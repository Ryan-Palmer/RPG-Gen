// #382: pages where a refused act leaves nothing happening, over the saved runs. No model.
// Fresh play only: see `again`.
// dotnet fsi spikes/refused-acts/empty.fsx <runs folder> <first run, e.g. 20261223> <out.tsv>
// out.tsv holds story text (bots' play): never commit it.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

/// Not fresh play: old stories written out or played again (#395, #400), and single fights (#398).
let again (run: string) = Regex.IsMatch(run, "-(395|400|398)[a-z]?-")

let turns =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 && not (again (fst story)) then yield! Saved.turns story ]

/// The party's own refusals. An act of somebody else is not the player's.
let refusals (turn: Saved.Turn) =
    turn.Page.Rolls |> List.choose (function
        | Refused(who, reason) when List.contains who turn.Before.Party -> Some(who, reason)
        | _ -> None)

let down (reason: string) = Regex.IsMatch(reason, "cannot act right now|is dead$")

let time = function TimeAdvanced _ | SecondsPassed _ -> true | _ -> false

/// An act of the party that was not refused.
let played (turn: Saved.Turn) =
    let refused = refusals turn |> List.map fst
    turn.Page.Actions |> List.exists (fun action ->
        List.contains action.Actor turn.Before.Party
        && not action.Kind.IsImpossible
        && not (List.contains action.Actor refused))

let nothing (turn: Saved.Turn) = turn.Page.Events |> List.forall time

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let report name (pages: Saved.Turn list) =
    let refused = pages |> List.filter (refusals >> List.isEmpty >> not)
    let able = refused |> List.filter (refusals >> List.exists (snd >> down >> not))
    let alone = able |> List.filter (played >> not)
    let empty = alone |> List.filter nothing
    let share (group: 'a list) = $"{group.Length} ({100.0 * float group.Length / float (max 1 pages.Length):F2}%%)"
    printfn $"{name}: {pages.Length} pages; a refusal {share refused}; of a hero who can act {share able}; no other act played {share alone}; and no event but time {share empty}"

for name, pages in turns |> List.groupBy (fun turn -> if turn.Page.Round.IsNone then "turn pages" else "round pages") do
    report name pages
    for run, inRun in pages |> List.groupBy _.Run do
        report $"  {run}" inRun

File.WriteAllLines(out,
    [ for turn in turns do
          let able = refusals turn |> List.filter (snd >> down >> not)
          if not able.IsEmpty then
              String.Join("\t",
                  [ (if turn.Page.Round.IsNone then "turn" else "round")
                    (if played turn then "other-act" else "alone"); (if nothing turn then "empty" else "events")
                    turn.Run; turn.Story; string turn.Page.Number
                    able |> List.map (fun (who, reason) -> $"{Id.character who}: {clean reason}") |> List.distinct |> String.concat " / "
                    clean turn.Page.Input; clean turn.Page.Narration
                    turn.Page.Events |> List.filter (time >> not) |> List.map (sprintf "%A" >> clean) |> String.concat " | " ]) ])

let fresh = turns |> List.filter _.Page.Round.IsNone
let lines = fresh |> List.map _.Page.Input |> List.distinct
printfn $"different lines: {lines.Length}; stories {fresh |> List.distinctBy (fun turn -> turn.Run, turn.Story) |> List.length}"
for scenario, pages in fresh |> List.groupBy (fun turn -> turn.Story.Split('/')[0]) |> List.sortByDescending (snd >> List.length) |> List.truncate 24 do
    report $"  by scenario {scenario}" pages
