// Parked (#266): runs only on `claude/links-in-play-745cfe`, which keeps the ties call.
// #266 stage 2: the ties call on the frozen arcs (evals/ties, marks in docs/design/links-in-play.md section 7).
//   --check: no model; the frozen files read, every arc asks, and the size of each request.
//   otherwise (LM Studio only; ask for the GPU first): asks each arc `--repeats` times through ArcStep.ties, as play
//   would, and writes ties.jsonl and summary.json to evals/runs/<stamp>-<label>, plus read.md: repeat 1's ties beside
//   each arc for the reader, with no word of which are open, and read-open.md: the open ones.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/links-in-play/ties.fsx tune|marks [--check | <repeats> <label>]
#load "../refs.fsx"

open System
open System.IO
open System.Diagnostics
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Key: string; Source: string; Arc: Arc }

type Row =
    { Key: string
      Repeat: int
      Ties: Tie list
      Dropped: string list
      Error: string option
      Seconds: float }

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let items name =
    File.ReadAllLines(Path.Combine(root, "evals", "ties", name + ".jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<Item> >> Result.defaultWith failwith)

let nameOf (arc: Arc) key = (StoryArc.tryCast key arc |> Option.get).Name
let line (arc: Arc) (tie: Tie) = $"{nameOf arc tie.From} {tie.Kind} {nameOf arc tie.To}"

let sheet (items: Item list) (rows: Row list) (keep: Tie -> bool) =
    [ for item in items do
          match rows |> List.tryFind (fun row -> row.Key = item.Key && row.Repeat = 1) with
          | Some row when row.Ties |> List.exists keep ->
              yield $"## {item.Key}"
              yield ArcPrompts.arcText item.Arc
              yield "TIES:"

              for index, tie in row.Ties |> List.filter keep |> List.indexed do
                  yield $"{index + 1}. {line item.Arc tie}"

              yield ""
          | _ -> () ]

let play name repeats label =
    task {
        let items = items name
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let guard = ModelGuard.live mode
        let folder = Path.Combine(RunsRoot.folder root, RunsRoot.runId label)

        let! rows =
            [ for repeat in 1..repeats do
                  for item in items -> repeat, item ]
            |> Shared.inOrder (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure guard "before an arc"
                    let clock = Stopwatch.StartNew()
                    let! result = ArcStep.ties engine item.Arc CancellationToken.None

                    let ties, dropped, error =
                        match result with
                        | Ok(ties, dropped) -> ties, dropped, None
                        | Error error -> [], [], Some error

                    return
                        { Key = item.Key
                          Repeat = repeat
                          Ties = ties
                          Dropped = dropped
                          Error = error
                          Seconds = clock.Elapsed.TotalSeconds }
                })

        let withOpen =
            items
            |> List.filter (fun item ->
                let hits = rows |> List.filter (fun row -> row.Key = item.Key && row.Ties |> List.exists _.Open)
                hits.Length * 2 > repeats)

        let ties = rows |> List.collect _.Ties
        let seconds = rows |> List.map _.Seconds

        let summary =
            {| Set = name
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Arcs = items.Length
               ArcsWithAnOpenTie = withOpen.Length
               Ties = ties.Length
               Open = ties |> List.filter _.Open |> List.length
               ByKind = ties |> List.countBy (_.Kind >> string)
               Dropped = rows |> List.collect _.Dropped
               Failed = rows |> List.choose _.Error
               SecondsP50 = Stats.percentile 0.5 seconds
               SecondsP95 = Stats.percentile 0.95 seconds |}

        Directory.CreateDirectory folder |> ignore
        File.WriteAllLines(Path.Combine(folder, "ties.jsonl"), rows |> List.map Json.serialize)
        File.WriteAllText(Path.Combine(folder, "summary.json"), Json.serialize summary)
        File.WriteAllLines(Path.Combine(folder, "read.md"), sheet items rows (fun _ -> true))
        File.WriteAllLines(Path.Combine(folder, "read-open.md"), sheet items rows _.Open)
        printfn $"{Json.serialize summary}\nwritten: {folder}"
    }

match arguments with
| [ name; "--check" ] ->
    let items = items name

    for item in items do
        let people = Ties.people item.Arc
        let request = ArcPrompts.tiesUser item.Arc

        if people.Length < 2 || Schema.arcTies(people |> List.map _.Name) = "" then
            failwith $"{item.Key} would not ask"

        if name = "tune" then
            printfn $"{item.Key}: {people.Length} people, request {request.Length} characters"

    printfn $"{name}: {items.Length} arcs, all ask"

    if name = "tune" then
        printfn $"\n{ArcPrompts.tiesUser items.Head.Arc}\n\n{Schema.arcTies (Ties.people items.Head.Arc |> List.map _.Name)}"
| [ name; repeats; label ] -> (play name (int repeats) label).GetAwaiter().GetResult()
| _ -> eprintfn "usage: ties.fsx tune|marks [--check | <repeats> <label>]"
