/// #283: how often heroes are under water in saved eval stories, and what a breath limit would do to them. No model.
///   dotnet fsi water.fsx count                 pages whose beat matches the water words, and runs of them
///   dotnet fsi water.fsx pages <run> <scenario> <seed> <from> <to>    print pages in full, for a reader
///   dotnet fsi water.fsx checks <run> <scenario> <from> <to>    checks won and lost, conditions given
///   dotnet fsi water.fsx exhaustion            pages with an ExhaustionSet event
///   dotnet fsi water.fsx why <run> <scenario> <from> <to>    why the checks fail; tags and facts set
///   dotnet fsi water.fsx recall <labels file>    how many UNDER pages the word match finds
///   dotnet fsi water.fsx labels <file>...      replay the breath limit over readers' labels (labels/*.tsv)
/// The word match only finds pages to read. It is no judge: about one page in seven it finds has a hero under water.
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let root =
    match Environment.GetEnvironmentVariable "RPGGEN_RUNS" |> Option.ofObj with
    | Some folder -> folder
    | None -> @"I:\Repos\RPGGen\evals\runs"

type Row = { Story: string; Number: int; Seconds: int; Input: string; Beat: string }

let text (name: string) (page: JsonElement) =
    match page.TryGetProperty name with
    | true, value -> value.ToString().Replace("\r", "").Replace("\n", " ")
    | _ -> ""

let seconds (page: JsonElement) =
    let events = text "Events" page
    let total (pattern: string) = Regex.Matches(events, pattern) |> Seq.sumBy (fun found -> int found.Groups[1].Value)
    total "\"SecondsPassed\":\{\"seconds\":(\d+)" + 60 * total "\"TimeAdvanced\":\{\"minutes\":(\d+)"

let readPage (run: string) (line: string) =
    try
        use document = JsonDocument.Parse line
        let row = document.RootElement
        let page = row.GetProperty "Page"

        Some
            { Story = $"""{run}/{text "Scenario" row}/{text "Seed" row}"""
              Number = (page.GetProperty "Number").GetInt32()
              Seconds = seconds page
              Input = text "Input" page
              Beat = text "Beat" page }
    with _ ->
        None

let runPages (run: string) =
    let file = Path.Combine(root, run, "pages.jsonl")
    if File.Exists file then File.ReadLines file |> Seq.choose (readPage run) |> Seq.toArray else [||]

let under =
    Regex(
        @"(under ?water|(beneath|below|under) the (surface|waves|water|waterline|current|tide|silt)|pulled under|drag(s|ged|ging) (him|her|them|both)? ?(under|down|deeper)|(dive|dives|dived|plunge|plunges|sink|sinks|sinking) (into|beneath|under|deeper|below)|lungs|murky (depths|gloom|dark)|bubbles|submerged|swallow(s|ed)? (him|her|them) )",
        RegexOptions.IgnoreCase ||| RegexOptions.Compiled
    )

let wet =
    Regex(@"(water|canal|sea|surf|tide|current|river|lake|brine|silt|waves|flood)", RegexOptions.IgnoreCase ||| RegexOptions.Compiled)

/// The longest run of matching pages, with at most one page between two of them.
let longest (numbers: int list) =
    numbers
    |> List.fold
        (fun (last, run, best) number ->
            let now = if number - last <= 2 then run + 1 else 1
            number, now, max best now)
        (-9, 0, 0)
    |> fun (_, _, best) -> best

let count () =
    let pages = Directory.GetDirectories root |> Array.Parallel.collect (Path.GetFileName >> string >> runPages)
    let found = pages |> Array.filter (fun row -> under.IsMatch row.Beat && wet.IsMatch row.Beat)
    let runs = found |> Array.groupBy _.Story |> Array.map (fun (_, rows) -> rows |> Seq.map _.Number |> Seq.sort |> Seq.toList |> longest)
    printfn $"stories {(pages |> Array.distinctBy _.Story).Length}, pages {pages.Length}"
    printfn $"matching pages {found.Length}, in {runs.Length} stories"
    for length in [ 2; 3; 5 ] do
        printfn $"stories with a run of {length} or more: {(runs |> Array.filter (fun run -> run >= length)).Length}"

