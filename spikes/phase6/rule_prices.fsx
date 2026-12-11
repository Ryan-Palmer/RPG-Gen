// #133: the SRD price rule (Rulings.fixPrices) on a saved Resolver run's kept answers: every charge it would change.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/phase6/rule_prices.fsx <resolver run folder> [...]
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
for folder in fsi.CommandLineArgs |> Array.skip 1 do
    for line in File.ReadLines(Path.Combine(folder, "outcomes.jsonl")) do
        match Json.deserialize<RPGGen.Eval.ResolverSet.Outcome> line with
        | Ok outcome when outcome.Error.IsNone ->
            let world = RPGGen.Eval.Fixtures.world outcome.Item.Fixture
            let mechanics = Mechanics.run (Rng.fixedRolls outcome.Item.Dice) world outcome.Item.Actions
            let ops, changed = Rulings.fixPrices mechanics.World outcome.Item.Input outcome.Ops
            if not changed.IsEmpty then
                let now = ops |> List.filter (fun op -> op.IsChangeGold)
                printfn "%s r%d %s: %A -> %A" (Path.GetFileName folder) outcome.Repeat (outcome.Item.Input.Substring(0, 40)) changed now
        | _ -> ()
