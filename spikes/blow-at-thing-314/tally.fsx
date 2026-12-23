// #314: the refusals refusals.fsx lists, sorted into what the blow fell on, by words in the intent. The classes were
// written after reading every intent once; the rest ("other") is read by hand.
// Usage: dotnet fsi tally.fsx <refusals.tsv> [class to list]
open System.IO
open System.Text.RegularExpressions

let classes =
    [ "a thing", @"bottle|lid of the crate|water's surface"
      "a scenery animal", @"\b(sea)?gull\b"
      "no blow: a move, a stance or a drawn weapon",
      @"\b(read(y|ies)|raises?|draws?|prepar(e|es|ing)|braces|grips|retreats?|scrambles?|moves?|walks|balance|crawl|catch|tightens|steps forward|charge|holds her ground|stands ready|steady herself|cast|casts)\b"
      "the dark, a shadow or a sound",
      @"dark|shadow|sound|gloom|silhouette|noise|thud|source|clinking|splashing|smoke|presence|skittering|distortion"
      "someone absent (labelled refuse)", @"\b(thief|lookout)\b" ]

let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map _.Split('\t')

let classOf (intent: string) =
    classes
    |> List.tryFind (fun (_, pattern) -> Regex.IsMatch(intent, pattern, RegexOptions.IgnoreCase))
    |> Option.map fst
    |> Option.defaultValue "other"

for kind, group in rows |> Array.groupBy (fun row -> row[0]) do
    printfn "%s: %d" kind group.Length

    for name, held in group |> Array.countBy (fun row -> classOf row[3]) |> Array.sortByDescending snd do
        printfn "  %4d  %s" held name

        // On replay.fsx's output the third column is the blow question's verdict.
        for verdict, count in group |> Array.filter (fun row -> classOf row[3] = name) |> Array.countBy (fun row -> row[2]) do
            if verdict.StartsWith "played" || verdict = "refused" || verdict = "no odds" then
                printfn "          %4d  %s" count verdict

match fsi.CommandLineArgs |> Array.tryItem 2 with
| Some wanted ->
    for row in rows do
        if classOf row[3] = wanted then printfn "%s | %s" row[2] row[3]
| None -> ()
