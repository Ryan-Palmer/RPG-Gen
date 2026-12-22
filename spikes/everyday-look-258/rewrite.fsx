// #258, live (Gemma in LM Studio): ask the look writer again for every look a saved story run wrote, or for the people of
// a frozen list (gate2.tsv, freeze.fsx: run, story, page, name; people.fsx rebuilds what the writer reads), over the same
// pages, so a prompt change is read head against new on the same asks (docs/design/revealed-look.md §6). For each
// person's LookWritten in the run (places and things are pinned by a test, §7) it rebuilds the writer's request from the pages up to that page (PlayersView.lookAsk, as play
// does), sends it `repeats` times through the real writer (LookStep.writer and LookPrompts.user of this build) and
// prints each look as Core would store it (PlayersView.lookWritten) beside the name, the page words and the look the run
// saved (the head arm for a run made by the head writer), for reading by hand.
// A refused look is asked again, at most PlayersView.lookAttempts times in all, as play does; each refusal is printed.
// Output: evals/runs/<stamp>-<label>/looks.txt in the main checkout (RunsRoot.folder), with build and mode in its head.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi [--define:HEAD] spikes/everyday-look-258/rewrite.fsx <run folder | list.tsv> <label> [repeats]
// HEAD: for a build before §7, whose writer takes no kind.
#load "people.fsx"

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
    | _ -> failwith "usage: rewrite.fsx <run folder | list.tsv> <label> [repeats]"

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

/// The people of a frozen list, in its order; an error if a run or a person of it is not found.
let listed (file: string) : Result<Asked list, string> =
    let rows = File.ReadAllLines file |> Array.toList |> List.map _.Split('\t')

    let people =
        rows
        |> List.map (fun row -> row[0])
        |> List.distinct
        |> List.map (fun run -> run, People.ofRun (Path.Combine(RunsRoot.folder repoRoot, run)))
        |> Map.ofList

    rows
    |> List.map (fun row ->
        people[row[0]]
        |> Result.bind (fun found ->
            found
            |> List.tryFind (fun person -> person.Story = row[1] && person.Page = int row[2] && person.Name = row[3])
            |> function
                | None -> Error $"not found: {row}"
                | Some person ->
                    Ok
                        { Story = person.Story
                          Page = person.Page
                          Before = person.Before
                          World = person.World
                          Target = person.Target
                          Ask = person.Ask
                          Saved = "" }))
    |> List.fold (fun all next -> Result.bind (fun done' -> Result.map (fun one -> done' @ [ one ]) next) all) (Ok [])

let toAsk =
    if source.EndsWith ".tsv" then
        listed source
    else
        Images.readSet (Path.Combine(source, "pages.jsonl")) |> Result.map asks

match toAsk with
| Error error -> eprintfn "%s" error
| Ok asked ->
    // Repeats 0 is a dry run: the asks only, no model and no mode.
    let mode =
        if repeats = 0 then
            "none (dry run)"
        else
            (ModelGuard.detect "before the run").GetAwaiter().GetResult() |> ModelGuard.modeName

    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
    let engine = Shared.create http Llm.defaults
#if HEAD
    let writer (_: CastKind) request ct =
        task {
            let! draft = LookStep.writer engine request ct
            return draft |> Result.map _.Look
        }
#else
    let writer = LookStep.writer engine
#endif
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore

    let lines =
        [ yield $"looks again over {Path.GetFileName(source.TrimEnd('/', '\\'))}; build {BuildStamp.current.Commit}; mode {mode}; repeats {repeats}"

          for asked in asked do
              yield ""
              yield $"=== {asked.Story} p{asked.Page} {asked.Ask.Name} ==="

              for text in asked.Ask.Words do
                  yield $"  named: {text.Trim()}"

              yield $"  saved: {asked.Saved}"

              for repeat in 1..repeats do
                  // The page's step already wrote this look, so it is kept as on a world where it is still plain.
                  let plain =
                      Evolve.fold asked.World [ LookWritten(asked.Target, PlayersView.publicLook, PlayersView.publicLook) ]

                  let rec attempt number =
                      let result =
                          (writer asked.Ask.Kind (LookPrompts.user asked.World.Bible asked.Ask) CancellationToken.None)
                              .GetAwaiter()
                              .GetResult()

                      match result |> Result.bind (PlayersView.lookWritten asked.Before plain asked.Target) with
                      | Ok(LookWritten(_, look, _)) -> [ $"  look {repeat}: {look}" ]
                      | Ok other -> [ $"  look {repeat} FAILED: {other}" ]
                      | Error error when number < PlayersView.lookAttempts ->
                          $"  look {repeat} try {number} refused: {error}" :: attempt (number + 1)
                      | Error error -> [ $"  look {repeat} FAILED: {error}" ]

                  yield! attempt 1

              printfn "%s p%d %s" asked.Story asked.Page asked.Ask.Name ]

    let path = Path.Combine(folder, "looks.txt")
    File.WriteAllLines(path, lines)
    printfn "written: %s" path
