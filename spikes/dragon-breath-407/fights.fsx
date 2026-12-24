// #407: whole fights against one young white dragon, by Core alone, with its breath, with one breath a fight, and with claws only (no model).
// The two sample heroes at full health attack every round, or on half their turns; nobody flees, heals or casts, so read the
// change and not the level. "Claws only": the script orders the dragon to attack the weakest hero every time.
// Since the breath is at Hard only, the other two rows play the game itself at Gentle and Normal: claws, with the dragon choosing
// its target. The breath figures at Gentle and Normal in dragon-breath.md came from 75cd0f06, when it breathed at every difficulty.
// Usage: dotnet fsi spikes/dragon-breath-407/fights.fsx [fights per cell, default 2000]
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

type Breathing = Never | Once | Recharging

let play (breathing: Breathing) (hesitant: bool) (difficulty: StoryDifficulty) (start: World) (seed: uint64) =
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
                  | _ -> ()
              if breathing = Never then
                  let target = match world.Combat with Some fight -> CombatOrders.foeTarget world fight | None -> Some world.Party.Head
                  match target with
                  | Some target when CombatOrders.standing world (fst foes.Head) ->
                      { Actor = fst foes.Head; Intent = "claws"; Kind = Attack(target, None) }
                  | _ -> () ]

        match Combat.playRoundWith (Some difficulty) seed round world (if round = 1 then foes else []) last orders with
        | None -> failwith "no fight"
        | Some played ->
            let closing = Combat.close played.Outcome.World
            // One breath a fight: whatever came back is taken away again.
            let taken = if breathing = Once then [ for id, _ in foes do if world.Characters[id].Resources.ContainsKey Srd.BreathPool || played.Outcome.World.Characters[id].Resources.ContainsKey Srd.BreathPool then ResourceSet(id, Srd.BreathPool, 0) ] else []
            let after = Evolve.fold played.Outcome.World (closing @ taken)
            let downs = downs + count Down (played.Outcome.Events @ closing)
            let deaths = deaths + count Dead (played.Outcome.Events @ closing)
            let ended = closing |> List.tryPick (function FightEnded how -> Some how | _ -> None)
            if ended.IsSome || round = 40 then { End = ended; Rounds = round; Downs = downs; Deaths = deaths }
            else go after played.Orders (round + 1) downs deaths

    go start [] 1 0 0

let percent test (fights: Result list) = 100.0 * float (fights |> List.filter test |> List.length) / float fights.Length
let won (fight: Result) = fight.End = Some FightEnd.Won || fight.End = Some FightEnd.Routed

for level in [ 1 .. 12 ] do
    let world = atLevel level opened
    let budget =
        let low, moderate, high = Srd.xpBudget[level - 1]
        [ low; moderate; high ] |> List.map ((*) world.Party.Length)
    printfn $"level {level}: budget Low/Moderate/High {budget}; hit points {world.Party |> List.map (fun id -> world.Characters[id].Hp.Max)}"

for hesitant in [ false; true ] do
    printfn ""
    printfn "Hesitant: %b. Won / a hero died, in %%, at Gentle, Normal, Hard" hesitant
    for level in [ 5; 6; 8; 10 ] do
        let start = arena level [ "young-white-dragon" ]
        for breathing in [ Never; Once; Recharging ] do
            let cells =
                [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ]
                |> List.map (fun difficulty ->
                    let fights = [| 1 .. wanted |] |> Array.Parallel.map (fun seed -> play breathing hesitant difficulty start (uint64 seed)) |> Array.toList
                    $"{percent won fights:F1} / {percent (fun fight -> fight.Deaths > 0) fights:F1}")
            printfn "| %d | %s | %s |" level (match breathing with Never -> "claws only" | Once -> "one breath" | Recharging -> "breath, back on 5-6") (String.concat " | " cells)
