// #534: what a won disarm is worth. No model; Core alone at fixed seeds. The first hero spends round 1 on a won act against
// the first foe, and the others attack; then everybody attacks.
//   dotnet fsi spikes/lost-weapons-534/sim.fsx <fights a cell> [first seed]
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

let fights, first =
    match fsi.CommandLineArgs |> Array.toList |> List.tail |> List.map int with
    | [ fights; first ] -> fights, first
    | [ fights ] -> fights, 1
    | _ -> failwith "fights a cell, first seed"

type Arm =
    | Attacks
    | Nothing
    | Hampered
    | Taken
    | Both

let weaponOf (world: World) (who: CharacterId) =
    World.itemsHeldBy who world |> List.tryFind (fun item -> item.Kind.IsWeapon && world.Characters[who].Equipped.Contains item.Id)

/// The weapon of the foe's first line, into the hero's hands as the Resolver's op gives it.
let taken (world: World) hero foe =
    let line = (Sheet.attackWith world world.Characters[foe] None).Name

    match World.itemsHeldBy foe world |> List.tryFind (fun item -> item.Kind.IsWeapon && line.EndsWith item.Name) with
    | None -> failwith $"no weapon for {line}"
    | Some item ->
        let (CharacterId toward) = hero
        let context: Decide.Context =
            { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty
              RoundPage = true; Budget = Decide.Budget.Unchecked }
        let after, _, rejected = Decide.applyOps context world [ TransferItem(item.Id, Destination toward) ]
        if not rejected.IsEmpty then failwithf "%A" rejected
        after

let hampered (world: World) round hero foe =
    Evolve.fold world [ EdgeWon { On = foe; Kind = EdgeKind.Hindered; By = hero; EndsAfterRound = round + 3 } ]

let playOut arm (start: World) (seed: uint64) =
    let foeIds = Encounter.foesAt start start.PartyLocation |> List.map _.Id
    let order (who: CharacterId) kind : PlannedAction = { Actor = who; Intent = "acts"; Kind = kind }
    let hero, foe = start.Party.Head, foeIds.Head

    let rec go (world: World) last round =
        let foes =
            match world.Combat with
            | Some fight ->
                CombatOrders.standingOn world fight FoeSide
                |> List.sortBy (fun one -> (if one.Zone = Some Close then 0 else 1), world.Characters[one.Id].Hp.Current)
                |> List.map _.Id
            | None -> foeIds

        let given =
            world.Party
            |> List.filter (fun who -> Sheet.canAct world.Characters[who])
            |> List.map (fun who ->
                if round = 1 && who = hero && arm <> Attacks then
                    order who (NoRoll "disarms")
                else
                    order who (Attack(foes.Head, weaponOf world who |> Option.map _.Id)))

        let arrivals = if world.Combat.IsNone then foeIds |> List.mapi (fun index id -> id, (if index = 0 then Close else Near)) else []

        match Combat.playRoundWith (Some StoryDifficulty.Normal) seed (round + 1) world arrivals last given with
        | None -> failwith "no fight"
        | Some played ->
            let won =
                let world = played.Outcome.World

                if round > 1 || world.Characters[foe].Life <> Alive || world.Characters[foe].Attitude <> Hostile then
                    world
                else
                    match arm with
                    | Attacks
                    | Nothing -> world
                    | Hampered -> hampered world 1 hero foe
                    | Taken -> taken world hero foe
                    | Both -> hampered (taken world hero foe) 1 hero foe

            let closing = Combat.close won
            let after = Evolve.fold won closing

            match closing @ played.Outcome.Events |> List.tryPick (function FightEnded how -> Some how | _ -> None) with
            | Some how -> how = FightEnd.PartyFell, round, after
            | None when round = limit -> false, round, after
            | None -> go after played.Orders (round + 1)

    let lost, rounds, after = go start [] 1
    let sum pick = start.Party |> List.sumBy pick
    lost, rounds, float (sum (fun id -> after.Characters[id].Hp.Current)) / float (sum (fun id -> start.Characters[id].Hp.Max))

let one = [ "guard"; "cultist"; "noble"; "pirate"; "warrior-infantry"; "berserker" ]
let two = [ "bandit"; "goblin-warrior"; "scout"; "skeleton"; "tough"; "bandit-captain"; "warrior-veteran" ]

let parties =
    [ 1, allClasses |> List.map List.singleton
      2, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ]; [ "paladin"; "sorcerer" ]; [ "ranger"; "druid" ]; [ "monk"; "warlock" ] ] ]

/// A lone foe, the dearest and the others that fit a Hard budget: a fight that a disarm can turn.
let cells =
    [ for name, blocks in [ "one weapon", one; "two weapons", two ] do
          for level in [ 1; 3 ] do
              for size, classes in parties do
                  let starts =
                      [ for heroes in classes do
                            let world = party level 1.0 heroes
                            let budget = budgetOf StoryDifficulty.Hard world
                            for block in blocks do
                                if xpOf block <= Encounter.ceiling budget && 3 * xpOf block >= budget then
                                    withFoes [ block ] world ]

                  if not starts.IsEmpty then $"{name}, level {level}, {size} heroes", List.toArray starts ]

printfn $"{fights} fights a cell from seed {first}: lost, in %%, and the party's hit points left, in %%"
printfn "| Cell (starts) | attacks | nothing gained | hampered 3 rounds | weapon taken | both |\n|---|---|---|---|---|---|"

for name, starts in cells do
    let line =
        [ Attacks; Nothing; Hampered; Taken; Both ]
        |> List.map (fun arm ->
            let played =
                System.Linq.Enumerable.Range(first, fights)
                |> System.Linq.ParallelEnumerable.AsParallel
                |> fun jobs -> System.Linq.ParallelEnumerable.WithDegreeOfParallelism(jobs, 6)
                |> fun jobs -> System.Linq.ParallelEnumerable.Select(jobs, fun seed -> playOut arm starts[seed % starts.Length] (uint64 seed))
                |> Seq.toList

            let share = 100.0 * float (played |> List.filter (fun (lost, _, _) -> lost) |> List.length) / float fights
            $"{share:F1}, {100.0 * (played |> List.averageBy (fun (_, _, left) -> left)):F0}")
        |> String.concat " | "

    printfn $"| {name} ({starts.Length}) | {line} |"