/// Breath by the SRD: 1 + the Constitution modifier, in minutes (the sample heroes' Con: Mira, Fenn, Pip +1, the rest +2).
let breath (hero: string) = if List.contains hero [ "Mira"; "Fenn"; "Pip" ] then 120 else 180

/// Seconds without air at each page: the page a hero goes under on costs nothing. `holds`: UNCLEAR leaves a hero where
/// they were; otherwise UNCLEAR is air.
let replay (holds: bool) (pages: (int * int * string) list) =
    pages
    |> List.scan
        (fun (last, spent: int option, _) (number, secs, label) ->
            let before = if number = last + 1 then spent else None

            let now =
                match label, before with
                | "UNDER", Some spent -> Some(spent + secs)
                | "UNDER", None -> Some 0
                | "UNCLEAR", Some spent when holds -> Some(spent + secs)
                | _ -> None

            number, now, number)
        (-9, None, 0)
    |> List.choose (fun (number, spent, _) -> spent |> Option.map (fun spent -> number, spent))

let labels (files: string list) =
    let rows =
        [ for file in files do
              for line in File.ReadLines file do
                  let cells = line.Split '\t'
                  for cell in cells[3..] do
                      match cell.Split '=' with
                      | [| hero; label |] -> (cells[0], hero), (int (cells[1].TrimStart 'p'), int cells[2], label.Trim())
                      | _ -> () ]

    printfn "story | hero | pages UNDER | UNCLEAR as air: longest seconds, first page past breath | UNCLEAR holds: the same"

    for (story, hero), entries in rows |> List.groupBy fst do
        let pages = entries |> List.map snd |> List.distinctBy (fun (number, _, _) -> number) |> List.sort
        let undered = pages |> List.filter (fun (_, _, label) -> label = "UNDER") |> List.length

        if undered > 0 then
            let show holds =
                let spent = replay holds pages
                let most = if spent.IsEmpty then 0 else spent |> List.map snd |> List.max
                let past = spent |> List.tryFind (fun (_, secs) -> secs > breath hero) |> Option.map (fun (number, _) -> $"p{number}")
                $"""{most} s, {past |> Option.defaultValue "-"}"""

            printfn $"{story} | {hero} | {undered} | {show false} | {show true}"

let matches (pattern: string) (line: string) = Regex.Matches(line, pattern).Count

/// Checks won and lost and conditions given in a stretch of a story.
let checks (run: string) (scenario: string) (first: int) (last: int) =
    let lines =
        File.ReadLines(Path.Combine(root, run, "pages.jsonl"))
        |> Seq.filter (fun line -> line.Contains $"\"Scenario\":\"{scenario}\"")
        |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement.GetProperty "Page")
        |> Seq.filter (fun page -> let number = (page.GetProperty "Number").GetInt32() in number >= first && number <= last)
        |> Seq.toList

    let total name pattern = lines |> List.sumBy (text name >> matches pattern)
    printfn $"""{scenario} {first}-{last}: won {total "Rolls" "\"success\":true"}, lost {total "Rolls" "\"success\":false"}, conditions given {total "Events" "\"ConditionAdded\""}"""

/// How many saved pages have an ExhaustionSet event.
let exhaustion () =
    let lines = Directory.GetDirectories root |> Array.map (fun run -> Path.Combine(run, "pages.jsonl")) |> Array.filter File.Exists
    let counts = lines |> Array.Parallel.map (fun file -> File.ReadLines file |> Seq.fold (fun (all, set) line -> all + 1, set + min 1 (matches "\"ExhaustionSet\"" line)) (0, 0))
    printfn $"lines {counts |> Array.sumBy fst}, with ExhaustionSet {counts |> Array.sumBy snd}"

