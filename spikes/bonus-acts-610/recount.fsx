// #614: what BonusActs.add adds over all saved pages, in a fight and out of one. No model. The output holds story text: never commit it.
// dotnet fsi spikes/bonus-acts-610/recount.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let turns = [ for story in Saved.stories runs do for turn in Saved.turns story do turn ] |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
let added =
    [ for turn in turns do
          let defaulted = turn.Page.Defaulted |> Option.defaultValue []
          let given = turn.Page.Actions |> List.filter (fun act -> List.contains act.Actor turn.Before.Party && not (List.contains act.Actor defaulted))
          let made = BonusActs.add turn.Before turn.Page.Input given
          if made <> given then $"[{turn.Run} {turn.Story} p{turn.Page.Number}] {turn.Page.Input} => {made |> List.except given |> List.map _.Intent}" ]
File.WriteAllLines(out, added)
printfn $"{turns.Length} pages, {turns |> List.filter _.Page.Round.IsSome |> List.length} rounds; added on {added.Length}"
