/// #483 offline (no model): the first words of every journey of a saved run, drafted again as this build tells it, and who
/// was there when the party set out.
/// Usage: dotnet fsi -I <folder with the built DLLs, full path> spikes/along-483/retold.fsx <run folder>
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

match Images.readSet (Path.Combine(fsi.CommandLineArgs[1], "pages.jsonl")) with
| Error problem -> failwith $"{problem}"
| Ok stories ->
    for scenario, seed, pages in stories do
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = scenario
              Title = scenario
              Seed = Rng.scenarioSeed scenario seed
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        for page in pages |> List.filter (_.Events >> List.exists _.IsRoadTaken) do
            let earlier = pages |> List.filter (fun other -> other.Number < page.Number)
            let world = Evolve.ofPages earlier

            let goal =
                page.Events
                |> List.tryPick (function
                    | RoadStopped stop -> Some stop.Goal
                    | _ -> None)
                |> Option.orElseWith (fun () ->
                    page.Events
                    |> List.tryPick (function
                        | PartyMoved(place, _) -> Some place
                        | _ -> None))

            match goal |> Option.bind (Road.alone earlier world) with
            | None -> printfn $"{scenario}-{seed} p{page.Number}: no journey in this build"
            | Some journey ->
                let told, note = JourneyStep.draft header earlier page.Input journey

                let there =
                    World.present world
                    |> List.filter (fun who -> not (List.contains who.Id world.Party))
                    |> List.map _.Name
                    |> String.concat ", "

                let teller = if note.IsSome then "Narrator, under" else "code"
                let first = told.Narration.Split(". ")[0]
                printfn $"{scenario}-{seed} p{page.Number} [{there}] {teller}: {first}"
