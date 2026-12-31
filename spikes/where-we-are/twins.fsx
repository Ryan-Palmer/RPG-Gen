/// Pages that made a place with the name of a known one, by day. No model: dotnet fsi spikes/where-we-are/twins.fsx <runs>
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let made =
    [ for turn in Saved.stories fsi.CommandLineArgs[1] |> Seq.collect Saved.turns do
        for event in turn.Page.Events do
            match event with
            | LocationCreated place when turn.Before.Locations.Values |> Seq.exists (fun known -> StoryArc.sameName known.Name place.Name) -> turn.Run.Substring(0, 8), place.Name, turn.Page.Input
            | _ -> () ]
for day, group in made |> List.countBy (fun (day, _, _) -> day) do printfn $"{day} {group}"
