/// What a foe's aim changes in a fight (#399, docs/design/foe-aims.md section 3). A foe with no aim, or one that means to
/// kill, fights as `FoeAi` has it.
module RPGGen.Core.Aims

open RPGGen.Core.CombatOrders

/// The creatures who live by robbing: nobody else is offered that aim.
let private robbers = set [ "bandit"; "bandit-captain"; "pirate"; "goblin-warrior"; "goblin-boss" ]

/// The mindless that hunt the living. The others were made or set to watch something: skeletons, armour, guardians.
let private hunters = set [ "zombie"; "ghoul"; "shadow"; "specter"; "gray-ooze" ]

/// What this foe may want, by its stat block. Only one who lives by robbing has a choice, and so a question.
let mayWant (foe: Character) =
    if foe.StatBlock |> Option.exists robbers.Contains then
        [ FoeAim.Rob; FoeAim.DriveOff ]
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

/// The events that give foes the aims chosen for them. A foe never gets one that is not on its list, and one foe a fight
/// robs, the least of those who would: a chief sends a man, and fights on. Whoever is left out means to kill.
let given (world: World) (wanted: (CharacterId * FoeAim) list) =
    let allowed =
        wanted
        |> List.map (fun (foe, aim) ->
            // One who still has a hero's gold from an earlier fight has what they came for.
            let sated = aim = FoeAim.Rob && world.Stolen.ContainsKey foe
            foe, (if not sated && mayWant world.Characters[foe] |> List.contains aim then aim else FoeAim.Kill))

    let robber =
        match allowed |> List.filter (snd >> _.IsRob) |> List.map fst with
        | [] -> None
        | foes -> Some(foes |> List.minBy (Xp.foeXp world))

    [ for foe, aim in allowed -> FoeAimed(foe, (if aim.IsRob && Some foe <> robber then FoeAim.Kill else aim)) ]

let of' (world: World) (foe: CharacterId) = world.FoeAims.TryFind foe

// ---------- drive off ----------

/// Whether an order does more than leave: a hero's own act, or a feature that strikes.
let private isAct (order: PlannedAction) =
    Leaving.takesAction order
    || usableOf order.Kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// Whether this foe holds its blow this round: it wants the party gone, and the party goes and does nothing else.
let holdsBlow (world: World) (fight: Combat) (orders: PlannedAction list) (foe: CharacterId) =
    let own = orders |> List.filter (fun order -> List.contains order.Actor world.Party)

    match of' world foe with
    | Some FoeAim.DriveOff -> (fleeing world fight orders).IsOk && not (List.exists isAct own)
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
            | CombatantLeft(who, LeftHow.Fled) when who = foe -> Some LeftHow.Fled
            | _ -> None)

/// The foe who says a line on this page, if any: one who can talk, is still in the fight and has a hero to say it to, the
/// chief first. A foe speaks once as the fight begins (on the next page, if no line came of it: `lines` counts those told), and
/// once when its aim changes something: the robber who has just taken the purse, or a foe who lets the party go. With no line
/// told yet and nobody left to say one, a foe who gives up or runs in this round says it. `before`: the
/// round's start, with the aims; `after`: its end.
let speaker
    (before: World)
    (after: World)
    (fight: Combat)
    (orders: PlannedAction list)
    (events: Event list)
    (lines: int)
    =
    /// Those who can say a line now, the chief first.
    let speakers foes =
        foes
        |> List.filter (fun foe -> foe.Life = Alive && Sheet.canAct foe && Srd.talks foe.StatBlock)
        |> List.sortByDescending (fun foe -> Xp.foeXp after foe.Id)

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

    let robber =
        events
        |> List.tryPick (function
            | PurseTaken(robber, _, _) -> Some robber
            | _ -> None)

    let lets = able |> List.filter (fun foe -> holdsBlow before fight orders foe.Id)

    if before.FoeAims.IsEmpty || not isHeard || lines >= mostLines then
        None
    else
        match robber, lets with
        | Some robber, _ -> able |> List.tryFind (fun foe -> foe.Id = robber)
        | None, foe :: _ -> Some foe
        | None, [] -> if lines = 0 then List.tryHead (able @ quitting) else None

// ---------- rob ----------

/// The way out a robber takes: one the players can see, so that the party can go after them.
let private wayOut (world: World) (foe: Character) =
    if Sheet.held foe then
        None
    else
        Commands.exits world
        |> List.tryFind (fun exit -> not (exit.Tags.Contains "locked"))
        |> Option.map _.To

