// #288 first experiment (docs/design/player-paced.md §11): from each frozen arrival at the turning point's place, three
// pages, head beside new. One build; in `new` the pages start with "this happens now" pending for the turning point.
// The first input is the story's own next one, the same for both arms; inputs 2 and 3 are each arm's own player-bot.
// Page 1 of every start is played before any page 2, so a run stopped by the cap still has whole pages. After each page
// the plot step's strict question ("did it happen?") is asked and recorded in both arms. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/front-build
//   dotnet fsi --lib:.run/front-build -r:.run/front-build/<each dll> spikes/player-paced/play.fsx <out.jsonl> <half: 0|1> <cap minutes>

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
      Page: int
      Event: string
      Input: string }

let args = fsi.CommandLineArgs |> Array.skip 1
let out = args[0]
let half = int args[1]
let cap = TimeSpan.FromMinutes(float args[2])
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

/// The pages with the pending notes of the last page's notebook changed.
let repend (change: DmNote list -> DmNote list) (pages: Page list) =
    let notebook = (Evolve.ofPages pages).Notebook
    let last = List.last pages

    List.truncate (pages.Length - 1) pages
    @ [ { last with
            Plotted =
                Some
                    { notebook with
                        Pending = change notebook.Pending } } ]

/// The scenario's own persona; a scripted story's later inputs come from the cooperative player of its opening.
let persona (scenario: Runner.Scenario) =
    match scenario.Player with
    | Runner.Bot(persona, _) -> persona
    | Runner.Scripted _ ->
        match scenarios[$"{scenario.Opening}-cooperative"].Player with
        | Runner.Bot(persona, _) -> persona
        | Runner.Scripted _ -> failwith "no cooperative player"

let input (scenario: Runner.Scenario) (pages: Page list) =
    task {
        let persona = persona scenario

        let bot =
            Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot persona) 0.9f

        let! result, _, _ = Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt pages) none

        match result with
        | Ok move when move.Input.Trim() <> "" -> return move.Input.Trim()
        | Ok _ -> return failwith "the player-bot wrote nothing"
        | Error error -> return failwith error
    }

type Story =
    { Index: int
      Start: Start
      Arm: string
      Scenario: Runner.Scenario
      mutable Pages: Page list
      mutable Dead: bool }

let asked (event: string) (turn: Beat) (page: Page) =
    task {
        let! odds =
            Shared.yesNoOdds
                engine
                "beatcheck"
                ArcPrompts.beatRule
                (ArcPrompts.beatQuestion turn.What page.Input page.Beat)
                none

        return Notebook.yes odds, odds
    }

let step (story: Story) (number: int) =
    task {
        let header = Runner.header None story.Scenario story.Start.Seed

        try
            let! said =
                if number = 1 then
                    Threading.Tasks.Task.FromResult story.Start.Input
                else
                    input story.Scenario story.Pages

            let before = Evolve.ofPages story.Pages
            let! outcome, retried = Runner.withRetry (fun () -> Pipeline.turn engine header story.Pages said ignore none)

            match outcome with
            | Error error ->
                story.Dead <- true

                emit
                    {| Start = story.Index
                       Arm = story.Arm
                       Turn = number
                       Failed = error |}
            | Ok page ->
                let turn = before.Arc |> Option.bind (StoryArc.turnOf 1)

                let! strict =
                    match turn with
                    | Some turn -> asked story.Start.Event turn page
                    | None -> Threading.Tasks.Task.FromResult((false, []))

                story.Pages <- story.Pages @ [ page ]

                if number < 3 then
                    let! plotted = PlotStep.plotStep (PlotStep.plotter engine) story.Pages none
                    let arced = plotted.Arc @ plotted.Looks

                    let last =
                        { page with
                            Plotted = plotted.Notebook |> Option.orElse page.Plotted
                            Arced = if arced.IsEmpty then page.Arced else Some arced }

                    story.Pages <- List.truncate (story.Pages.Length - 1) story.Pages @ [ last ]

                emit
                    {| Start = story.Index
                       Arm = story.Arm
                       Turn = number
                       Input = said
                       Broken = Invariants.checkPage before page
                       Retried = retried
                       Strict = fst strict
                       Odds = snd strict
                       Page = List.last story.Pages |}
        with error ->
            story.Dead <- true

            emit
                {| Start = story.Index
                   Arm = story.Arm
                   Turn = number
                   Failed = error.Message |}
    }

let clock = Stopwatch.StartNew()

(task {
    let stories =
        [ for index, start in List.indexed starts do
              if index % 2 = half then
                  let saved =
                      match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
                      | Error error -> failwithf "%A" error
                      | Ok stories ->
                          stories
                          |> Seq.pick (fun (name, seed, pages) ->
                              if name = start.Scenario && seed = start.Seed then
                                  Some(pages |> List.ofSeq |> List.filter (fun page -> page.Number <= start.Page))
                              else
                                  None)

                  for arm in (if index % 4 < 2 then [ "new"; "head" ] else [ "head"; "new" ]) do
                      yield
                          { Index = index
                            Start = start
                            Arm = arm
                            Scenario = scenarios[start.Scenario]
                            Pages =
                              if arm = "new" then
                                  repend (fun notes -> notes @ [ Complication(Some start.Event) ]) saved
                              else
                                  saved
                            Dead = false } ]

    for number in 1..3 do
        for story in stories do
            if not story.Dead && clock.Elapsed < cap then
                do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                do! step story number

        printfn "half %d: pages %d done at %.1f min" half number clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
