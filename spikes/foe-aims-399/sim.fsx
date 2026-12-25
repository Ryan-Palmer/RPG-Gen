// #399: what a foe's aim does to a fight. dotnet fsi spikes/foe-aims-399/sim.fsx <table> [seeds a cell]
// Tables: aims, mix, lineups, common, rare, disarmed. No model; the same seeds in every arm.
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

let table, seeds =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ table ] -> table, 100
    | [ table; count ] -> table, int count
    | _ -> failwith "say which table"

// ---------- arms ----------

let private talks (foe: Character) = foe.StatBlock |> Option.bind Srd.tryStatBlock |> Option.exists _.Talks

let private aimed (aimOf: Character -> FoeAim option) (world: World) =
    Encounter.foesAt world world.PartyLocation
    |> List.choose (fun foe -> aimOf foe |> Option.map (fun aim -> FoeAimed(foe.Id, aim)))
    |> Evolve.fold world

/// As play will give them: only what is on a foe's list, and one robber a fight.
let private given (aimOf: Character -> FoeAim option) (world: World) =
    Encounter.foesAt world world.PartyLocation
    |> List.choose (fun foe -> aimOf foe |> Option.map (fun aim -> foe.Id, aim))
    |> Aims.given world
    |> Evolve.fold world

/// The aims as code would pick them with no story to go by: beasts eat, the cowardly rob, the disciplined and the mindless
/// guard a place, the cruel kill.
let private byTemper robs (foe: Character) =
    match Srd.temperament foe.StatBlock with
    | Srd.Pack -> Some FoeAim.Feed
    | Srd.Cowardly -> robs
    | Srd.Disciplined
    | Srd.Mindless -> Some FoeAim.Guard
    | Srd.Cruel -> Some FoeAim.Kill

let head: World -> World = id
let mixes' =
    [ "head", head
      "head, other dice", head
      "aims, nothing taken", aimed (byTemper None)
      // Gold or a spare thing gives the same fights to the last blow (table aims), so it is not played again.
      "aims, robbers take", aimed (byTemper (Some(FoeAim.Rob Loot.Weapon)))
      "aims, one robber", given (byTemper (Some(FoeAim.Rob Loot.Spare))) ]

let people aim (foe: Character) = if talks foe then Some aim else None
let beasts (foe: Character) = if Srd.temperament foe.StatBlock = Srd.Pack then Some FoeAim.Feed else None

// ---------- parties and foes ----------

let parties =
    [ 1, allClasses |> List.map List.singleton
      2, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ]; [ "paladin"; "sorcerer" ]; [ "ranger"; "druid" ]; [ "monk"; "warlock" ] ]
      4, [ [ "fighter"; "cleric"; "rogue"; "wizard" ]; [ "barbarian"; "druid"; "ranger"; "bard" ]; [ "paladin"; "monk"; "sorcerer"; "warlock" ] ] ]

let partiesOf size = parties |> List.find (fst >> (=) size) |> snd

let run (jobs: (Player * StoryDifficulty * World * uint64) list) =
    jobs
    |> List.toArray
    |> System.Linq.ParallelEnumerable.AsParallel
    |> System.Linq.ParallelEnumerable.AsOrdered
    |> fun jobs -> System.Linq.ParallelEnumerable.WithDegreeOfParallelism(jobs, 6)
    |> fun jobs ->
        System.Linq.ParallelEnumerable.Select(
            jobs,
            fun (player, difficulty, start, offset) -> [ for seed in 1..seeds -> play player (Some difficulty) start (offset + uint64 seed) ]
        )
    |> Seq.toList

/// The fights of one arm, by line-up.
let fightsOf (name: string, arm: World -> World) player size level difficulty (foesFor: int -> string list list) =
    let offset = if name = "head, other dice" then 1000000UL else 0UL
    let foes = foesFor (budgetOf difficulty (party level 1.0 (partiesOf size).Head))

    let jobs =
        [ for line in foes do
              for classes in partiesOf size -> line, (player, difficulty, arm (withFoes line (party level 1.0 classes)), offset) ]

    List.zip (List.map fst jobs) (run (List.map snd jobs))
    |> List.groupBy fst
    |> List.map (fun (line, cells) -> line, cells |> List.collect snd)

let temperOf key = Srd.temperament (Some key)
let has test (line: string list) = line |> List.exists test

let show (fights: Fight list) =
    $"{percent (fun fight -> won fight && not fight.Robbed) fights:F1} | {percent fled fights:F1} | {percent lost fights:F1} | {average _.Downs fights:F2} | {average _.Deaths fights:F3} | {average _.Rounds fights:F1} | {percent _.Robbed fights:F1} | {percent (fun fight -> fight.LetGo > 0) fights:F1} | {percent (fun fight -> fight.Hunted > 0) fights:F1}"

let heading = "Won, not robbed % | Left % | Lost % | Falls a fight | Deaths a fight | Rounds | Robbed % | Let go % | Beast left %"
let signed (value: float) = value.ToString "+0.000;-0.000"
let line count = "|" + String.replicate count "---|"

