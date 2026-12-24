// #323 (docs/design/fair-mix.md section 8): the pronouns code deals on each line of a people set, known before any run. Build first.
//   dotnet fsi spikes/fair-mix-323/deals.fsx <set.json>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for number, item in ResolverSet.load fsi.CommandLineArgs[1] |> List.indexed do
    let before = Fixtures.world item.Fixture
    let mechanics = Mechanics.run (Rng.fixedRolls item.Dice) before item.Actions
    let state = Slice.resolversState mechanics.World (item.Told |> Option.map Fixtures.told |> Option.toList)
    let words = Commands.turnSaid before mechanics item.Actions item.Input
    let dealt = Pronouns.deal (Rng.seeded (Rng.hashText ((state + words).ReplaceLineEndings "\n"))) |> List.head
    printfn "%d %s %s | %s" number (Pronouns.subject dealt) (item.Labels |> List.last) item.Input
