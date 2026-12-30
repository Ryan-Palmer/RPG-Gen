// #357: the fight study's figures. Usage: dotnet fsi spikes/fight-study-357/sim.fsx <table> [seeds a cell]
// Tables: solo, party, boss, foes, one, levels, flee, health, same, crowd, budget. No model; the same seeds for every cell.
#load "play.fsx"

open RPGGen.Core
open Play

let table, seeds =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ table ] -> table, 200
    | [ table; count ] -> table, int count
    | _ -> failwith "say which table"

let players = [ Plain; Able; Hesitant; Careful ]
let three cells = cells |> List.map (sprintf "%.0f") |> String.concat " / "

/// Every fight of these jobs, played side by side.
let run (jobs: (Player * StoryDifficulty * World) list) =
    jobs
    |> List.toArray
    |> fun jobs -> System.Linq.ParallelEnumerable.AsOrdered(System.Linq.ParallelEnumerable.AsParallel jobs)
    |> fun jobs -> System.Linq.ParallelEnumerable.WithDegreeOfParallelism(jobs, 6)
    |> fun jobs -> System.Linq.ParallelEnumerable.Select(jobs, fun (player, difficulty, start) -> [ for seed in 1..seeds -> play player (Some difficulty) start (uint64 seed) ])
    |> Seq.toList

/// All the fights of one party at one difficulty: every line-up that spends the budget counts the same.
let atBudget player classes level health ups difficulty =
    let world = party level health classes
    let foes: string list list = ups (budgetOf difficulty world)
    foes |> List.map (fun foes -> foes, (player, difficulty, withFoes foes world))

/// Parties of each size, mixed as players mix them.
let mixes =
    [ 1, allClasses |> List.map List.singleton
      2, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ]; [ "paladin"; "sorcerer" ]; [ "ranger"; "druid" ]; [ "monk"; "warlock" ] ]
      3, [ [ "fighter"; "cleric"; "wizard" ]; [ "barbarian"; "rogue"; "bard" ]; [ "paladin"; "ranger"; "sorcerer" ]; [ "monk"; "druid"; "warlock" ] ]
      4, [ [ "fighter"; "cleric"; "rogue"; "wizard" ]; [ "barbarian"; "druid"; "ranger"; "bard" ]; [ "paladin"; "monk"; "sorcerer"; "warlock" ] ] ]

let mixesOf size = mixes |> List.find (fst >> (=) size) |> snd
let full size budget = lineUps budget size

let cell player classes level health ups difficulty = atBudget player classes level health ups difficulty |> List.map snd |> run |> List.concat

match table with
| "solo" ->
    for player in players do
        printfn $"\n**{player}**: a hero alone, foes that spend the budget. Lost, in %%, at Gentle / Normal / Hard, by level\n"
        printfn "| Class | 1 | 2 | 3 | 4 | 5 |"
        printfn "|---|---|---|---|---|---|"
        let rows =
            [ for key in allClasses ->
                  key, [ for level in 1..5 -> [ for difficulty in difficulties -> cell player [ key ] level 1.0 (full 1) difficulty ] ] ]
        for key, cells in rows do
            let line = cells |> List.map (fun cell -> cell |> List.map (percent lost) |> three) |> String.concat " | "
            printfn $"| {key} | {line} |"
        let all = [ for level in 0..4 -> [ for difficulty in 0..2 -> rows |> List.collect (fun (_, cells) -> cells[level][difficulty]) ] ]
        let line pick = all |> List.map (fun cell -> cell |> List.map pick |> three) |> String.concat " | "
        printfn $"| **all, lost** | {line (percent lost)} |"
        printfn $"| all, fled | {line (percent fled)} |"
        printfn $"| all, died | {line (percent died)} |"
        printfn $"| all, felled in one round from over 3/4 | {line (percent _.FromFull)} |"

| "party" ->
    for player in players do
        printfn $"\n**{player}**: foes that spend the budget, at Gentle / Normal / Hard\n"
        printfn "| Heroes | Level | Won | Lost | A hero down | A hero died | Rounds, mean | Rounds, 9 in 10 | Health left if won | Foes that broke |"
        printfn "|---|---|---|---|---|---|---|---|---|---|"
        for size in 1..4 do
            for level in 1..5 do
                let cells = [ for difficulty in difficulties -> mixesOf size |> List.collect (fun classes -> atBudget player classes level 1.0 (full size) difficulty |> List.map snd) |> run |> List.concat ]
                let line pick = cells |> List.map pick |> three
                let decimal pick = cells |> List.map (pick >> sprintf "%.1f") |> String.concat " / "
                let broke fights = 100.0 * float (fights |> List.sumBy _.Broke) / float (max 1 (fights |> List.sumBy (fun fight -> fight.Broke + fight.Felled)))
                printfn $"| {size} | {level} | {line (percent won)} | {line (percent lost)} | {line (percent downed)} | {line (percent died)} | {decimal (average _.Rounds)} | {line (at 0.9 _.Rounds)} | {line (List.filter won >> average (fun fight -> 100.0 * fight.Left))} | {line broke} |"

