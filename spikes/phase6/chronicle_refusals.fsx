// #269: why the chronicle is refused page after page, from saved story runs. Offline, no model. Each due attempt is a
// page with a "chronicle" timing: accepted when the page carries an entry, else refused (length from log.txt) or
// unreadable. The raw replies were not kept, so refused answers are known only by their length.
//
// Build first (`dotnet build RPGGen.slnx`), then: dotnet fsi spikes/phase6/chronicle_refusals.fsx <run folder>...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folders = fsi.CommandLineArgs |> Array.tail |> Array.toList

type Outcome =
    | Accepted of int
    | Refused of int
    | Unread

type Attempt =
    { Story: string
      Page: int
      Previous: int
      Lag: int
      Appended: int
      Outcome: Outcome
      Seconds: float }

let private noChronicle =
    Regex(@"^\s*(\S+) s(\d+) p(\d+) NO CHRONICLE: (?:the chronicler's whole story is (\d+) characters)?")

let stories (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line ->
        match Json.deserialize<Scorecard.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> Array.toList
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun (key, lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)

let attempts (folder: string) =
    let refused =
        File.ReadAllLines(Path.Combine(folder, "log.txt"))
        |> Array.choose (fun line ->
            let found = noChronicle.Match line

            if not found.Success then
                None
            else
                let outcome =
                    if found.Groups[4].Success then Refused(int found.Groups[4].Value) else Unread

                Some((found.Groups[1].Value, int found.Groups[2].Value, int found.Groups[3].Value), outcome))
        |> Map.ofArray

    [ for (scenario, seed), pages in stories folder do
          for page in pages do
              match page.Timings.TryFind "chronicle" with
              | None -> ()
              | Some seconds ->
                  let before = pages |> List.filter (fun one -> one.Number < page.Number)
                  let previous = Slice.latestChronicle before
                  let after = previous |> Option.map (fun (one, _) -> one.Number) |> Option.defaultValue -1
                  let since = pages |> List.filter (fun one -> one.Number > after && one.Number <= page.Number)

                  let previousLength =
                      previous |> Option.map (fun (_, entry) -> entry.WholeStory.Length) |> Option.defaultValue 0

                  let outcome =
                      match page.Chronicle with
                      | Some entry -> Some(Accepted entry.WholeStory.Length)
                      | None -> refused.TryFind((scenario, seed, page.Number))

                  match outcome with
                  | None -> ()
                  | Some outcome ->
                      yield
                          { Story = $"{Path.GetFileName folder}/{scenario}-s{seed}"
                            Page = page.Number
                            Previous = previousLength
                            Lag = page.Number - after
                            Appended = previousLength + (since |> List.sumBy (fun one -> one.Summary.Length + 1))
                            Outcome = outcome
                            Seconds = seconds } ]

let all = folders |> List.collect attempts

let median (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted -> sorted[sorted.Length / 2]

let failed attempt =
    match attempt.Outcome with
    | Accepted _ -> false
    | _ -> true

let rate (group: Attempt list) =
    $"{group |> List.filter (failed >> not) |> List.length}/{group.Length} accepted"

printfn "attempts %d: %s; failed seconds %.0f of %.0f" all.Length (rate all) (all |> List.filter failed |> List.sumBy _.Seconds) (all |> List.sumBy _.Seconds)

printfn "\nBy the answer's length"

let band attempt =
    match attempt.Outcome with
    | Accepted _ -> "0 accepted (<=1600)"
    | Refused length when length <= 2500 -> "1 refused 1601-2500"
    | Refused length when length <= 4700 -> "2 refused 2501-4700"
    | Refused _ -> "3 refused over 4700"
    | Unread -> "4 unreadable"

for name, group in all |> List.groupBy band |> List.sortBy fst do
    printfn "  %-22s %3d attempts, median %.1f s, max %.1f s, total %.0f s" name group.Length (group |> List.map _.Seconds |> median) (group |> List.map _.Seconds |> List.max) (group |> List.sumBy _.Seconds)

printfn "\nFirst attempts (8 pages since): %d, %.0f s" (all |> List.filter (fun attempt -> attempt.Lag = 8) |> List.length) (all |> List.filter (fun attempt -> attempt.Lag = 8) |> List.sumBy _.Seconds)

// An answer that only appends the new pages to the entry is about as long as the entry plus their summaries.
let ratios =
    all
    |> List.choose (fun attempt ->
        match attempt.Outcome with
        | Refused length when length <= 4700 -> Some(float length / float attempt.Appended)
        | _ -> None)

printfn "\nRefused up to 4700: length / (entry + summaries since): median %.2f, %d of %d within 0.75-1.25" (median ratios) (ratios |> List.filter (fun ratio -> ratio >= 0.75 && ratio <= 1.25) |> List.length) ratios.Length

printfn "\nFirst attempt (8 pages since) by the previous entry's length"

for name, group in
    all
    |> List.filter (fun attempt -> attempt.Lag = 8 || attempt.Previous = 0 && attempt.Lag = 8)
    |> List.groupBy (fun attempt ->
        if attempt.Previous = 0 then "0 none"
        elif attempt.Previous <= 800 then "1 up to 800"
        elif attempt.Previous <= 1100 then "2 801-1100"
        elif attempt.Previous <= 1350 then "3 1101-1350"
        else "4 1351-1600")
    |> List.sortBy fst do
    printfn "  %-14s %s" name (rate group)

printfn "\nBy pages since the latest entry"

for name, group in
    all
    |> List.groupBy (fun attempt ->
        if attempt.Lag <= 8 then "0 8 (first)"
        elif attempt.Lag = 9 then "1 9"
        elif attempt.Lag <= 12 then "2 10-12"
        elif attempt.Lag <= 16 then "3 13-16"
        else "4 17+")
    |> List.sortBy fst do
    printfn "  %-14s %s" name (rate group)

printfn "\nAt each story's last page: the story so far in the slice, and pages a sequel would not be told of"

for folder in folders do
    for (scenario, seed), pages in stories folder do
        let last = List.last pages
        let chars = (Slice.storySoFar pages |> String.concat "\n").Length

        let entryAt =
            Slice.latestChronicle pages |> Option.map (fun (one, _) -> one.Number) |> Option.defaultValue -1

        // Sequel.tale tells the latest entry and the last 12 summaries after it.
        let untold = max 0 (last.Number - entryAt - 12)

        printfn "  %-60s pages %2d, last entry at %2d, slice %5d chars, sequel misses %2d pages" $"{Path.GetFileName folder}/{scenario}" (last.Number + 1) entryAt chars untold

printfn "\nSeconds by page (mean turn total / chronicle), all stories"

for low, high in [ 1, 15; 16, 30; 31, 45; 46, 60 ] do
    let pages =
        folders
        |> List.collect stories
        |> List.collect snd
        |> List.filter (fun page -> page.Number >= low && page.Number <= high)

    let mean stage =
        pages |> List.averageBy (fun page -> page.Timings.TryFind stage |> Option.defaultValue 0.0)

    printfn "  pages %2d-%2d: turn %.1f, plot %.1f, chronicle %.1f" low high (mean "total") (mean "plot") (mean "chronicle")

// How big a refused answer is against what it would replace: one line per page up to its page.
let linesAt =
    folders
    |> List.collect (fun folder ->
        stories folder
        |> List.collect (fun ((scenario, seed), pages) ->
            [ for page in pages ->
                  ($"{Path.GetFileName folder}/{scenario}-s{seed}", page.Number),
                  pages
                  |> List.filter (fun one -> one.Number <= page.Number)
                  |> List.sumBy (fun one -> one.Summary.Length + 1) ]))
    |> Map.ofList

printfn "\nFirst attempts (8 pages since): kept under a limit of max(1600, share of one line per page)"

let firsts = all |> List.filter (fun attempt -> attempt.Lag = 8)

for share in [ 0.0; 0.5; 0.6; 0.75; 1.0 ] do
    let kept =
        firsts
        |> List.filter (fun attempt ->
            let limit = max 1600.0 (share * float linesAt[(attempt.Story, attempt.Page)])

            match attempt.Outcome with
            | Accepted _ -> true
            | Refused length -> float length <= limit
            | Unread -> false)

    printfn "  share %.2f: %d of %d" share kept.Length firsts.Length

printfn "\nRefused first attempts: length as a share of one line per page, by page"

for name, group in
    firsts
    |> List.choose (fun attempt ->
        match attempt.Outcome with
        | Refused length -> Some(attempt.Page, float length / float linesAt[(attempt.Story, attempt.Page)])
        | _ -> None)
    |> List.groupBy (fun (page, _) -> (page - 1) / 15)
    |> List.sortBy fst do
    printfn "  pages %2d-%2d: %2d refusals, median share %.2f" (name * 15 + 1) (name * 15 + 15) group.Length (group |> List.map snd |> median)
