// #336: the arrival note's wording (docs/design/player-paced.md §12). One page from each of the 24 saved arrivals of the
// first experiment, the turning point opened and pending as the code now does it. One build per arm (the arms differ
// only in prompt text): a = today's note, b = without the "do not tell it yet" sentence, c = without "THE STORY'S NEXT
// TURN" while the turning point is pending, d = without both. The input is the story's own next one, the same for every
// arm. After the page today's "was it told" question is asked and recorded. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/note-a
//   dotnet fsi --lib:.run/note-a -r:<each dll> spikes/events-336/note-ab.fsx <out.jsonl> <arm> <cap minutes>
// A cap of 0 plays nothing and prints each request's note (no model).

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
let arm = args[1]
let cap = TimeSpan.FromMinutes(float args[2])
let none = CancellationToken.None

let starts =
    JsonSerializer.Deserialize<Start list>(
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "player-paced", "set.json"))
    )

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

/// The saved pages up to the arrival, with the turning point opened on the last of them and waiting in its note.
let arrived (start: Start) =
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

    let world = Evolve.ofPages saved
    let arc = world.Arc.Value
    let turn = (StoryArc.turnOf 1 arc).Value
    let last = List.last saved

    let made =
        StoryArc.gathered world arc.Cast turn.Needs
        @ [ BeatOpened(turn.Key, last.Number) ]

    let note = Arrival(turn.What, Some world.Locations[world.PartyLocation].Name)
    let notebook = world.Notebook

    List.truncate (saved.Length - 1) saved
    @ [ { last with
            Arced = Some((last.Arced |> Option.defaultValue []) @ made)
            Plotted =
                Some
                    { notebook with
                        Pending = notebook.Pending @ [ note ] } } ]

if cap = TimeSpan.Zero then
    for index, start in List.indexed starts do
        let pages = arrived start
        let note = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false

        printfn
            "%s %d: arrival=%b wait=%b next=%b"
            arm
            index
            (note.Contains "this happens now")
            (note.Contains "do not tell it yet")
            (note.Contains "THE STORY'S NEXT TURN")
else
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let clock = Stopwatch.StartNew()

    let step (index: int) (start: Start) =
        task {
            try
                let pages = arrived start
                let scenario = scenarios[start.Scenario]
                let header = Runner.header None scenario start.Seed
                let before = Evolve.ofPages pages
                let! outcome, retried = Runner.withRetry (fun () -> Pipeline.turn engine header pages start.Input ignore none)

                match outcome with
                | Error error ->
                    File.AppendAllText(
                        out,
                        Json.serialize
                            {| Start = index
                               Arm = arm
                               Failed = error |}
                        + "\n"
                    )
                | Ok page ->
                    let! odds =
                        Shared.yesNoOdds
                            engine
                            "beatcheck"
                            ArcPrompts.beatRule
                            (ArcPrompts.beatQuestion start.Event page.Input page.Beat)
                            none

                    File.AppendAllText(
                        out,
                        Json.serialize
                            {| Start = index
                               Arm = arm
                               Event = start.Event
                               Place = before.Locations[before.PartyLocation].Name
                               Earlier = [ for earlier in List.rev pages |> List.truncate 2 |> List.rev -> earlier.Beat ]
                               Input = start.Input
                               Broken = Invariants.checkPage before page
                               Retried = retried
                               Strict = Notebook.yes odds
                               Odds = odds
                               Page = page |}
                        + "\n"
                    )
            with error ->
                File.AppendAllText(
                    out,
                    Json.serialize
                        {| Start = index
                           Arm = arm
                           Failed = error.Message |}
                    + "\n"
                )
        }

    (task {
        for index, start in List.indexed starts do
            if clock.Elapsed < cap then
                do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                do! step index start

        printfn "arm %s done at %.1f min" arm clock.Elapsed.TotalMinutes
    })
        .GetAwaiter()
        .GetResult()