| "levels" ->
    // #600: what the abilities of levels 4 and 5 do to fights that spend the budget.
    printfn "| Player | Heroes | Level | Won | Lost | A hero down | Rounds, mean | Health left if won |\n|---|---|---|---|---|---|---|---|"
    for player in [ Plain; Able ] do
        for size in [ 2; 4 ] do
            for level in [ 4; 5 ] do
                let cells = [ for difficulty in difficulties -> mixesOf size |> List.collect (fun classes -> atBudget player classes level 1.0 (full size) difficulty |> List.map snd) |> run |> List.concat ]
                let line pick = cells |> List.map pick |> three
                let rounds = cells |> List.map (average _.Rounds >> sprintf "%.1f") |> String.concat " / "
                printfn $"| {player} | {size} | {level} | {line (percent won)} | {line (percent lost)} | {line (percent downed)} | {rounds} | {line (List.filter won >> average (fun fight -> 100.0 * fight.Left))} |"

| "boss" ->
    printfn "The chapter's one foe over the budget, against a hero alone and against two (level 1 to 5). Lost, in %%, Gentle / Normal / Hard\n"
    printfn "| Heroes | Level | Player | One within the budget | One over the budget | Which |"
    printfn "|---|---|---|---|---|---|"
    for size in 1..2 do
        for level in 1..5 do
            for player in [ Able; Hesitant ] do
                let all ups = [ for difficulty in difficulties -> mixesOf size |> List.collect (fun classes -> atBudget player classes level 1.0 ups difficulty) ]
                let share cells = cells |> List.map (List.map snd >> run >> List.concat >> fun fights -> if fights.IsEmpty then "-" else sprintf "%.0f" (percent lost fights)) |> String.concat " / "
                let which = all bosses |> List.map (List.map (fst >> nameOf) >> List.distinct >> String.concat ", ") |> String.concat " / "
                printfn $"| {size} | {level} | {player} | {share (all lone)} | {share (all bosses)} | {which} |"

| "foes" ->
    for size, level in [ 1, 1; 1, 2; 1, 3; 2, 1; 2, 3; 4, 3; 4, 5 ] do
        printfn $"\n**{size} heroes of level {level}**, able player, line-ups that spend the budget at each difficulty\n"
        printfn "| Difficulty | Foes | XP / budget | Lost | A hero down | From over 3/4 to 0 in a round | Rounds | Blank rounds | Foes that broke |"
        printfn "|---|---|---|---|---|---|---|---|---|"
        for difficulty in difficulties do
            let budget = budgetOf difficulty (party level 1.0 (mixesOf size).Head)
            let rows =
                [ for foes in lineUps budget size ->
                      foes, mixesOf size |> List.map (fun classes -> Able, difficulty, withFoes foes (party level 1.0 classes)) |> run |> List.concat ]
            for foes, fights in rows |> List.sortByDescending (snd >> percent lost) do
                let blank = 100.0 * float (fights |> List.sumBy _.Blank) / float (fights |> List.sumBy _.Rounds)
                let broke = 100.0 * float (fights |> List.sumBy _.Broke) / float (max 1 (fights |> List.sumBy (fun fight -> fight.Broke + fight.Felled)))
                printfn $"| {difficulty} | {nameOf foes} | {foes |> List.sumBy xpOf} / {budget} | {percent lost fights:F0} | {percent downed fights:F0} | {percent _.FromFull fights:F0} | {average _.Rounds fights:F1} | {blank:F0} | {broke:F0} |"

| "one" ->
    printfn "One hero of each class against one foe (the usual fight), at Normal. Lost, in %%: plain / able / hesitant; then the able player's figures\n"
    printfn "| Level | Foe | XP | Lost | Fewest and most, by class (able) | Rounds | Rounds, 9 in 10 | Blank rounds | Broke | Refused |"
    printfn "|---|---|---|---|---|---|---|---|---|---|"
    for level in [ 1; 2; 3; 5 ] do
        for block in Srd.statBlocks |> List.sortBy _.Xp do
            let fights player = allClasses |> List.map (fun key -> player, StoryDifficulty.Normal, party level 1.0 [ key ] |> withFoes [ block.Key ]) |> run
            let able = fights Able
            let all = List.concat able
            let byClass = List.zip allClasses able |> List.map (fun (key, fights) -> percent lost fights, key) |> List.sort
            let share ups downs = 100.0 * float ups / float (max 1 downs)
            let show (value: float, key) = $"{key} {value:F0}"
            printfn $"| {level} | {block.Key} | {block.Xp} | {three [ percent lost (List.concat (fights Plain)); percent lost all; percent lost (List.concat (fights Hesitant)) ]} | {show byClass.Head}, {show (List.last byClass)} | {average _.Rounds all:F1} | {at 0.9 _.Rounds all:F0} | {share (all |> List.sumBy _.Blank) (all |> List.sumBy _.Rounds):F0} | {share (all |> List.sumBy _.Broke) all.Length:F0} | {all |> List.sumBy _.Refused} |"

