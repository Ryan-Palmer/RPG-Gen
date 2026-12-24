// #401: which saved rounds came after the fight was decided (no model). Usage, after a build:
//   dotnet fsi spikes/clever-acts-398/decided.fsx <runs folder> <from yyyymmdd> [tries] [out.tsv]
// At the end of each saved round the fight is played on many times, with every hero attacking. It is won when nearly every
// try is won with no more heroes down and the foes left have half their hit points or fewer.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let folder, from, tries, out =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | folder :: from :: rest -> folder, from, (rest |> List.tryItem 0 |> Option.map int |> Option.defaultValue 60), List.tryItem 1 rest
    | _ -> failwith "runs folder, from"

let stories =
    Directory.GetDirectories folder
    |> Array.filter (fun path ->
        let name = Path.GetFileName path
        name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun path ->
        match Images.readSet (Path.Combine(path, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, seed, pages) -> Path.GetFileName path, scenario, seed, pages) |> List.toArray
        | Error _ -> [||])
    |> Array.distinctBy (fun (_, _, _, pages: Page list) -> pages |> List.filter _.Round.IsSome |> List.map _.Narration)

let up (world: World) = world.Party |> List.filter (fun id -> world.Characters[id].Life = Alive) |> List.length

let weaponOf (world: World) (who: Character) =
    World.itemsHeldBy who.Id world |> List.tryFind (fun item -> item.Kind.IsWeapon && who.Equipped.Contains item.Id) |> Option.map _.Id

/// Every hero who can act attacks the nearest foe.
let blows (world: World) (fight: Combat) : PlannedAction list =
    match CombatOrders.partyRetarget world fight with
    | None -> []
    | Some foe ->
        CombatOrders.actors world fight PartySide
        |> List.map (fun id -> { Actor = id; Intent = "attacks"; Kind = Attack(foe, weaponOf world world.Characters[id]) })

/// Won with nobody more down, won, or neither; and how many rounds it took.
let rec private playOn seed (page: int) (standing: int) (lastRound: PlannedAction list) rounds (world: World) =
    match world.Combat with
    | None -> (if up world = 0 then "lost" elif up world >= standing then "clean" else "won"), rounds
    | Some _ when rounds >= 20 -> "long", rounds
    | Some fight ->
        match Combat.playRoundWith None seed page world [] lastRound (blows world fight) with
        | None -> "none", rounds
        | Some play ->
            let after = Evolve.fold play.Outcome.World (Combat.close play.Outcome.World)
            playOn seed (page + 1) standing play.Orders (rounds + 1) after

let judge (world: World) lastRound =
    let results = [ for seed in 1..tries -> playOn (uint64 seed) 1000 (up world) lastRound 0 world ]
    let share what = float (results |> List.filter (fst >> what) |> List.length) / float tries
    share ((=) "clean"), share ((=) "lost"), results |> List.averageBy (snd >> float)

let rows =
    stories
    |> Array.Parallel.collect (fun (run, scenario, seed, pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

        List.zip worlds pages
        |> List.filter (fun (world, page) -> page.Round.IsSome && world.Combat.IsSome)
        |> List.map (fun (world, page) ->
            let clean, lost, length = judge world page.Actions
            // What came of it: the rounds the saved fight still ran, and how it ended.
            let later = List.zip worlds pages |> List.skipWhile (fun (_, other) -> other.Number <= page.Number)
            let fight = later |> List.takeWhile (fun (world, other) -> other.Round.IsSome && world.Combat.IsSome)
            let ended = later |> List.tryItem fight.Length |> Option.bind (fun (_, last) -> last.Events |> List.tryPick (function FightEnded how -> Some(string how) | _ -> None))
            let left = fight.Length + (if ended.IsSome then 1 else 0)
            let foes = world.Combat.Value.Order |> List.filter (fun one -> one.Side = FoeSide && world.Characters[one.Id].Life = Alive && world.Characters[one.Id].Attitude = Hostile)
            // Every foe of the fight counts, the fallen with nothing left.
            let sides = world.Combat.Value.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> world.Characters[one.Id])
            let halved = 2 * (sides |> List.sumBy (fun foe -> if foe.Life = Alive && foe.Attitude = Hostile then foe.Hp.Current else 0)) <= (sides |> List.sumBy _.Hp.Max)
            let foeText = foes |> List.map (fun one -> let foe = world.Characters[one.Id] in $"""{foe.StatBlock |> Option.defaultValue "none"} {foe.Hp.Current}/{foe.Hp.Max}""") |> String.concat "+"
            let party = world.Party |> List.map (fun id -> let hero = world.Characters[id] in $"{hero.Hp.Current}/{hero.Hp.Max}") |> String.concat "+"
            let scripted = [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ] |> List.contains scenario
            String.concat "\t" [ run; scenario; string seed; string page.Number; string page.Round.Value; $"{(if halved then clean else 0.0):F2}"; $"{lost:F2}"; $"{length:F1}"; string left; ended |> Option.defaultValue "running"; party; foeText; string scripted ])
        |> List.toArray)

match out with
| Some file -> File.WriteAllLines(file, rows)
| None -> ()

let all = rows |> Array.map (fun row -> row.Split '\t')
let count = stories |> Array.sumBy (fun (_, _, _, pages) -> pages |> List.filter _.Round.IsSome |> List.length)
printfn $"{stories.Length} stories, {count} round pages, {all.Length} rounds that left the fight running"

for level in [ 0.8; 0.9; 0.95; 1.0 ] do
    let won = all |> Array.filter (fun row -> float row[5] >= level)
    let lost = all |> Array.filter (fun row -> float row[6] >= level)
    let firsts (rows: string array array) = rows |> Array.distinctBy (fun row -> row[0], row[1], row[2], int row[3] - int row[4])
    printfn $"at {level}: won after {won.Length} rounds in {(firsts won).Length} fights; lost after {lost.Length} rounds in {(firsts lost).Length} fights"
    printfn "   won ones ended: %A" (firsts won |> Array.countBy (fun row -> row[9]))
    printfn "   rounds still played: %A" (firsts won |> Array.countBy (fun row -> row[8]) |> Array.sort)
    printfn "   lost ones ended: %A" (firsts lost |> Array.countBy (fun row -> row[9]))
    printfn "   rounds still played: %A" (firsts lost |> Array.countBy (fun row -> row[8]) |> Array.sort)
