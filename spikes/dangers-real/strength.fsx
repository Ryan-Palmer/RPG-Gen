// Offline, no model: the plan's danger against saved parties (docs/design/real-dangers.md section 11), with the block that
// `Menaces.blockFor` picks for each list of blocks, by the rules alone. Each hero strikes the foe every round: no spells, no
// healing, no flight, so an upper bound of the fights lost.
// Usage: dotnet fsi spikes/dangers-real/strength.fsx <seeds> <pages.jsonl of a run with pairs> <folder of a story of four heroes>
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
        { Name = "The Danger"; Pronouns = None; Concept = "a danger"; Visual = "dark shapes"; Description = "dark shapes"
          StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] }

let foes (world: World) = Encounter.foesAt world world.PartyLocation |> List.map _.Id

/// One fight: how many foes stood, how it ended, whether a hero died, and its rounds.
let play difficulty name start seed =
    let storySeed = Rng.scenarioSeed name seed
    let arrival = [ StartFight(foes start, false, "they come") ]

    let begun, _ =
        Combat.ambushWith (Some difficulty) storySeed 1 start arrival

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

/// Every list that the questions can give (`MenaceStep`): people, then each creature of each kind.
let ladders =
    [ "bandit-captain"; "tough"; "scout"; "bandit" ]
    :: [ "cultist-fanatic"; "priest-acolyte"; "cultist" ]
    :: [ for kind in Creatures.kinds do
             if kind <> Creatures.Kind.Person then
                 Creatures.ladder (Some kind) None

                 for creature in Creatures.within kind |> List.choose id do
                     Creatures.ladder (Some kind) (Some creature) ]

for level in [ 1; 2; 3 ] do
    for name, party in parties do
        let party = atLevel level party
        let classes = World.heroes party |> List.map (fun hero -> Option.defaultValue "none" hero.Class) |> String.concat ", "

        let picked =
            ladders
            |> List.map (fun blocks -> Menaces.blockFor party { Blocks = blocks; Attacks = true; Risen = None } |> Option.defaultValue "none")
            |> List.countBy id

        let lost =
            picked
            |> List.filter (fst >> (<>) "none")
            |> List.toArray
            |> Array.Parallel.map (fun (block, count) ->
                let met, _, _ = Decide.applyOps (Decide.unchecked (Rng.seeded 7UL)) party [ foe block ]

                let share difficulty =
                    let fell = [ 101 .. 100 + seeds ] |> List.filter (fun seed -> let _, ending, _, _ = play difficulty name met seed in ending = Some FightEnd.PartyFell)
                    100 * fell.Length / seeds

                $"{block} x{count} {share StoryDifficulty.Normal}%% (Hard {share StoryDifficulty.Hard}%%)")

        let none = picked |> List.tryFind (fst >> (=) "none") |> Option.map snd |> Option.defaultValue 0
        let lost = String.concat ", " lost
        printfn $"Level {level}, {name} ({classes}), limit {Menaces.limit party}: {lost}; no block x{none}"
