// #317: the scenes of the labelled sets in plain words, for the author of a blind set. No model.
// Usage: dotnet fsi spikes/ready-317/scenes.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval
open RPGGen.Engine

for name in [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "view-shore"; "view-harbour" ] do
    let world = (Interpret.view (Fixtures.world name) (Fixtures.pages name)).Seen.World
    let place = world.Locations[world.PartyLocation]
    printfn "\n## %s\n%s. %s" name place.Name place.Description

    for person in world.Characters.Values |> Seq.filter (fun one -> one.Location = world.PartyLocation && one.Life <> Dead && not (one.Tags.Contains "hidden")) do
        let holds = world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy person.Id) |> Seq.map _.Name |> String.concat ", "
        let side = if List.contains person.Id world.Party then "HERO" else string person.Attitude
        printfn "- %s (%s; id %s). %s. Holds: %s" person.Name side (Id.character person.Id) person.Concept holds

    match List.tryLast (Fixtures.pages name) with
    | Some page -> printfn "Last page: %s" page.Narration
    | None -> ()
