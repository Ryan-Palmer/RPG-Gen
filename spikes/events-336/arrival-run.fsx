// #336: the call on arrival (docs/design/player-paced.md §12): one turn from each saved start of the named sets, with
// the story's own next input, through `Pipeline.turn` as play runs it. Needs Gemma in eval mode.
// `fresh-set.json`: the party is at the place already. `travel-set.json`: the input takes it there.
//   dotnet build src/RPGGen.Eval -o .run/call-build
//   dotnet fsi --lib:.run/call-build -r:<each dll> spikes/events-336/arrival-run.fsx <out.jsonl> <cap minutes> <set.json>...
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

let sets = args |> Array.skip 2 |> List.ofArray

let read (set: string) =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set)))

let starts = sets |> List.collect read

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

    // The real `arrive` with a question that says no: what the arrival adds to each page, checked as a page is.
    for index, start in List.indexed starts do
        let pages = saved start
        let before = Evolve.ofPages pages

        let draft =
            { List.last pages with
                Number = pages.Length
                Input = start.Input
                Events = []
                Arced = None
                Plotted = None }

        let no _ _ _ = Tasks.Task.FromResult false

        match (ArcStep.arrive no (pages @ [ draft ])).GetAwaiter().GetResult() with
        | None -> printfn "%d: nothing" index
        | Some arriving ->
            let drafted = { draft with Events = arriving.Events }
            let broken = Invariants.checkPage before drafted
            let made = arriving.Events |> List.filter _.IsCharacterCreated |> List.length
            printfn "%d: events %d, people made %d, broken %A" index arriving.Events.Length made broken

            if made > 0 then
                let after = Evolve.ofPages (pages @ [ drafted ])
                let what = defaultArg arriving.Tell ""
                let seen = PlayersView.seenOn (pages @ [ drafted ]) [] what after
                printfn "---- slice for %d, telling: %s\n%s\n----" index what (Slice.narratorsState seen pages)
                for event in arriving.Events do
                    match event with
                    | CharacterCreated person -> printfn "secret role of %s: %s" person.Name person.Concept
                    | _ -> ()
else
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let clock = Stopwatch.StartNew()
    let none = CancellationToken.None

    let step (set: string) (index: int) (start: Start) =
        task {
            try
                let pages = saved start
                let header = Runner.header None scenarios[start.Scenario] start.Seed
                let before = Evolve.ofPages pages
                let! outcome, retried = Runner.withRetry (fun () -> Pipeline.turn engine header pages start.Input ignore none)

                match outcome with
                | Error error ->
                    File.AppendAllText(out, Json.serialize {| Set = set; Start = index; Failed = error |} + "\n")
                | Ok page ->
                    let after = Evolve.ofPages (pages @ [ page ])

                    let bound = Evolve.fold after (StoryArc.bind after page.Number page.Events)

                    // Why the page told it or did not.
                    let reason =
                        if page.Events |> List.exists _.IsBeatOpened then "written"
                        elif page.Events |> List.exists _.IsBeatReached then "told already"
                        elif after.Combat.IsSome then "fight"
                        elif not (Deaths.between before after).IsEmpty then "death"
                        elif (StoryArc.arrival (pages @ [ page ]) bound).IsSome then "call failed or gave nothing"
                        else "the party is not at the place"

                    File.AppendAllText(
                        out,
                        Json.serialize
                            {| Set = set
                               Start = index
                               Reason = reason
                               Moved = after.PartyLocation <> before.PartyLocation
                               After = after.Locations[after.PartyLocation].Name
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
                File.AppendAllText(out, Json.serialize {| Set = set; Start = index; Failed = error.Message |} + "\n")
        }

    (task {
        for set in sets do
            for index, start in List.indexed (read set) do
                if clock.Elapsed < cap then
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                    do! step set index start

        printfn "done at %.1f min" clock.Elapsed.TotalMinutes
    })
        .GetAwaiter()
        .GetResult()
