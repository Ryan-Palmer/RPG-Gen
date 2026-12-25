// #500: the 40 second looks of step 1, drawn once by code (seed 500), from other stories than the rehearsal's, two from a story at most.
//   dotnet fsi spikes/won-looks-500/draw.fsx > spikes/won-looks-500/set.tsv
#load "second.fsx"

open System
open System.IO
open RPGGen.Core

let spent = File.ReadAllText "spikes/exploring-500/sets.tsv" + File.ReadAllText "spikes/refused-acts/sets.tsv"
let isSpent (turn: Saved.Turn) = spent.Contains $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}" || spent.Contains turn.Page.Input

/// Somebody here with a stat block other than the commoner that everybody gets, and no friend: the log may not say that they press the heroes (the Iron Scavenger, an ogre, Indifferent).
let isDoubtful (turn: Saved.Turn) =
    Second.here turn |> List.exists (fun person -> person.StatBlock <> None && person.StatBlock <> Some "commoner" && person.Attitude <> Friendly)

/// Whole stories only: the other scenarios are scenes cut from saved stories (fight-38, F21), so their pages lie twice.
let whole = [ "bell-"; "greyhollow-"; "compass-" ]

let found =
    Second.stories "20261223"
    |> List.collect Second.second
    |> List.filter (fun turn ->
        not (turn.Run.Contains "rehearsal")
        && not (String.IsNullOrWhiteSpace turn.Page.Input)
        && whole |> List.exists turn.Story.StartsWith)

let fresh = found |> List.filter (isSpent >> not)
eprintfn $"second looks {found.Length}, not spent {fresh.Length}, of these with a doubtful one here {fresh |> List.filter isDoubtful |> List.length}"

for name, people in
    fresh
    |> List.collect Second.here
    |> List.filter (fun person -> person.StatBlock <> None && person.StatBlock <> Some "commoner" && person.Attitude <> Friendly)
    |> List.countBy (fun person -> $"{person.StatBlock.Value} {person.Attitude}")
    |> List.sortByDescending snd do
    eprintf $"{name} {people}; "

eprintfn ""

let random = Random 500

let set =
    fresh
    |> List.filter (isDoubtful >> not)
    |> List.sortBy (fun _ -> random.Next())
    |> List.distinctBy _.Page.Input
    |> List.groupBy (fun turn -> turn.Run, turn.Story)
    |> List.collect (snd >> List.truncate 2)
    |> List.sortBy (fun _ -> random.Next())
    |> List.truncate 40

let count name key = eprintfn "%s: %A" name (set |> List.countBy key |> List.sortByDescending snd)
count "scenario" (fun turn -> turn.Story.Split('/')[0])
count "clue ready" (fun turn -> not (Notebook.cluesOnOffer turn.Before turn.Page.Number).IsEmpty)
count "looks lost" (Second.looks >> List.length)

count "another roll lost" (fun turn ->
    turn.Page.Rolls
    |> List.exists (function
        | Checked(_, kind, _, _, false) -> not (Second.isLook kind)
        | Contested(_, _, _, _, false) -> true
        | _ -> false))

eprintfn $"stories {set |> List.distinctBy (fun turn -> turn.Run, turn.Story) |> List.length}, set {set.Length}"

for turn in set do
    printfn $"second\tagain\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}"
