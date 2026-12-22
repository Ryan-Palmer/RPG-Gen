// #269: replay the chronicle over saved long stories with the rule that code writes the entry when the answer cannot be
// kept. Offline, no model. The answer played is the worst case the runs showed (refusals up to 4,700 characters were
// about the last entry plus one summary per new page): the last entry plus those summaries, so it is kept only while
// it fits. Runs the real TableCalls.chronicleEntry and Slice.storySoFar. Marks M1 to M5 are in #269's note.
//
// Build first (`dotnet build RPGGen.slnx`), then: dotnet fsi spikes/phase6/chronicle_fold.fsx <run folder>...
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folders = fsi.CommandLineArgs |> Array.tail |> Array.toList

let stories (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line ->
        match Json.deserialize<Scorecard.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> Array.toList
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun ((scenario, seed), lines) ->
        $"{Path.GetFileName folder}/{scenario}-s{seed}", lines |> List.map _.Page |> List.sortBy _.Number)

/// The answer that appends the new pages to the last entry instead of folding them in.
let appending (pages: Page list) =
    let folded = TablePrompts.foldedChronicle pages None |> Option.get

    Task.FromResult(
        Ok(
            { ThesePages = "They went on."
              WholeStory = folded.WholeStory }
            : Schema.ChronicleReply
        )
    )

type Replayed =
    { Pages: Page list
      Calls: int
      ByCode: int }

let replay (saved: Page list) =
    saved
    |> List.fold
        (fun (state: Replayed) page ->
            let pages = state.Pages @ [ { page with Chronicle = None } ]

            let entry =
                (TableCalls.chronicleEntry (fun _ _ -> appending pages) "A story" pages CancellationToken.None).Result

            match entry with
            | None -> { state with Pages = pages }
            | Some(Ok(written, refused)) ->
                { Pages = state.Pages @ [ { page with Chronicle = Some written } ]
                  Calls = state.Calls + 1
                  ByCode = state.ByCode + (if refused.IsSome then 1 else 0) }
            | Some(Error error) -> failwith error)
        { Pages = []; Calls = 0; ByCode = 0 }

let chars (pages: Page list) = (Slice.storySoFar pages |> String.concat "\n").Length

let linesOnly (pages: Page list) =
    chars (pages |> List.map (fun page -> { page with Chronicle = None }))

let entryPages (pages: Page list) =
    pages |> List.filter (fun page -> page.Chronicle.IsSome) |> List.map _.Number

let longestGap (pages: Page list) =
    (-1 :: entryPages pages) @ [ (List.last pages).Number ]
    |> List.pairwise
    |> List.map (fun (low, high) -> high - low)
    |> List.max

/// Pages a sequel begun from the last page would not be told of (Sequel.tale: the latest entry and 12 summaries).
let sequelMisses (pages: Page list) =
    let entryAt = entryPages pages |> List.tryLast |> Option.defaultValue -1
    max 0 ((List.last pages).Number - entryAt - 12)

/// Every (turn, earlier page) whose summary the story so far before that turn does not hold, and every turn whose
/// story so far is longer than one line per page.
let perTurn (pages: Page list) =
    [ for turn in 1 .. pages.Length - 1 ->
          let before = List.take turn pages
          let story = Slice.storySoFar before |> String.concat "\n"

          let missing =
              before
              |> List.filter (fun page -> not (story.Contains(page.Summary.Trim().TrimEnd('.'))))
              |> List.length

          missing, chars before - linesOnly before ]

/// The names in the quiz's which-came-first questions that the story so far holds, over every checkpoint.
let names (pages: Page list) (told: Page list) =
    [ for checkpoint in Quiz.checkpoints Quiz.defaultEvery pages do
          let story = Quiz.storyAt told checkpoint

          for question in Quiz.questions (pages |> List.filter (fun page -> page.Number < checkpoint)) do
              match question.Form with
              | Quiz.Pick(one, other) ->
                  yield story.Contains(one, StringComparison.OrdinalIgnoreCase)
                  yield story.Contains(other, StringComparison.OrdinalIgnoreCase)
              | Quiz.YesNo _ -> () ]

let percent (held: bool list) =
    100.0 * float (held |> List.filter id |> List.length) / float held.Length

let results =
    [ for folder in folders do
          for name, saved in stories folder do
              let replayed = replay saved
              name, saved, replayed ]

printfn "%-72s %11s %7s %9s %20s %13s" "story" "calls" "gap" "by code" "chars saved/new/lines" "sequel misses"

for name, saved, replayed in results do
    let attempts = saved |> List.filter (fun page -> page.Timings.ContainsKey "chronicle") |> List.length

    printfn
        "%-72s %4d -> %3d %3d->%2d %9d %6d %6d %6d %6d -> %2d"
        name
        attempts
        replayed.Calls
        (longestGap saved)
        (longestGap replayed.Pages)
        replayed.ByCode
        (chars saved)
        (chars replayed.Pages)
        (linesOnly saved)
        (sequelMisses saved)
        (sequelMisses replayed.Pages)

let turns = results |> List.collect (fun (_, _, replayed) -> perTurn replayed.Pages)

printfn "\nstories %d, turns %d" results.Length turns.Length
printfn "M1 longest gap between entries: %d" (results |> List.map (fun (_, _, replayed) -> longestGap replayed.Pages) |> List.max)
printfn "M2 most calls in one story: %d (saved: %d calls in all, new: %d)" (results |> List.map (fun (_, _, replayed) -> replayed.Calls) |> List.max) (results |> List.sumBy (fun (_, saved, _) -> saved |> List.filter (fun page -> page.Timings.ContainsKey "chronicle") |> List.length)) (results |> List.sumBy (fun (_, _, replayed) -> replayed.Calls))
printfn "M3 turns with a page's summary missing: %d" (turns |> List.filter (fun (missing, _) -> missing > 0) |> List.length)
printfn "M4 turns longer than one line per page: %d (worst by %d chars)" (turns |> List.filter (fun (_, over) -> over > 0) |> List.length) (turns |> List.map snd |> List.max)
printfn "M5 pages a sequel misses, all stories: saved %d, new %d" (results |> List.sumBy (fun (_, saved, _) -> sequelMisses saved)) (results |> List.sumBy (fun (_, _, replayed) -> sequelMisses replayed.Pages))

let held (told: Page list * Replayed -> Page list) =
    results |> List.collect (fun (_, saved, replayed) -> names saved (told (saved, replayed))) |> percent

printfn "Quiz names in the story so far: as saved %.1f%%, new %.1f%%, one line per page %.1f%%" (held fst) (held (fun (_, replayed) -> replayed.Pages)) (held (fun (saved, _) -> saved |> List.map (fun page -> { page with Chronicle = None })))
