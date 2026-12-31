// #601: heroes' own things that leave them while coin moves, and that the words do not name. No model.
// Usage: dotnet fsi spikes/deals-586/unnamed.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let found =
    [ for turn in Saved.stories runs |> Seq.collect Saved.turns do
          let world, input = turn.Before, turn.Page.Input
          let isMember who = List.contains who world.Party
          let ops = turn.Page.Requested

          let gains =
              ops
              |> List.exists (function
                  | ChangeGold(who, gold) -> gold > 0 && isMember who
                  | _ -> false)

          let pays = ops |> List.exists (Op.payer >> Option.exists isMember)

          if gains || pays then
              for op in ops do
                  match op with
                  | TransferItem(id, Destination target) ->
                      match world.Items.TryFind id, Denials.holderOf world Set.empty target with
                      | Some({ Holder = HeldBy owner } as item), Some taker when
                          isMember owner && taker <> owner && not (Cues.namesThing input item)
                          ->
                          let kind =
                              (if gains then "gains" else "pays")
                              + (if isMember taker then " to party" else " to other")
                              + (if world.Characters[owner].Equipped.Contains id then " WORN" else "")

                          let asked = (PayerGear.asked world input ops op).IsSome
                          kind + (if asked then " (asked today)" else ""), turn, item, owner, taker
                      | _ -> ()
                  | _ -> () ]

for kind, group in List.groupBy (fun (kind, _, _, _, _) -> kind) found |> List.sort do
    let pages = group |> List.distinctBy (fun (_, turn, _, _, _) -> turn.Run, turn.Story, turn.Page.Number)
    let lines = pages |> List.distinctBy (fun (_, turn, _, _, _) -> turn.Page.Input)
    printfn "%-40s %4d things %4d pages %4d lines" kind group.Length pages.Length lines.Length

File.WriteAllLines(
    out,
    found
    |> List.map (fun (kind, turn, item, owner, taker) ->
        $"{kind} | {turn.Run} {turn.Story} p{turn.Page.Number} | {turn.Page.Input} | {item.Name} of {Id.character owner} -> {Id.character taker}")
    |> List.sort
)
