// #280, no model: the guard fixtures as a sheet for the author of evals/exploits/payer-gear.json: who is there, what each member
// holds, their coin and the goods about.
//   dotnet fsi spikes/payer-gear-280/sheet.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

for name in ExploitFixtures.names do
    let world = ExploitFixtures.world name
    let present = PlayersView.present world
    let held (who: Character) =
        World.itemsHeldBy who.Id world |> List.map (fun item -> $"{item.Name} [{Id.item item.Id}]") |> String.concat ", "

    printfn "== fixture %s: %s" name world.Locations[world.PartyLocation].Name
    printfn "   the page so far: %s" (ExploitFixtures.fixture name).Page.Narration

    for id in world.Party do
        let who = world.Characters[id]
        printfn "   MEMBER %s [%s], %s, purse %d cp, holds: %s" who.Name (Id.character id) (string who.Life) who.Gold (held who)

    for who in present |> List.filter (fun who -> not (List.contains who.Id world.Party)) do
        printfn "   PERSON %s [%s], %A, holds: %s" who.Name (Id.character who.Id) who.Attitude (held who)

    printfn ""
