// #346: whole fights played by Core alone, at fixed seeds, to see how deadly they are (no model).
// Two heroes at full health (the sample story's Mira and Bram) attack the nearest foe each round until the fight ends.
// Nobody flees, heals, talks or uses a feature: read the change, not the level. A second table has a player who hesitates.
// Usage: dotnet fsi spikes/creature-abilities-346/fights.fsx [fights per cell, default 2000]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine

let wanted = match fsi.CommandLineArgs with [| _; count |] -> int count | _ -> 2000

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

let opened = Evolve.fold Evolve.empty (get (Setup.opening Samples.compass))

let atLevel (level: int) (world: World) =
    if level = 1 then world
    else
        world.Party
        |> List.collect (fun id -> Xp.gain world.Characters[id] ([ 0 .. 400000 ] |> List.find (fun xp -> Srd.levelForXp xp = level)))
        |> Evolve.fold world

/// The heroes at `level` with these foes, Hostile, here.
let arena (level: int) (foes: string list) =
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let create index block =
        CreateCharacter
            { Name = $"{block} {index}"
              Pronouns = Some Pronouns.It
              Concept = block
              Visual = block
              Description = block
              StatBlock = Some block
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let after, _, rejected = Decide.applyOps context (atLevel level opened) (foes |> List.mapi create)
    if not rejected.IsEmpty then failwithf "%A" rejected
    after

type Result = { End: FightEnd option; Rounds: int; Downs: int; Deaths: int }

let weaponOf (world: World) id =
    let hero = world.Characters[id]
    World.itemsHeldBy id world
    |> List.filter (fun item -> item.Kind.IsWeapon && hero.Equipped.Contains item.Id)
    |> List.tryHead
    |> Option.map _.Id

let play (hesitant: bool) (difficulty: StoryDifficulty) (start: World) (seed: uint64) =
    let foes =
        start.Characters.Values
        |> Seq.filter (fun one -> one.Attitude = Hostile)
        |> Seq.map _.Id
        |> Seq.toList
        |> List.mapi (fun index id -> id, (if index = 0 then Close else Near))

    let count change events = events |> List.filter (function LifeChanged(who, life) -> life = change && List.contains who start.Party | _ -> false) |> List.length

    let mood = Rng.forKey seed 0 "mood"

    let rec go (world: World) (last: PlannedAction list) round downs deaths =
        let orders: PlannedAction list =
            [ for id in world.Party do
                  let target =
                      match world.Combat with
                      | Some fight -> CombatOrders.partyRetarget world fight
                      | None -> Some(fst foes.Head)
                  match target with
                  | Some target when Sheet.canAct world.Characters[id] ->
                      let kind = if hesitant && mood.Next 2 = 1 then NoRoll "hesitates" else Attack(target, weaponOf world id)
                      { Actor = id; Intent = "acts"; Kind = kind }
                  | _ -> () ]

        match Combat.playRoundWith (Some difficulty) seed round world (if round = 1 then foes else []) last orders with
        | None -> failwith "no fight"
        | Some played ->
            let closing = Combat.close played.Outcome.World
            let after = Evolve.fold played.Outcome.World closing
            let downs = downs + count Down (played.Outcome.Events @ closing)
            let deaths = deaths + count Dead (played.Outcome.Events @ closing)
            let ended = closing |> List.tryPick (function FightEnded how -> Some how | _ -> None)
            if ended.IsSome || round = 40 then { End = ended; Rounds = round; Downs = downs; Deaths = deaths }
            else go after played.Orders (round + 1) downs deaths

    go start [] 1 0 0

/// The line-ups of saved fights (survey.fsx, "other stories"), with how often each was met; then rarer ones at level 1
/// and level 3 that show a creature of each kind.
let met =
    [ 88, [ "zombie" ]; 58, [ "skeleton" ]; 55, [ "bandit" ]; 25, [ "commoner" ]; 21, [ "wolf" ]; 12, [ "guard" ]
      11, [ "bandit"; "bandit" ]; 11, [ "goblin-warrior" ]; 7, [ "giant-rat" ]; 5, [ "scout" ]; 4, [ "brown-bear" ]
      4, [ "zombie"; "zombie" ]; 4, [ "ogre" ]; 3, [ "wolf"; "wolf" ]; 3, [ "skeleton"; "skeleton" ] ]

let shown =
    [ yield! met |> List.map (fun (_, foes) -> 1, foes)
      1, [ "giant-rat"; "giant-rat"; "giant-rat" ]
      1, [ "goblin-warrior"; "goblin-warrior" ]
      3, [ "wolf"; "wolf"; "wolf"; "wolf" ]
      3, [ "brown-bear"; "brown-bear" ]
      3, [ "scout"; "scout"; "scout" ]
      3, [ "bandit-captain"; "bandit"; "bandit" ]
      3, [ "zombie"; "zombie"; "zombie"; "zombie" ] ]

let name foes = foes |> List.countBy id |> List.map (fun (block, count) -> $"{count} {block}") |> String.concat " + "
let difficulties = [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ]

let resultsOf hesitant =
    shown
    |> List.toArray
    |> Array.Parallel.map (fun (level, foes) ->
        let start = arena level foes
        (level, foes), [ for difficulty in difficulties -> [ for seed in 1 .. wanted -> play hesitant difficulty start (uint64 seed) ] ])
    |> Array.toList

let percent test (fights: Result list) = 100.0 * float (fights |> List.filter test |> List.length) / float fights.Length
let won (fight: Result) = fight.End = Some FightEnd.Won || fight.End = Some FightEnd.Routed
let fell (fight: Result) = fight.End = Some FightEnd.PartyFell
let died (fight: Result) = fight.Deaths > 0

let row label (cells: Result list list) =
    let three test = cells |> List.map (fun fights -> $"{percent test fights:F1}") |> String.concat " / "
    let normal = cells[1]
    printfn $"| {label} | {three won} | {three fell} | {three died} | {normal |> List.averageBy (fun fight -> float fight.Downs):F2} | {normal |> List.averageBy (fun fight -> float fight.Rounds):F1} |"

printfn $"{wanted} fights a cell. Won: beaten or routed. Fell: the whole party down. Died: a hero died. G / N / H: Gentle, Normal, Hard. Downs and rounds: a fight's mean, at Normal."

for hesitant in [ false; true ] do
    let results = resultsOf hesitant
    printfn ""
    printfn $"""**{(if hesitant then "Hesitant player: each hero attacks on half of their turns" else "Every hero attacks every round")}**"""
    printfn ""
    printfn "| Level | Foes | Won G / N / H | Fell G / N / H | Died G / N / H | Downs | Rounds |"
    printfn "|---|---|---|---|---|---|---|"
    for (level, foes), cells in results do row $"{level} | {name foes}" cells

    let weighted =
        [ for index in 0 .. 2 ->
              [ for count, foes in met do
                    let _, cells = results |> List.find (fun (key, _) -> key = (1, foes))
                    yield! cells[index] |> List.truncate (wanted * count / 100) ] ]

    row "1 | **as met in saved stories**" weighted
