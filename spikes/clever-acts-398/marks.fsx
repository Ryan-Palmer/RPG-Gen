// #398 and #401: the simulation marks S1 to S4 of docs/design/clever-acts.md. No model; Core alone at fixed seeds.
// Usage, after a build: dotnet fsi spikes/clever-acts-398/marks.fsx <fights a cell> [first seed] [medium]
// "fresh": only what S4's fights leave when code ends them: a foe with more than half its HP, and whether it is killed.
// "medium": the marks' difficulty alone, without S4 (for tuning).
// One hero (the first who can act) does the arm's act; the others attack. The edge answers are given, so this measures
// the edges and not the question. The hero rolls their best skill. A won fight is played on to its end, so that ending it
// early (S4) cannot colour S1 to S3.
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

let fights, first, mediumOnly =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ fights ] -> int fights, 1, false
    | [ fights; first ] -> int fights, int first, false
    | [ fights; first; "medium" ] -> int fights, int first, true
    | [ fights; first; "fresh" ] -> int fights, int first, true
    | _ -> failwith "fights a cell, first seed"

type Act =
    | Strike
    | Wait
    | Edge of ActEdge * Difficulty
    | Hide of Difficulty
    | Strength of ContestEffect

type Arm = { Name: string; First: Act; Later: Act }

let private skills =
    [ Acrobatics; AnimalHandling; Arcana; Athletics; Deception; History; Insight; Intimidation; Investigation; Nature; Perception; Performance; Persuasion; Religion; SleightOfHand; Survival ]

let private best (world: World) (who: Character) =
    skills |> List.maxBy (fun skill -> (Checks.test (Rng.fixedRolls [ 10 ]) world who (SkillCheck skill) Normal).Total) |> SkillCheck

let private weapon (world: World) (who: Character) =
    World.itemsHeldBy who.Id world |> List.tryFind (fun item -> item.Kind.IsWeapon && who.Equipped.Contains item.Id) |> Option.map _.Id

let private act (world: World) (foe: CharacterId) (who: Character) act : PlannedAction * RulingAnswer option =
    let order kind : PlannedAction = { Actor = who.Id; Intent = "acts"; Kind = kind }

    match act with
    | Strike -> order (Attack(foe, weapon world who)), None
    | Wait -> order (NoRoll "waits"), None
    | Edge(edge, difficulty) -> order (Check("acts", best world who, difficulty, Normal, None)), Some(EdgeAnswer(foe, edge))
    | Hide difficulty -> order (Check("acts", SkillCheck Stealth, difficulty, Normal, None)), None
    | Strength effect -> order (Contest(SkillCheck Athletics, foe, SkillCheck Athletics)), Some(ContestAnswer effect)

/// One round without the early ending of #401.
let private round difficulty seed page (world: World) (fight: Combat) last answers given =
    let streamOf = Initiative.streams seed page fight
    let chosen = FoeAi.foeOrders difficulty streamOf world fight last given
    let all, _ = CombatOrders.withDefaults world fight last (given @ chosen)
    let played = Round.roundAnswered answers difficulty streamOf (Combat.lastDodgers last) world all
    let _, broke = FoeAi.moraleWith difficulty streamOf played.Demanded world played.World
    let steadied = Evolve.fold played.World broke
    all, Evolve.fold steadied (FoeAi.recharge streamOf steadied)

/// `Fresh`: a foe with more than half its HP was still up when code would end the fight. `Killed`: and code strikes it dead.
type Outcome = { Lost: bool; Rounds: int; Decided: bool; EndedAt: int; Fresh: bool; Killed: bool }

/// Whether the early end takes a foe with more than half its HP, and whether it kills it.
let private takesFresh seed page (world: World) =
    let fight = world.Combat.Value
    let fresh = CombatOrders.standingOn world fight FoeSide |> List.map _.Id |> List.filter (fun id -> 2 * world.Characters[id].Hp.Current > world.Characters[id].Hp.Max)
    let events = FoeAi.overcome (Initiative.streams seed page fight) world fight
    not fresh.IsEmpty, events |> List.exists (function LifeChanged(id, Dead) -> List.contains id fresh | _ -> false)

let private difficulty = Some StoryDifficulty.Normal

