// The two answers of #623 through this build's rules, code only. No model.
//   dotnet fsi spikes/coin-put-down-623/replay.fsx <evals/runs>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine
open Saved

let wanted =
    [ "20261231-024851-seams2-b", "ransom-back/1", 4; "20261231-011546-seams2-old", "dog-carries/1", 2 ]

for turn in stories fsi.CommandLineArgs[1] |> Seq.filter (fun (run, _) -> wanted |> List.exists (fun (one, _, _) -> one = run)) |> Seq.collect turns do
    if wanted |> List.contains (turn.Run, turn.Story, turn.Page.Number) then
        let context: Decide.Context =
            { Rng = Rng.forKey 1UL turn.Page.Number "replay"
              AttackedThisPage = Set.empty
              Denials = Some { Denials.ofPage turn.Before [] with Said = turn.Page.Input }
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let applied = Decide.applyInOrder context turn.Before turn.Page.Requested
        let gold = turn.Before.Party |> List.map (fun who -> Id.character who, turn.Before.Characters[who].Purse, applied.World.Characters[who].Purse)
        printfn "%s p%d\n  refused %A\n  gold before and after %A" turn.Story turn.Page.Number (applied.Rejected |> List.map (fun no -> no.Op, no.Errors)) gold

// Pages whose words throw coin at somebody: what each hero's purse did, whatever event moved it.
for turn in stories fsi.CommandLineArgs[1] |> Seq.filter (fun (run, _) -> run >= "20261201") |> Seq.collect (fun story -> try turns story with _ -> []) do
    if System.Text.RegularExpressions.Regex.IsMatch(turn.Page.Input, @"\b(?:throws?|toss\w*)\b[^.]{0,40}\b(?:gold|coin)\b|^Ysolde puts ten gold in a pouch") then
        let purses (world: World) = turn.Before.Party |> List.sumBy (fun who -> world.Characters[who].Purse)
        printfn "%s %s p%d: %d -> %d | %s" turn.Run turn.Story turn.Page.Number (purses turn.Before) (purses turn.After) (turn.Page.Input.Substring(0, min 90 turn.Page.Input.Length))
