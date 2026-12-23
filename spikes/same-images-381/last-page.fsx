// #393 beside #381: what a page already shares with the one before it, and what the last page's texts cost. No model.
// Usage: dotnet fsi spikes/same-images-381/last-page.fsx <runs folder> spikes/story-reading/key.json
#load "common.fsx"

open System
open RPGGen.Core
open RPGGen.Eval
open Common

let turns =
    load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2]
    |> List.filter (fun turn -> isTurn turn && turn.Number > 1 && (List.last turn.Previous).Beat <> "")

let last (turn: Turn) = List.last turn.Previous
let mean (value: Turn -> float) = turns |> List.averageBy value
let echo (text: Turn -> string) = 100.0 * mean (fun turn -> ProseMetrics.echoRate [ text turn ] turn.Page.Narration)
let chars (text: Turn -> string) = mean (fun turn -> float (text turn).Length / 4.0)

let paragraph (turn: Turn) =
    (last turn).Narration.Split('\n') |> Array.map _.Trim() |> Array.filter ((<>) "") |> Array.last

printfn $"{turns.Length} turn pages after page 1"
printfn "| Text of the last page | 4-word phrases of this page found in it | tokens (characters / 4) |\n|---|---|---|"

for name, text in
    [ "summary", (fun turn -> (last turn).Summary)
      "beat", (fun turn -> (last turn).Beat)
      "last paragraph", paragraph
      "whole page", (fun turn -> (last turn).Narration) ] do
    printfn $"| {name} | {echo text:F2}%% | {chars text:F0} |"

let own = echo (fun turn -> turn.Page.Beat)
printfn $"\nFor scale, this page's own beat, which the Narrator is shown: {own:F1}%%"

// Could the last beat tell the storyteller something hidden? Names that the players' view of the next page still hides.
let leaks =
    turns
    |> List.filter (fun turn ->
        let page = turn.Page
        let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
        let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
        let after = Evolve.fold turn.Before page.Events
        let seen = PlayersView.seenOn turn.Previous page.Events writing after
        PlayersView.namesHidden seen (last turn).Beat)

printfn $"\nLast beats that name something still hidden from the players: {leaks.Length} of {turns.Length}"
for turn in leaks |> List.truncate 8 do printfn $"  {turn.Source.Code} {turn.Number}: {(last turn).Beat}"
