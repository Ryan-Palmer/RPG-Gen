// What both writers would read now on the saved pages with a refused attack: the player's line, the acts and the dice. No model.
//   dotnet fsi spikes/refused-beat/lines.fsx <out.txt> <since> <folder> ...
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let pageOf (line: string) =
    try
        use doc = JsonDocument.Parse line
        let whole = doc.RootElement
        let page = match whole.TryGetProperty "Page" with | true, page -> page | _ -> whole
        let text (name: string) = match whole.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
        match Json.deserialize<Page>(page.GetRawText()) with
        | Ok page -> Some((text "Scenario", text "Seed"), page)
        | Error _ -> None
    with _ -> None

let since = fsi.CommandLineArgs[2]
let out = new StreamWriter(fsi.CommandLineArgs[1], AutoFlush = true)
let seen = Collections.Generic.HashSet<string>()
let mutable pagesRead, changed, cut = 0, 0, 0
for folder in fsi.CommandLineArgs[3..] do
    for file in Directory.EnumerateFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |> Seq.sort do
        let run = Regex.Match(file.Replace('\\', '/'), @"/(202\d{5}-[^/]+)/").Groups[1].Value
        if String.CompareOrdinal(run, since) >= 0 then
            for _, pages in File.ReadLines file |> Seq.choose pageOf |> List.ofSeq |> List.groupBy fst do
                let mutable world = Evolve.ofPages []
                for _, page in pages do
                    if page.Round.IsNone && page.Input <> "" && seen.Add page.Narration then
                        pagesRead <- pagesRead + 1
                        // Each act with its hero's refusal, as the page keeps no pairs.
                        let played =
                            page.Actions
                            |> List.map (fun action ->
                                let refusals = page.Rolls |> List.filter (function Refused(who, reason) -> who = action.Actor && (action.Kind.IsAttack || action.Kind.IsCast || action.Kind = Impossible reason) | _ -> false)
                                action, (if refusals.IsEmpty then [ Unrolled action.Actor ] else refusals))
                        let outcome: Mechanics.Outcome = { World = world; Rolls = page.Rolls; Events = []; Attacked = Set.empty; Rested = false; Played = played }
                        let note = SettledPrompts.noAttackNote world outcome
                        if note <> "" then
                            changed <- changed + 1
                            let said = SettledPrompts.saidWithout world outcome page.Input
                            if said <> page.Input then cut <- cut + 1
                            let acts, rolls = SettledPrompts.withoutRefused world outcome page.Actions page.Rolls
                            out.WriteLine $"{run} p{page.Number}\n  WAS  {page.Input}\n  NOW  {said}\n  ACTS {acts |> List.map _.Intent}\n  DICE {rolls |> List.map (Slice.rollLine world)}\n  NOTE {note.Trim().Substring(66, 60)}"
                    world <- Evolve.fold world (Evolve.pageEvents page)
printfn "ordinary pages %d, with a refused attack %d, line changed %d" pagesRead changed cut
