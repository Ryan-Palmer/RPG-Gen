// The cast bound while an act is in another land than the party: made where? (docs/design/act-turn-read.md). No model.
// dotnet fsi spikes/act-turn/cast.fsx <runs folder> [<word in the run's name>,...]
#load "../story-bugs/saved.fsx"
open RPGGen.Core
open Saved
let args = fsi.CommandLineArgs |> Array.tail
let words = if args.Length > 1 then args[1].Split ',' |> List.ofArray else []

for run, story in stories args[0] do
    if words.IsEmpty || words |> List.exists run.Contains then
        for turn in turns (run, story) do
            let arced = turn.Page.Arced |> Option.defaultValue []
            let world = turn.After
            if World.isAbroad world then
                for event in arced do
                    match event with
                    | CastBound(key, entity, _) ->
                        let arc = world.Arc.Value
                        let entry = StoryArc.tryCast key arc |> Option.get
                        let act = (StoryArc.current arc).Value
                        let beats = StoryArc.beatsOf act.Number arc
                        let via = beats |> List.exists (fun b -> b.Routes |> List.exists (fun r -> r.Via = Some key))
                        let need = beats |> List.exists (fun b -> List.contains key b.Needs)
                        let place =
                            match entity with
                            | EntityRef.Character c -> Some world.Characters[c].Location
                            | EntityRef.Location l -> Some l
                            | EntityRef.Item i -> (match world.Items[i].Holder with InLocation p -> Some p | _ -> None)
                            | _ -> None
                        let inOwn = place |> Option.bind (fun p -> World.regionOf p world) |> Option.map _.Name = act.Land
                        let isMade = arced |> List.exists (function CharacterCreated c -> EntityRef.Character c.Id = entity | LocationCreated l -> EntityRef.Location l.Id = entity | ItemCreated i -> EntityRef.Item i.Id = entity | _ -> false)
                        printfn $"{run} {turn.Story} p{turn.Page.Number} act {act.Number} {entry.Kind} via {via} need {need} made {isMade} inActLand {inOwn}"
                    | _ -> ()
