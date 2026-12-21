// #258, live (Gemma in LM Studio): ask the look writer again for every look a saved story run wrote, over the same
// pages, so a prompt change is read head against new on the same asks (docs/design/revealed-look.md §6). For each
// LookWritten in the run it rebuilds the writer's request from the pages up to that page (PlayersView.lookAsk, as play
// does), sends it `repeats` times through the real writer (LookStep.writer, LookPrompts.user, the describer agent of
// this build) and prints each look beside the entity's name and the page words, for reading by hand. Run it once on
// the head build and once on the new build, in the same Gemma mode.
// Output: evals/runs/<stamp>-<label>/looks.txt in the main checkout (RunsRoot.folder), with build and mode in its head.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/everyday-look-258/rewrite.fsx <run folder> <label> [repeats]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail

let source, label, repeats =
    match arguments with
    | [ source; label ] -> source, label, 3
    | [ source; label; repeats ] -> source, label, int repeats
    | _ -> failwith "usage: rewrite.fsx <run folder> <label> [repeats]"

let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

let kindName (kind: CastKind) =
    match kind with
    | CastPerson -> "person"
    | CastPlace -> "place"
    | CastThing -> "thing"

/// Every look the run wrote: scenario, page number, entity, and the writer's request as play built it.
let asks (stories: (string * int * Page list) list) =
    [ for scenario, seed, pages in stories do
          for index, page in List.indexed pages do
              let before = pages |> List.take (index + 1)
              let world = Evolve.ofPages before

              for event in page.Arced |> Option.defaultValue [] do
                  match event with
                  | LookWritten(target, _, _) ->
                      // The pages up to the one whose DM step wrote the look: the words the writer read.
                      match PlayersView.lookAsk before world target with
                      | Some ask -> yield $"{scenario} s{seed}", page.Number, world.Bible, ask
                      | None -> ()
                  | _ -> () ]

match Images.readSet (Path.Combine(source, "pages.jsonl")) with
| Error error -> eprintfn "%s" error
| Ok stories ->
    // Repeats 0 is a dry run: the asks only, no model and no mode.
    let mode =
        if repeats = 0 then
            "none (dry run)"
        else
            (ModelGuard.detect "before the run").GetAwaiter().GetResult() |> ModelGuard.modeName

    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
    let engine = Shared.create http Llm.defaults
    let writer = LookStep.writer engine
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore

    let lines =
        [ yield $"looks again over {Path.GetFileName(source.TrimEnd('/', '\\'))}; build {BuildStamp.current.Commit}; mode {mode}; repeats {repeats}"

          for story, number, bible, ask in asks stories do
              yield ""
              yield $"=== {story} p{number} {kindName ask.Kind} {ask.Name} ==="

              for text in ask.Words do
                  yield $"  named: {text.Trim()}"

              for repeat in 1..repeats do
                  let result =
                      (writer (LookPrompts.user bible ask) CancellationToken.None).GetAwaiter().GetResult()

                  match result with
                  | Ok draft -> yield $"  look {repeat}: {draft.Look.Trim()}"
                  | Error error -> yield $"  look {repeat} FAILED: {error}"

              printfn "%s p%d %s" story number ask.Name ]

    let path = Path.Combine(folder, "looks.txt")
    File.WriteAllLines(path, lines)
    printfn "written: %s" path
