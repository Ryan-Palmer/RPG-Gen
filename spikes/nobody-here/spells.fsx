// The harmful casts of saved turns outside a fight, aimed again by this build's rule (docs/design/nobody-here.md), beside the page's own
// result. No model.
//   dotnet fsi spikes/nobody-here/spells.fsx <out.txt> [<stories folder>]
#load "read.fsx"

open System.IO
open RPGGen.Core

let rows =
    Read.turns (fsi.CommandLineArgs |> Array.tryItem 2)
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.collect (fun turn ->
        let world = turn.Before
        let answer = turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue turn.Page.Actions

        [ for action in answer do
              match action.Kind, world.Characters.TryFind action.Actor with
              | Cast(spell, targets), Some actor when List.contains action.Actor world.Party ->
                  match Spells.tryFind (Id.spell spell) with
                  | Some data when Spells.harms data && not targets.IsEmpty ->
                      let isAway id =
                          world.Characters.TryFind id
                          |> Option.forall (fun one -> one.Life = Dead || one.Location <> actor.Location)

                      if targets |> List.forall (fun id -> isAway id || List.contains id world.Party) then
                          let ally (one: Character) = List.contains one.Id world.Party

                          let now =
                              match SpellAim.aim world actor ally action.Intent data targets with
                              | Ok [] -> "GOES at a thing"
                              | Ok ids -> $"GOES at %A{ids}"
                              | Error reason -> $"REFUSED {reason}"

                          $"{now} | level {data.Level} | {targets |> List.map Id.character} | {action.Intent} | {turn.Run} {turn.Story} p{turn.Page.Number}"
                  | _ -> ()
              | _ -> () ])
    |> Seq.toList

File.WriteAllLines(fsi.CommandLineArgs[1], rows)
printfn $"{rows.Length} casts"
