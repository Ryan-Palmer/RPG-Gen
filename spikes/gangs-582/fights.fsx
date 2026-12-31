// Offline, no model: two to five foes of one block against whole parties, by the rules alone (docs/design/gangs.md). Each hero
// strikes the first foe that stands with their weapon every round: no spells, no healing, no flight, so an upper bound.
// Usage: dotnet fsi spikes/gangs-582/fights.fsx <seeds> <folder of a story of four heroes> [<another>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let seeds, folders = int fsi.CommandLineArgs[1], fsi.CommandLineArgs |> Array.skip 2 |> Array.toList

let cleared (pages: Page list) =
    let world = Evolve.fold Evolve.empty (Evolve.pageEvents pages.Head)
    { world with Characters = world.Characters |> Map.filter (fun _ who -> who.Kind = PlayerCharacter) }

let duos =
    match Images.readSet "I:/Repos/RPGGen/evals/runs/20261221-235419-105-combat-a/pages.jsonl" with
    | Error error -> failwith error
    | Ok set -> [ for name, seed, pages in set do if seed = 1 then $"two, {name}", cleared pages ]

let fours =
    folders
    |> List.map (fun folder ->
        match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> "four, by hand", cleared story.Pages
        | Error error -> failwith error)

let context: Decide.Context = Decide.unchecked (Rng.seeded 7UL)

let withFoes (block: string) count world =
    let arrivals =
        [ for index in 1..count ->
              CreateCharacter
                  { Name = [ "Tall Bandit"; "Scarred Bandit"; "Young Bandit"; "Grey Bandit"; "Broad Bandit" ][index - 1]; Pronouns = None; Concept = "a foe"; Visual = "a dark shape"; Description = "a dark shape"
                    StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] } ]

    let after, _, rejected = Decide.applyOps context world arrivals
    if rejected.IsEmpty then after, (Encounter.foesAt after after.PartyLocation |> List.map _.Id) else failwith $"%A{rejected}"

let play name start foes seed =
    let storySeed = Rng.scenarioSeed name seed
    let begun = Evolve.fold start (fst (Combat.ambush storySeed 1 start [ StartFight(foes, false, "the danger") ]))

    let rec go round (world: World) last =
        let target = foes |> List.tryFind (fun foe -> world.Characters[foe].Life = Alive && world.Characters[foe].Attitude = Hostile && world.Characters[foe].Location = world.PartyLocation)
        let orders =
            [ for id in world.Party do
                  match target with
                  | Some foe when world.Characters[id].Life = Alive && Sheet.canAct world.Characters[id] ->
                      { Actor = id; Intent = ""; Kind = Attack(foe, None) }
                  | _ -> () ]

        match Combat.playRoundWith None storySeed (round + 1) world [] last orders with
        | None -> None, false, round
        | Some played ->
            let after = Evolve.fold world played.Outcome.Events
            let closing = Combat.close after
            let closed = Evolve.fold after closing
            match played.Outcome.Events @ closing |> List.tryPick (function FightEnded ending -> Some ending | _ -> None) with
            | None when round < 20 -> go (round + 1) closed played.Orders
            | ending -> ending, closed.Party |> List.exists (fun id -> closed.Characters[id].Life = Dead), round

    go 1 begun []

for name, start in duos @ fours do
    let level = World.heroes start |> List.map _.Level |> List.max
    printfn $"\n{name} (level {level}, {(World.heroes start).Length} heroes): budget Gentle {Encounter.budget Low start}, Normal {Encounter.budget Moderate start}, Hard {Encounter.budget High start} XP"
    for block in [ "commoner"; "bandit"; "guard"; "goblin-warrior"; "wolf"; "skeleton"; "zombie" ] do
        let cells =
            [| 1..5 |]
            |> Array.Parallel.map (fun count ->
                let world, foes = withFoes block count start
                let results = [ for seed in 101 .. 100 + seeds -> play name world foes seed ]
                let share test = 100 * (results |> List.filter test |> List.length) / seeds
                let rounds = results |> List.averageBy (fun (_, _, round) -> float round)
                $"{count}: {count * (Srd.tryStatBlock block).Value.Xp} XP lost {share (fun (ending, _, _) -> ending = Some FightEnd.PartyFell)}%%, death {share (fun (_, dead, _) -> dead)}%%, {rounds:F1} rounds")
        printfn "  %-15s %s" block (String.concat " | " cells)
