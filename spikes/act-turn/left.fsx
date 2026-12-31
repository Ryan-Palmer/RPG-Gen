// What each page in a new land still holds of the land they left: the plotter's secrets and the scene's question (docs/design/act-turn-read.md). No model.
// dotnet fsi spikes/act-turn/left.fsx <runs folder> [<word in the run's name>,...]
#load "../story-bugs/saved.fsx"
open RPGGen.Core
open Saved
let landOf (world: World) p = World.regionOf p world |> Option.map _.Name
let args = fsi.CommandLineArgs |> Array.tail
let words = if args.Length > 1 then args[1].Split ',' |> List.ofArray else []

for run, story in stories args[0] do
    if words.IsEmpty || words |> List.exists run.Contains then
        let turns = turns (run, story)
        for turn in turns do
            let world = turn.After
            let here = landOf world world.PartyLocation
            // a land they came to
            if world.Regions.Length > 1 && here <> Some world.Regions.Head.Name && not (World.isRoadside world world.PartyLocation) then
                let parked = World.parked world
                let isMain t = World.storyOf world t |> Option.isSome
                let site = function
                    | AtPlace p -> landOf world p
                    | WithPerson c -> landOf world world.Characters[c].Location
                    | OnThing i -> (match world.Items.TryFind i |> Option.map _.Holder with Some(InLocation p) -> landOf world p | Some(HeldBy c) -> landOf world world.Characters[c].Location | _ -> here)
                    | Anywhere _ -> None
                let first = turns |> List.find (fun t -> landOf t.After t.After.PartyLocation = here)
                let openOnes = Notebook.openSecrets parked world.Notebook |> List.filter (fun s -> not (isMain s.Truth))
                let old = openOnes |> List.filter (fun s -> first.Before.Notebook.Secrets |> List.exists (fun o -> o.Truth = s.Truth))
                let far = old |> List.filter (fun s -> s.Clues |> List.filter _.FoundOn.IsNone |> List.forall (fun c -> match site c.Site with Some l -> Some l <> here | None -> false))
                let anywhere = old |> List.filter (fun s -> s.Clues |> List.exists (fun c -> c.FoundOn.IsNone && c.Site.IsAnywhere))
                let foundNow = old |> List.exists (fun s -> s.Clues |> List.exists (fun c -> c.FoundOn = Some turn.Page.Number))
                let sceneOld = world.Notebook.Scene |> Option.exists (fun s -> first.Before.Notebook.Scene |> Option.exists (fun o -> o.Question = s.Question))
                printfn $"{run} {turn.Story} p{turn.Page.Number} since {turn.Page.Number - first.Page.Number}: open own {openOnes.Length}, from old land {old.Length}, far {far.Length}, anywhere {anywhere.Length}, found {foundNow}, old scene {sceneOld}"