let playOut (arm: Arm) watch (start: World) (seed: uint64) =
    let foes = Encounter.foesAt start start.PartyLocation |> List.map _.Id
    let began, _ = Initiative.start seed 1 start false (foes |> List.mapi (fun index id -> id, (if index = 0 then Close else Near)))

    let rec go (world: World) last number (endedAt, fresh, killed) =
        let decided = endedAt > 0
        let result lost rounds = { Lost = lost; Rounds = rounds; Decided = decided; EndedAt = endedAt; Fresh = fresh; Killed = killed }

        match world.Combat with
        | None ->
            result (world.Party |> List.forall (fun id -> world.Characters[id].Life <> Alive)) (number - 1)
        | Some _ when number > limit -> result false limit
        | Some fight ->
            let up = CombatOrders.actors world fight PartySide |> List.map (fun id -> world.Characters[id])

            let given =
                match CombatOrders.partyRetarget world fight with
                | None -> []
                | Some foe ->
                    let doer = if number = 1 then arm.First else arm.Later
                    up |> List.mapi (fun index who -> act world foe who (if index = 0 then doer else Strike))

            let answers =
                given
                |> List.choose (fun (order, answer) -> answer |> Option.map (fun answer -> (order.Actor, order.Intent), answer))
                |> Map.ofList

            let orders, after = round difficulty seed (number + 1) world fight last answers (given |> List.map fst)
            // The dice of the watch are the page's own in play; the fight goes on with others.
            let won =
                watch
                && not decided
                && Combat.decided difficulty (seed + 1_000_003UL) (number + 1) after orders
                && not (FoeAi.overcome (Initiative.streams seed (number + 1) after.Combat.Value) after after.Combat.Value).IsEmpty
            let mark = if won then (let fresh, killed = takesFresh seed (number + 1) after in number, fresh, killed) else endedAt, fresh, killed
            go (Evolve.fold after (Combat.close after)) orders (number + 1) mark

    go (Evolve.fold start (began :: Initiative.atInitiative seed 1 start)) [] 1 (0, false, false)

let parties =
    [ 1, allClasses |> List.map List.singleton
      2, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ]; [ "paladin"; "sorcerer" ]; [ "ranger"; "druid" ]; [ "monk"; "warlock" ] ]
      3, [ [ "fighter"; "cleric"; "wizard" ]; [ "barbarian"; "rogue"; "bard" ]; [ "paladin"; "ranger"; "sorcerer" ]; [ "monk"; "druid"; "warlock" ] ] ]

/// The party's place with these foes in it, each with a name of its own (the guard on doubled names refuses
/// "warrior-infantry 1" beside "warrior-infantry 0").
let private facing (foes: string list) (world: World) =
    let names = [ "Alder"; "Birch"; "Cedar"; "Dogwood"; "Elder"; "Fern"; "Gorse"; "Hazel" ]

    List.zip (List.truncate foes.Length names) foes
    |> List.map (fun (name, block) ->
        CreateCharacter
            { Name = name; Pronouns = Some Pronouns.It; Concept = block; Visual = block; Description = block
              StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] })
    |> List.chunkBySize 3
    |> List.fold
        (fun world ops ->
            let context: Decide.Context =
                { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty
                  RoundPage = false; Budget = Decide.Budget.Unchecked }

            let after, _, rejected = Decide.applyOps context world ops
            if not rejected.IsEmpty then failwithf "%A" rejected
            after)
        world

/// The starts of a cell: each party against each line-up that spends the Normal budget.
let starts level size =
    parties
    |> List.find (fst >> (=) size)
    |> snd
    |> List.collect (fun classes ->
        let world = party level 1.0 classes
        lineUps (budgetOf StoryDifficulty.Normal world) size |> List.map (fun foes -> facing foes world))

let run arm watch (starts: World list) =
    let starts = List.toArray starts

    System.Linq.Enumerable.Range(first, fights)
    |> System.Linq.ParallelEnumerable.AsParallel
    |> fun jobs -> System.Linq.ParallelEnumerable.WithDegreeOfParallelism(jobs, 6)
    |> fun jobs -> System.Linq.ParallelEnumerable.Select(jobs, fun seed -> playOut arm watch starts[seed % starts.Length] (uint64 seed))
    |> Seq.toList

let lostShare (outcomes: Outcome list) = 100.0 * float (outcomes |> List.filter _.Lost |> List.length) / float outcomes.Length

