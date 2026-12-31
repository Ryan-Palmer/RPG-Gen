// #586: coin that leaves a hero in a saved answer while nobody gets it and nothing comes for it. No model.
//   dotnet fsi spikes/deals-586/lone.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let found =
    [ for turn in Saved.stories runs |> Seq.collect Saved.turns do
          let world, input, ops = turn.Before, turn.Page.Input, turn.Page.Requested
          let isMember who = List.contains who world.Party

          let charges =
              ops
              |> List.choose (function
                  | ChangeGold(who, gold) when gold < 0 && isMember who -> Some(who, -gold)
                  | _ -> None)

          let isOurs target =
              Denials.holderOf world Set.empty target |> Option.exists isMember

          let comes =
              ops
              |> List.exists (function
                  | ChangeGold(_, gold) -> gold > 0
                  | TransferItem(id, _) ->
                      match world.Items.TryFind id with
                      | Some { Holder = HeldBy who } -> not (isMember who)
                      | _ -> true
                  | CreateItem _
                  | PayPromise _
                  | KeepPromise _
                  | PromiseReward _
                  | TendWound _
                  | CompleteQuest _
                  | StartQuest _ -> true
                  | _ -> false)

          if not charges.IsEmpty && not comes && world.Combat.IsNone then
              // What each hero gained on the last two pages.
              let gains =
                  turn.Earlier
                  |> List.skip (max 0 (turn.Earlier.Length - 2))
                  |> List.collect Evolve.pageEvents
                  |> List.choose (function
                      | GoldChanged(who, gold) when gold > 0 && isMember who -> Some(who, gold)
                      | _ -> None)

              let asked = ops |> List.exists (CoinKept.asked world ops >> Option.isSome)
              let isBack = charges |> List.forall (fun one -> List.contains one gains)
              (if isBack then "BACK " else "     ") + (if asked then "asked" else "NOT  "), charges, turn ]

// What the question about a thing that never comes is asked about.
let unsaid =
    [ for turn in Saved.stories runs |> Seq.collect Saved.turns do
          match ShopSlip.forNothing turn.Before turn.Earlier turn.Page.Input turn.Page.Requested with
          | Some(payer, gold) -> $"FOR | {Id.character payer.Id} {gold} | {turn.Page.Input} | {turn.Run} {turn.Story} p{turn.Page.Number}"
          | None -> () ]

printfn "for nothing: %d pages" unsaid.Length

for kind, group in found |> List.groupBy (fun (kind, _, _) -> kind) do
    printfn "%s %d pages, %d lines" kind group.Length (group |> List.distinctBy (fun (_, _, turn) -> turn.Page.Input)).Length

File.WriteAllLines(
    out,
    found
    |> List.map (fun (kind, charges, turn) ->
        let sums = charges |> List.map (fun (who, gold) -> $"{Id.character who} {gold}") |> String.concat ", "
        $"{kind} | {sums} | {turn.Page.Input} | {turn.Run} {turn.Story} p{turn.Page.Number}")
    |> List.sort
    |> List.append unsaid
)
