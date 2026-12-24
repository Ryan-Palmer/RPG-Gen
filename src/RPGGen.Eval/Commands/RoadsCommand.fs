/// The `roads` command: the road questions' sets (#348, docs/design/travel.md section 13).
module RPGGen.Eval.RoadsCommand

open System.IO
open System.Text.RegularExpressions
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

/// `--check` of the journey pages: those that code tells, as a blind reader gets them. No model.
let checkPages (set: string) =
    JourneySet.byCode set |> JourneySet.sheet |> printf "%s"
    0

/// How alike the pages begin (a report, no mark): the words that carry an image in the first two sentences, each with the
/// share of pages that open with it, the ten commonest; and the mean of those shares.
let openings (narrations: string list) =
    let words (narration: string) =
        Regex.Split(narration.Trim(), @"(?<=[.!?])\s+")
        |> Array.truncate 2
        |> String.concat " "
        |> SamenessMetrics.imageWords
        |> Array.distinct
        |> Array.toList

    let common =
        narrations
        |> List.collect words
        |> List.countBy id
        |> List.sortByDescending (fun (word, count) -> count, word)
        |> List.truncate 10
        |> List.map (fun (word, count) -> word, float count / float narrations.Length)

    let mean = if common.IsEmpty then 0.0 else common |> List.averageBy snd
    mean, common

/// The journey pages that the Narrator tells, written as play writes them, and `reader.md` for a blind reader.
let runPages (set: string) (label: string) =
    task {
        let items = JourneySet.byNarrator set
        let! run = SetRun.start "roads" set $"{items.Length} pages" 1 label
        let! outcomes = items |> SetRun.ask run (JourneySet.write run.Engine)
        File.WriteAllText(Path.Combine(run.Folder, "reader.md"), JourneySet.sheet outcomes)

        let alike, common = outcomes |> List.map _.Narration |> openings

        let summary =
            {| Openings = System.Math.Round(alike, 3)
               OpeningWords = common |> List.map (fun (word, share) -> $"{word} {100.0 * share:F0}%%")
               Failed = outcomes |> List.filter _.Failed.IsSome |> List.map _.Id
               Named = outcomes |> List.filter (_.Named.IsEmpty >> not) |> List.map _.Id
               Seconds = outcomes |> List.map _.Seconds |> List.sort |}

        return SetRun.finish run summary summary
    }