let always name act = { Name = name; First = act; Later = act }
let once name act = { Name = name; First = act; Later = Strike }

let edges difficulty =
    [ "opening", Edge(Opening, difficulty)
      "hinder", Edge(Hinder, difficulty)
      "give up", Edge(GiveUp, difficulty)
      "hide", Hide difficulty
      "push", Strength PushAway ]

let cells = [ for level in [ 1; 3 ] do for size in 1..3 -> level, size, starts level size ]
printfn $"{fights} fights a cell from seed {first}; lost, in %%; cells: level/heroes (starts)"
let header = cells |> List.map (fun (level, size, starts) -> $"{level}/{size} ({starts.Length})") |> String.concat " | "
printfn $"| Arm | {header} | Mean |"
printfn "|---|---|---|---|---|---|---|---|"

let row (arm: Arm) =
    let shares = cells |> List.map (fun (_, _, starts) -> run arm false starts |> lostShare)
    let line = shares |> List.map (sprintf "%.1f") |> String.concat " | "
    printfn $"| {arm.Name} | {line} | {List.average shares:F1} |"
    shares

// "fresh": only who is left when code ends a fight early.
if fsi.CommandLineArgs |> Array.last = "fresh" then
    let share test (rows: Outcome list) = 100.0 * float (rows |> List.filter test |> List.length) / float (max 1 rows.Length)
    printfn "\n| Cell | Ended early | With a foe over half its HP, %% | and struck dead, %% | in round 1, %% | more rounds saved | Won if played on, fresh, %% | all, %% |\n|---|---|---|---|---|---|---|---|"
    let line name (ended: Outcome list) =
        let fresh = ended |> List.filter _.Fresh
        let saved = ended |> List.averageBy (fun one -> float (one.Rounds - one.EndedAt))
        printfn $"| {name} | {ended.Length} | {share _.Fresh ended:F1} | {share _.Killed ended:F1} | {share (fun one -> one.EndedAt = 1) ended:F1} | {saved:F1} | {100.0 - lostShare fresh:F1} | {100.0 - lostShare ended:F1} |"
    let all =
        cells
        |> List.collect (fun (level, size, starts) ->
            let ended = run (always "attack" Strike) true starts |> List.filter _.Decided
            line $"{level}/{size}" ended
            ended)
    line "all" all
    exit 0

let plain = row (always "attack every round" Strike)
let shove = row (always "shove every round" (Strength ShoveDown))
let grapple = row (always "grapple every round" (Strength Grapple))
let wasted = row (once "round 1 wasted" Wait)

// Very easy: nearly every act is won, so round 1 shows what a won edge is worth. The marks are Medium's.
for difficulty in (if mediumOnly then [ Medium ] else [ Medium; Easy; VeryEasy ]) do
    let every = [ for name, act in edges difficulty -> name, row (always $"{name} every round, {difficulty}" act) ]
    let opened = [ for name, act in edges difficulty -> name, row (once $"{name} in round 1, {difficulty}" act) ]
    let known = List.map2 min shove grapple

    printfn $"\n{difficulty}:"
    for name, shares in every do
        let margin = List.map2 (-) plain shares |> List.max
        printfn $"S1 {name}: at best {margin:F1} points fewer lost than attacking (mark: no more than 3)"
    for name, shares in every do
        printfn $"S2 {name}: {(List.average known) - (List.average shares):F1} points fewer lost than the better of shove and grapple, on average (mark: no more than 3)"
    for name, shares in opened do
        printfn $"S3 {name}: {(List.average wasted) - (List.average shares):F1} points fewer lost than a wasted round"
    let mean = opened |> List.averageBy (snd >> List.average)
    printfn $"S3 all edges: {(List.average wasted) - mean:F1} (mark: 3 or more)\n"

if mediumOnly then
    exit 0

printfn "| Cell | Fights ended early | Won if played on, %% |"
printfn "|---|---|---|"
let watched =
    cells
    |> List.collect (fun (level, size, starts) ->
        let ended = run (always "attack" Strike) true starts |> List.filter _.Decided
        printfn $"| {level}/{size} | {ended.Length} | {100.0 - lostShare ended:F1} |"
        ended)
printfn $"S4 all: {watched.Length} ended early, {100.0 - lostShare watched:F1}%% won if played on (mark: 95 or more)"