/// Why the checks of a stretch fail: DCs, Disadvantage, the roller's conditions, and the wins the dice would give on
/// average with and without the Disadvantage. Also the tags and facts set.
let why (run: string) (scenario: string) (first: int) (last: int) =
    let pages =
        File.ReadLines(Path.Combine(root, run, "pages.jsonl"))
        |> Seq.filter (fun line -> line.Contains $"\"Scenario\":\"{scenario}\"")
        |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement.GetProperty "Page")
        |> Seq.toList

    let cases (name: string) (page: JsonElement) =
        [ for entry in (page.GetProperty name).EnumerateArray() do
              if entry.ValueKind = JsonValueKind.Object then
                  for case in entry.EnumerateObject() do
                      case.Name, case.Value ]

    let conditions held page =
        cases "Events" page
        |> List.fold
            (fun held (name, value) ->
                match name with
                | "ConditionAdded" -> Set.add (text "who" value, text "condition" value) held
                | "ConditionRemoved" -> Set.remove (text "who" value, text "condition" value) held
                | _ -> held)
            held

    let before = pages |> List.scan conditions Set.empty |> List.take pages.Length
    let inRange (page: JsonElement) = let number = (page.GetProperty "Number").GetInt32() in number >= first && number <= last

    let rolls =
        [ for page, held in List.zip pages before do
              if inRange page then
                  for name, value in cases "Rolls" page do
                      if name = "Checked" then
                          let roll = value.GetProperty "roll"
                          let dc = (value.GetProperty "dc").GetInt32()
                          let chance = float (max 0 (min 20 (21 - dc + (roll.GetProperty "Modifier").GetInt32()))) / 20.
                          let who = text "actor" value
                          let cause = [ "Poisoned"; "Frightened"; "Restrained" ] |> List.filter (fun condition -> held.Contains(who, condition))
                          dc, text "Advantage" roll, cause, (value.GetProperty "success").GetBoolean(), chance ]

    let lost = rolls |> List.filter (fun (_, _, _, success, _) -> not success)
    let average pick = rolls |> List.sumBy pick
    printfn $"== {scenario} {first}-{last}: {rolls.Length} checks, {lost.Length} lost"
    printfn $"  lost by DC: %A{lost |> List.countBy (fun (dc, _, _, _, _) -> dc) |> List.sort}"
    printfn $"  lost by dice: %A{lost |> List.countBy (fun (_, advantage, _, _, _) -> advantage)}"
    printfn $"  lost with Poisoned, Frightened or Restrained: {lost |> List.filter (fun (_, _, cause, _, _) -> not cause.IsEmpty) |> List.length}"
    printfn "  wins to expect: %.1f as rolled, %.1f with no Disadvantage" (average (fun (_, advantage, _, _, p) -> if advantage = "Disadvantage" then p * p elif advantage = "Advantage" then 1. - (1. - p) ** 2. else p)) (average (fun (_, _, _, _, p) -> p))
    for page in pages |> List.filter inRange do
        for name, value in cases "Events" page do
            if name = "TagSet" || name = "FactSet" then printfn $"""  p{text "Number" page} {name} {value.ToString()}"""

/// Of the pages readers labelled UNDER, how many the word match finds.
let recall (file: string) =
    let wanted =
        [ for line in File.ReadLines file do
              let cells = line.Split '\t'
              if line.Contains "=UNDER" then cells[0], int (cells[1].TrimStart 'p') ]

    let found =
        wanted
        |> List.groupBy fst
        |> List.map (fun (story, pages) ->
            let rows = runPages (story.Split('/')[0]) |> Array.filter (fun row -> row.Story = story && under.IsMatch row.Beat && wet.IsMatch row.Beat) |> Array.map _.Number |> Set
            story, pages |> List.filter (snd >> rows.Contains) |> List.length, pages.Length)
    printfn $"%A{found}"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "count" ] -> count ()
| [ "why"; run; scenario; first; last ] -> why run scenario (int first) (int last)
| [ "recall"; file ] -> recall file
| [ "exhaustion" ] -> exhaustion ()
| [ "checks"; run; scenario; first; last ] -> checks run scenario (int first) (int last)
| [ "pages"; run; scenario; seed; first; last ] ->
    for row in runPages run do
        if row.Story = $"{run}/{scenario}/{seed}" && row.Number >= int first && row.Number <= int last then
            printfn $"{row.Story}\tp{row.Number}\t{row.Seconds}\n  PLAYER: {row.Input}\n  BEAT: {row.Beat}"
| "labels" :: files when not files.IsEmpty -> labels files
| _ -> eprintfn "usage: water.fsx count | why <run> <scenario> <from> <to> | recall <file> | exhaustion | checks <run> <scenario> <from> <to> | pages <run> <scenario> <seed> <from> <to> | labels <file>..."; exit 2
