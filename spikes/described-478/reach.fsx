// #478, no model: how many struck lines of a set today's rules would refuse even when the act says exactly what the player wrote
// (`Cues.namesSomeone`): the most that mark D can count. Prints counts only. Usage, after a build: dotnet fsi reach.fsx <set.json> ...
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Eval

for path in fsi.CommandLineArgs[1..] do
    let scenes, items = DescribedSet.load path

    for shape, struck in items |> List.filter (fun item -> item.Kind = "struck") |> List.groupBy _.Shape do
        let refused =
            struck
            |> List.filter (fun item ->
                let scene = scenes |> List.find (fun scene -> scene.Id = item.Scene)
                not (Cues.namesSomeone item.Who.Value (Id.character scene.People[item.Who.Value]) item.Input))

        printfn "%s, %s: %d struck, %d refused by today's rules" path shape struck.Length refused.Length
