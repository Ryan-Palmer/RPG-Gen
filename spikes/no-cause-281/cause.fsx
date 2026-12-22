/// #281, design C: the cause check asked on a saved `resolver-labelled --set conditions` run's own answers, saved as a new
/// run without the conditions it drops (score the pair with marks.fsx). Asks only about Poisoned and Frightened.
///   dotnet fsi spikes/no-cause-281/cause.fsx <head run> <label>
///   dotnet fsi spikes/no-cause-281/cause.fsx <head run>             (no model: rescoring reproduces the saved results)
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let runs = RunsRoot.folder Context.repoRoot
let folder = Directory.GetDirectories runs |> Array.filter _.EndsWith("-" + args.Head) |> Array.exactlyOne

let head =
    File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<ResolverSet.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

let differing =
    List.zip head (ResolverSet.rescore head) |> List.filter (fun (saved, again) -> saved.Results <> again.Results)

let gives = head |> List.collect (fun outcome -> outcome.Ops |> List.choose (Causes.askedAbout (Fixtures.world outcome.Item.Fixture).Party))
printfn "%d answers, %d to ask about; rescored differently from saved: %d" head.Length gives.Length differing.Length

match args.Tail with
| [] -> ()
| label :: _ ->
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the run").Result
    printfn "mode %s" (ModelGuard.modeName mode)

    let settled =
        [ for outcome in head do
              let world = Fixtures.world outcome.Item.Fixture
              let mechanics, _, said, _ = ResolverSet.playedItem (Rng.fixedRolls outcome.Item.Dice) world outcome.Item

              let answer: Resolution =
                  { Beat = outcome.Beat
                    Time = Moments 6
                    Ops = outcome.Ops
                    Illustration = { Shot = ""; Mood = "" }
                    Summary = "" }

              let kept, asked, calls = (Settle.settleCauses engine mechanics.World said answer CancellationToken.None).Result

              for op, keep, odds in asked do
                  let shown =
                      odds
                      |> List.map (function
                          | Some found -> found |> Map.toList |> List.map (fun (word, odds) -> $"{word} {odds:F2}") |> String.concat " "
                          | None -> "no odds")
                      |> String.concat " / "

                  let seconds = calls |> List.sumBy _.Seconds
                  printfn "%s | %s | %s | %s | %.2fs" (if keep then "keep" else "DROP") outcome.Item.Labels.Head (Json.serialize op) shown seconds

              { outcome with Ops = kept.Ops; FirstOps = kept.Ops } ]

    (ModelGuard.ensure (ModelGuard.live mode) "after the run").Wait()
    let runFolder = Path.Combine(runs, RunsRoot.runId label)
    Directory.CreateDirectory runFolder |> ignore

    let after = ResolverSet.rescore settled

    for outcome in after do
        Jsonl.append (Path.Combine(runFolder, "outcomes.jsonl")) outcome

    let lost =
        List.zip (ResolverSet.rescore head) after
        |> List.collect (fun (before, now) ->
            List.zip before.Results now.Results
            |> List.filter (fun ((_, was), (_, isNow)) -> was && not isNow)
            |> List.map (fun ((name, _), _) -> $"{name}: {now.Item.Input}"))

    printfn "labels lost: %d" lost.Length
    lost |> List.iter (printfn "   %s")

    printfn "written: %s" runFolder
