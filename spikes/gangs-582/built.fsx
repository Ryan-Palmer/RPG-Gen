// Offline, no model: fights with a band as the built rule makes it (docs/design/gangs.md), by the rules alone, at the story's
// difficulty: how many stand, and the share of fights that the heroes lose. Beside it the same fight with the band as one, as
// before. Each hero strikes the first foe that stands every round: no spells, no healing, no flight, so an upper bound.
// Usage: dotnet fsi spikes/gangs-582/built.fsx <seeds> <pages.jsonl of a run with pairs> <folder of a story of four heroes>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let seeds, run, folder = int fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let cleared (pages: Page list) =
    let world = Evolve.fold Evolve.empty (Evolve.pageEvents pages.Head)
    { world with Characters = world.Characters |> Map.filter (fun _ who -> who.Kind = PlayerCharacter) }

let parties =
    let pairs =
        match Images.readSet run with
        | Error error -> failwith error
        | Ok set -> [ for name, seed, pages in set do if seed = 1 then $"two, {name}", cleared pages ]

    match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
    | Ok story -> pairs @ [ "four, by hand", cleared story.Pages ]
    | Error error -> failwith error

let atLevel level (world: World) =
    World.heroes world
    |> List.fold (fun world one -> Evolve.fold world (Xp.gained world one (max 0 (Srd.xpForLevel[level - 1] - one.Xp)))) world

let foe block =
    CreateCharacter
        { Name = "The Toll-Takers"; Pronouns = None; Concept = "a gang"; Visual = "dark shapes"; Description = "dark shapes"
          StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] }

let foes (world: World) = Encounter.foesAt world world.PartyLocation |> List.map _.Id

/// One fight: how many foes stood, how it ended, whether a hero died, and its rounds.
let play difficulty isOne name start seed =
    let storySeed = Rng.scenarioSeed name seed
    let arrival = [ StartFight(foes start, false, "they come") ]

    let begun, _ =
        if isOne then Combat.ambushWith (Some difficulty) storySeed 1 start arrival
        else Combat.ambushGathered (Some difficulty) storySeed 1 [] "" start arrival

    let begun = Evolve.fold start begun
    let count = (CombatOrders.allOn begun.Combat.Value FoeSide).Length

    let rec go round (world: World) last =
        let target = CombatOrders.targets world world.Combat.Value PartySide |> List.tryHead

        let orders =
            [ for id in CombatOrders.actors world world.Combat.Value PartySide do
                  match target with
                  | Some foe -> { Actor = id; Intent = ""; Kind = Attack(foe, None) }
                  | None -> () ]

        let played = (Combat.playRoundWith (Some difficulty) storySeed (round + 1) world [] last orders).Value
        let after = Evolve.fold world played.Outcome.Events
        let closing = Combat.close after
        let closed = Evolve.fold after closing

        match played.Outcome.Events @ closing |> List.tryPick (function FightEnded ending -> Some ending | _ -> None) with
        | None when round < 20 -> go (round + 1) closed played.Orders
        | ending -> count, ending, closed.Party |> List.exists (fun id -> closed.Characters[id].Life = Dead), round

    go 1 begun []

for level in [ 1; 3 ] do
    for name, party in parties do
        let party = atLevel level party
        let heroes = World.heroes party
        let classes = heroes |> List.map (fun hero -> Option.defaultValue "none" hero.Class) |> String.concat ", "
        printfn $"\nLevel {level}, {name} ({classes})"

        for block in [ "bandit"; "guard"; "goblin-warrior"; "wolf"; "skeleton" ] do
            let met, _, _ = Decide.applyOps (Decide.unchecked (Rng.seeded 7UL)) party [ foe block ]

            let cells =
                [| StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard |]
                |> Array.Parallel.map (fun difficulty ->
                    let lost isOne =
                        let results = [ for seed in 101 .. 100 + seeds -> play difficulty isOne name met seed ]
                        let share test = 100 * (results |> List.filter test |> List.length) / seeds
                        let count, _, _, _ = results.Head
                        count, share (fun (_, ending, _, _) -> ending = Some FightEnd.PartyFell), results |> List.averageBy (fun (_, _, _, round) -> float round)

                    let count, now, rounds = lost false
                    let _, before, _ = lost true
                    $"{difficulty} {count}: lost {now}%% (one: {before}%%), {rounds:F1} rounds")

            printfn "  %-15s %s" block (String.concat " | " cells)
