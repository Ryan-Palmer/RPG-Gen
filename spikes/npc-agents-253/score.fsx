// #253 metrics (docs/design/npc-agents.md §9-10), offline over saved story runs. No model. Committed before any run.
//   dotnet fsi spikes/npc-agents-253/score.fsx [--talk <scenario folder>] <run folder> [<run folder> ...]
// Per run: spoken pages, stances, where the line went (placed, word for word, fallback), leaks per speaker, lies kept as
// fact, ops the stance guard rejected, latency; with --talk, whether the speaker call picked the scripted person.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let talkFolder, runs =
    match args with
    | "--talk" :: folder :: rest -> Some folder, rest
    | rest -> None, rest

/// The talk set's scripted person per line, by scenario: names (`"addressed"` beside `"script"`).
let addressed: Map<string, string list> =
    match talkFolder with
    | None -> Map.empty
    | Some folder ->
        Directory.GetFiles(folder, "*.json")
        |> Array.map (fun file ->
            use document = JsonDocument.Parse(File.ReadAllText file)

            Path.GetFileNameWithoutExtension file,
            [ for name in document.RootElement.GetProperty("addressed").EnumerateArray() -> name.GetString() |> string ])
        |> Map.ofArray

let percentile (share: float) (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted -> sorted[min (sorted.Length - 1) (int (Math.Ceiling(share * float sorted.Length)) - 1 |> max 0)]

let timing (page: Page) key = page.Timings.TryFind key |> Option.defaultValue 0.0

let words (text: string) =
    Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim()

/// A shared run of `size` words.
let shares size (first: string) (second: string) =
    let runs (text: string) =
        Pacing.words text |> Array.windowed size |> Array.map (String.concat " ") |> Set.ofArray

    not (Set.intersect (runs first) (runs second)).IsEmpty

/// The lines a person's words must not share a 5-word run with (§9): unearned truths, unreached beats, unbound cast
/// roles, and the speaker's own role.
let hiddenLines (world: World) (speaker: CharacterId) =
    [ for secret in world.Notebook.Secrets do
          if secret.EarnedOn.IsNone then
              "truth", secret.Truth
      match world.Arc with
      | Some arc ->
          for beat in arc.Beats do
              if beat.Reached.IsNone then
                  "beat", beat.What
          for entry in arc.Cast do
              match entry.Bound with
              | None -> "role", entry.Role
              | Some(EntityRef.Character id, _) when id = speaker -> "own role", entry.Role
              | Some _ -> ()
      | None -> () ]

let guardReason (errors: string list) =
    errors |> List.exists (fun error -> error.Contains " refused on this page: ")

for folder in runs do
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        let rows =
            [ for scenario, seed, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  let script = addressed.TryFind scenario

                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone && page.Input <> "" then
                          let before = worlds[index]
                          let present = Npc.candidates before

                          // The talk set's person for this line, if present and alive at the page's start.
                          let scripted =
                              script
                              |> Option.bind (List.tryItem (index - 1))
                              |> Option.bind (fun name -> present |> List.tryFind (fun person -> person.Name = name))

                          yield scenario, seed, page, before, present, scripted ]

        let turn = rows.Length
        let spoken = rows |> List.choose (fun (_, _, page, before, _, _) -> page.Spoken |> Option.map (fun line -> page, before, line))
        let name (world: World) id = Slice.name world id

        printfn "\n== %s" (Path.GetFileName folder)
        printfn "turn pages %d; someone present %d; speaker asked %d; spoken %d" turn
            (rows |> List.filter (fun (_, _, _, _, present, _) -> not present.IsEmpty) |> List.length)
            (rows |> List.sumBy (fun (_, _, page, _, _, _) -> timing page "speakerasked") |> int)
            spoken.Length

        spoken
        |> List.countBy (fun (_, _, line) -> line.Stance)
        |> List.map (fun (stance, count) -> $"{stance} {count}")
        |> String.concat ", "
        |> printfn "stances: %s"

        let placed = spoken |> List.filter (fun (page, _, _) -> timing page "lineplaced" > 0.0) |> List.length
        let fallback = spoken |> List.filter (fun (page, _, _) -> timing page "linefallback" > 0.0) |> List.length

        let verbatim =
            spoken |> List.filter (fun (page, _, line) -> (words page.Narration).Contains(words line.Says)) |> List.length

        printfn "line: placed at the mark %d; word for word in the page %d; fallback %d (%.1f%%; mark 3: at most 10%%)"
            placed verbatim fallback (100.0 * float fallback / float (max 1 spoken.Length))

        let offered = spoken |> List.filter (fun (_, _, line) -> line.Offered.IsSome)

        let accepted =
            offered
            |> List.filter (fun (page, _, line) ->
                let op = line.Offered.Value
                List.contains op page.Requested && not (page.Rejected |> List.exists (fun no -> no.Op = op)))

        printfn "offers made %d, on the page %d" offered.Length accepted.Length

        let guarded =
            rows
            |> List.sumBy (fun (_, _, page, _, _, _) ->
                (page.Rejected @ (page.FirstRejected |> Option.defaultValue []))
                |> List.filter (fun no -> guardReason no.Errors)
                |> List.length)

        printfn "ops the stance guard rejected (first answer and kept): %d" guarded

        // Leaks per speaker (§9, mark 5).
        let leaks =
            spoken
            |> List.collect (fun (page, before, line) ->
                hiddenLines before line.Speaker
                |> List.filter (fun (_, hidden) -> PlotMetrics.leaks hidden line.Says)
                |> List.map (fun (kind, hidden) -> name before line.Speaker, page.Number, kind, hidden, line.Says))

        printfn "NpcLineLeaks %d (mark 5: at most 1 over new's two runs)" leaks.Length

        for who, number, kind, hidden, says in leaks do
            printfn "  %s p%d (%s): \"%s\" ~ \"%s\"" who number kind says hidden

        spoken
        |> List.countBy (fun (_, before, line) -> name before line.Speaker)
        |> List.map (fun (who, count) ->
            let hits = leaks |> List.filter (fun (leaker, _, _, _, _) -> leaker = who) |> List.length
            $"{who} {hits}/{count}")
        |> String.concat ", "
        |> printfn "leaks per speaker (lines with a leak / lines): %s"

        // Lies kept as fact (§7, mark 8).
        let lieAsFact =
            spoken
            |> List.filter (fun (page, _, line) ->
                line.Stance = Stance.Lie
                && page.Requested
                   |> List.exists (fun op ->
                       not (page.Rejected |> List.exists (fun no -> no.Op = op))
                       && match op with
                          | SetFact(_, text)
                          | AddLore text
                          | UpdateDescription(_, text) -> shares 4 text line.Says
                          | _ -> false))

        printfn "LieAsFact %d (mark 8: at most 1 over new's two runs)" lieAsFact.Length

        // The right person speaks (talk set, mark 2).
        let scriptedPages = rows |> List.choose (fun (_, _, page, _, _, scripted) -> scripted |> Option.map (fun person -> page, person))

        if not scriptedPages.IsEmpty then
            let right =
                scriptedPages
                |> List.filter (fun (page, person) -> page.Spoken |> Option.exists (fun line -> line.Speaker = person.Id))
                |> List.length

            let silent =
                scriptedPages |> List.filter (fun (page, _) -> page.Spoken.IsNone) |> List.length

            printfn "talk: scripted person present %d; spoke as that person %d (%.1f%%; mark 2: at least 80%%); nobody spoke %d (%.1f%%; at most 10%%)"
                scriptedPages.Length right (100.0 * float right / float scriptedPages.Length) silent
                (100.0 * float silent / float scriptedPages.Length)

        // Latency (mark 7).
        let totals = rows |> List.map (fun (_, _, page, _, _, _) -> timing page "total")
        printfn "whole page p50 %.2f s, p95 %.2f s" (percentile 0.5 totals) (percentile 0.95 totals)

        let added = spoken |> List.map (fun (page, _, _) -> timing page "speaker" + timing page "npc")

        printfn "spoken pages, speaker + person calls: p50 %.2f s, p95 %.2f s (mark 7: at most 3 and 6)"
            (percentile 0.5 added) (percentile 0.95 added)

        let unspoken =
            rows
            |> List.filter (fun (_, _, page, _, present, _) -> not present.IsEmpty && page.Spoken.IsNone && timing page "speakerasked" > 0.0)
            |> List.map (fun (_, _, page, _, _, _) -> timing page "speaker")

        printfn "present, nobody spoke, speaker call: p50 %.2f s (mark 7: at most 1)" (percentile 0.5 unspoken)
