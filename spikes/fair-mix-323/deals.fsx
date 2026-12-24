// #323 (docs/design/fair-mix.md section 8): the pronouns code deals on each line of a people set, known before any run. Build first.
//   dotnet fsi spikes/fair-mix-323/deals.fsx <set.json>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The last choice of the line's list is the stranger, with the dealt pronouns (Resolve.requestFor).
let stranger (item: ResolverSet.Item) =
    let before = Fixtures.world item.Fixture
    let mechanics = Mechanics.run (Rng.fixedRolls item.Dice) before item.Actions
    let state = Slice.resolversState mechanics.World (item.Told |> Option.map Fixtures.told |> Option.toList)
    let choice = ArcPrompts.newcomers mechanics.World (state + Commands.turnSaid before mechanics item.Actions item.Input) |> List.last
    choice.Substring(choice.IndexOf ", " + 2)

if fsi.CommandLineArgs.Length = 2 && fsi.CommandLineArgs[1].EndsWith ".json" then
    for number, item in ResolverSet.load fsi.CommandLineArgs[1] |> List.indexed do
        printfn "%d %s %s | %s" number (stranger item) (List.last item.Labels) item.Input
