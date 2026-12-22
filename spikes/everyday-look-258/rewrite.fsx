// #258, live (Gemma in LM Studio): ask the look writer again for every look a saved story run wrote, over the same
// pages, so a prompt change is read head against new on the same asks (docs/design/revealed-look.md §6). For each
// person's LookWritten in the run (places and things are pinned by a test, §7) it rebuilds the writer's request from the pages up to that page (PlayersView.lookAsk, as play
// does), sends it `repeats` times through the real writer (LookStep.writer and LookPrompts.user of this build) and
// prints each look as Core would store it (PlayersView.lookWritten) beside the name, the page words and the look the run
// saved (the head arm for a run made by the head writer), for reading by hand.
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

/// One look the run wrote, with what the writer read as play built it, and the look saved.
type Asked =
    { Story: string
      Page: int
      Before: Page list
      World: World
      Target: EntityRef
      Ask: PlayersView.LookAsk
      Saved: string }

/// Every person's look the run wrote.
let asks (stories: (string * int * Page list) list) =
    [ for scenario, seed, pages in stories do
          for index, page in List.indexed pages do
              let before = pages |> List.take (index + 1)
              let world = Evolve.ofPages before

              for event in page.Arced |> Option.defaultValue [] do
                  match event with
                  | LookWritten(target, saved, _) when target.IsCharacter ->
                      // The pages up to the one whose DM step wrote the look: the words the writer read.
                      match PlayersView.lookAsk before world target with
                      | Some ask ->
                          yield
                              { Story = $"{scenario} s{seed}"
                                Page = page.Number
                                Before = before
                                World = world
                                Target = target
                                Ask = ask
                                Saved = saved }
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

          for asked in asks stories do
              yield ""
              yield $"=== {asked.Story} p{asked.Page} {asked.Ask.Name} ==="

              for text in asked.Ask.Words do
                  yield $"  named: {text.Trim()}"

              yield $"  saved: {asked.Saved}"

              for repeat in 1..repeats do
                  let result =
                      (writer asked.Ask.Kind (LookPrompts.user asked.World.Bible asked.Ask) CancellationToken.None)
                          .GetAwaiter()
                          .GetResult()

                  // The page's step already wrote this look, so it is kept as on a world where it is still plain.
                  let plain =
                      Evolve.fold asked.World [ LookWritten(asked.Target, PlayersView.publicLook, PlayersView.publicLook) ]

                  match result |> Result.bind (PlayersView.lookWritten asked.Before plain asked.Target) with
                  | Ok(LookWritten(_, look, _)) -> yield $"  look {repeat}: {look}"
                  | Ok other -> yield $"  look {repeat} FAILED: {other}"
                  | Error error -> yield $"  look {repeat} FAILED: {error}"

              printfn "%s p%d %s" asked.Story asked.Page asked.Ask.Name ]

    let path = Path.Combine(folder, "looks.txt")
    File.WriteAllLines(path, lines)
    printfn "written: %s" path
