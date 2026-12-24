// Where the stock words come in (#381). No model.
// Usage: dotnet fsi spikes/same-images-381/trace.fsx <runs folder> spikes/story-reading/key.json
#load "common.fsx"

open System
open RPGGen.Core
open RPGGen.Engine
open Common

let all = load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2]
let turns = all |> List.filter isTurn

let rows =
    turns
    |> List.map (fun turn ->
        let parts = narratorParts turn

        {| Turn = turn
           Page = turn.Page.Narration
           Beat = turn.Page.Beat
           State = parts.State
           Summaries = parts.Summaries
           Facts = String.concat "\n" parts.Facts
           Worn = String.concat "\n" parts.Worn
           Input = turn.Page.Input
           Note = resolverNote turn
           Notebook = NotebookPrompts.notebookText turn.Before
           Slice = resolverSlice turn |})

printfn $"{all.Length} pages, {turns.Length} turn pages"
// 1. The words on the most pages, in how many scenarios.
let nameWords (world: World) =
    [ for person in world.Characters.Values -> person.Name
      for place in world.Locations.Values -> place.Name
      for item in world.Items.Values -> item.Name ]
    |> List.collect (Text.words >> Array.toList)
    |> Set.ofList

printfn "\nTOP WORDS (turn pages with the word, scenarios of worlds)"

rows
|> List.collect (fun row ->
    let names = nameWords row.Turn.After
    Text.words row.Page |> Array.distinct |> Array.toList |> List.filter (names.Contains >> not))
|> List.countBy id
|> List.sortByDescending snd
|> List.truncate 160
|> List.map (fun (word, count) -> $"{word} {percent count rows.Length}")
|> String.concat ", "
|> printfn "%s"

let words =
    [ "heavy", @"\bheav(y|ier|ily|iness)\b"
      "rhythmic", @"\brhythm"
      "salt/brine", @"\b(salt\w*|brin\w+)\b"
      "damp", @"\bdamp"
      "scent/smell", @"\b(scent|smell)"
      "thud/scrape", @"\b(thud|thump|scrap|thrum|clink|click)"
      "shadow", @"\bshadow"
      "silence", @"\bsilen"
      "cold", @"\bcold"
      "sharp", @"\bsharp"
      "air", @"\bair\b"
      "stone", @"\bstones?\b" ]

// 2. For each word: how often the page has it, given which of the Narrator's sources had it.
printfn "\n| Word | Page | Page 1 | In beat | Page if beat has it | Page if no source has it (n) | state | summaries | facts | input | worn note |"
printfn "|---|---|---|---|---|---|---|---|---|---|---|"

for name, pattern in words do
    let given (test: _ -> bool) =
        let some = rows |> List.filter test
        let hits = some |> List.filter (fun row -> has pattern row.Page) |> List.length
        $"{percent hits some.Length} ({some.Length})"

    let first = rows |> List.filter (fun row -> row.Turn.Number = 1)
    let page1 = percent (first |> List.filter (fun row -> has pattern row.Page) |> List.length) first.Length

    let bare (row: {| Turn: Turn; Page: string; Beat: string; State: string; Summaries: string; Facts: string; Worn: string; Input: string; Note: string; Notebook: string; Slice: string |}) =
        [ row.Beat; row.State; row.Summaries; row.Facts; row.Input; row.Worn ] |> List.forall (has pattern >> not)

    let only pick =
        given (fun row -> has pattern (pick row) && not (has pattern row.Beat))

    let inBeat = rows |> List.filter (fun row -> has pattern row.Beat) |> List.length
    printfn $"| {name} | {given (fun _ -> true)} | {page1} | {percent inBeat rows.Length} | {given (fun row -> has pattern row.Beat)} | {given bare} | {only _.State} | {only _.Summaries} | {only _.Facts} | {only _.Input} | {only _.Worn} |"

// 3. The beat: given what the Resolver was shown.
printfn "\n| Word | Beat if the DM note has it | Beat if only slice has it | Beat if neither | Notebook has it |"
printfn "|---|---|---|---|---|"

for name, pattern in words do
    let given (test: _ -> bool) =
        let some = rows |> List.filter test
        let hits = some |> List.filter (fun row -> has pattern row.Beat) |> List.length
        $"{percent hits some.Length} ({some.Length})"

    let note = rows |> List.filter (fun row -> has pattern row.Notebook) |> List.length
    printfn $"| {name} | {given (fun row -> has pattern row.Note)} | {given (fun row -> has pattern row.Slice && not (has pattern row.Note))} | {given (fun row -> not (has pattern row.Slice || has pattern row.Note))} | {percent note rows.Length} |"

// 4. Does it grow with the story?
printfn "\n| Word | opening | pages 1-3 | 4-8 | 9-16 | 17-24 | 25+ |\n|---|---|---|---|---|---|---|"

for name, pattern in words do
    let band low high =
        let some = all |> List.filter (fun turn -> turn.Number >= low && turn.Number <= high && turn.Page.Round.IsNone)
        percent (some |> List.filter (fun turn -> has pattern turn.Page.Narration) |> List.length) some.Length

    printfn $"| {name} | {band 0 0} | {band 1 3} | {band 4 8} | {band 9 16} | {band 17 24} | {band 25 99} |"
