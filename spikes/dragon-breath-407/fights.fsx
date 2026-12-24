// #407: whole fights by Core alone (no model): the young white dragon as the game plays it, against other foes of the same budget.
// The heroes, at full health, attack every round, or on half their turns ("hesitant"); nobody flees, heals, casts or uses a feature, so
// read the differences and not the level. Every foe chooses its own targets. "No breath" is a story without a difficulty, whose rules are
// Normal's but for the breath and the budget. "Held to round 2" plays round 1 without the breath and the rest at Normal.
// Written before the first run: the dragon costs too little at Normal if it is won 15 points or more less often than the middle one of
// the other line-ups, at the first level whose budget admits it.
// The table of 24 Dec's first part (the dragon always at the weakest hero) came from this script at 4684906d; its breath rows at Gentle and Normal came from 75cd0f06.
// Usage: dotnet fsi spikes/dragon-breath-407/fights.fsx [fights per cell, default 2000] [party sizes for the second part, default 2 3 4]
// One hero alone wins none of these fights at levels 8 to 12, against any of the line-ups.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine

let wanted = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map int |> Option.defaultValue 2000
let sizes = match fsi.CommandLineArgs |> Array.skip (min 2 fsi.CommandLineArgs.Length) |> Array.map int |> Array.toList with [] -> [ 2; 3; 4 ] | some -> some

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

let atLevel (level: int) (world: World) =
    if level = 1 then world
    else
        world.Party
        |> List.collect (fun id -> Xp.gain world.Characters[id] ([ 0 .. 400000 ] |> List.find (fun xp -> Srd.levelForXp xp = level)))
        |> Evolve.fold world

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
            { Name = [ "Ash"; "Birch"; "Cedar"; "Dock"; "Elm" ][index]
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
    [| 1 .. wanted |] |> Array.Parallel.map (fun seed -> play difficultyIn hesitant start (uint64 seed)) |> Array.toList

let cell fights = $"{percent won fights:F0} / {percent (fun fight -> fight.Deaths > 0) fights:F0}"

let normal = Some StoryDifficulty.Normal
let dragon = [ "young-white-dragon" ]

/// Two heroes, at every difficulty.
for hesitant in (if List.contains 2 sizes then [ false; true ] else []) do
    printfn $"\nTwo heroes, hesitant {hesitant}: won / a hero died, in %%"
    printfn "| Level | No breath | Gentle | Normal | Normal, held to round 2 | Hard |"
    for level in [ 6 .. 10 ] do
        let start = arena (party 2) level dragon
        [ (fun _ -> None)
          (fun _ -> Some StoryDifficulty.Gentle)
          (fun _ -> normal)
          (fun round -> if round = 1 then None else normal)
          (fun _ -> Some StoryDifficulty.Hard) ]
        |> List.map (fun rule -> cell (fights rule hesitant start))
        |> String.concat " | "
        |> printfn "| %d | %s |" level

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

for size, levels in [ 1, [ 8 .. 12 ]; 2, [ 6 .. 10 ]; 3, [ 5 .. 8 ]; 4, [ 5 .. 8 ] ] |> List.filter (fun (size, _) -> List.contains size sizes) do
    for hesitant in [ false; true ] do
        printfn $"\n{size} heroes at Normal, hesitant {hesitant}: won / a hero died, in %%"
        let world level = atLevel level (party size)
        let budgets = levels |> List.map (fun level -> string (Encounter.budget Moderate (world level))) |> String.concat " | "
        let levelsRow = levels |> List.map string |> String.concat " | "
        printfn $"| Foes | XP | {levelsRow} |"
        printfn $"| budget | | {budgets} |"
        for keys in dragon :: others do
            let row = levels |> List.map (fun level -> cell (fights (fun _ -> normal) hesitant (arena (party size) level keys)))
            let name = String.concat " + " keys
            let cells = String.concat " | " row
            printfn $"| {name} | {xp keys} | {cells} |"
        let bare = levels |> List.map (fun level -> cell (fights (fun _ -> None) hesitant (arena (party size) level dragon))) |> String.concat " | "
        printfn $"| dragon, no breath | 2300 | {bare} |"
