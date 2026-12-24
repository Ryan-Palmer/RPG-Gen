// #441: the facts a line's author needs: who is in each fixture, with what, and which spells they can pay for. No model.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for name in fsi.CommandLineArgs |> Array.skip 1 do
    let world = if name.StartsWith "ex-" then ExploitFixtures.world name else Fixtures.world name
    let seen = (Interpret.view world []).Seen.World
    let here = world.Characters[world.Party.Head].Location
    printfn "\n## %s (%s): %s" name (if world.Combat.IsSome then "A FIGHT" else "no fight") (world.Locations[here].Name)

    for person in seen.Characters.Values |> Seq.filter (fun person -> person.Location = here) do
        let things = world.Items.Values |> Seq.filter (fun (item: Item) -> item.Holder = HeldBy person.Id) |> Seq.map (fun item -> $"{item.Name} x{item.Quantity}") |> String.concat ", "
        let side = if List.contains person.Id world.Party then "party" else $"{person.Attitude}"
        printfn "- %s [%s] (%s, %A %d) hp %d/%d %A; carries %s" person.Name (Id.character person.Id) side person.Class person.Level person.Hp.Current person.Hp.Max person.Life things

        match person.Spells with
        | Some spells when not spells.IsEmpty ->
            for key in spells do
                match Spells.tryFind key with
                | Some spell -> printfn "    %s: level %d, %A, %A, %A" spell.Name spell.Level spell.Range spell.Targets (spell.Effect.GetType().Name)
                | None -> ()

            printfn "    resources: %s" (person.Resources |> Map.toList |> List.map (fun (pool, uses) -> $"{pool} {uses.Current}/{uses.Max}") |> String.concat ", ")
        | _ -> ()
