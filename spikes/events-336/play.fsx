// #336 whole-story run (the plan: docs/design/player-paced.md section 12). From each frozen opening (page 0, with its
// arc, its act 1 not yet detailed), the plot step details the act and drafts its events, then a cooperative player is
// told to make for the first event's place, and two pages after its note is written (or after page 4) for the turning point's
// place (#335's marks). A story stops two pages after the turning point opens, or at eight turn pages. All ten openings
// are drafted; seven are played.
// Page 1 of every story is played before any page 2. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/ev-build
//   dotnet fsi --lib:.run/ev-build -r:<each dll> spikes/events-336/play.fsx <out.jsonl> <cap minutes>

open System
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Start =
    { Run: string
      Scenario: string
      Seed: int
      Place: string
      Event: string }

let turns = 8
let played = [ 0; 1; 4; 5; 7; 8; 9 ]
let args = fsi.CommandLineArgs |> Array.skip 1
let out = args[0]
let cap = TimeSpan.FromMinutes(float args[1])
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
let none = CancellationToken.None

let starts =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "set.json")))

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

let private emit (row: obj) =
    File.AppendAllText(out, Json.serialize row + "\n")

type Story =
    { Index: int
      Start: Start
      Scenario: Runner.Scenario
      Persona: EvalPrompts.Persona
      mutable Pages: Page list
      mutable Target: string
      mutable ToldAt: int option
      mutable Turn: string
      mutable OpenedAt: int option
      mutable Dead: bool }

let private plot (story: Story) =
    task {
        let! plotted = PlotStep.plotStep (PlotStep.plotter engine) story.Pages none
        let arced = plotted.Arc @ plotted.Looks
        let last = List.last story.Pages

        story.Pages <-
            List.truncate (story.Pages.Length - 1) story.Pages
            @ [ { last with
                    Plotted = plotted.Notebook |> Option.orElse last.Plotted
                    Arced = if arced.IsEmpty then last.Arced else Some arced } ]
    }

let private write (story: Story) (number: int) (input: string) (broken: obj) =
    let world = Evolve.ofPages story.Pages

    emit
        {| Start = story.Index
           Turn = number
           Input = input
           Broken = broken
           Place = (world.Locations.TryFind world.PartyLocation |> Option.map _.Name |> Option.toObj)
           Target = story.Target
           Told =
            defaultArg (List.last story.Pages).Arced []
            |> List.exists (fun event -> event.IsHappeningTold)
           Page = List.last story.Pages |}

let step (story: Story) (number: int) =
    task {
        try
            if number > (story.ToldAt |> Option.map ((+) 2) |> Option.defaultValue 4) then
                story.Target <- story.Turn

            let header = Runner.header None story.Scenario story.Start.Seed

            let bot =
                Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot story.Persona) 0.9f

            let! move, _, _ =
                Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt story.Pages
                 + $"\n\nThe party means to get to {story.Target}: make your way there, and once there deal with what you find.")
                    none

            let said =
                match move with
                | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                | _ -> "We press on."

            let before = Evolve.ofPages story.Pages
            let! outcome, _ = Runner.withRetry (fun () -> Pipeline.turn engine header story.Pages said ignore none)

            match outcome with
            | Error error ->
                story.Dead <- true
                emit {| Start = story.Index; Turn = number; Failed = error |}
            | Ok page ->
                story.Pages <- story.Pages @ [ page ]
                do! plot story

                if
                    story.ToldAt.IsNone
                    && defaultArg (List.last story.Pages).Arced [] |> List.exists (fun event -> event.IsHappeningCame)
                then
                    story.ToldAt <- Some number

                if
                    story.OpenedAt.IsNone
                    && defaultArg (List.last story.Pages).Arced [] |> List.exists (fun event -> event.IsBeatOpened)
                then
                    story.OpenedAt <- Some number

                write story number said (box (Invariants.checkPage before (List.last story.Pages)))
        with error ->
            story.Dead <- true
            emit {| Start = story.Index; Turn = number; Failed = error.Message |}
    }

let clock = Stopwatch.StartNew()

(task {
    let stories =
        [ for index, start in List.indexed starts do
              let opening =
                  match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
                  | Error error -> failwithf "%A" error
                  | Ok found ->
                      found
                      |> Seq.pick (fun (name, seed, pages) ->
                          if name = start.Scenario && seed = start.Seed then
                              let opening = Seq.head pages

                              Some
                                  { opening with
                                      Events =
                                          opening.Events |> List.filter (fun event -> not event.IsActDetailed) }
                          else
                              None)

              let scenario = scenarios[start.Scenario]
              let cooperative = scenarios[$"{scenario.Opening}-cooperative"]

              let persona =
                  match cooperative.Player with
                  | Runner.Bot(persona, _) -> persona
                  | Runner.Scripted _ -> failwith "no cooperative player"

              yield
                  { Index = index
                    Start = start
                    Scenario = scenario
                    Persona = persona
                    Pages = [ { opening with Plotted = None; Arced = None } ]
                    Target = ""
                    ToldAt = None
                    Turn = ""
                    OpenedAt = None
                    Dead = false } ]

    for story in stories do
        if clock.Elapsed < cap then
            do! ModelGuard.ensure (ModelGuard.live mode) "before a draft"
            do! plot story
            let world = Evolve.ofPages story.Pages
            let cast = world.Arc |> Option.map _.Cast |> Option.defaultValue []

            let name key =
                cast
                |> List.tryFind (fun entry -> entry.Key = key)
                |> Option.map _.Name
                |> Option.defaultValue "?"

            let drafted =
                [ for happening in world.Happenings do
                      let (OnArrival place) = happening.When

                      yield
                          {| Place = name place
                             What = happening.What
                             Needs = List.map name happening.Needs |} ]

            story.Turn <-
                world.Arc
                |> Option.bind (fun arc -> StoryArc.turnOf 1 arc |> Option.bind (StoryArc.placeOf arc))
                |> Option.map _.Name
                |> Option.defaultValue "somewhere new"

            match drafted with
            | first :: _ -> story.Target <- first.Place
            | [] -> story.Target <- story.Turn

            if not (List.contains story.Index played) then
                story.Dead <- true

            let turn =
                world.Arc |> Option.bind (StoryArc.turnOf 1) |> Option.map _.What |> Option.toObj

            emit
                {| Start = story.Index
                   Drafted = drafted
                   TurningPoint = turn
                   Cast = [ for entry in cast -> $"{entry.Name} ({entry.Kind}): {entry.Role}" ] |}

            write story 0 "" (box [])
            printfn "story %d drafted %d at %.1f min" story.Index drafted.Length clock.Elapsed.TotalMinutes

    for number in 1..turns do
        for story in stories do
            if
                not story.Dead
                && clock.Elapsed < cap
                && (story.OpenedAt |> Option.forall (fun opened -> number <= opened + 2))
            then
                do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                do! step story number

        printfn "pages %d done at %.1f min" number clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
