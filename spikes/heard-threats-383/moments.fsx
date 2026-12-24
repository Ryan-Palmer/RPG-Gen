// #383: how often the design's question would be asked: a turn page off a fight where a hero won a roll, needed none, or struck at nobody.
// Usage: dotnet fsi spikes/heard-threats-383/moments.fsx <runs folder>. No model. Saved runs since 20 December; fights and cheating bots left out.
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let special = [ "foe-"; "fight-"; "hunt-"; "exploit" ]

let pages =
    [ for run, story in Saved.stories fsi.CommandLineArgs[1] do
          if run >= "20261220" && not (special |> List.exists (fun (prefix: string) -> story.Scenario.StartsWith prefix)) then
              for turn in Saved.turns (run, story) do
                  if turn.Page.Round.IsNone then turn ]
    |> List.distinctBy _.Page.Narration

let struckAtNobody (turn: Saved.Turn) =
    turn.Page.Rolls |> List.exists (function Refused(_, why) -> why.Contains "nobody here is its target" | _ -> false)

let won (turn: Saved.Turn) = (Slice.rolls turn.After turn.Page.Rolls).Contains "SUCCESS"
let free (turn: Saved.Turn) = (Slice.rolls turn.After turn.Page.Rolls).Contains "no roll needed"
let share test = let found = pages |> List.filter test |> List.length in $"{found} ({100.0 * float found / float pages.Length:F1}%%)"

printfn $"turn pages off a fight: {pages.Length}"
printfn "struck at nobody: %s; a roll won: %s; no roll needed: %s" (share struckAtNobody) (share won) (share free)
printfn "won or struck: %s; any of the three: %s" (share (fun turn -> struckAtNobody turn || won turn)) (share (fun turn -> struckAtNobody turn || won turn || free turn))
