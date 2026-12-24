/// The `dangers` command: the danger questions' sets (#286, docs/design/dangers.md section 6).
module RPGGen.Eval.DangersCommand

open System.IO
open System.Threading
open RPGGen.Engine

let private items (set: string) =
    DangerSet.load (Path.Combine(Context.repoRoot, "evals", "dangers")) set |> DangerSet.asked

/// `--check`: how many items of each part and label. No model.
let check (set: string) =
    for (part, want), group in items set |> List.groupBy (fun item -> item.Part, item.Want) do
        let label = if want then "yes" else "no"
        printfn "%s %-7s %-3s %d" set part label group.Length

    0

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        let! run = SetRun.start "dangers" set $"{items.Length} items" repeats label

        let odds agent rule question = Shared.yesNoOdds run.Engine agent rule question CancellationToken.None

        let! outcomes = items |> SetRun.ask run (DangerSet.ask odds)
        let marks = DangerSet.marks outcomes

        return
            marks
            |> List.map (fun mark ->
                let verdict = if mark.Passed then "pass" else "FAIL"
                $"""{verdict}  {mark.Name}: {Stats.format mark.Found} {String.concat " " mark.Misses}""")
            |> SetRun.finish run marks
    }
