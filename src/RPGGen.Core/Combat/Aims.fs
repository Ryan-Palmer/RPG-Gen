/// What a foe's aim changes in a fight (#399, docs/design/foe-aims.md section 3). A foe with no aim, or one that means to
/// kill, fights as `FoeAi` has it.
module RPGGen.Core.Aims

open RPGGen.Core.CombatOrders

/// The creatures who live by robbing: nobody else is offered that aim.
let private robbers = set [ "bandit"; "bandit-captain"; "pirate"; "goblin-warrior"; "goblin-boss" ]

/// What this foe may want, by what it is: the closed list its aim is chosen from. `loot`: what robbers take.
let mayWant (loot: Loot) (foe: Character) =
    if Srd.temperament foe.StatBlock = Srd.Pack then
        [ FoeAim.Feed ]
    else
        [ if foe.StatBlock |> Option.exists robbers.Contains then
              FoeAim.Rob loot
          FoeAim.DriveOff
          FoeAim.Guard
          FoeAim.Kill ]

/// The events that give foes the aims chosen for them. A foe never gets one that is not on its list, and one foe a fight
/// robs, the least of those who would: a chief sends a man, and fights on. Whoever is left out means to kill.
let given (world: World) (wanted: (CharacterId * FoeAim) list) =
    let allowed =
        wanted
        |> List.map (fun (foe, aim) ->
            let loot =
                match aim with
                | FoeAim.Rob loot -> loot
                | _ -> Loot.Spare

            foe, (if mayWant loot world.Characters[foe] |> List.contains aim then aim else FoeAim.Kill))

    let robber =
        match allowed |> List.filter (snd >> _.IsRob) |> List.map fst with
        | [] -> None
        | foes -> Some(foes |> List.minBy (Xp.foeXp world))

    [ for foe, aim in allowed -> FoeAimed(foe, (if aim.IsRob && Some foe <> robber then FoeAim.Kill else aim)) ]

let of' (world: World) (foe: CharacterId) = world.FoeAims.TryFind foe

// ---------- guard, drive off ----------

/// Whether an order does more than leave: a hero's own act, or a feature that strikes.
let private isAct (order: PlannedAction) =
    Leaving.takesAction order
    || usableOf order.Kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// Whether this foe holds its blow this round: it wants the party gone, and the party goes and does nothing else.
let holdsBlow (world: World) (fight: Combat) (orders: PlannedAction list) (foe: CharacterId) =
    let own = orders |> List.filter (fun order -> List.contains order.Actor world.Party)

    match of' world foe with
    | Some FoeAim.DriveOff
    | Some FoeAim.Guard -> (fleeing world fight orders).IsOk && not (List.exists isAct own)
    | _ -> false

// ---------- rob ----------

/// What a robber takes in one go.
type Taken =
    | Thing of Item
    | Gold of int

/// The way out a robber takes: one the players can see, so that the party can go after them.
let private wayOut (world: World) (foe: Character) =
    if Sheet.held foe then
        None
    else
        Commands.exits world
        |> List.tryFind (fun exit -> not (exit.Tags.Contains "locked"))
        |> Option.map _.To

/// What this fallen hero has that a robber would take, by what robbers take.
let lootOf (loot: Loot) (world: World) (hero: Character) =
    let held = World.itemsHeldBy hero.Id world |> List.filter (Aftermath.mayTake world)

    match loot with
    | Loot.Weapon ->
        held
        |> List.filter _.Kind.IsWeapon
        |> List.sortBy (fun item -> not (hero.Equipped.Contains item.Id))
        |> List.tryHead
        |> Option.map Thing
    | Loot.Spare when hero.Purse > 0 -> Some(Gold hero.Purse)
    | Loot.Spare ->
        held
        |> List.filter (fun item -> (item.Kind.IsGear || item.Kind.IsTreasure) && not (hero.Equipped.Contains item.Id))
        |> List.sortBy (fun item -> not item.Kind.IsTreasure)
        |> List.tryHead
        |> Option.map Thing

/// Whether this foe is a robber who can still go: up, hostile, able, and with a way out.
let private robs (world: World) (fight: Combat) (foe: CharacterId) =
    match of' world foe, world.Characters.TryFind foe with
    | Some(FoeAim.Rob loot), Some robber when
        standingOn world fight FoeSide |> List.exists (fun one -> one.Id = foe) && Sheet.canAct robber
        ->
        wayOut world robber |> Option.map (fun way -> loot, way)
    | _ -> None

/// The one robber who goes for a fallen hero this round, that hero, and what they would take. Somebody else must be up:
/// when all have fallen, what the foes do is `Aftermath`'s.
let robbery (world: World) (fight: Combat) =
    if (standingOn world fight PartySide).IsEmpty then
        None
    else
        let robber =
            standingOn world fight FoeSide
            |> List.filter (fun foe -> foe.Zone <> Some Far)
            |> List.tryPick (fun foe -> robs world fight foe.Id |> Option.map (fun (loot, _) -> foe.Id, loot))

        robber
        |> Option.bind (fun (robber, loot) ->
            World.heroes world
            |> List.filter (fun hero -> hero.Life = Down && hero.Location = world.PartyLocation)
            |> List.tryPick (fun hero -> lootOf loot world hero |> Option.map (fun taken -> robber, hero.Id, taken)))

/// The order of the robber who goes for the fallen: their turn, instead of a blow.
let robberyOrder (world: World) (fight: Combat) : PlannedAction option =
    robbery world fight
    |> Option.map (fun (robber, hero, taken) ->
        let what =
            match taken with
            | Thing item -> $"the {item.Name}"
            | Gold _ -> "the gold"

        let name id = world.Characters[id].Name

        { Actor = robber
          Intent = $"{name robber} takes {what} from the fallen {name hero}"
          Kind = NoRoll "takes what they came for" })

/// The end of a round that began as `before` and stands as `after`: the robber has the thing, if they are still able to take
/// it and the hero still lies there, and leaves with it. The others fight on.
let robbed (before: World) (after: World) =
    match before.Combat |> Option.bind (robbery before), after.Combat with
    | Some(robber, hero, taken), Some fight ->
        let lies = after.Characters[hero].Life <> Alive

        let still =
            match taken with
            | Thing item -> after.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder = HeldBy hero)
            | Gold gold -> after.Characters[hero].Purse >= gold

        match robs after fight robber with
        | Some(_, way) when lies && still ->
            [ match taken with
              | Thing item ->
                  if after.Characters[hero].Equipped.Contains item.Id then
                      Unequipped(hero, item.Id)

                  ItemTransferred(item.Id, HeldBy robber)
              | Gold gold ->
                  GoldChanged(hero, -gold)
                  GoldChanged(robber, gold)

              CombatantLeft(robber, LeftHow.Robbed)
              CharacterMoved(robber, way) ]
        | _ -> []
    | _ -> []
