// #258, live (Gemma in LM Studio): draft the story arc for a set of opening worlds with this build's real arc writer
// (ArcStep.draft: the spine, act 1's beats and their routes, with code's checks), and write down every person, creature,
// place and thing it cast, with the kind it gave (docs/design/revealed-look.md §10). The kind is written as the build's own
// word, so the same script runs on a build from before Creature.
// Output, in evals/runs/<stamp>-<label>/ of the main checkout (RunsRoot.folder): cast.tsv (case, sort, repeat, name, role,
// kind, wants) and drafts.tsv (case, sort, repeat, seconds, spine calls, detail calls, routes calls, outcome). Only counts
// are printed, so whoever runs it does not read the frozen cases.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/everyday-look-258/casts.fsx <cases.json | openings> <label> <repeats>
#load "../refs.fsx"

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let source, label, repeats =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ source; label; repeats ] -> source, label, int repeats
    | _ -> failwith "usage: casts.fsx <cases.json | openings> <label> <repeats>"

let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

type Case =
    { Id: string
      Sort: string
      Spec: Setup.OpeningSpec }

/// A frozen case: its own world and start, with the party, weather and hour of a ready-made opening.
let private ofJson (element: JsonElement) =
    let field (name: string) = element.GetProperty(name).GetString() |> string
    let ready = Samples.openings[field "Party"]

    { Id = field "Id"
      Sort = field "Sort"
      Spec =
        { ready with
            Bible =
                { Title = field "Title"
                  Genre = field "Genre"
                  Tone = field "Tone"
                  Magic = field "Magic"
                  Limits = field "Limits"
                  ArtStyle = field "ArtStyle" }
            StartName = field "StartName"
            StartDescription = field "StartDescription"
            StartVisual = field "StartVisual" } }

let cases =
    if source = "openings" then
        [ for KeyValue(id, spec) in Samples.openings do
              { Id = id
                Sort = "ordinary"
                Spec = spec } ]
    else
        use json = JsonDocument.Parse(File.ReadAllText source)
        [ for element in json.RootElement.EnumerateArray() -> ofJson element ]

let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')

let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult() |> ModelGuard.modeName
let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let writer = ArcStep.writer (Shared.create http Llm.defaults)

/// One draft: its row, and a row for each cast entry the arc keeps.
let draft (case: Case) (repeat: int) =
    let calls = ConcurrentQueue<string>()

    let counted: ArcStep.ArcWriter =
        { writer with
            Spine =
                fun prompt ct ->
                    calls.Enqueue "spine"
                    writer.Spine prompt ct
            Detail =
                fun prompt ct ->
                    calls.Enqueue "detail"
                    writer.Detail prompt ct
            Routes =
                fun beats sites prompt ct ->
                    calls.Enqueue "routes"
                    writer.Routes beats sites prompt ct }

    let world =
        match Setup.opening case.Spec with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error problems -> failwith $"""{case.Id}: {String.Join("; ", problems)}"""

    let clock = Diagnostics.Stopwatch.StartNew()

    let events, outcome =
        match (ArcStep.draft counted world [] world.PartyLocation 0 CancellationToken.None).GetAwaiter().GetResult() with
        | Ok(events, None) -> events, "whole"
        | Ok(events, Some problem) -> events, $"no detail: {problem}"
        | Error problem -> [], $"no arc: {problem}"

    let count (name: string) = calls |> Seq.filter ((=) name) |> Seq.length |> string

    let entries =
        (Evolve.fold world events).Arc
        |> Option.map _.Cast
        |> Option.defaultValue []
        // The start place is code's own entry.
        |> List.filter (fun entry -> entry.Role <> "where the story begins")

    let key = [ case.Id; case.Sort; string repeat ]

    key
    @ [ clock.Elapsed.TotalSeconds.ToString "0.0"; count "spine"; count "detail"; count "routes"; outcome ],
    entries
    |> List.map (fun entry ->
        key @ [ entry.Name; entry.Role; string entry.Kind; Option.defaultValue "" entry.Wants ])

let line (cells: string list) = cells |> List.map clean |> String.concat "\t"

let results =
    [ for repeat in 1..repeats do
          for case in cases -> draft case repeat ]

let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
Directory.CreateDirectory folder |> ignore
File.WriteAllLines(Path.Combine(folder, "drafts.tsv"), results |> List.map (fst >> line))
File.WriteAllLines(Path.Combine(folder, "cast.tsv"), results |> List.collect snd |> List.map line)
File.WriteAllText(Path.Combine(folder, "settings.txt"), $"build {BuildStamp.current.Commit}; mode {mode}; repeats {repeats}; {source}")

let kinds =
    results
    |> List.collect snd
    |> List.countBy (List.item 5)
    |> List.map (fun (kind, count) -> $"{kind} {count}")
    |> String.concat ", "

let whole = results |> List.filter (fun (row, _) -> List.last row = "whole") |> List.length
printfn $"written: {folder}; build {BuildStamp.current.Commit}; mode {mode}; drafts {results.Length}, whole {whole}; {kinds}"
