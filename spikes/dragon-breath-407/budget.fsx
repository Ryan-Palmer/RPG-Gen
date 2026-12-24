// #407: what should the young white dragon count as in the budget of four heroes at Normal? Fresh seeds (no model).
// 2.5 times its XP was chosen on fights.fsx's seeds, 1 to 2,000. This uses seeds from 1,000,001 on.
// Written before the first run:
// - The mark, as before: a cost is enough if, at the first level whose budget admits it, the dragon is won less than 15 points less
//   often than the middle one of nine line-ups. The line-ups are now worth what the dragon would count as.
// - The line-ups are not picked by hand: each of fights.fsx's nine is repeated, creature by creature, while that brings its XP nearer
//   to the dragon's count.
// - The nine as they were, worth 2,100 to 2,900, are played too: does the first result repeat? It does not decide.
// - 1.5 was added after a trial of 20 fights a cell, in which every line-up of 4,400 XP or more, but the mages, was almost never won.
// Four heroes attack every round. Usage: dotnet fsi spikes/dragon-breath-407/budget.fsx [fights per cell, default 1000]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

let atLevel (level: int) (world: World) =
    if level = 1 then world
    else
        world.Party
        |> List.collect (fun id -> Xp.gain world.Characters[id] ([ 0 .. 400000 ] |> List.find (fun xp -> Srd.levelForXp xp = level)))
        |> Evolve.fold world

let wanted = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map int |> Option.defaultValue 1000

/// These heroes at `level` with these foes, Hostile, here.
let arena (opened: World) (level: int) (foes: string list) =
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let create index block =
        CreateCharacter
            { Name = $"Foe{char (65 + index)}"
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

/// The compass beach with this many heroes.
let party (size: int) =
    let spec =
        match size with
        | 1 -> Samples.lone
        | 2 -> Samples.compass
        | _ -> { Samples.compass with Party = Samples.compass.Party @ Samples.drownedBell.Party |> List.truncate size }

    Evolve.fold Evolve.empty (get (Setup.opening spec))

let play (difficultyIn: int -> StoryDifficulty option) (hesitant: bool) (start: World) (seed: uint64) =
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

        match Combat.playRoundWith (difficultyIn round) seed round world (if round = 1 then foes else []) last orders with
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

let percent test (fights: Result list) = 100.0 * float (fights |> List.filter test |> List.length) / float fights.Length
let won (fight: Result) = fight.End = Some FightEnd.Won || fight.End = Some FightEnd.Routed

let fights difficultyIn hesitant start =
    [| 1_000_001 .. 1_000_000 + wanted |] |> Array.Parallel.map (fun seed -> play difficultyIn hesitant start (uint64 seed)) |> Array.toList

let cell fights = $"{percent won fights:F0} / {percent (fun fight -> fight.Deaths > 0) fights:F0}"

let normal = Some StoryDifficulty.Normal
let dragon = [ "young-white-dragon" ]

let others =
    [ [ "mage" ]
      [ "shield-guardian" ]
      [ "troll"; "ogre" ]
      [ "hill-giant"; "berserker" ]
      [ "ghost"; "ghost" ]
      [ "guard-captain"; "guard-captain" ]
      [ "owlbear"; "owlbear"; "owlbear" ]
      [ "knight"; "knight"; "knight" ]
      [ "ogre"; "ogre"; "ogre"; "ogre"; "ogre" ] ]

let xp keys = keys |> List.sumBy (fun key -> (Srd.tryStatBlock key).Value.Xp)

/// The line-up repeated, creature by creature, while that brings it nearer to this XP.
let grownTo target keys =
    let rec grow taken =
        let next = taken @ [ List.item (List.length taken % List.length keys) keys ]
        if abs (target - xp next) < abs (target - xp taken) then grow next else taken
    grow [ List.head keys ]

let wonBy level keys = fights (fun _ -> normal) false (arena (party 4) level keys) |> percent won

for cost in [ 1.0; 1.5; 2.0; 2.5; 3.0 ] do
    let counts = int (2300.0 * cost)
    let level = [ 1 .. 20 ] |> List.find (fun level -> Encounter.budget Moderate (atLevel level (party 4)) >= counts)
    let mine = wonBy level dragon
    let show name lineups =
        let all = lineups |> List.map (fun keys -> keys, wonBy level keys)
        let middle = all |> List.map snd |> List.sort |> List.item 4
        let worth = lineups |> List.map xp
        printfn $"cost {cost:F1} = {counts} XP, level {level}: dragon {mine:F1}; {name} ({List.min worth} to {List.max worth} XP) middle {middle:F1}, gap {middle - mine:F1}"
        for keys, share in all do
            let made = keys |> List.countBy id |> List.map (fun (key, count) -> $"{count} {key}") |> String.concat ", "
            printfn $"    {share, 5:F1}  {xp keys} XP: {made}"
    show "line-ups of its count" (others |> List.map (grownTo counts))
    if cost > 1.0 then show "the first nine" others
