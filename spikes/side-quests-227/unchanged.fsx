// #227, offline (no model): a story with no side quest is played exactly as before. For every page of saved arc runs,
// what the arc and the notebook make of the story so far: drift, the revision trigger, the beat brought to the party,
// the arc's part of the plot step (`ArcStep.after`), the notebook moved on (`Notebook.advance`), the Resolver's note and
// the plotter's lines. Then the whole plot step after the page (`PlotStep.plotStep`, so `ArcStep.before`, the side
// questions, `Notebook.needs`, `Notebook.merge` and the revision too), with the page's own saved step taken off, against
// a fake model: every prompt and question it is sent, in order, and what the step records. Twice: a model that says yes
// to everything, and one whose yes or no depends on the question's words. A run or a story this build cannot read is
// skipped, and its line says so (a story line that differs between two builds is then a difference too). The arc
// writer's requests are compared without the words on hubs that slice 2 of #272 added to them. Run it in a checkout of each build and compare the two outputs (no difference: unchanged).
//
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/side-quests-227/unchanged.fsx <run folder>...
#load "../refs.fsx"

open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let stories (run: string) =
    File.ReadLines(Path.Combine(run, "pages.jsonl"))
    |> Seq.map (fun line ->
        let saved = (JsonDocument.Parse line).RootElement
        let page = Json.deserialize<Page>(saved.GetProperty("Page").GetRawText())

        $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""",
        (match page with
         | Ok page -> page
         | Error error -> failwith $"{run}: {error}"))
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd)

/// The arc writer never offers jobs here (`ArcWriter.Hooks`, #272, is left as the build makes it: none).
let writer =
    ArcStep.writer (Shared.create (new System.Net.Http.HttpClient()) Llm.defaults)

let withoutHubs (prompt: string) =
    prompt
        .Replace(
            " Hub: Hub for a place where strangers come and go and could hear of paid work (a village, an inn, a market), else NotHub.",
            ""
        )
        .Replace("Safety, Hub as before", "Safety as before")

let hash (text: string) =
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes text)

/// The plot step after the last of `pages`: every call with its words, then what it records.
let step (yes: string -> bool) (pages: Page list) =
    let sent = ConcurrentQueue<string>()

    let odds agent rule (question: string list -> string) (_: CancellationToken) =
        let asked = $"{agent}|{rule}|" + question [ "YES"; "NO" ] + "|" + question [ "NO"; "YES" ]
        sent.Enqueue asked
        let answer = if yes asked then Map [ "YES", 1.0; "NO", 0.0 ] else Map [ "YES", 0.0; "NO", 1.0 ]
        Task.FromResult [ Some answer; Some answer ]

    // The arc writer's own words are not needed: a failed call is recorded and the step goes on.
    let written (name: string) (prompt: string) =
        sent.Enqueue $"{name}|{withoutHubs prompt}"
        Task.FromResult(Error "no model")

    let scene: Plot.Scene =
        { Question = "What does the party do now?"
          Endings = [ "it ends" ] }

    let plotter: PlotStep.Plotter =
        { Odds = odds
          Plan =
            fun _ prompt _ ->
                sent.Enqueue $"plan|{prompt}"

                Task.FromResult(
                    Ok(
                        { Secrets =
                            [ { Truth = "A truth of the plotter's own."
                                Clues =
                                  [ { Clue = "a first sign"
                                      Where = Anywhere "" }
                                    { Clue = "a second sign"
                                      Where = Anywhere "" } ] } ]
                          Clocks =
                            [ { Owner = OwnerId "nobody"
                                Wants = "to be done"
                                Steps = [ "one"; "two"; "three" ]
                                Pace = ClockPace.Steady
                                Name = "A new danger" } ]
                          Scene = scene }
                        : Plot.Plan
                    )
                )
          Scene =
            fun prompt _ ->
                sent.Enqueue $"scene|{prompt}"
                Task.FromResult(Ok({ Scene = scene }: Plot.NextScene))
          Arc =
            Some
                { writer with
                    Spine = fun prompt _ -> written "spine" prompt
                    Detail = fun prompt _ -> written "detail" prompt
                    Routes = fun _ _ prompt _ -> written "routes" prompt
                    Move = fun _ _ -> failwith "not asked"
                    Surrounds = fun _ _ -> failwith "not asked"
                    Revise = fun ids prompt _ -> written $"revise %A{ids}" prompt
                    Odds = odds
                    Noted = ignore }
          Looks = None }

    let before =
        List.updateAt
            (pages.Length - 1)
            { List.last pages with
                Arced = None
                Plotted = None }
            pages

    let result = (PlotStep.plotStep plotter before CancellationToken.None).GetAwaiter().GetResult()
    sent.Count, String.concat "\n" sent + Json.serialize (result.Arc, result.Notebook, result.Problem)

let lines (run: string) (key: string, story: Page list) =
    [| for count in 1 .. story.Length do
           let pages = List.truncate count story
           let world = Evolve.ofPages pages

           let read =
               StoryArc.drift pages,
               StoryArc.trigger pages,
               StoryArc.comesHome pages |> Option.map _.Key,
               Json.serialize (ArcStep.after pages world.Notebook),
               Json.serialize (Notebook.advance pages Notebook.noAnswers),
               NotebookPrompts.notebookNote world pages,
               ArcPrompts.plotLines world pages

           let calls, all = step (fun _ -> true) pages
           let calls', mixed = step (fun asked -> (hash asked)[0] < 128uy) pages
           let hex (text: string) = System.Convert.ToHexString(hash text)
           let read = $"%A{read}"
           $"{Path.GetFileName run} {key} p{count - 1} drift {StoryArc.drift pages} arc {world.Arc.IsSome} calls {calls} {calls'} {hex read} {hex all} {hex mixed}" |]

let firstLine (error: exn) = error.Message.Split('\n') |> Array.head |> _.Trim()

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let name = Path.GetFileName run

    try
        stories run
        |> List.toArray
        |> Array.Parallel.collect (fun (key, story) ->
            try
                lines run (key, story)
            with error ->
                [| $"SKIPPED {name} {key}: {firstLine error}" |])
        |> Array.iter (printfn "%s")
    with error ->
        printfn "SKIPPED %s: %s" name (firstLine error)
