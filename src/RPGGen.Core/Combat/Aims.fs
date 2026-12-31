/// What a foe's aim changes in a fight (#399, docs/design/foe-aims.md section 3). A foe with no aim, or a robber who is not
/// paid (`Ransom`), fights as `FoeAi` has it.
module RPGGen.Core.Aims

open RPGGen.Core.CombatOrders

/// The creatures who live by robbing: nobody else is offered that aim.
let private robbers = set [ "bandit"; "bandit-captain"; "pirate"; "goblin-warrior"; "goblin-boss" ]

/// The mindless that hunt the living. The others were made or set to watch something: skeletons, armour, guardians.
let private hunters = set [ "zombie"; "ghoul"; "shadow"; "specter"; "gray-ooze" ]

/// The beasts that eat no meat: they want to be left alone.
let private grazers = set [ "mule"; "riding-horse"; "goat" ]

/// What this foe may want, by its stat block. Only one who lives by robbing has a choice, and so a question.
let mayWant (foe: Character) =
    if foe.StatBlock |> Option.exists robbers.Contains then
        [ FoeAim.Rob; FoeAim.DriveOff ]
    elif foe.StatBlock |> Option.exists grazers.Contains then
        [ FoeAim.DriveOff ]
    elif Srd.temperament foe.StatBlock = Srd.Pack || foe.StatBlock |> Option.exists hunters.Contains then
        [ FoeAim.Feed ]
    else
        [ FoeAim.DriveOff ]

/// The foes who need an aim, one list for each kind (stat block): `foes` are those of the fight, arriving or here. None once
/// the fight has aims, so they are chosen once.
let kinds (world: World) (foes: CharacterId list) : Character list list =
    if world.FoeAims.IsEmpty then
        foes
        |> List.choose world.Characters.TryFind
        |> List.filter (fun foe -> foe.Life = Alive)
        |> List.groupBy _.StatBlock
        |> List.map snd
    else
        []

/// The aim by the question's odds, each order's list with its odds: the one that every order puts first. An unclear answer
/// never robs.
let chosen (orders: (FoeAim list * Map<string, float> option) list) : FoeAim =
    let firsts =
        orders
        |> List.map (fun order -> Creatures.shares [ order ] |> Option.map (List.maxBy snd >> fst))
        |> List.distinct

    match firsts with
    | [ Some aim ] -> aim
    | _ -> FoeAim.DriveOff

let of' (world: World) (foe: CharacterId) = world.FoeAims.TryFind foe

// ---------- drive off ----------

/// Whether an order does more than leave: a hero's own act, or a feature that strikes.
let private isAct (order: PlannedAction) =
    Leaving.takesAction order
    || usableOf order.Kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// Whether this foe holds its blow this round: it wants the party gone, and the party goes and does nothing else; or it
/// is a robber, and the party pays.
let holdsBlow (world: World) (fight: Combat) (orders: PlannedAction list) (foe: CharacterId) =
    let own = orders |> List.filter (fun order -> List.contains order.Actor world.Party)

    match of' world foe with
    | Some FoeAim.DriveOff -> (fleeing world fight orders).IsOk && not (List.exists isAct own)
    | Some FoeAim.Rob -> Ransom.isMet world
    | _ -> false

// ---------- the one who speaks ----------

/// The most lines foes say in a fight.
let private mostLines = 2

/// How a foe who could fight on goes out of the fight in this round, if it does: it gives up, or it runs.
let quits (fight: Combat) (events: Event list) (foe: CharacterId) =
    if not (fight.Order |> List.exists (fun one -> one.Id = foe && one.Side = FoeSide)) then
        None
    else
        events
        |> List.tryPick (function
            | AttitudeChanged(who, Indifferent) when who = foe -> Some LeftHow.Yielded
            | CombatantLeft(who, (LeftHow.Fled | LeftHow.Paid as how)) when who = foe -> Some how
            | _ -> None)

/// The foe who says a line on this page, if any: one who can talk, is still in the fight and has a hero to say it to, the
/// chief first. A foe speaks once as the fight begins (on the next page, if no line came of it: `lines` counts those told), and
/// once when it lets the party go. With no line told yet and nobody left to say one, a foe who gives up or runs in this round
/// says it. `before`: the round's start, with the aims; `after`: its end.
let speaker
    (before: World)
    (after: World)
    (fight: Combat)
    (orders: PlannedAction list)
    (events: Event list)
    (lines: int)
    =
    /// Those who can say a line now, the chief first. One who joined the fight later has no aim to speak of.
    let speakers foes =
        foes
        |> List.filter (fun foe ->
            foe.Life = Alive && Sheet.canAct foe && Srd.talks foe.StatBlock && before.FoeAims.ContainsKey foe.Id)
        |> List.sortByDescending (fun foe -> Xp.foeXp after foe.Id, World.leadsBand after foe.Id)

    let able =
        // Where the round began: the party may have left.
        standingOn
            { after with
                PartyLocation = before.PartyLocation }
            fight
            FoeSide
        |> List.map _.Id
        |> List.choose after.Characters.TryFind
        |> List.filter (fun foe -> foe.Location = before.PartyLocation && foe.Attitude = Hostile)
        |> speakers

    let quitting =
        fight.Order
        |> List.map _.Id
        |> List.filter (quits fight events >> Option.isSome)
        |> List.choose after.Characters.TryFind
        |> speakers

    let isHeard = World.heroes after |> List.exists (fun hero -> hero.Life = Alive)

    let lets = able |> List.filter (fun foe -> holdsBlow before fight orders foe.Id)

    /// The robber who asks for gold on this page, or has it (#531).
    let robber =
        events
        |> List.tryPick (function
            | RansomAsked(by, _) -> able |> List.tryFind (fun foe -> foe.Id = by)
            | RansomPaid(robber, _, _) -> quitting |> List.tryFind (fun foe -> foe.Id = robber)
            | _ -> None)

    if not isHeard || lines >= mostLines then
        None
    else
        match robber, lets with
        | Some foe, _
        | None, foe :: _ -> Some foe
        | None, [] -> if lines = 0 then List.tryHead (able @ quitting) else None
