// What the probe's pages took from the beat, and which arms moved more than chance (#381). No model.
//   dotnet fsi spikes/same-images-381/carried.fsx <run folder of narrate.fsx or beats.fsx> <heads, comma-separated>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

type Row =
    { Story: string
      Number: int
      World: string
      Beat: string
      Text: string }

let folder, heads = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',' |> Array.toList

let arms =
    Directory.GetFiles(folder, "*.jsonl")
    |> Array.toList
    |> List.map (fun file -> Path.GetFileNameWithoutExtension file, Jsonl.read<Row> file |> orFail)

/// The ten house words of the heads, frozen, so every arm is measured by the same list.
let stems =
    let page (row: Row) : string * Page =
        let blank = (StoryJudge.readStories "I:/Repos/RPGGen/evals/runs/20261222-080325-288-head1" |> orFail).Head.Pages.Head
        row.World, { blank with Number = 1; Beat = row.Beat; Narration = row.Text; Events = [] }

    arms
    |> List.filter (fun (name, _) -> List.contains name heads)
    |> List.collect (snd >> List.map page)
    |> SamenessMetrics.sameness
    |> _.HouseWords
    |> List.map _.Word

printfn "house words of the heads: %s" (String.concat ", " stems)

let menace =
    @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))"

let last (text: string) = Regex.Split(text.Trim(), @"(?<=[.!?][""”]?)\s+") |> Array.last
let words (text: string) = Regex.Matches(text, @"[\p{L}']+").Count

let held (text: string) = stems |> List.filter (fun stem -> has (@"\b" + stem) text)
let uses (text: string) = stems |> List.sumBy (fun stem -> Regex.Matches(text, @"\b" + stem, RegexOptions.IgnoreCase).Count)

/// Pages, house words held, uses, words and dark last sentences, so a set of rows is a sum and a draw is quick.
let sums (row: Row) =
    [| 1.0
       float (held row.Text).Length
       float (uses row.Text)
       float (words row.Text)
       (if has menace (last row.Text) then 1.0 else 0.0) |]

let add = Array.map2 (+)

/// Share of the ten on a page, uses in 1,000 words, dark last sentence, from a sum.
let measures (sum: float[]) =
    [ 100.0 * sum[1] / sum[0] / float stems.Length
      1000.0 * sum[2] / sum[3]
      100.0 * sum[4] / sum[0] ]

/// A page told more than once (set `known`) keeps each telling, in its order.
let byKey rows =
    rows
    |> List.groupBy (fun row -> row.Story, row.Number)
    |> List.collect (fun ((story, number), told) -> told |> List.mapi (fun time row -> (story, number, time), row))
    |> Map.ofList
let headRows = arms |> List.filter (fun (name, _) -> List.contains name heads) |> List.map (snd >> byKey)

printfn "\n| Arm | share | rate | dark ending | change in each, 95%% of 2,000 draws of stories |\n|---|---|---|---|---|"

for name, rows in arms do
    let arm = byKey rows
    let shared = headRows |> List.fold (fun keys head -> keys |> List.filter head.ContainsKey) (arm.Keys |> List.ofSeq)
    let random = Random 381

    // Each story's sum in the arm and in each head.
    let stories =
        shared
        |> List.groupBy (fun (story, _, _) -> story)
        |> List.map (fun (_, keys) ->
            [ for rows in arm :: headRows -> keys |> List.map (fun key -> sums rows[key]) |> List.reduce add ])
        |> Array.ofList

    let change (drawn: float[] list list) =
        match drawn |> List.reduce (List.map2 add) |> List.map measures with
        | arm :: heads ->
            let mean = heads |> List.reduce (List.map2 (+)) |> List.map (fun value -> value / float heads.Length)
            List.map2 (-) arm mean
        | [] -> []

    let draws =
        [ for _ in 1..2000 -> [ for _ in stories -> stories[random.Next stories.Length] ] |> change ]

    let range index =
        let sorted = draws |> List.map (List.item index) |> List.sort
        $"{(change (List.ofArray stories))[index]:F1} ({sorted[50]:F1} to {sorted[1949]:F1})"

    match rows |> List.map sums |> List.reduce add |> measures with
    | [ share; rate; dark ] -> printfn $"| {name} | {share:F1} | {rate:F1} | {dark:F0} | {range 0}; {range 1}; {range 2} |"
    | _ -> ()

let shareWith (pattern: string) (rows: Row list) =
    let some = rows |> List.filter (fun row -> has pattern row.Text)
    $"{percent some.Length rows.Length} of {rows.Length}"

printfn "\n| Arm | word | page has it if the beat does | if not |\n|---|---|---|---|"

for name, rows in arms do
    for word, pattern in
        [ "heavy", @"\bheav"; "rhythm", "rhythm"; "thud, scrape", @"\b(thud|thump|scrap|thrum|clink|click)"; "shadow", @"\bshadow"; "silence", @"\bsilen" ] do
        let has', not' = rows |> List.partition (fun row -> has pattern row.Beat)
        printfn $"| {name} | {word} | {shareWith pattern has'} | {shareWith pattern not'} |"

    let dark, light = rows |> List.partition (fun row -> has menace (last row.Beat))
    let ends (some: Row list) = $"{percent (some |> List.filter (fun row -> has menace (last row.Text)) |> List.length) some.Length} of {some.Length}"
    printfn $"| {name} | (dark last sentence) | {ends dark} | {ends light} |"

printfn "\nFour-word phrases of the page that its own beat has:"

for name, rows in arms do
    let share = rows |> List.averageBy (fun row -> ProseMetrics.echoRate [ row.Beat ] row.Text)
    printfn $"  {name}: {100.0 * share:F1}%%"
