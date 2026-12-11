// #152: does the slice (Prompts.storySoFar) cover every page of a saved story run once an over-long WholeStory is
// refused instead of cut? Offline, no model. The saved entries are already tidied (the raw replies were not kept), so
// the entries that were cut are found by a proxy: a WholeStory over `suspectWords` words (an over-long reply cut by the
// old code ends at a sentence between half the cap and the cap). The script prints each suspect's last sentence beside
// its ThesePages to check by reading. Those entries are dropped, as the new tidyChronicle would refuse them; the real
// engine would ask again after the next page.
//
// Build first (`dotnet build RPGGen.slnx`), then: dotnet fsi spikes/phase6/chronicle_slice.fsx <run folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultWith (fun () -> failwith "usage: <run folder>")
let suspectWords = 250

let words (text: string) =
    text.Split([| ' ' |], StringSplitOptions.RemoveEmptyEntries).Length

let suspect (chronicle: Chronicle) =
    words chronicle.WholeStory > suspectWords

let stories =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line ->
        match Json.deserialize<Runner.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> Array.toList
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun (key, lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)

/// The pages a turn before `checkpoint` would not see: neither told by the latest entry nor listed after it. With the
/// stored entries, a suspect latest entry counts as not telling the pages it alone covers (From to its page).
let missing (cut: Chronicle -> bool) (before: Page list) =
    let lines = Prompts.storySoFar before |> Set.ofList

    let told =
        match Prompts.latestChronicle before with
        | Some(page, chronicle) when cut chronicle -> chronicle.From - 1
        | Some(page, _) -> page.Number
        | None -> -1

    before
    |> List.filter (fun page -> page.Number > told && not (lines.Contains $"{page.Number}. {page.Summary}"))
    |> List.map _.Number

let refuse (pages: Page list) =
    pages
    |> List.map (fun page ->
        match page.Chronicle with
        | Some chronicle when suspect chronicle -> { page with Chronicle = None }
        | _ -> page)

let entries =
    [ for (scenario, seed), pages in stories do
          for page in pages do
              match page.Chronicle with
              | Some chronicle -> scenario, seed, page.Number, chronicle
              | None -> () ]

printfn "run %s: %d stories, %d entries" (Path.GetFileName folder) stories.Length entries.Length

for scenario, seed, number, chronicle in entries do
    printfn
        "  %-14s seed %d page %2d: %4d chars, %3d words%s"
        scenario
        seed
        number
        chronicle.WholeStory.Length
        (words chronicle.WholeStory)
        (if suspect chronicle then "  <- suspect (fits a cut)" else "")

let suspects = entries |> List.filter (fun (_, _, _, chronicle) -> suspect chronicle)
printfn "suspect entries: %d of %d (over %d words)" suspects.Length entries.Length suspectWords

let check (label: string) (prepare: Page list -> Page list) (cut: Chronicle -> bool) =
    let results =
        [ for (scenario, seed), pages in stories do
              let pages = prepare pages

              for checkpoint in 1 .. (List.last pages).Number + 1 do
                  let before = pages |> List.filter (fun page -> page.Number < checkpoint)
                  let lost = missing cut before
                  let length = Prompts.storySoFar before |> String.concat "\n" |> _.Length
                  scenario, seed, checkpoint, lost, length ]

    let gaps = results |> List.filter (fun (_, _, _, lost, _) -> not lost.IsEmpty)
    let longest = results |> List.map (fun (_, _, _, _, length) -> length) |> List.max
    printfn "%s: %d slices, %d leave pages out, longest story-so-far %d chars" label results.Length gaps.Length longest

    for scenario, seed, checkpoint, lost, _ in gaps |> List.truncate 12 do
        printfn "    %s seed %d, turn %d: pages %A told only by a suspect entry" scenario seed checkpoint lost

check "stored entries (old: suspect entries were cut)" id suspect
check "suspect entries refused (new)" refuse (fun _ -> false)

// The suspects' last sentences beside their own account of the new pages (is the tail missing?).
for scenario, seed, number, chronicle in suspects do
    let tail = chronicle.WholeStory.Substring(max 0 (chronicle.WholeStory.Length - 160))
    printfn "\n%s seed %d page %d\n  WholeStory ends: ...%s\n  ThesePages: %s" scenario seed number tail chronicle.ThesePages

// #29's length mark: story so far at the last quiz checkpoint (page 24), all stories, against every page's line.
let atCheckpoint (prepare: Page list -> Page list) =
    stories
    |> List.sumBy (fun (_, pages) ->
        prepare pages
        |> List.filter (fun page -> page.Number < 24)
        |> Prompts.storySoFar
        |> String.concat "\n"
        |> _.Length)

let stored, refused, everyPage =
    atCheckpoint id, atCheckpoint refuse, atCheckpoint (List.map (fun page -> { page with Chronicle = None }))

printfn
    "\nstory so far at page 24: stored %d (%.0f%%), suspects refused %d (%.0f%%), every page %d"
    stored
    (100.0 * float stored / float everyPage)
    refused
    (100.0 * float refused / float everyPage)
    everyPage
