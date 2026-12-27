/// #399: the sets of foes (evals/aims/*.json; kept as `AimsCommand` has them) and the saved fights they point at. Loaded by the other scripts.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The page that a fight follows, and the kind of foe asked about (its stat block; "none" without one).
type Item =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Kind: string }

/// The world after the item's page, the foes of its kind there in the fight that the next page starts, and the pages so far.
let start (item: Item) =
    let file = Path.Combine(RunsRoot.find Context.repoRoot item.Run, "pages.jsonl")

    match Images.readSet file with
    | Error error -> failwith $"{file}: {error}"
    | Ok stories ->
        let _, _, pages =
            stories |> List.find (fun (scenario, seed, _) -> scenario = item.Scenario && seed = item.Seed)

        let before = pages |> List.filter (fun page -> page.Number <= item.Page)
        let world = Evolve.ofPages before

        let fight =
            world.Combat
            |> Option.orElse (
                pages
                |> List.tryFind (fun page -> page.Number = item.Page + 1)
                |> Option.bind (fun page ->
                    page.Events
                    |> List.tryPick (function
                        | FightBegan fight -> Some fight
                        | _ -> None))
            )

        let foes =
            fight
            |> Option.map (fun fight ->
                fight.Order
                |> List.filter (fun one -> one.Side = FoeSide)
                |> List.choose (fun one -> world.Characters.TryFind one.Id)
                |> List.filter (fun foe -> Option.defaultValue "none" foe.StatBlock = item.Kind))
            |> Option.defaultValue []

        world, foes, before

let setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "aims", set + ".json")

let load (set: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText(setFile set)) with
    | Ok items -> items
    | Error error -> failwith $"{setFile set}: {error}"


