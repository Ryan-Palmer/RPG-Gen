// #288 step 1 (docs/design/books-end.md §7): play 3 pages on from each frozen start, head beside new. The arms are one
// build: in `new` the outcome's pending note is "this happens now" (Complication) instead of "away from the party"
// (Meanwhile), and after page 1 it is told once more when the model says the page did not show it. The first input is
// the same for both arms; inputs 2 and 3 are each arm's own player-bot. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/front-build
//   dotnet fsi --lib:.run/front-build -r:.run/front-build/<each dll> spikes/books-end/play.fsx <out.jsonl> <half: 0|1> <cap minutes>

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
      Outcome: string }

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

let input (scenario: Runner.Scenario) (pages: Page list) =
    task {
        let persona =
            match scenario.Player with
            | Runner.Bot(persona, _) -> persona
            | Runner.Scripted _ -> failwith "a scripted scenario"

        let bot =
            Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot persona) 0.9f

        let! result, _, _ = Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt pages) none

        match result with
        | Ok move when move.Input.Trim() <> "" -> return move.Input.Trim()
        | Ok _ -> return failwith "the player-bot wrote nothing"
        | Error error -> return failwith error
    }

let shownRule =
    "You check one page of a story. Say whether the event happens on this page: the party sees it, hears it or is caught in it. A sign, a hint or a threat of it is not enough."

let shown (outcome: string) (page: Page) =
    task {
        let question (order: string list) =
            $"EVENT: {outcome}\n\nTHE PAGE:\n{page.Narration}\n\nDoes the event happen on this page? Answer {order[0]} or {order[1]}."

        let! odds = Shared.yesNoOdds engine "cluecheck" shownRule question none
        return Notebook.yes odds, odds
    }

let play (index: int) (start: Start) (arm: string) (scenario: Runner.Scenario) (saved: Page list) (first: string) =
    task {
        let header = Runner.header None scenario start.Seed

        let outcomeNote =
            fun (notes: DmNote list) ->
                notes
                |> List.map (fun note ->
                    if note = Meanwhile start.Outcome then
                        Complication(Some start.Outcome)
                    else
                        note)

        let mutable pages = if arm = "new" then repend outcomeNote saved else saved

        for turn in 1..3 do
            try
                let! said = if turn = 1 then Threading.Tasks.Task.FromResult first else input scenario pages
                let before = Evolve.ofPages pages

                let! outcome, retried =
                    Runner.withRetry (fun () -> Pipeline.turn engine header pages said ignore none)

                match outcome with
                | Error error ->
                    emit
                        {| Start = index
                           Arm = arm
                           Turn = turn
                           Failed = error |}
                | Ok page ->
                    let broken = Invariants.checkPage before page
                    pages <- pages @ [ page ]
                    let mutable asked = None

                    if turn < 3 then
                        let! step = PlotStep.plotStep (PlotStep.plotter engine) pages none
                        let arced = step.Arc @ step.Looks

                        let last =
                            { page with
                                Plotted = step.Notebook |> Option.orElse page.Plotted
                                Arced = if arced.IsEmpty then page.Arced else Some arced }

                        pages <- List.truncate (pages.Length - 1) pages @ [ last ]

                        if arm = "new" && turn = 1 then
                            let! yes, odds = shown start.Outcome page
                            asked <- Some {| Shown = yes; Odds = odds |}

                            if not yes then
                                pages <- repend (fun notes -> notes @ [ Complication(Some start.Outcome) ]) pages

                    emit
                        {| Start = index
                           Arm = arm
                           Turn = turn
                           Input = said
                           Broken = broken
                           Retried = retried
                           Asked = asked
                           Page = List.last pages |}
            with error ->
                emit
                    {| Start = index
                       Arm = arm
                       Turn = turn
                       Failed = error.Message |}
    }

let clock = Stopwatch.StartNew()

(task {
    for index, start in List.indexed starts do
        if index % 2 = half && clock.Elapsed < cap then
            do! ModelGuard.ensure (ModelGuard.live mode) "before a start"

            let stories =
                match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
                | Ok stories -> stories
                | Error error -> failwithf "%A" error

            let saved =
                stories
                |> Seq.pick (fun (name, seed, pages) ->
                    if name = start.Scenario && seed = start.Seed then
                        Some(pages |> List.ofSeq |> List.filter (fun page -> page.Number <= start.Page))
                    else
                        None)

            let scenario = scenarios[start.Scenario]
            let! first = input scenario saved

            for arm in (if index % 4 < 2 then [ "new"; "head" ] else [ "head"; "new" ]) do
                do! play index start arm scenario saved first

            printfn "start %d done at %.1f min" index clock.Elapsed.TotalMinutes

    printfn "finished half %d at %.1f min" half clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