/// Whether this foe, with this aim, can still go: up, hostile, able, and with a way out.
let private canGo aim (world: World) (fight: Combat) (foe: CharacterId) =
    match world.Characters.TryFind foe with
    | Some robber when
        of' world foe = Some aim
        && standingOn world fight FoeSide |> List.exists (fun one -> one.Id = foe)
        && Sheet.canAct robber
        ->
        wayOut world robber
    | _ -> None

/// It goes badly for the robber: hurt to half or worse. Until then they fight for more than one purse.
let private isPressed (foe: Character) = foe.Hp.Current * 2 <= foe.Hp.Max

/// The one robber who goes for a fallen hero this round, that hero, and the gold they have. Somebody else must be up: when
/// all have fallen, what the foes do is `Aftermath`'s. None for an empty purse: the foe fights on.
let robbery (world: World) (fight: Combat) =
    if (standingOn world fight PartySide).IsEmpty then
        None
    else
        let robber =
            standingOn world fight FoeSide
            |> List.filter (fun foe -> foe.Zone <> Some Far)
            |> List.tryFind (fun foe ->
                isPressed world.Characters[foe.Id] && (canGo FoeAim.Rob world fight foe.Id).IsSome)

        let fallen =
            World.heroes world
            |> List.tryFind (fun hero -> hero.Life = Down && hero.Location = world.PartyLocation && hero.Purse > 0)

        Option.map2 (fun (robber: Combatant) (hero: Character) -> robber.Id, hero.Id, hero.Purse) robber fallen

/// The order of the robber who goes for the fallen: their turn, instead of a blow. It says the try only: a hero who acts
/// later in the round may still stop them (`settled`).
let robberyOrder (world: World) (fight: Combat) : PlannedAction option =
    robbery world fight
    |> Option.map (fun (robber, hero, _) ->
        let name id = world.Characters[id].Name

        { Actor = robber
          Intent = $"{name robber} goes for the purse of the fallen {name hero}"
          Kind = NoRoll "goes for the purse" })

/// The order of a robber who has the gold: the turn after, they run. With no way out they fight on.
let runOrder (world: World) (fight: Combat) (foe: CharacterId) : PlannedAction option =
    canGo FoeAim.GetAway world fight foe
    |> Option.map (fun _ ->
        { Actor = foe
          Intent = $"{world.Characters[foe].Name} makes for the way out with the gold"
          Kind = NoRoll "makes for the way out" })

/// The end of a round that began as `before` and stands as `after`. A robber who went for the fallen has the gold, if they
/// can still go and the hero still lies there with it. One who had it as the round began, and can still go, is away: so the
/// party has had a whole round to stop them.
let settled (before: World) (after: World) =
    match before.Combat, after.Combat with
    | Some was, Some fight ->
        [ match robbery before was with
          | Some(robber, hero, gold) when
              (canGo FoeAim.Rob after fight robber).IsSome
              && after.Characters[hero].Life <> Alive
              && after.Characters[hero].Purse >= gold
              ->
              PurseTaken(robber, hero, gold)
          | _ -> ()

          for foe in standingOn before was FoeSide do
              match canGo FoeAim.GetAway before was foe.Id, canGo FoeAim.GetAway after fight foe.Id with
              | Some _, Some way ->
                  CombatantLeft(foe.Id, LeftHow.Robbed)
                  CharacterMoved(foe.Id, way)
              | _ -> () ]
    | _ -> []

/// The answer's own coin orders for gold that a robber took (#399), dropped and counted, never rejected: code moves it, as it
/// is taken and as it comes back. Only the same sum, in either direction, to or from a robber of this fight or a party member.
let dropPurse (fight: Combat) (world: World) (ops: Op list) =
    let taken =
        world.Stolen |> Map.filter (fun robber _ -> fight.Order |> List.exists (fun one -> one.Id = robber))

    ops
    |> List.partition (function
        | ChangeGold(who, gold) ->
            taken
            |> Map.exists (fun robber (_, sum) -> abs gold = sum && (who = robber || List.contains who world.Party))
            |> not
        | _ -> true)

/// The gold that the party has back as a fight ends: from each robber who is here and beaten, to its owner, or to another
/// hero when the owner is dead or gone. `world`: a party member still stands.
let returned (world: World) =
    let heroes = World.heroes world |> List.filter (fun hero -> hero.Life <> Dead)

    [ for KeyValue(robber, (owner, gold)) in world.Stolen do
          match world.Characters.TryFind robber with
          | Some foe when foe.Location = world.PartyLocation && (foe.Life <> Alive || foe.Attitude <> Hostile) ->
              let hero = heroes |> List.tryFind (fun hero -> hero.Id = owner) |> Option.orElse (List.tryHead heroes)

              match hero with
              | Some hero when min gold foe.Purse > 0 -> PurseReturned(robber, hero.Id, min gold foe.Purse)
              | _ -> ()
          | _ -> () ]