match table with
| "aims" ->
    // Each aim by itself, given to every foe it fits, only in line-ups that hold such a foe. Normal, levels 1 and 3.
    let isPack key = temperOf key = Srd.Pack
    let isPerson key = (Srd.tryStatBlock key).Value.Talks
    let arms =
        [ "guard or drive off", (fun _ -> true), aimed (fun _ -> Some FoeAim.Guard), [ Careful; Runner; Parting ]
          "rob: a weapon", isPerson, aimed (people (FoeAim.Rob Loot.Weapon)), [ Able; Hesitant ]
          "rob: gold or a spare thing", isPerson, aimed (people (FoeAim.Rob Loot.Spare)), [ Able; Hesitant ]
          "feed", isPack, aimed beasts, [ Able; Hesitant ] ]

    printfn $"| Aim | Heroes | Player | Arm | {heading} |\n{line 13}"

    for name, fits, arm, players in arms do
        for size in [ 1; 2; 4 ] do
            for player in players do
                for label, arm in [ "head", head; "aim", arm ] do
                    let fights =
                        [ for level in [ 1; 3 ] do
                              yield! fightsOf (label, arm) player size level StoryDifficulty.Normal (fun budget -> lineUps budget size |> List.filter (has fits)) |> List.collect snd ]

                    printfn $"| {name} | {size} | {player} | {label} | {show fights} |"

| "mix" ->
    printfn $"| Heroes | Difficulty | Player | Arm | {heading} |\n{line 13}"

    for size in [ 2; 4 ] do
        for difficulty in difficulties do
            for player in [ Able; Hesitant; Careful ] do
                for name, arm in mixes' do
                    let fights = [ for level in [ 1; 3; 5 ] do yield! fightsOf (name, arm) player size level difficulty (fun budget -> lineUps budget size) |> List.collect snd ]
                    printfn $"| {size} | {difficulty} | {player} | {name} | {show fights} |"

| "lineups" ->
    // The stop rule: in each line-up, falls and deaths against head, beside what head differs by from its own other dice.
    let cells =
        [ for size in [ 2; 4 ] do
              for level in [ 1; 3; 5 ] do
                  for player in [ Able; Hesitant; Careful; Parting ] do
                      let foesFor budget = if level = 1 && size = 2 then (lineUps budget size @ lone budget) |> List.distinct else lineUps budget size
                      let arms = mixes' |> List.map (fun (name, arm) -> name, fightsOf (name, arm) player size level StoryDifficulty.Normal foesFor |> Map.ofList)
                      let first = snd arms.Head

                      for KeyValue(foes, before) in first do
                          for name, fights in arms.Tail do
                              let now = fights[foes]
                              (size, level, player, foes), name, average _.Downs now - average _.Downs before, average _.Deaths now - average _.Deaths before, average _.Rounds now - average _.Rounds before ]

    let widest pick name = cells |> List.filter (fun (_, arm, _, _, _) -> arm = name) |> List.map pick |> List.max
    let falls (_, _, value: float, _, _) = value
    let deaths (_, _, _, value: float, _) = value
    let noiseOf pick = cells |> List.filter (fun (_, arm, _, _, _) -> arm = "head, other dice") |> List.map (pick >> abs) |> List.max
    let noiseFalls, noiseDeaths = noiseOf falls, noiseOf deaths
    printfn $"{cells.Length / mixes'.Tail.Length} cells (line-up, party size, level, player), {seeds} seeds for each party. Largest difference of head from its own other dice: falls {noiseFalls:F3}, deaths {noiseDeaths:F3}\n"

    // The largest of hundreds hides much, so also: how many cells rise by more than all but one in twenty of head's own.
    let usual pick =
        cells |> List.filter (fun (_, arm, _, _, _) -> arm = "head, other dice") |> List.map (pick >> abs) |> List.sort |> fun sorted -> sorted[sorted.Length * 95 / 100]

    let rises name pick = cells |> List.filter (fun cell -> (let (_, arm, _, _, _) = cell in arm = name) && pick cell > usual pick) |> List.length

    for name, _ in mixes'.Tail do
        printfn $"{name}: cells that rise by more than head's usual (falls {usual falls:F3}, deaths {usual deaths:F3}): falls {rises name falls}, deaths {rises name deaths}"

    for name, _ in mixes' |> List.skip 2 do
        let own = cells |> List.filter (fun (_, arm, _, _, _) -> arm = name)
        let mean pick = own |> List.averageBy pick
        let over = own |> List.filter (fun cell -> falls cell > noiseFalls || deaths cell > noiseDeaths)
        printfn $"**{name}**: falls {signed (mean falls)} a fight on average (worst {signed (widest falls name)}), deaths {signed (mean deaths)} (worst {signed (widest deaths name)}); past the noise in {over.Length}"

        for (size, level, player, foes), _, falls, deaths, rounds in over |> List.sortByDescending falls do
            printfn $"- {size} heroes, level {level}, {player}, {nameOf foes}: falls {signed (falls)}, deaths {signed (deaths)}, rounds {signed (rounds)}"

