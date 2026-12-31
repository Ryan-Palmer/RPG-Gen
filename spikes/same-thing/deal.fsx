// Why trade-01 of a saved sheet run was not settled as a deal at the counter. No model.
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Eval
let world = Evolve.ofPages [ (MechanicsScenes.scene "smithy").Page ]
let spec name worth = { Name = name; Description = ""; Category = ItemCategory.Weapon; SrdKey = Some "dagger"; Worth = worth; Destination = Destination "mira"; Quantity = 1 }
for name in [ "Dagger"; "Steel Dagger" ] do
    for sum in [ 2; 5 ] do
        for won in [ false; true ] do
            let deal = TypedDeal.settle world [] won None "Mira buys one of the daggers." [ ChangeGold(CharacterId "mira", -sum); CreateItem(spec name (Some 5)) ]
            printfn "%s %d won=%b: %A" name sum won (deal |> Option.map (fun deal -> deal.Ops, deal.Left, deal.Coin))
printfn "%A" [ for one in world.Items.Values -> one.Name, one.Holder ]
