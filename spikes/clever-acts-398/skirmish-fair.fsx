// Is a win in round 1 of the `skirmish` cassette's fight fair (#401)? No model; Core alone. After a build:
//   dotnet fsi spikes/clever-acts-398/skirmish-fair.fsx <seeds>
// The test's own fight and first words (Bram strikes the grey wolf), page 1. A fight that code ends in round 1 is also played on
// from the same dice with nobody ended early, both heroes attacking.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine

let seeds = fsi.CommandLineArgs |> Array.last |> int

let start =
    let opening = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty; RoundPage = false; Budget = Decide.Budget.Unchecked }
    let world, _, refused = Decide.applyOps context (Evolve.fold Evolve.empty opening) Samples.skirmishSetup
    if not refused.IsEmpty then failwithf "%A" refused
    world

let bram, mira, grey, scarred = CharacterId "bram", CharacterId "mira", CharacterId "grey-wolf", CharacterId "scarred-wolf"
let weapon id = World.itemsHeldBy id start |> List.tryFind (fun item -> item.Kind.IsWeapon && start.Characters[id].Equipped.Contains item.Id) |> Option.map _.Id
let strike id foe : PlannedAction = { Actor = id; Intent = "strikes"; Kind = Attack(foe, weapon id) }
let up (world: World) = world.Party |> List.filter (fun id -> world.Characters[id].Life = Alive) |> List.length

for id in [ bram; mira; grey; scarred ] do
    let who = start.Characters[id]
    printfn $"{who.Name}: {who.Hp.Current} hp, exits {start.Locations[start.PartyLocation].Exits.Length}"

/// One round with no early end: the orders, and the world before the round's close.
let playedOut seed page world lastRound orders =
    let fight = (world: World).Combat.Value
    let streamOf = Initiative.streams seed page fight
    let chosen = FoeAi.foeOrders None streamOf world fight lastRound orders
    let all, _ = CombatOrders.withDefaults world fight lastRound (orders @ chosen)
    let round = Round.roundWith None streamOf (Combat.lastDodgers lastRound) world all
    let saves, broke = FoeAi.moraleWith None streamOf round.Demanded world round.World
    all, round, saves, broke, Evolve.fold round.World broke

let rec fightOn seed page (world: World) lastRound =
    match world.Combat with
    | None -> page, world
    | Some _ when page > 40 -> page, world
    | Some fight ->
        let orders =
            match CombatOrders.partyRetarget world fight with
            | None -> []
            | Some foe -> CombatOrders.actors world fight PartySide |> List.map (fun id -> strike id foe)
        let all, _, _, _, after = playedOut seed page world lastRound orders
        fightOn seed (page + 1) (Evolve.fold after (Combat.close after)) all

type Kind = Dice | Morale | Early
type Row = { Seed: uint64; Kind: Kind; GreyDown: bool; HpLeft: int; Hurt: int; Won: bool; Clean: bool; Rounds: int }

let study name orders =
    let rows =
        [ 1UL .. uint64 seeds ]
        |> List.toArray
        |> Array.Parallel.choose (fun seed ->
            let foes = Combat.partyAttacks seed 1 start orders |> Combat.startingFoes start
            let play = Combat.playRoundWith None seed 1 start foes [] orders |> Option.get
            let begun = Evolve.fold start (play.Outcome.Events |> List.takeWhile (fun event -> not event.IsFightBegan) |> fun before -> before @ (play.Outcome.Events |> List.filter _.IsFightBegan))
            let ended = play.Outcome.World.Combat |> Option.bind (Combat.ending play.Outcome.World)
            match ended with
            | None | Some FightEnd.PartyFell -> None
            | Some _ ->
                // The same round with nobody ended early: the page's events before the early end.
                let all, round, _, broke, after = playedOut seed 1 { begun with Combat = Some play.Fight } [] orders
                let standing = CombatOrders.standingOn after after.Combat.Value FoeSide
                let kind = if not standing.IsEmpty then Early elif broke.IsEmpty then Dice else Morale
                let rounds, final = fightOn seed 2 (Evolve.fold after (Combat.close after)) all
                Some
                    { Seed = seed; Kind = kind; GreyDown = after.Characters[grey].Life <> Alive
                      HpLeft = standing |> List.sumBy (fun foe -> after.Characters[foe.Id].Hp.Current)
                      Hurt = up after; Won = up final > 0 && final.Combat.IsNone; Clean = up final >= up after; Rounds = rounds - 2 })
        |> Array.toList
    printfn $"\n{name}: over in round 1: {rows.Length} of {seeds}"
    for kind, rows in rows |> List.groupBy _.Kind do
        let count test = rows |> List.filter test |> List.length
        printfn $"  {kind}: {rows.Length}; played on: won {count _.Won}, nobody more down {count _.Clean}, more rounds {rows |> List.averageBy (fun row -> float row.Rounds):F1}; hp left on foes {rows |> List.countBy _.HpLeft |> List.sort}"
    rows

let one = study "Bram strikes, Mira has no order" [ strike bram grey ]
let both = study "both strike the grey wolf" [ strike bram grey; strike mira grey ]
let apart = study "each strikes a wolf" [ strike bram grey; strike mira scarred ]
printfn "\nseed 42: %A" (one |> List.filter (fun row -> row.Seed = 42UL))
let play = Combat.playRoundWith None 42UL 1 start (Combat.partyAttacks 42UL 1 start [ strike bram grey ] |> Combat.startingFoes start) [] [ strike bram grey ] |> Option.get
for order in play.Orders do printfn "%A %A" order.Actor order.Kind
for roll in play.Outcome.Rolls do printfn "%s" (sprintf "%A" roll |> fun text -> text.Replace("\n", " "))
for event in play.Outcome.Events do printfn "%s" (sprintf "%A" event |> fun text -> text.Replace("\n", " "))
