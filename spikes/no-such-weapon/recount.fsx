// Which blows of the saved pages would be refused for a weapon that nobody here has. No model. The output holds story text: never commit it.
// dotnet fsi spikes/no-such-weapon/recount.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let turns = [ for story in Saved.stories runs do yield! Seq.pairwise (Saved.turns story) ] |> List.distinctBy (fun (_, turn) -> turn.Page.Input, turn.Page.Narration)
let blows = turns |> List.filter (fun (_, turn) -> turn.Page.Actions |> List.exists (fun act -> act.Kind.IsAttack && List.contains act.Actor turn.Before.Party))

let refused =
    [ for _, turn in blows do
          let told = turn.Earlier |> List.rev |> List.truncate 3 |> List.map _.Narration |> String.concat "\n"

          for _, why in NoSuchWeapon.refuse turn.Before told turn.Page.Input turn.Page.Actions |> snd do
              $"{why} | {turn.Page.Input}" ]

File.WriteAllLines(out, List.distinct refused)
printfn $"{turns.Length} pages, {blows.Length} with a hero's blow; refused {refused.Length}, {(List.distinct refused).Length} different"