| "flee" ->
    // A hero alone who leaves at a third of their hit points, or from the first round on, against one foe.
    printfn "Leaving a fight, one hero against one foe or two, at Normal, in %%\n"
    printfn "| Level | Foes | Fights on: won | Leaves at a third: won / got away / lost | Leaves at once: got away / lost |"
    printfn "|---|---|---|---|---|"
    for level in [ 1; 3 ] do
        for foes in [ [ "bandit" ]; [ "skeleton" ]; [ "wolf" ]; [ "goblin-warrior" ]; [ "bandit"; "bandit" ]; [ "wolf"; "wolf" ]; [ "brown-bear" ]; [ "ogre" ] ] do
            let fights player = allClasses |> List.map (fun key -> player, StoryDifficulty.Normal, party level 1.0 [ key ] |> withFoes foes) |> run |> List.concat
            let careful, runner = fights Careful, fights Runner
            printfn $"| {level} | {nameOf foes} | {percent won (fights Able):F0} | {three [ percent won careful; percent fled careful; percent lost careful ]} | {three [ percent fled runner; percent lost runner ]} |"

| "health" ->
    printfn "Lost, in %%, at Gentle / Normal / Hard, able player, foes that spend the budget, by the health the heroes begin with\n"
    printfn "| Heroes | Level | Full | 3/4 | Half |"
    printfn "|---|---|---|---|---|"
    for size in 1..4 do
        for level in [ 1; 3; 5 ] do
            let line =
                [ 1.0; 0.75; 0.5 ]
                |> List.map (fun health ->
                    [ for difficulty in difficulties -> mixesOf size |> List.collect (fun classes -> atBudget Able classes level health (full size) difficulty |> List.map snd) |> run |> List.concat |> percent lost ] |> three)
                |> String.concat " | "
            printfn $"| {size} | {level} | {line} |"

| "same" ->
    // What the difficulty does with the foes held the same: only the rules of play change.
    printfn "The same foes at each difficulty (Normal's line-ups): lost, a hero down, died, in %%; rounds. Gentle / Normal / Hard\n"
    printfn "| Heroes | Level | Player | Lost | Down | Died | Rounds | Broke |"
    printfn "|---|---|---|---|---|---|---|---|"
    for size in 1..4 do
        for level in [ 1; 3; 5 ] do
            for player in [ Able; Hesitant ] do
                let cells =
                    [ for difficulty in difficulties ->
                          mixesOf size
                          |> List.collect (fun classes -> atBudget player classes level 1.0 (full size) StoryDifficulty.Normal |> List.map (snd >> fun (_, _, world) -> player, difficulty, world))
                          |> run
                          |> List.concat ]
                let line pick = cells |> List.map pick |> three
                let rounds = cells |> List.map (average _.Rounds >> sprintf "%.1f") |> String.concat " / "
                let broke fights = 100.0 * float (fights |> List.sumBy _.Broke) / float (max 1 (fights |> List.sumBy (fun fight -> fight.Broke + fight.Felled)))
                printfn $"| {size} | {level} | {player} | {line (percent lost)} | {line (percent downed)} | {line (percent died)} | {rounds} | {line broke} |"

| "crowd" ->
    // The same budgets, split by how many foes stand against each hero.
    printfn "Lost, in %%, at Gentle / Normal / Hard, able player, line-ups that spend the budget, by how many more foes than heroes\n"
    printfn "| Heroes | Level | Any | No more foes than heroes | One more | Two more | Three or more |"
    printfn "|---|---|---|---|---|---|---|"
    for size in 1..4 do
        for level in [ 1; 2; 3; 5 ] do
            let split =
                [ for difficulty in difficulties ->
                      let jobs = mixesOf size |> List.collect (fun classes -> atBudget Able classes level 1.0 (full size) difficulty)
                      List.zip (jobs |> List.map (fun (foes, _) -> foes.Length - size)) (jobs |> List.map snd |> run) ]
            let line test = split |> List.map (fun cell -> match cell |> List.filter (fst >> test) |> List.collect snd with [] -> "-" | fights -> sprintf "%.0f" (percent lost fights)) |> String.concat " / "
            printfn $"| {size} | {level} | {line (fun _ -> true)} | {line (fun more -> more <= 0)} | {line ((=) 1)} | {line ((=) 2)} | {line (fun more -> more >= 3)} |"

| "budget" ->
    printfn "The budget in XP, Gentle / Normal / Hard, and the line-ups that spend it\n"
    for size in 1..4 do
        for level in 1..5 do
            let world = party level 1.0 (mixesOf size).Head
            let line = difficulties |> List.map (fun difficulty -> let budget = budgetOf difficulty world in $"{budget}: {lineUps budget size |> List.map nameOf |> List.length} line-ups, over: {bosses budget |> List.map nameOf}") |> String.concat " / "
            printfn $"{size} x level {level}: {line}"
| other -> failwith $"no table {other}"
