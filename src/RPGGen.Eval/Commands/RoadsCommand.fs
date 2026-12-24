/// The `roads` command: the road questions' sets (#348, docs/design/travel.md section 13).
module RPGGen.Eval.RoadsCommand

open System.IO
open System.Threading
open RPGGen.Engine

let private items (set: string) = RoadSet.load (Path.Combine(Context.repoRoot, "evals", "roads")) set |> RoadSet.asked

/// `--check`: how many items of each part, and how many wait for each answer. No model.
let check (set: string) =
    for part, group in items set |> List.groupBy _.Part do
        let wants =
            group
            |> List.countBy _.Want
            |> List.map (fun (want, count) -> $"{want} {count}")
            |> String.concat ", "

        printfn "%s %-7s %d: %s" set part group.Length wants

    0

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        let! run = SetRun.start "roads" set $"{items.Length} items" repeats label

        let odds: RoadStep.Ask =
            fun agent rule question words ->
                task {
                    let! found, _ = Shared.askOdds run.Engine agent rule question words CancellationToken.None
                    return found
                }

        let! outcomes = items |> SetRun.ask run (RoadSet.ask odds)
        let marks = RoadSet.marks outcomes

        return
            marks
            |> List.map (fun mark ->
                let verdict = if mark.Passed then "pass" else "FAIL"
                $"""{verdict}  {mark.Name}: {Stats.format mark.Found} {String.concat " " mark.Misses}""")
            |> SetRun.finish run marks
    }

/// `--check` of the journey pages (marks P): what each will tell. No model.
let checkPages (set: string) =
    for item in JourneySet.items set do
        printfn "%-10s %-9s %s" item.Id item.Want item.Beat

    0

/// The journey pages, written as play writes them, and `reader.md` for a blind reader.
let runPages (set: string) (label: string) =
    task {
        let items = JourneySet.items set
        let! run = SetRun.start "roads" set $"{items.Length} pages" 1 label
        let! outcomes = items |> SetRun.ask run (JourneySet.write run.Engine)
        File.WriteAllText(Path.Combine(run.Folder, "reader.md"), JourneySet.sheet outcomes)

        let summary =
            {| Failed = outcomes |> List.filter _.Failed.IsSome |> List.map _.Id
               Named = outcomes |> List.filter (_.Named.IsEmpty >> not) |> List.map _.Id
               Seconds = outcomes |> List.map _.Seconds |> List.sort |}

        return SetRun.finish run summary summary
    }
