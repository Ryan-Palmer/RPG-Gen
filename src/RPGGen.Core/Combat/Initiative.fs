/// Initiative (docs/combat-rounds.md §4, §7): the dice streams, the rolls, and the order a fight starts in.
module RPGGen.Core.Initiative

/// One stream per combatant per page: a combatant's rolls depend only on its own draws, so a second d20 for
/// Disadvantage, or a turn lost to going Down, moves nobody else's dice.
let private streamKey (id: CharacterId) = "combatant:" + Id.character id

/// Every combatant's stream for one round page, each built once (a stream re-created per turn would restart).
/// An id outside the order gets a fresh stream; the runner never draws for one.
let streams (storySeed: uint64) (page: int) (combat: Combat) : CharacterId -> Rng =
    let built =
        combat.Order
        |> List.map (fun combatant -> combatant.Id, Rng.forKey storySeed page (streamKey combatant.Id))
        |> Map.ofList

    fun id -> built.TryFind id |> Option.defaultWith (fun () -> Rng.forKey storySeed page (streamKey id))

// ---------- initiative (§4) ----------

/// SRD 5.2.1: Incapacitated (and the conditions that bring it) gives Disadvantage on the Initiative roll, Invisible
/// Advantage (#360).
let private readiness (character: Character) =
    [ if not (Sheet.canAct character) then
          Disadvantage
      if character.Conditions.ContainsKey Invisible then
          Advantage ]

/// The key of an entrant's initiative roll group: each party member alone; foes of one stat block together (the
/// SRD option for a group of identical creatures), but one whose condition changes its roll alone; any other foe alone.
let private rollGroup (world: World) (entrant: Entrant) =
    let character = world.Characters.TryFind entrant.Id

    match entrant.Side, character |> Option.bind _.StatBlock with
    | FoeSide, Some block when character |> Option.forall (readiness >> List.isEmpty) -> "block:" + block
    | _ -> "id:" + Id.character entrant.Id

/// The initiative stream of one roll group. Each group draws from its own, so adding a foe, or surprise's second
/// d20, changes only that group's roll (the design's single stream drawn in id order could not promise that).
let initiativeKey (group: string) = "initiative:" + group

let private dexScore (world: World) (id: CharacterId) =
    world.Characters.TryFind id |> Option.map _.Abilities.Dex |> Option.defaultValue 0

/// Initiative order, highest first. Ties: higher Dexterity score, then party before foes, then id (ordinal), so
/// replays stay fixed (the SRD leaves ties to the table).
let sortOrder (world: World) (order: Combatant list) =
    order
    |> List.sortBy (fun combatant ->
        -combatant.Initiative,
        -(dexScore world combatant.Id),
        (if combatant.Side = PartySide then 0 else 1),
        Id.character combatant.Id)

/// Roll initiative for the entrants (a Dexterity check, so the roller's conditions and armour count), one roll per
/// group (`rollGroup`) from the group's own stream (`rngFor` takes its key). The surprised party rolls with
/// Disadvantage (SRD 5.2.1: no surprise round); a member who got ready (#322) rolls with Advantage, and the two cancel.
/// Entrants who do not exist are left out. Returns the order and the
/// rolls, both highest first.
let rollInitiative
    (rngFor: string -> Rng)
    (world: World)
    (partySurprised: bool)
    (ready: Set<CharacterId>)
    (entrants: Entrant list)
    =
    let groups =
        entrants
        |> List.distinctBy _.Id
        |> List.filter (fun entrant -> world.Characters.ContainsKey entrant.Id)
        |> List.groupBy (rollGroup world)
        |> List.sortBy fst

    let rolled =
        groups
        |> List.map (fun (group, members) ->
            let members = members |> List.sortBy (fun entrant -> Id.character entrant.Id)
            let leader = members.Head
            let surprised = if partySurprised && leader.Side = PartySide then [ Disadvantage ] else []
            let prepared = if ready.Contains leader.Id then [ Advantage ] else []
            let asked = Rules.combine (surprised @ prepared @ readiness world.Characters[leader.Id])

            let roll =
                Checks.test
                    (rngFor (initiativeKey group))
                    world
                    world.Characters[leader.Id]
                    (AbilityCheck Dexterity)
                    asked

            members, roll)

    let order =
        rolled
        |> List.collect (fun (members, roll) ->
            members
            |> List.map (fun entrant ->
                { Id = entrant.Id
                  Side = entrant.Side
                  Initiative = roll.Total
                  Zone = entrant.Zone }))
        |> sortOrder world

    let position id = order |> List.findIndex (fun combatant -> combatant.Id = id)

    let rolls =
        rolled
        |> List.sortBy (fun (members, _) -> members |> List.map (fun entrant -> position entrant.Id) |> List.min)
        |> List.map (fun (members, roll) -> Initiative(members |> List.map _.Id, roll, roll.Total))

    order, rolls

/// The party members who fight: present and not dead (the downed are in the order; they make death saves).
let partyEntrants (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun character -> character.Location = world.PartyLocation && character.Life <> Dead)
    |> List.map (fun character ->
        { Id = character.Id
          Side = PartySide
          Zone = None })

/// A fight begins: initiative rolled for the party (`ready`: the members who got ready for it) and the given foes.
/// Round 1 is the page that plays it.
let start
    (storySeed: uint64)
    (page: int)
    (world: World)
    (partySurprised: bool)
    (ready: Set<CharacterId>)
    (foes: (CharacterId * Zone) list)
    =
    let entrants =
        partyEntrants world
        @ (foes
           |> List.map (fun (id, zone) ->
               { Id = id
                 Side = FoeSide
                 Zone = Some zone }))

    let order, rolls = rollInitiative (Rng.forKey storySeed page) world partySurprised ready entrants

    FightBegan
        { Round = 1
          Order = order
          Timers = []
          StartedOnPage = page
          Fled = None },
    rolls

/// What the party's features do as initiative is rolled (#190): a Monk 2's Uncanny Metabolism
/// (`UseFeature.uncannyMetabolism`) regains spent Focus and heals, once per Long Rest. Each member draws from its own
/// stream, so nobody else's dice move. `world` is the world before the fight began.
let atInitiative (storySeed: uint64) (page: int) (world: World) =
    partyEntrants world
    |> List.collect (fun entrant ->
        let rng = Rng.forKey storySeed page ("uncanny-metabolism:" + Id.character entrant.Id)
        UseFeature.uncannyMetabolism rng world entrant.Id)

/// A newcomer joins a running fight with its own roll (Evolve places it after everyone with the same or a higher
/// total). None if it is already in the order or does not exist.
let join (storySeed: uint64) (page: int) (world: World) (combat: Combat) (entrant: Entrant) =
    if combat.Order |> List.exists (fun combatant -> combatant.Id = entrant.Id) then
        None
    else
        match rollInitiative (Rng.forKey storySeed page) world false Set.empty [ entrant ] with
        | [ joiner ], [ roll ] -> Some(CombatantJoined joiner, roll)
        | _ -> None
