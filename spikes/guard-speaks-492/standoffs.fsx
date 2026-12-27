// #492's second try: the saved stand-offs that new lines are written for. No model.
// strike: the foe has spoken on the last page and strikes on the next one. warned: a person's warning, nothing said yet.
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/guard-speaks-492/standoffs.fsx <out.json> strike|warned <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let out, stage, folders = match fsi.CommandLineArgs |> Array.toList |> List.tail with out :: stage :: folders -> out, stage, folders | _ -> failwith "usage"

/// A run's stories, with the plot step of each page (the stories' own folders keep that apart).
let storiesOf (folder: string) =
    let file = Path.Combine(runs, folder, "pages.jsonl")

    match (if File.Exists file then Images.readSet file else Ok []) with
    | Ok stories -> stories |> List.map (fun (scenario, seed, pages) -> scenario, seed, pages)
    | Error _ ->
        printfn $"not readable by this build: {folder}"
        []

let wanted (pages: Page list) =
    let world = Evolve.ofPages pages
    Dangers.live pages world
    |> Option.bind (fun danger ->
        let foe = world.Characters[danger.Foe]
        match danger.Stage with
        | _ when not (Creatures.isPerson foe) -> None
        | DangerStage.Striking(on, waits) when stage = "strike" && (List.last pages).Number = on + 1 + waits -> Some(world, foe, on)
        | DangerStage.Warned on when stage = "warned" && (List.last pages).Number = on -> Some(world, foe, on)
        | _ -> None)

let found =
    [ for folder in folders do
          for scenario, seed, pages in storiesOf folder do
              // The first such page of a story only, so that no story counts twice.
              let first =
                  [ 1 .. pages.Length ]
                  |> List.tryPick (fun count ->
                      let part = List.truncate count pages
                      wanted part |> Option.map (fun hit -> part, hit))

              match first with
              | None -> ()
              | Some(part, (world, foe, on)) ->
                  {| Run = folder
                     Scenario = scenario
                     Seed = seed
                     Page = (List.last part).Number
                     Foe = foe.Name
                     Concept = foe.Concept
                     Heroes = world.Party |> List.map (fun id -> world.Characters[id].Name)
                     Pages =
                      part
                      |> List.filter (fun page -> page.Number >= on)
                      |> List.map (fun page -> {| Player = page.Input; Text = page.Narration |}) |} ]
    |> List.distinctBy _.Pages

File.WriteAllText(out, RPGGen.Engine.Json.serialize found)
printfn $"{found.Length} stand-offs"
