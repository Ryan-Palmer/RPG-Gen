// #339: the blind readers' sheets (reader.md), and their scores. No model.
// dotnet fsi spikes/clocks-339/sheet.fsx make <sheet folder> <key file> <run folder>...
// dotnet fsi spikes/clocks-339/sheet.fsx score <key file> <answers.tsv>...
// dotnet fsi spikes/clocks-339/sheet.fsx marks <run folder>...   (the marks that need no reader, for each arm)
open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let text (node: JsonNode | null) =
    match node with
    | null -> ""
    | value -> value.GetValue<string>().ReplaceLineEndings(" ").Trim()

/// The arm of a run: its label without the stamp and the seed (`-s2`), so an arm's jobs are counted as one.
let armOf (run: string) =
    System.Text.RegularExpressions.Regex.Replace(run, @"^\d{8}-\d{6}-|-s\d+$", "")

/// A run's turn pages with the page before each: (run, story, number), before, player, page.
let pagesOf (run: string) =
    File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
    |> Array.filter (String.IsNullOrWhiteSpace >> not)
    |> Array.map (fun line -> JsonNode.Parse(line).AsObject())
    |> Array.groupBy (fun saved -> $"""{text saved["Scenario"]}/{saved["Seed"].ToJsonString()}""")
    |> Array.collect (fun (story, saved) ->
        saved
        |> Array.map (fun line -> line["Page"])
        |> Array.sortBy (fun page -> page["Number"].GetValue<int>())
        |> Array.pairwise
        |> Array.filter (fun (_, page) -> isNull page["Round"] && text page["Input"] <> "")
        |> Array.map (fun (before, page) ->
            let number = page["Number"].GetValue<int>()
            $"{Path.GetFileName run} {story} {number}", text before["Narration"], text page["Input"], text page["Narration"]))

match fsi.CommandLineArgs |> Array.skip 1 |> Array.toList with
| "make" :: folder :: key :: runs ->
    let rng = Random 339
    let letters = "ABCDEFGHJKLMNPQRSTUVWXYZ"

    let pages =
        runs |> List.toArray |> Array.collect pagesOf |> Array.sortBy (fun _ -> rng.Next())

    // Three letters by place, scrambled: 7919 shares no factor with 24 * 24 * 24, so no two are alike.
    let codeOf index =
        let value = (index * 7919 + 339) % (24 * 24 * 24)
        String [| letters[value / 576]; letters[value / 24 % 24]; letters[value % 24] |]

    Directory.CreateDirectory folder |> ignore

    let sheet =
        pages
        |> Array.mapi (fun index (_, before, player, page) ->
            $"=== {codeOf index}\nBEFORE: {before}\nPLAYER: {player}\nPAGE: {page}\n")

    File.WriteAllLines(Path.Combine(folder, "sheet.txt"), sheet)
    File.WriteAllLines(key, pages |> Array.mapi (fun index (source, _, _, _) -> $"{codeOf index}\t{source}"))
    printfn $"{pages.Length} pages"
| "score" :: key :: answers ->
    let sources =
        File.ReadAllLines key |> Array.map (fun line -> line.Split '\t') |> Array.map (fun cells -> cells[0], cells[1])

    for file in answers do
        let read =
            File.ReadAllLines file
            |> Array.map (fun line -> line.Split '\t')
            |> Array.filter (fun cells -> cells.Length >= 3)
            |> Array.map (fun cells -> cells[0].Trim(), (cells[1].Trim() = "yes", cells[2].Trim() = "yes"))
            |> Map

        let missing = sources |> Array.filter (fst >> read.ContainsKey >> not) |> Array.length
        printfn $"{Path.GetFileName file}: {read.Count} read, {missing} missing"

        for run, items in sources |> Array.groupBy (fun (_, source) -> armOf (source.Split(' ')[0])) do
            let marks = items |> Array.choose (fst >> read.TryFind)
            let share (holds: bool * bool -> bool) = 100.0 * float (marks |> Array.filter holds |> Array.length) / float marks.Length
            printfn $"  {run}: {marks.Length} pages, answers {share fst:F1}, comes {share snd:F1}, both {share (fun (first, second) -> first && second):F1}"
| "marks" :: runs ->
    for arm, folders in runs |> List.groupBy (Path.GetFileName >> string >> armOf) do
        let cards =
            folders
            |> List.map (fun run ->
                let saved = File.ReadAllText(Path.Combine(run, "scorecard.json"))
                JsonDocument.Parse(saved).RootElement.GetProperty "Overall")

        let total (path: string list) =
            cards
            |> List.sumBy (fun card ->
                let found = (card, path) ||> List.fold (fun (at: JsonElement) name -> at.GetProperty name)
                if found.ValueKind = JsonValueKind.Array then found.GetArrayLength() else found.GetInt32())

        let stuck = total [ "StuckPages"; "Hits" ]
        let pages = total [ "StuckPages"; "Of" ]
        let failed = total [ "TurnFailures" ]
        let broken = total [ "InvariantViolations" ]
        let missing = total [ "Notebook"; "MissingPlotSteps" ]

        printfn
            $"{arm}: {folders.Length} runs, failed turns {failed}, broken rules {broken}, missing plot steps {missing}, stuck {stuck} of {pages} = {100.0 * float stuck / float pages:F1}"
| _ -> eprintfn "marks <run>... | make <sheet folder> <key file> <run>... | score <key file> <answers.tsv>..."
