/// #399, mark 8: how many robberies to expect in the pair. The fights of the pair are played by dice alone, each from the
/// moment it began in its saved story, as if every foe who may rob wants to. No model, and no story text is printed. The five
/// fights with four heroes have no saved story: for those, table rare of sim.fsx.
/// dotnet fsi spikes/foe-aims-399/pairset.fsx <runs folder> <folder of rounds-aims>
#load "../fight-study-357/play.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval
open Play

let runs = fsi.CommandLineArgs[1]
let scenarios = Runner.loadScenarios fsi.CommandLineArgs[2]

let stories run =
    match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
    | Ok stories -> stories
    | Error error -> failwithf "%A" error

/// The story as it stood when the fight began, with its foes hostile.
let startOf (scenario: Runner.Scenario) =
    let from = scenario.From.Value
    let _, _, pages = stories from.Run |> List.find (fun (name, seed, _) -> name = from.Scenario && seed = from.Seed)
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip (List.truncate pages.Length worlds) pages
    |> List.filter (fun (_, page) -> page.Number >= from.Page - 1)
    |> List.tryPick (fun (before, page) ->
        let events = Evolve.pageEvents page

        events
        |> List.tryFindIndex _.IsFightBegan
        |> Option.map (fun index ->
            let foes =
                match events[index] with
                | FightBegan fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id
                | _ -> []

            let world = Evolve.fold before (List.take index events)
            foes, Evolve.fold world (foes |> List.filter (fun foe -> world.Characters[foe].Attitude <> Hostile) |> List.map (fun foe -> AttitudeChanged(foe, Hostile)))))

let seeds = 100

let rows =
    [ for scenario in scenarios do
          match startOf scenario with
          | None -> printfn "%s: no start of a fight found" scenario.Name
          | Some(foes, world) ->
              let start = foes |> List.map (fun foe -> foe, FoeAim.Rob Loot.Spare) |> Aims.given world |> Evolve.fold world
              let robber = start.FoeAims |> Map.exists (fun _ aim -> aim.IsRob)
              let robbed player = [ for seed in 1..seeds -> play player None start (uint64 seed) ] |> percent _.Robbed
              let blocks = foes |> List.map (fun foe -> world.Characters[foe].StatBlock |> Option.defaultValue "none") |> String.concat ", "
              let able, hesitant = if robber then robbed Able, robbed Hesitant else 0.0, 0.0
              printfn "| %s | %d | %s | %.0f | %.0f |" scenario.Name world.Party.Length blocks able hesitant
              robber, able, hesitant ]

let expected pick = (rows |> List.sumBy pick) / 100.0
printfn "%d fights, %d with a robber; robberies to expect: %.1f when the heroes play well, %.1f when they lose turns" rows.Length (rows |> List.filter (fun (robber, _, _) -> robber) |> List.length) (expected (fun (_, able, _) -> able)) (expected (fun (_, _, hesitant) -> hesitant))
