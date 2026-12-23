// The count of the readers' notes (#358; docs/design/story-reading-sheet.md section 4). No model.
// Usage: dotnet fsi spikes/story-reading/score.fsx <folder of sheets.fsx> <notes.jsonl> [<out.md>]
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Engine
open RPGGen.Eval

type Mark = { Page: int; Quote: string }

type Fault =
    { Code: string
      Spoil: int
      Count: int
      Note: string
      Pages: Mark list }

type Reading =
    { Reader: string
      Story: string
      ReadOn: int
      Worst: string
      Best: string
      Faults: Fault list }

type Source =
    { Code: string
      Group: string
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

let folder = fsi.CommandLineArgs[1]

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let key = File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Source list> |> orFail

let readings = Jsonl.read<Reading> fsi.CommandLineArgs[2] |> orFail

let codes =
    [ "ignored"; "puppet"; "dead-end"; "contradiction"; "forgotten"; "no-cause"; "against-dice" ]
    @ [ "same-image"; "same-shape"; "same-ending"; "retold"; "same-people"; "empty-person"; "no-talk" ]
    @ [ "goes-nowhere"; "vague"; "never-fed"; "too-easy"; "unfair"; "forced"; "tone"; "overwritten" ]
    @ [ "unclear"; "other" ]

/// (story, page) -> all the words the reader was shown for it.
let shown =
    key
    |> List.collect (fun source ->
        let text = File.ReadAllText(Path.Combine(folder, "stories", source.Code + ".md"))

        Regex.Split(text, @"^## Page (\d+)\s*$", RegexOptions.Multiline)
        |> Array.toList
        |> List.tail
        |> List.chunkBySize 2
        |> List.map (fun pair -> (source.Code, int pair[0]), pair[1]))
    |> Map.ofList

let onPage story mark =
    shown.TryFind(story, mark.Page)
    |> Option.exists (fun text -> StoryJudge.quoteOnPage text mark.Quote)

let allMarks =
    [ for reading in readings do
          for fault in reading.Faults do
              for mark in fault.Pages do
                  onPage reading.Story mark ]

/// The faults whose quotes are found, with only those quotes.
let checkedFaults (reading: Reading) =
    reading.Faults
    |> List.map (fun fault ->
        { fault with
            Pages = fault.Pages |> List.filter (onPage reading.Story) })
    |> List.filter (fun fault -> not fault.Pages.IsEmpty)

let faults =
    readings
    |> List.map (fun reading -> (reading.Reader, reading.Story), checkedFaults reading)
    |> Map.ofList

let stories =
    key
    |> List.filter (fun source -> faults.ContainsKey("A", source.Code) && faults.ContainsKey("B", source.Code))

let spoil reader story code =
    faults[reader, story]
    |> List.filter (fun fault -> fault.Code = code)
    |> List.map _.Spoil
    |> List.fold max 0
    |> float

let long, short = stories |> List.partition (fun source -> source.Group <> "Short")

let both code (source: Source) = (spoil "A" source.Code code + spoil "B" source.Code code) / 2.0

/// Mean of the two groups' means.
let score valueOf (longs: Source list) (shorts: Source list) =
    (List.averageBy valueOf longs + List.averageBy valueOf shorts) / 2.0

let random = Random 358
let resample (items: 'item list) = List.init items.Length (fun _ -> items[random.Next items.Length])

let samples = List.init 2000 (fun _ -> resample long, resample short)

let interval code =
    let sorted = samples |> List.map (fun (longs, shorts) -> score (both code) longs shorts) |> List.sort
    sorted[100], sorted[1899]

/// Observed agreement and Cohen's kappa on "the fault is in this story".
let agreement code =
    let pairs =
        stories
        |> List.map (fun source -> spoil "A" source.Code code > 0.0, spoil "B" source.Code code > 0.0)

    let share test = (pairs |> List.filter test |> List.length |> float) / float pairs.Length
    let same = share (fun (a, b) -> a = b)
    let a, b = share fst, share snd
    let chance = a * b + (1.0 - a) * (1.0 - b)
    same, (if chance >= 1.0 then nan else (same - chance) / (1.0 - chance)), a, b

/// Of `one`'s marks on the short stories: how many `other` also made (same code, within one page).
let matched one other code =
    let pagesOf reader story =
        faults[reader, story]
        |> List.filter (fun fault -> fault.Code = code)
        |> List.collect (fun fault -> fault.Pages |> List.map _.Page)
        |> List.distinct

    short
    |> List.collect (fun source ->
        let others = pagesOf other source.Code

        pagesOf one source.Code
        |> List.map (fun page -> others |> List.exists (fun twin -> abs (twin - page) <= 1)))

let spearman (left: float list) (right: float list) =
    let ranks (values: float list) =
        values
        |> List.map (fun value ->
            let below = values |> List.filter (fun other -> other < value) |> List.length
            let equal = values |> List.filter (fun other -> other = value) |> List.length
            float below + float (equal + 1) / 2.0)

    let a, b = ranks left, ranks right
    let meanA, meanB = List.average a, List.average b
    let covariance = List.map2 (fun x y -> (x - meanA) * (y - meanB)) a b |> List.sum
    let spread mean values = values |> List.sumBy (fun value -> (value - mean) ** 2.0)
    covariance / sqrt (spread meanA a * spread meanB b)

let percent (hits: bool list) =
    if hits.IsEmpty then
        "-"
    else
        $"{100.0 * float (hits |> List.filter id |> List.length) / float hits.Length:F0}%% ({hits.Length})"

let ranked = codes |> List.sortByDescending (fun code -> score (both code) long short)

let rows =
    ranked
    |> List.mapi (fun index code ->
        let low, high = interval code
        let same, kappa, a, b = agreement code

        let seen =
            [ for source in stories do
                  for reader in [ "A"; "B" ] do
                      spoil reader source.Code code ]

        let present = seen |> List.filter (fun value -> value > 0.0)
        let meanSpoil = if present.IsEmpty then 0.0 else List.average present

        let marks = matched "A" "B" code @ matched "B" "A" code

        $"| {index + 1} | `{code}` | {score (both code) long short:F2} ({low:F2} to {high:F2}) | {List.averageBy (both code) long:F2} | {List.averageBy (both code) short:F2} | {100.0 * a:F0}%% / {100.0 * b:F0}%% | {meanSpoil:F1} | {100.0 * same:F0}%% | {kappa:F2} | {percent marks} |")

let one reader code = score (fun source -> spoil reader source.Code code) long short

let readOn reader group =
    readings
    |> List.filter (fun reading ->
        reading.Reader = reader && group |> List.exists (fun source -> source.Code = reading.Story))
    |> List.averageBy (fun reading -> float reading.ReadOn)

let pairsOf group =
    group
    |> List.map (fun source ->
        let of' reader = readings |> List.find (fun reading -> reading.Reader = reader && reading.Story = source.Code)
        float (of' "A").ReadOn, float (of' "B").ReadOn)

let a, b = pairsOf stories |> List.unzip

let allMatched = codes |> List.collect (fun code -> matched "A" "B" code @ matched "B" "A" code)

let report =
    [ $"Stories read by both: {stories.Length} ({long.Length} long, {short.Length} short). Quotes found on their page: {percent allMarks}."
      ""
      "| # | Code | Mark (90% interval) | Long | Short | Stories with it, A / B | Mean spoil | Readers agree | Kappa | Page marks met by the other reader |"
      "|---|---|---|---|---|---|---|---|---|---|" ]
    @ rows
    @ [ ""
        $"""Rank correlation of A and B over the codes: {spearman (codes |> List.map (one "A")) (codes |> List.map (one "B")):F2}."""
        $"All page marks on short stories met by the other reader: {percent allMatched}."
        $"""Would read on (1 to 5): long A {readOn "A" long:F2}, B {readOn "B" long:F2}; short A {readOn "A" short:F2}, B {readOn "B" short:F2}; correlation {spearman a b:F2}.""" ]
    |> String.concat "\n"

match fsi.CommandLineArgs |> Array.tryItem 3 with
| Some path -> File.WriteAllText(path, report + "\n")
| None -> printfn "%s" report