| "rare" ->
    // Who may rob: every foe that talks, those who live by it, or one of those. The same fights as in table aims (rob), but the
    // robber leaves alone. The older rule, where the whole side left, is in results/aims.txt with the same seeds.
    let isPerson key = (Srd.tryStatBlock key).Value.Talks
    let livesByIt (foe: Character) = Aims.mayWant Loot.Spare foe |> List.exists _.IsRob
    let rob = FoeAim.Rob Loot.Spare

    let oneOf loot (world: World) =
        Encounter.foesAt world world.PartyLocation
        |> List.map (fun foe -> foe.Id, FoeAim.Rob loot)
        |> Aims.given world
        |> Evolve.fold world

    let arms =
        [ "head", head
          "head, other dice", head
          "every foe that talks", aimed (people rob)
          "those who live by it", aimed (fun foe -> if livesByIt foe then Some rob else None)
          "one of those", oneOf Loot.Spare
          "one of those, a weapon", oneOf Loot.Weapon ]

    let robbed test = percent (fun (fight: Fight) -> fight.Robbed && test fight)
    printfn $"| Fights | Heroes | Player | Who may rob | Won %% | Lost %% | Robbed %% | Robbed and lost %% | Falls | Deaths | Rounds |\n{line 11}"

    let row title size player label fights =
        printfn
            $"| {title} | {size} | {player} | {label} | {percent won fights:F1} | {percent lost fights:F1} | {robbed (fun _ -> true) fights:F1} | {robbed lost fights:F1} | {average _.Downs fights:F2} | {average _.Deaths fights:F3} | {average _.Rounds fights:F1} |"

    for size in [ 2; 4 ] do
        for player in [ Able; Hesitant ] do
            for label, arm in arms do
                let cells =
                    [ for level in [ 1; 3 ] do
                          yield! fightsOf (label, arm) player size level StoryDifficulty.Normal (fun budget -> lineUps budget size |> List.filter (has isPerson)) ]

                let mayRob = List.exists (fun key -> List.contains key [ "bandit"; "bandit-captain"; "goblin-warrior"; "goblin-boss"; "pirate" ])
                cells |> List.collect snd |> row "with somebody who talks" size player label
                cells |> List.filter (fst >> mayRob) |> List.collect snd |> row "with a robber" size player label

    for foes in [ [ "bandit" ]; [ "goblin-warrior" ]; [ "bandit"; "bandit" ]; [ "goblin-warrior"; "goblin-warrior" ] ] do
        for player in [ Able; Hesitant ] do
            for label, arm in arms do
                fightsOf (label, arm) player 2 1 StoryDifficulty.Normal (fun _ -> [ foes ]) |> List.collect snd |> row (nameOf foes) 2 player label

| "common" ->
    // What play has most: two heroes of level 1 against one foe, or two of a kind.
    printfn $"| Foes | Difficulty | Player | Arm | {heading} |\n{line 13}"

    for foes in [ [ "bandit" ]; [ "goblin-warrior" ]; [ "bandit"; "bandit" ]; [ "wolf" ]; [ "guard" ] ] do
        for difficulty in [ StoryDifficulty.Gentle; StoryDifficulty.Normal ] do
            for player in [ Able; Hesitant ] do
                for name, arm in mixes' do
                    let fights = fightsOf (name, arm) player 2 1 difficulty (fun _ -> [ foes ]) |> List.collect snd
                    printfn $"| {nameOf foes} | {difficulty} | {player} | {name} | {show fights} |"

| "disarmed" ->
    // The next fight after a robbery: one hero of the party without the weapon that was in their hand, another one drawn if
    // they carry one.
    let disarm (world: World) (hero: CharacterId) =
        match Aims.lootOf Loot.Weapon world world.Characters[hero] with
        | Some(Aims.Thing item) ->
            let without = Evolve.fold world [ Unequipped(hero, item.Id); ItemDestroyed(item.Id, "taken") ]

            match World.itemsHeldBy hero without |> List.tryFind (fun held -> held.Kind.IsWeapon && held.Id <> item.Id && not (held.Tags.Contains "destroyed")) with
            | Some other -> Some(item.Name, other.Name, (if without.Characters[hero].Equipped.Contains other.Id then without else Evolve.fold without [ Equipped(hero, other.Id) ]))
            | None -> Some(item.Name, "bare hands", without)
        | _ -> None

    printfn "| Class | Takes | Fights on with | Won alone, armed %% | Won alone, after %% |\n%s" (line 5)

    for level in [ 1 ] do
        for key in allClasses do
            let world = party level 1.0 [ key ]
            let hero = world.Party.Head

            match disarm world hero with
            | None -> printfn $"| {key} | nothing | | | |"
            | Some(taken, next, without) ->
                let foes = [ [ "bandit" ]; [ "wolf" ]; [ "skeleton" ]; [ "zombie" ] ]
                let won' start = foes |> List.map (fun foes -> Able, StoryDifficulty.Normal, withFoes foes start, 0UL) |> run |> List.concat |> percent won
                printfn $"| {key} | {taken} | {next} | {won' world:F0} | {won' without:F0} |"
| other -> failwith $"no table {other}"
