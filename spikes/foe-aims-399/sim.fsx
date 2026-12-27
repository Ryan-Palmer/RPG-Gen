// #399: what a foe's aim does to a fight. dotnet fsi spikes/foe-aims-399/sim.fsx <table> [seeds a cell]
// Tables: aims, mix, lineups, common. No model; the same seeds in every arm.
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

let table, seeds =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ table ] -> table, 100
    | [ table; count ] -> table, int count
    | _ -> failwith "say which table"

// ---------- arms ----------

let private aimed (aimOf: Character -> FoeAim option) (world: World) =
    Encounter.foesAt world world.PartyLocation
    |> List.choose (fun foe -> aimOf foe |> Option.map (fun aim -> FoeAimed(foe.Id, aim)))
    |> Evolve.fold world

/// The aims as play gives them (section 11): by code, and for robbers the one answer or the other.
let private byCode robs (foe: Character) =
    match Aims.mayWant foe with
    | [ only ] -> Some only
    | _ -> Some robs

let head: World -> World = id
let mixes' =
    [ "head", head
      "head, other dice", head
      "robbers want them gone", aimed (byCode FoeAim.DriveOff)
      "robbers want money", aimed (byCode FoeAim.Rob) ]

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
    $"{percent (fun fight -> won fight) fights:F1} | {percent fled fights:F1} | {percent lost fights:F1} | {average _.Downs fights:F2} | {average _.Deaths fights:F3} | {average _.Rounds fights:F1} | {percent (fun fight -> fight.LetGo > 0) fights:F1} | {percent (fun fight -> fight.Hunted > 0) fights:F1}"

let heading = "Won % | Left % | Lost % | Falls a fight | Deaths a fight | Rounds | Let go % | Beast left %"
let signed (value: float) = value.ToString "+0.000;-0.000"
let line count = "|" + String.replicate count "---|"

match table with
| "aims" ->
    // Each aim by itself, given to every foe it fits, only in line-ups that hold such a foe. Normal, levels 1 and 3.
    let isPack key = temperOf key = Srd.Pack
    let arms =
        [ "drive off", (fun _ -> true), aimed (fun _ -> Some FoeAim.DriveOff), [ Careful; Runner; Parting ]
          "feed", isPack, aimed beasts, [ Able; Hesitant ] ]

    printfn $"| Aim | Heroes | Player | Arm | {heading} |\n{line 12}"

    for name, fits, arm, players in arms do
        for size in [ 1; 2; 4 ] do
            for player in players do
                for label, arm in [ "head", head; "aim", arm ] do
                    let fights =
                        [ for level in [ 1; 3 ] do
                              yield! fightsOf (label, arm) player size level StoryDifficulty.Normal (fun budget -> lineUps budget size |> List.filter (has fits)) |> List.collect snd ]

                    printfn $"| {name} | {size} | {player} | {label} | {show fights} |"

| "mix" ->
    printfn $"| Heroes | Difficulty | Player | Arm | {heading} |\n{line 12}"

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

| "common" ->
    // What play has most: two heroes of level 1 against one foe, or two of a kind.
    printfn $"| Foes | Difficulty | Player | Arm | {heading} |\n{line 12}"

    for foes in [ [ "bandit" ]; [ "goblin-warrior" ]; [ "bandit"; "bandit" ]; [ "wolf" ]; [ "guard" ] ] do
        for difficulty in [ StoryDifficulty.Gentle; StoryDifficulty.Normal ] do
            for player in [ Able; Hesitant ] do
                for name, arm in mixes' do
                    let fights = fightsOf (name, arm) player 2 1 difficulty (fun _ -> [ foes ]) |> List.collect snd
                    printfn $"| {nameOf foes} | {difficulty} | {player} | {name} | {show fights} |"

| other -> failwith $"no table {other}"
