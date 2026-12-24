// #336: the call on arrival on the fresh set (docs/design/player-paced.md §12): one turn from each of the 24 saved
// arrivals, with the story's own next input, through `Pipeline.turn` as play runs it. Needs Gemma in eval mode.
//   dotnet build src/RPGGen.Eval -o .run/call-build
//   dotnet fsi --lib:.run/call-build -r:<each dll> spikes/events-336/arrival-run.fsx <out.jsonl> <cap minutes>
// A cap of 0 plays nothing: it prints, for each start, whether the arrival is due on the next page.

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
let cap = TimeSpan.FromMinutes(float args[1])

let starts =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "fresh-set.json")))

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

let saved (start: Start) =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok stories ->
        stories
        |> Seq.pick (fun (name, seed, pages) ->
            if name = start.Scenario && seed = start.Seed then
                Some(pages |> List.ofSeq |> List.filter (fun page -> page.Number <= start.Page))
            else
                None)

/// Whether the turning point is due on the page after `pages`, were the party to stay where it is.
let due (pages: Page list) =
    let next =
        { List.last pages with
            Number = pages.Length
            Events = []
            Arced = None }

    let pages = pages @ [ next ]
    StoryArc.arrival pages (Evolve.ofPages pages) |> Option.isSome

if cap = TimeSpan.Zero then
    let found = starts |> List.map (saved >> due)
    let count = found |> List.filter id |> List.length
    printfn "due on the next page: %d of %d" count found.Length
    printfn "not due: %A" [ for index, one in List.indexed found do
                                if not one then
                                    index ]
else
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let clock = Stopwatch.StartNew()
    let none = CancellationToken.None

    let step (index: int) (start: Start) =
        task {
            try
                let pages = saved start
                let header = Runner.header None scenarios[start.Scenario] start.Seed
                let before = Evolve.ofPages pages
                let! outcome, retried = Runner.withRetry (fun () -> Pipeline.turn engine header pages start.Input ignore none)

                match outcome with
                | Error error ->
                    File.AppendAllText(out, Json.serialize {| Start = index; Failed = error |} + "\n")
                | Ok page ->
                    File.AppendAllText(
                        out,
                        Json.serialize
                            {| Start = index
                               Event = start.Event
                               Place = before.Locations[before.PartyLocation].Name
                               Earlier = [ for earlier in List.rev pages |> List.truncate 2 |> List.rev -> earlier.Beat ]
                               Input = start.Input
                               Broken = Invariants.checkPage before page
                               Retried = retried
                               Page = page |}
                        + "\n"
                    )
            with error ->
                File.AppendAllText(out, Json.serialize {| Start = index; Failed = error.Message |} + "\n")
        }

    (task {
        for index, start in List.indexed starts do
            if clock.Elapsed < cap then
                do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                do! step index start

        printfn "done at %.1f min" clock.Elapsed.TotalMinutes
    })
        .GetAwaiter()
        .GetResult()
