// #335 whole-story eval (the plan: docs/design/arrival-335.md). From each frozen opening (page 0, with its arc), ten
// turn pages by a cooperative player told to make for the turning point's place. Run once with head's build and once
// with new's; each does the opening's plot step itself. Page 1 of every story is played before any page 2. Uses only
// what both builds have. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/<arm>-build
//   dotnet fsi --lib:.run/<arm>-build -r:<each dll> spikes/arrival-335/play.fsx <out.jsonl> <cap minutes>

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

let turns = 10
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
           Page = List.last story.Pages |}

let step (story: Story) (number: int) =
    task {
        try
            let header = Runner.header None story.Scenario story.Start.Seed

            let bot =
                Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot story.Persona) 0.9f

            let! move, _, _ =
                Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt story.Pages
                 + $"\n\nThe party means to get to {story.Start.Place}: make your way there, and once there deal with what you find.")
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
                              Some(Seq.head pages)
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
                    Dead = false } ]

    for story in stories do
        if clock.Elapsed < cap then
            do! plot story
            write story 0 "" (box [])

    for number in 1..turns do
        for story in stories do
            if not story.Dead && clock.Elapsed < cap then
                do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                do! step story number

        printfn "pages %d done at %.1f min" number clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
