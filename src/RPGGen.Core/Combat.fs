namespace RPGGen.Core

// The pure round runner (docs/combat-rounds.md §4-§8, #96): initiative, default orders, and one round's turns in
// initiative order. Nothing in the Engine calls it yet (ticket 5a wires it into the turn pipeline). Orders are
// stored actions (`PlannedAction`); a Dodge is `ActionKind.Dodge`, hidden from the model's exploration schema (#98).
// Foes act with `Attack(target, None)`, which uses their first stat-block line, until `Strike` arrives. Code picks the
// foes' targets and their morale by temperament (#100, `foeOrders`, `moraleWith`); no model call.

/// Someone entering a fight, before initiative is rolled.
type Entrant =
    { Id: CharacterId
      Side: Side
      Zone: Zone option } // None for party members

type RoundOutcome =
    {
        World: World // after the round's events
        Rolls: RollResult list // in initiative order
        Events: Event list
        /// Combatants whose order code changed during the round: a target that had fallen or was not on the other
        /// side was swapped, or a foe with nobody to fight dodged (counted later as `foefallbacks`).
        Fallbacks: CharacterId list
    }

/// One round page as played by code (#99): the fight started first on round 1, the defaults filled in, every turn
/// played. The Engine adds the Resolver's ops and `Combat.close` after it.
type RoundPlay =
    {
        /// The round this page plays.
        Round: int
        /// The fight as the round began (after FightBegan on round 1).
        Fight: Combat
        /// Every order played, the defaults included, in initiative order (the page's Actions).
        Orders: PlannedAction list
        /// Party members whose order came from code (the page's Defaulted).
        Defaulted: CharacterId list
        /// Foe turns whose order code changed (`RoundOutcome.Fallbacks` on the foe side; "foefallbacks").
        FoeFallbacks: int
        /// The round: initiative rolls first on round 1, then the turns; on round 1 the events start with the foes
        /// turning Hostile (if any were not), then FightBegan.
        Outcome: RoundOutcome
    }

[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Combat =

    // ---------- dice streams (§7) ----------

    /// One stream per combatant per page: a combatant's rolls depend only on its own draws, so a second d20 for
    /// Disadvantage, or a turn lost to going Down, moves nobody else's dice.
    let streamKey (id: CharacterId) = "combatant:" + Id.character id

    /// Every combatant's stream for one round page, each built once (a stream re-created per turn would restart).
    /// An id outside the order gets a fresh stream; the runner never draws for one.
    let streams (storySeed: uint64) (page: int) (combat: Combat) : CharacterId -> Rng =
        let built =
            combat.Order
            |> List.map (fun combatant -> combatant.Id, Rng.forKey storySeed page (streamKey combatant.Id))
            |> Map.ofList

        fun id -> built.TryFind id |> Option.defaultWith (fun () -> Rng.forKey storySeed page (streamKey id))

    // ---------- initiative (§4) ----------

    /// The key of an entrant's initiative roll group: each party member alone; foes of one stat block together (the
    /// SRD option for a group of identical creatures); any other foe alone.
    let rollGroup (world: World) (entrant: Entrant) =
        match entrant.Side, world.Characters.TryFind entrant.Id |> Option.bind _.StatBlock with
        | FoeSide, Some block -> "block:" + block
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
    /// Disadvantage (SRD 5.2.1: no surprise round). Entrants who do not exist are left out. Returns the order and the
    /// rolls, both highest first.
    let rollInitiative (rngFor: string -> Rng) (world: World) (partySurprised: bool) (entrants: Entrant list) =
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
                let asked = if partySurprised && leader.Side = PartySide then Disadvantage else Normal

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

    /// A fight begins: initiative rolled for the party and the given foes. Round 1 is the page that plays it.
    let start (storySeed: uint64) (page: int) (world: World) (partySurprised: bool) (foes: (CharacterId * Zone) list) =
        let entrants =
            partyEntrants world
            @ (foes
               |> List.map (fun (id, zone) ->
                   { Id = id
                     Side = FoeSide
                     Zone = Some zone }))

        let order, rolls = rollInitiative (Rng.forKey storySeed page) world partySurprised entrants

        FightBegan
            { Round = 1
              Order = order
              Timers = []
              StartedOnPage = page
              Fled = None },
        rolls

    /// What the party's features do as initiative is rolled (#190): a Monk 2's Uncanny Metabolism
    /// (`Decide.uncannyMetabolism`) regains spent Focus and heals, once per Long Rest. Each member draws from its own
    /// stream, so nobody else's dice move. `world` is the world before the fight began.
    let atInitiative (storySeed: uint64) (page: int) (world: World) =
        partyEntrants world
        |> List.collect (fun entrant ->
            let rng = Rng.forKey storySeed page ("uncanny-metabolism:" + Id.character entrant.Id)
            Decide.uncannyMetabolism rng world entrant.Id)

    /// A newcomer joins a running fight with its own roll (Evolve places it after everyone with the same or a higher
    /// total). None if it is already in the order or does not exist.
    let join (storySeed: uint64) (page: int) (world: World) (combat: Combat) (entrant: Entrant) =
        if combat.Order |> List.exists (fun combatant -> combatant.Id = entrant.Id) then
            None
        else
            match rollInitiative (Rng.forKey storySeed page) world false [ entrant ] with
            | [ joiner ], [ roll ] -> Some(CombatantJoined joiner, roll)
            | _ -> None

    // ---------- who stands ----------

    let private standing (world: World) (id: CharacterId) =
        world.Characters.TryFind id
        |> Option.exists (fun character -> character.Life = Alive && character.Location = world.PartyLocation)

    let private combatantOf (combat: Combat) (id: CharacterId) =
        combat.Order |> List.tryFind (fun combatant -> combatant.Id = id)

    let private otherSide side =
        match side with
        | PartySide -> FoeSide
        | FoeSide -> PartySide

    /// Why a combatant that could act takes no turn: it is not here, or it is a foe that stopped being Hostile
    /// (yielded, §3.2: out of the fight, but still in the order, so it counts for the fight's XP).
    let private outOfFight (world: World) (combatant: Combatant) =
        match world.Characters.TryFind combatant.Id with
        | None -> Some "gone"
        | Some character when character.Location <> world.PartyLocation -> Some "gone"
        | Some character when combatant.Side = FoeSide && character.Attitude <> Hostile -> Some "yielded"
        | Some _ -> None

    /// The standing combatants on one side, in initiative order (a foe that yielded is not one).
    let private standingOn (world: World) (combat: Combat) (side: Side) =
        combat.Order
        |> List.filter (fun combatant ->
            combatant.Side = side && standing world combatant.Id && (outOfFight world combatant).IsNone)

    // ---------- who the round's orders may name (§5, §6; Engine `Schema.Ids.forFight`) ----------

    /// The combatants on one side who can act this round, in initiative order: standing (alive and here) and able
    /// to act. The downed are left out: their turn is code's (a death save, #26).
    let actors (world: World) (combat: Combat) (side: Side) =
        standingOn world combat side
        |> List.filter (fun combatant -> world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct)
        |> List.map _.Id

    /// Whom an order from `side` may target: the standing combatants on the other side, in initiative order. For
    /// the foes' orders that leaves out downed party members (D2, as `foeTarget` does).
    let targets (world: World) (combat: Combat) (side: Side) = standingOn world combat (otherSide side) |> List.map _.Id

    /// Whom a spell may be aimed at (#119): everyone in the order who is here and not dead, on either side (the downed
    /// included, to be healed), in initiative order.
    let fighters (world: World) (combat: Combat) =
        combat.Order
        |> List.filter (fun combatant ->
            world.Characters.TryFind combatant.Id
            |> Option.exists (fun character -> character.Life <> Dead && character.Location = world.PartyLocation))
        |> List.map _.Id

    /// A foe's default target:the standing party member with the lowest current HP; ties go to the earlier in the
    /// initiative order (§6; the downed are left out while anyone stands, as D2 proposes).
    let foeTarget (world: World) (combat: Combat) =
        standingOn world combat PartySide
        |> List.mapi (fun position combatant -> (world.Characters[combatant.Id].Hp.Current, position), combatant.Id)
        |> List.sortBy fst
        |> List.tryHead
        |> Option.map snd

    /// A party member's new target when theirs fell earlier in the round: a standing foe, Close ones first, then in
    /// initiative order.
    let private partyRetarget (world: World) (combat: Combat) =
        standingOn world combat FoeSide
        |> List.sortBy (fun combatant -> if combatant.Zone = Some Close then 0 else 1)
        |> List.tryHead
        |> Option.map _.Id

    // ---------- default orders (§5, §6) ----------

    /// The party member a foe with no order attacks (#118): attacks are spread, so the standing member fewest foes
    /// already go for this round (`assigned`); ties go to whoever attacked this foe last round (the nearest threat),
    /// then to the foe's own last target, then to the lowest current HP, then to the earlier in the initiative order.
    let private spreadTarget
        (world: World)
        (combat: Combat)
        (lastRound: PlannedAction list)
        (assigned: Map<CharacterId, int>)
        (foe: CharacterId)
        =
        let attacked attacker target =
            lastRound
            |> List.exists (fun action ->
                action.Actor = attacker
                && (match action.Kind with
                    | Attack(id, _) -> id = target
                    | _ -> false))

        standingOn world combat PartySide
        |> List.mapi (fun position combatant ->
            let id = combatant.Id

            (assigned.TryFind id |> Option.defaultValue 0,
             (if attacked id foe then 0 else 1),
             (if attacked foe id then 0 else 1),
             world.Characters[id].Hp.Current,
             position),
            id)
        |> List.sortBy fst
        |> List.tryHead
        |> Option.map snd

    /// Fill in an order for every combatant who can act and has none. A party member repeats last round's attack
    /// (same target and weapon) if that target still stands, else Dodges (D1, Ryan's call). A foe attacks a standing
    /// party member with its first line, spread across the party (`spreadTarget`, counting the foes' given orders
    /// too), else Dodges. Those who cannot act get
    /// nothing (their turn is Skipped). Returns the orders (given first, then the defaults in initiative order) and
    /// who was defaulted, party and foes alike (a page's `Defaulted` keeps the party members).
    let withDefaults (world: World) (combat: Combat) (lastRound: PlannedAction list) (orders: PlannedAction list) =
        // A Bonus Action feature is not the member's action (#27): with no other order they still get the default.
        let ordered =
            orders
            |> List.filter (fun order -> not (isBonusFeature order.Kind))
            |> List.map _.Actor
            |> Set.ofList

        let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

        let needing =
            combat.Order
            |> List.filter (fun combatant ->
                not (ordered.Contains combatant.Id)
                && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct
                && (outOfFight world combatant).IsNone)

        let isFoe id = combatantOf combat id |> Option.exists (fun combatant -> combatant.Side = FoeSide)

        let given =
            orders
            |> List.choose (fun order ->
                match order.Kind with
                | Attack(target, _) when isFoe order.Actor -> Some target
                | _ -> None)
            |> List.countBy id
            |> Map.ofList

        let _, foeTargets =
            needing
            |> List.filter (fun combatant -> combatant.Side = FoeSide)
            |> List.fold
                (fun (assigned: Map<CharacterId, int>, picks: Map<CharacterId, CharacterId>) foe ->
                    match spreadTarget world combat lastRound assigned foe.Id with
                    | Some target ->
                        assigned.Add(target, (assigned.TryFind target |> Option.defaultValue 0) + 1),
                        picks.Add(foe.Id, target)
                    | None -> assigned, picks)
                (given, Map.empty)

        let defaults =
            needing
            |> List.map (fun combatant ->
                let act =
                    (match combatant.Side with
                     | PartySide ->
                         lastRound
                         |> List.tryPick (fun action ->
                             match action.Kind with
                             | Attack(target, weapon) when action.Actor = combatant.Id -> Some(target, weapon)
                             | _ -> None)
                         |> Option.filter (fun (target, _) ->
                             combatantOf combat target
                             |> Option.exists (fun foe -> foe.Side = FoeSide && (outOfFight world foe).IsNone)
                             && standing world target)
                         |> Option.map (fun (target, weapon) ->
                             $"{name combatant.Id} keeps attacking {name target}", Attack(target, weapon))
                     | FoeSide ->
                         foeTargets.TryFind combatant.Id
                         |> Option.map (fun target ->
                             $"{name combatant.Id} attacks {name target}", Attack(target, None)))
                    |> Option.defaultValue ($"{name combatant.Id} keeps on guard", Dodge "no order given")

                ({ Actor = combatant.Id
                   Intent = fst act
                   Kind = snd act }
                : PlannedAction))

        orders @ defaults, defaults |> List.map _.Actor

    // ---------- foe AI (#100) ----------

    /// How a combatant fights: its stat block's temperament (`Srd.temperament`; Disciplined without one).
    let temperamentOf (world: World) (id: CharacterId) =
        world.Characters.TryFind id |> Option.bind _.StatBlock |> Srd.temperament

    /// The downed party members here a Cruel foe may strike (#107: "clever or cruel foes may attack the fallen"), in
    /// initiative order; none once nobody stands (the fight is over then).
    let private fallen (world: World) (combat: Combat) =
        if standingOn world combat PartySide |> List.isEmpty then
            []
        else
            combat.Order
            |> List.filter (fun combatant ->
                combatant.Side = PartySide
                && world.Characters.TryFind combatant.Id
                   |> Option.exists (fun character ->
                       character.Life = Down && character.Location = world.PartyLocation))

    /// The foes' orders this round, chosen by code (#100), for every foe who can act and has no order: a weighted,
    /// seeded pick among the party members it could strike (`Tactics.target`, by its temperament), drawn from the
    /// foe's own stream (`streamOf`, the instance the round then plays with) and only when there is a real choice. The
    /// foes choose in initiative order. A Pack foe follows the first of its stat block to choose this round (one draw
    /// for the pack). A foe with nobody to strike gets nothing here (`withDefaults` makes it dodge). Orders already
    /// given count toward the spread.
    let foeOrders
        (streamOf: CharacterId -> Rng)
        (world: World)
        (combat: Combat)
        (lastRound: PlannedAction list)
        (orders: PlannedAction list)
        =
        let ordered = orders |> List.map _.Actor |> Set.ofList
        let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

        let struck attacker target =
            lastRound
            |> List.exists (fun action ->
                action.Actor = attacker
                && (match action.Kind with
                    | Attack(id, _) -> id = target
                    | _ -> false))

        let given =
            orders
            |> List.choose (fun order ->
                match order.Kind with
                | Attack(target, _) when
                    combatantOf combat order.Actor |> Option.exists (fun combatant -> combatant.Side = FoeSide)
                    ->
                    Some target
                | _ -> None)
            |> List.countBy id
            |> Map.ofList

        let standingMembers = standingOn world combat PartySide

        let weakest =
            standingMembers
            |> List.mapi (fun position combatant -> (world.Characters[combatant.Id].Hp.Current, position), combatant.Id)
            |> List.sortBy fst
            |> List.tryHead
            |> Option.map snd

        let downed = fallen world combat

        let choosing =
            combat.Order
            |> List.filter (fun combatant ->
                combatant.Side = FoeSide
                && not (ordered.Contains combatant.Id)
                && standing world combatant.Id
                && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct
                && (outOfFight world combatant).IsNone)

        let _, _, picked =
            choosing
            |> List.fold
                (fun (assigned: Map<CharacterId, int>, packs: Map<string, CharacterId>, picked) foe ->
                    let temperament = temperamentOf world foe.Id
                    let block = world.Characters[foe.Id].StatBlock |> Option.defaultValue ""
                    let spread = spreadTarget world combat lastRound assigned foe.Id

                    let candidates =
                        (standingMembers
                         |> List.map (fun partyMember ->
                             { Id = partyMember.Id
                               Down = false
                               Weakest = Some partyMember.Id = weakest
                               StruckMe = struck partyMember.Id foe.Id
                               Spread = Some partyMember.Id = spread }))
                        @ (if temperament = Srd.Cruel then
                               downed
                               |> List.map (fun partyMember ->
                                   { Id = partyMember.Id
                                     Down = true
                                     Weakest = false
                                     StruckMe = struck partyMember.Id foe.Id
                                     Spread = false })
                           else
                               [])

                    let followed =
                        match temperament with
                        | Srd.Pack ->
                            packs.TryFind block
                            |> Option.filter (fun target -> candidates |> List.exists (fun one -> one.Id = target))
                        | _ -> None

                    let choice =
                        followed
                        |> Option.orElseWith (fun () -> Tactics.target (streamOf foe.Id) temperament candidates)

                    match choice with
                    | None -> assigned, packs, picked
                    | Some target ->
                        let onTheFallen = downed |> List.exists (fun partyMember -> partyMember.Id = target)

                        let intent =
                            if onTheFallen then
                                $"{name foe.Id} strikes at the fallen {name target}"
                            else
                                $"{name foe.Id} attacks {name target}"

                        let order: PlannedAction =
                            { Actor = foe.Id
                              Intent = intent
                              Kind = Attack(target, None) }

                        assigned.Add(target, (assigned.TryFind target |> Option.defaultValue 0) + 1),
                        (if temperament = Srd.Pack && not (packs.ContainsKey block) then
                             packs.Add(block, target)
                         else
                             packs),
                        picked @ [ order ])
                (given, Map.empty, [])

        picked

    /// The foe in the fight with the most stat-block XP, if one has strictly more than every other (a bandit captain
    /// among bandits); None with one foe, or with a tie at the top.
    let leader (world: World) (combat: Combat) =
        let xp id =
            world.Characters.TryFind id
            |> Option.bind _.StatBlock
            |> Option.bind Srd.tryStatBlock
            |> Option.map _.Xp
            |> Option.defaultValue 0

        match
            combat.Order
            |> List.filter (fun combatant -> combatant.Side = FoeSide)
            |> List.map (fun combatant -> xp combatant.Id, combatant.Id)
            |> List.sortByDescending fst
        with
        | (top, id) :: (next, _) :: _ when top > next -> Some id
        | _ -> None

    /// Morale at the round's end (#100), from the world the round began with (`before`) and ended with (`after`): each
    /// foe still standing, Hostile and able to act whose temperament says so (`Tactics.checksMorale`) makes a DC 10
    /// Wisdom save from its own stream when it dropped to half its HP or fewer this round, or when its leader (`leader`)
    /// fell this round. Each trigger happens once, so a foe that holds is not asked again next round. On a failure:
    /// a fleeing foe leaves the fight and the place (`CombatantLeft Fled`, then `CharacterMoved` through the first
    /// unlocked way out, hidden ones included: the foes know their ground); a yielding one turns Indifferent (out of
    /// the fight but in the order, so it counts for the fight's XP, as #101). Returns the saves and the events, in
    /// initiative order. Nothing once the fight has ended this round (the party fled or yielded), and nothing when no
    /// party member stands (#159: the foes have won; `close` ends it PartyFell and stabilises the dying).
    /// `moraleWith` the story's difficulty (#154): it sets the share of HP that bloodies (`Tactics.bloodiedAt`).
    let moraleWith (difficulty: StoryDifficulty option) (streamOf: CharacterId -> Rng) (before: World) (after: World) =
        let share = Tactics.bloodiedAt difficulty

        match before.Combat, after.Combat with
        | Some fight, Some current when not (standingOn after current PartySide).IsEmpty ->
            let boss = leader before fight

            let leaderFell =
                boss
                |> Option.exists (fun id ->
                    standing before id
                    && after.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive))

            let wayOut (world: World) =
                world.Locations.TryFind world.PartyLocation
                |> Option.bind (fun location ->
                    location.Exits |> List.tryFind (fun exit -> not (exit.Tags.Contains "locked")))
                |> Option.map _.To

            // The fallen leader is not standing, so it never checks.
            fight.Order
            |> List.filter (fun combatant -> combatant.Side = FoeSide)
            |> List.fold
                (fun (world: World, rolls, events) combatant ->
                    let bloodied =
                        match before.Characters.TryFind combatant.Id, world.Characters.TryFind combatant.Id with
                        | Some was, Some now -> Tactics.crossed share now.Hp.Max was.Hp.Current now.Hp.Current
                        | _ -> false

                    let temperament = temperamentOf world combatant.Id
                    let current = world.Combat |> Option.defaultValue fight

                    match world.Characters.TryFind combatant.Id, combatantOf current combatant.Id with
                    | Some foe, Some now when
                        standing world foe.Id
                        && foe.Attitude = Hostile
                        && Sheet.canAct foe
                        && Tactics.checksMorale temperament bloodied leaderFell
                        ->
                        let rng = streamOf foe.Id
                        let save = Checks.checkDc rng world foe (SavingThrow Wisdom) Tactics.moraleDc Normal

                        let broke =
                            match save with
                            | Checked(_, _, _, _, false) ->
                                match Tactics.broken rng temperament (now.Zone = Some Close) (wayOut world) with
                                | Flees toward ->
                                    [ CombatantLeft(foe.Id, LeftHow.Fled); CharacterMoved(foe.Id, toward) ]
                                | Yields -> [ AttitudeChanged(foe.Id, Indifferent) ]
                                | FightsOn -> []
                            | _ -> []

                        Evolve.fold world broke, rolls @ [ save ], events @ broke
                    | _ -> world, rolls, events)
                (after, [], [])
            |> fun (_, rolls, events) -> rolls, events
        | _ -> [], []

    // ---------- the round (§6-§8) ----------

    /// Why a combatant cannot take its turn.
    let private lostTurn (character: Character) =
        match character.Life with
        | Dead -> "dead"
        | Down -> "down"
        | Alive ->
            [ Incapacitated; Paralyzed; Petrified; Stunned; Unconscious ]
            |> List.tryFind character.Conditions.ContainsKey
            |> Option.map (fun condition -> (string condition).ToLowerInvariant())
            |> Option.defaultValue "cannot act"

    type private State =
        {
            Outcome: RoundOutcome
            /// Who is dodging now: from its own turn (an order, or a foe left with nobody to fight) to the start of its
            /// next, so a Dodge from last round lasts until the dodger's turn this round.
            Dodgers: Set<CharacterId>
            /// Who stood up from Prone at the start of their turn this round (#87): half their movement is spent.
            Stood: Set<CharacterId>
            /// The rulings' focused questions' answers for this round's orders (#181).
            Answers: RulingAnswers
        }

    let private add (state: State) roll events =
        { state with
            Outcome =
                { state.Outcome with
                    World = Evolve.fold state.Outcome.World events
                    Rolls = state.Outcome.Rolls @ [ roll ]
                    Events = state.Outcome.Events @ events } }

    let private fallback (state: State) (id: CharacterId) =
        { state with
            Outcome =
                { state.Outcome with
                    Fallbacks = state.Outcome.Fallbacks @ [ id ] } }

    let private currentCombat (state: State) (start: Combat) = state.Outcome.World.Combat |> Option.defaultValue start

    /// The foe's zone in an exchange between a party member and a foe (the party has none); Close for an NPC outside
    /// the order (no zone rules apply to it).
    let private zoneBetween (combat: Combat) (attacker: Combatant) (target: CharacterId) =
        (match attacker.Side with
         | FoeSide -> attacker.Zone
         | PartySide -> combatantOf combat target |> Option.bind _.Zone)
        |> Option.defaultValue Close

    let private foeOf (attacker: Combatant) (target: CharacterId) =
        match attacker.Side with
        | FoeSide -> attacker.Id
        | PartySide -> target

    /// The attack itself, once the target is settled: zones (melee moves in from Near; from Far the turn is spent
    /// closing to Near), then the roll with Disadvantage for a dodging target, a ranged attack at Far, or a ranged
    /// attack with a standing enemy Close.
    let private attackTarget
        (rng: Rng)
        (start: Combat)
        (state: State)
        (attacker: Combatant)
        (targetId: CharacterId)
        weapon
        =
        let world = state.Outcome.World
        let combat = currentCombat state start
        // The attacker as it stands now: an earlier turn this round may have moved it.
        let attacker = combatantOf combat attacker.Id |> Option.defaultValue attacker
        let actor = world.Characters[attacker.Id]
        let target = world.Characters[targetId]
        let line = Sheet.attackWith world actor weapon
        let zone = zoneBetween combat attacker targetId
        let foe = foeOf attacker targetId
        let inOrder = (combatantOf combat foe).IsSome

        let closeEnemy =
            match attacker.Side with
            | FoeSide -> zone = Close
            | PartySide -> standingOn world combat FoeSide |> List.exists (fun combatant -> combatant.Zone = Some Close)

        let dodging = state.Dodgers.Contains targetId && Sheet.canAct target

        let strike (state: State) moved sources =
            // The world once the attacker has moved in: Sneak Attack's "ally beside the target" reads the zone (#27).
            let world = Evolve.fold state.Outcome.World moved

            match
                Mechanics.strike rng world world.Characters[attacker.Id] world.Characters[targetId] weapon sources
            with
            | Error reason -> add state (Refused(attacker.Id, reason)) []
            | Ok(roll, events) -> add state roll (moved @ events)

        let sources =
            [ if dodging then
                  Disadvantage
              if line.Ranged && zone = Far then
                  Disadvantage
              if line.Ranged && closeEnemy then
                  Disadvantage ]

        match line.Ranged, zone with
        | false, Far when inOrder -> add state (Closed(attacker.Id, targetId, Near)) [ ZoneChanged(foe, Near) ]
        // Standing up spent half the movement (#87), so moving in from Near takes the rest of the turn: no strike.
        | false, Near when inOrder && state.Stood.Contains attacker.Id ->
            add state (Closed(attacker.Id, targetId, Close)) [ ZoneChanged(foe, Close) ]
        | false, Near when inOrder -> strike state [ ZoneChanged(foe, Close) ] sources
        | _ -> strike state [] sources

    let private attackTurn
        (rng: Rng)
        (start: Combat)
        (standingAtStart: Set<CharacterId>)
        (state: State)
        (attacker: Combatant)
        (actor: Character)
        (intent: string)
        (targetId: CharacterId)
        weapon
        =
        let world = state.Outcome.World
        let combat = currentCombat state start

        match attacker.Side with
        | FoeSide ->
            // A foe strikes only a standing combatant on the other side, or a Cruel one a downed member (#107);
            // otherwise code picks its target.
            let valid =
                combatantOf combat targetId |> Option.exists (fun target -> target.Side = PartySide)
                && (standing world targetId
                    || temperamentOf world attacker.Id = Srd.Cruel
                       && fallen world combat |> List.exists (fun partyMember -> partyMember.Id = targetId))

            if valid then
                attackTarget rng start state attacker targetId weapon
            else
                match foeTarget world combat with
                | Some other -> attackTarget rng start (fallback state attacker.Id) attacker other weapon
                | None ->
                    let state = fallback state attacker.Id

                    { add state (Unrolled attacker.Id) [] with
                        Dodgers = state.Dodgers.Add attacker.Id }
        | PartySide ->
            let fellThisRound =
                standingAtStart.Contains targetId
                && combatantOf combat targetId |> Option.exists (fun target -> target.Side = FoeSide)
                && not (standing world targetId)

            if fellThisRound then
                match partyRetarget world combat with
                | Some other -> attackTarget rng start (fallback state attacker.Id) attacker other weapon
                | None -> add (fallback state attacker.Id) (Skipped(attacker.Id, "no foe left standing")) []
            else
                // The party's guards, as outside a fight (Mechanics.step), plus the side: never a party combatant.
                let refuse reason = add state (Refused(attacker.Id, reason)) []

                match world.Characters.TryFind targetId with
                | None -> refuse "no such target"
                | Some target when target.Location <> actor.Location -> refuse $"{target.Name} is not here"
                | Some target when target.Life = Dead -> refuse $"{target.Name} is already dead"
                | Some target when
                    target.Kind = PlayerCharacter
                    || combatantOf combat targetId |> Option.exists (fun other -> other.Side = PartySide)
                    ->
                    refuse $"{actor.Name} will not attack {target.Name}, a companion"
                | Some target when
                    target.Attitude <> Hostile && not (Cues.namesSomeone target.Name (Id.character target.Id) intent)
                    ->
                    refuse $"there is no such foe here ({target.Name} is not hostile)"
                | Some _ -> attackTarget rng start state attacker targetId weapon

    /// Flurry of Blows in a fight (#27; SRD 5.2.1: 1 Focus Point, two Unarmed Strikes as a Bonus Action). The foe is
    /// the one named if it still stands; one that fell this round, or none named, gives another (Close ones first).
    /// The foe must be within a move (the round plays this after the member's action, which may have moved in): a
    /// foe Far off, or Near for a member who spent the move standing up, is refused and no point is spent. Then the
    /// point is spent and the strikes go through the round's attack rules (moving in from Near, a dodging foe); the
    /// second is not thrown at a foe the first felled.
    let private flurry
        (rng: Rng)
        (start: Combat)
        (state: State)
        (attacker: Combatant)
        (actor: Character)
        (entry: Features.Usable)
        (target: CharacterId option)
        =
        let world = state.Outcome.World
        let combat = currentCombat state start
        let refuse reason = add state (Refused(actor.Id, Mechanics.featureRefusal entry reason)) []
        let foeSide id = combatantOf combat id |> Option.exists (fun other -> other.Side <> attacker.Side)

        let aimed =
            match target with
            | Some id when foeSide id && standing world id -> Ok id
            | Some id when not (foeSide id) -> Error "it is aimed at no foe in the fight"
            | _ when attacker.Side = PartySide ->
                match partyRetarget world combat with
                | Some other -> Ok other
                | None -> Error "no foe is left standing"
            | _ -> Error "it is aimed at no foe in the fight"

        let ready =
            aimed
            |> Result.bind (fun foe ->
                Mechanics.featureReady actor entry
                |> Result.bind (fun () ->
                    let zone = zoneBetween combat attacker foe

                    if zone = Far || (zone = Near && state.Stood.Contains attacker.Id) then
                        Error $"{world.Characters[foe].Name} is not within reach"
                    else
                        Decide.useFeature
                            rng
                            world
                            { User = actor.Id
                              Use = Decide.FeatureUse.FlurryOfBlows }
                        |> Result.mapError (String.concat "; ")
                        |> Result.map (fun spent -> foe, spent.Events)))

        match ready with
        | Error reason -> refuse reason
        | Ok(foe, spent) ->
            let paid =
                { state with
                    Outcome =
                        { state.Outcome with
                            World = Evolve.fold world spent
                            Events = state.Outcome.Events @ spent } }

            let first = attackTarget rng start paid attacker foe None

            if standing first.Outcome.World foe then attackTarget rng start first attacker foe None else first

    let private takeTurn
        (streamOf: CharacterId -> Rng)
        (start: Combat)
        (standingAtStart: Set<CharacterId>)
        (leaving: Result<LocationId, string>)
        (surrender: Result<unit, string>)
        (state: State)
        (attacker: Combatant)
        (order: PlannedAction)
        =
        let world = state.Outcome.World
        let actor = world.Characters[attacker.Id]
        let rng = streamOf attacker.Id
        let answer = RulingAnswers.tryFind state.Answers order

        match order.Kind with
        // A flee spends the turn heading for the exit; the party leaves at the round's end (`leave`).
        | Flee _ when leaving.IsOk -> add state (Unrolled actor.Id) []
        | Flee _ ->
            add
                state
                (Refused(
                    actor.Id,
                    (match leaving with
                     | Error reason -> reason
                     | Ok _ -> "")
                ))
                []
        // The party gives up together; the fight ends at the round's end (`round`).
        | Yield _ when surrender.IsOk -> add state (Unrolled actor.Id) []
        | Yield _ ->
            add
                state
                (Refused(
                    actor.Id,
                    (match surrender with
                     | Error reason -> reason
                     | Ok() -> "")
                ))
                []
        // A Dodge starts on the dodger's turn and lasts until the start of its next (SRD 5.2.1).
        | Dodge _ ->
            { add state (Unrolled actor.Id) [] with
                Dodgers = state.Dodgers.Add actor.Id }
        | NoRoll _ -> add state (Unrolled actor.Id) []
        | Impossible reason -> add state (Refused(actor.Id, reason)) []
        | TakeRest _ -> add state (Refused(actor.Id, "there is no resting in a fight")) []
        | Check(reason, check, difficulty, advantage, _) ->
            let roll, inspired = Mechanics.rollCheck rng world actor check difficulty advantage
            // A Medicine check can stabilise a dying companion (#26).
            // A Strength or Dexterity check frees a Grappled or Restrained actor (#138): the turn's action.
            add
                state
                roll
                (inspired
                 @ Decide.stabiliseWith answer world actor (order.Intent + " " + reason) roll
                 @ Decide.breakFree actor roll)
        | Contest(check, opponentId, opposing) ->
            match world.Characters.TryFind opponentId with
            | Some opponent when opponent.Location = actor.Location && opponent.Life = Alive ->
                // A dodger's Dexterity save has Advantage; every die of the turn comes from the actor's stream.
                let asked =
                    if
                        opposing = SavingThrow Dexterity && state.Dodgers.Contains opponentId && Sheet.canAct opponent
                    then
                        Advantage
                    else
                        Normal

                let roll, spent = Mechanics.rollContest rng world actor check opponent opposing asked
                add state roll (spent @ Rulings.contestWonWith answer world order.Intent check roll)
            | _ -> add state (Refused(actor.Id, "the opponent is not here")) []
        | Attack(targetId, weapon) ->
            attackTurn rng start standingAtStart state attacker actor order.Intent targetId weapon
        // A class feature (#27): code's guards and `Decide.useFeature`, every die from the user's stream.
        | UseFeature(feature, target) ->
            let combat = currentCombat state start

            let ally (other: Character) =
                match combatantOf combat other.Id with
                | Some combatant -> combatant.Side = attacker.Side
                | None -> attacker.Side = PartySide && other.Kind = PlayerCharacter

            match Features.tryUsable (Id.feature feature) with
            | Some entry when entry.Aim = Features.Foe -> flurry rng start state attacker actor entry target
            | _ ->
                match Mechanics.useFeatureWith answer rng world actor order.Intent ally feature target with
                | Error reason -> add state (Refused(actor.Id, reason)) []
                | Ok played ->
                    // The events with the first roll; a use always has one (`Mechanics.useFeature`).
                    let state =
                        played.Rolls
                        |> List.mapi (fun index roll -> roll, (if index = 0 then played.Events else []))
                        |> List.fold (fun state (roll, events) -> add state roll events) state

                    // Patient Defense is a Dodge from now on (`Dodging` carries it to the next page).
                    if Active.has Dodging state.Outcome.World.Characters[actor.Id] then
                        { state with
                            Dodgers = state.Dodgers.Add actor.Id }
                    else
                        state
        // A cast (#119): code's guards and `Decide.cast`, every die from the caster's stream. No zones yet (§8.2's
        // range to zone is not built) and no Dodge Disadvantage on a spell attack (`Decide.cast` takes no sources).
        | Cast(spell, targets) ->
            let combat = currentCombat state start

            let ally (target: Character) =
                match combatantOf combat target.Id with
                | Some combatant -> combatant.Side = attacker.Side
                | None -> attacker.Side = PartySide && target.Kind = PlayerCharacter

            let cast state targets =
                match Mechanics.castSpell rng world actor order.Intent ally spell targets with
                | Error reason -> add state (Refused(actor.Id, reason)) []
                | Ok(rolls, events) ->
                    // The events with the first roll; a cast always has one (`castSpell`).
                    rolls
                    |> List.mapi (fun index roll -> roll, (if index = 0 then events else []))
                    |> List.fold (fun state (roll, events) -> add state roll events) state

            // A harmful spell drops the foes who fell earlier this round (#161) and goes on at those still standing;
            // if none is left it goes to another foe, as an attack does (`attackTurn`).
            let fellThisRound target =
                standingAtStart.Contains target
                && combatantOf combat target |> Option.exists (fun other -> other.Side = FoeSide)
                && not (standing world target)

            match harmfulCast order.Kind, attacker.Side with
            | Some aimed, PartySide when aimed |> List.exists fellThisRound ->
                match aimed |> List.filter (fellThisRound >> not) with
                | [] ->
                    match partyRetarget world combat with
                    | Some other -> cast (fallback state attacker.Id) [ other ]
                    | None -> add (fallback state attacker.Id) (Skipped(attacker.Id, "no foe left standing")) []
                | left -> cast (fallback state attacker.Id) left
            | _ -> cast state targets

    /// Where the party flees this round (§3.2: the party leaves together): Ok when every party member who can act
    /// has a Flee order through the same visible exit from here; otherwise the reason each Flee order is refused.
    let private fleeing (world: World) (start: Combat) (first: PlannedAction list) =
        let towards =
            actors world start PartySide
            |> List.map (fun id ->
                first
                |> List.tryPick (fun order ->
                    match order.Kind with
                    | Flee toward when order.Actor = id -> Some toward
                    | _ -> None))

        match towards |> List.choose id |> List.distinct with
        | [ toward ] when towards |> List.forall Option.isSome ->
            if Commands.exits world |> List.exists (fun exit -> exit.To = toward) then
                Ok toward
            else
                Error "there is no such way out of here"
        | [] -> Error "nobody flees"
        | _ -> Error "the party leaves together, by one way out"

    /// Whether the party yields this round (§3.2): Ok when every party member who can act has a Yield order.
    let private yielding (world: World) (start: Combat) (first: PlannedAction list) =
        let yields =
            actors world start PartySide
            |> List.map (fun id -> first |> List.exists (fun order -> order.Actor = id && order.Kind.IsYield))

        if not yields.IsEmpty && List.forall id yields then Ok()
        elif List.exists id yields then Error "the party yields together"
        else Error "nobody yields"

    /// The party leaves at the round's end, after every turn (§3.2). Each foe Close to the party that can act makes
    /// one opportunity attack on the weakest standing member as the party leaves its reach (#109, Ryan's call: by the
    /// rules; pursuit is the DM's, not code's). If anyone is still standing, the party moves (the fallen are carried)
    /// and the fight ends Fled, with no XP; if nobody is, the fight goes to `close` (PartyFell).
    let private leave (streamOf: CharacterId -> Rng) (start: Combat) (state: State) (toward: LocationId) =
        let combat = currentCombat state start

        let attacked =
            standingOn state.Outcome.World combat FoeSide
            |> List.filter (fun foe ->
                foe.Zone = Some Close
                && state.Outcome.World.Characters.TryFind foe.Id
                   |> Option.exists (fun character -> Sheet.canAct character && character.Attitude = Hostile))
            |> List.fold
                (fun (state: State) foe ->
                    let world = state.Outcome.World

                    match foeTarget world (currentCombat state start) with
                    | Some target -> attackTarget (streamOf foe.Id) start state foe target None
                    | None -> state)
                state

        let world = attacked.Outcome.World

        if standingOn world (currentCombat attacked start) PartySide |> List.isEmpty then
            attacked
        else
            // The fight's rounds reach the clock and its timers go with the party (#142).
            let events = PartyMoved(toward, world.Party) :: Decide.endFight world FightEnd.Fled

            { attacked with
                Outcome =
                    { attacked.Outcome with
                        World = Evolve.fold world events
                        Events = attacked.Outcome.Events @ events } }

    /// A Prone combatant who can act stands up first, as part of the turn (#87, `Mechanics.standUp`); standing costs
    /// half its movement (`attackTarget`). A refused turn leaves it lying where it was.
    let private turn
        (streamOf: CharacterId -> Rng)
        (start: Combat)
        (standingAtStart: Set<CharacterId>)
        (leaving: Result<LocationId, string>)
        (surrender: Result<unit, string>)
        (state: State)
        (attacker: Combatant)
        (order: PlannedAction)
        =
        let world = state.Outcome.World

        match Mechanics.standUp world.Characters[attacker.Id] order.Kind with
        | [] -> takeTurn streamOf start standingAtStart leaving surrender state attacker order
        | standing ->
            let stood =
                { state with
                    Outcome =
                        { state.Outcome with
                            World = Evolve.fold world standing
                            Events = state.Outcome.Events @ standing }
                    Stood = state.Stood.Add attacker.Id }

            let taken = takeTurn streamOf start standingAtStart leaving surrender stood attacker order

            match List.tryLast taken.Outcome.Rolls with
            | Some(Refused(who, _) as refused) when who = attacker.Id -> add state refused []
            | _ -> taken

    /// Play one round: every combatant in the order at the round's start takes its turn in initiative order, against
    /// the world the turns before it left. A downed party member's turn is a death save (`Decide.deathSave`, from its
    /// own stream; Skipped "stable" once stable), even if they fell earlier this round. Anyone else Down, Dead or
    /// unable to act at their turn is Skipped; a party member who could not act as the round began has any order of
    /// theirs Refused after it (#115). A combatant's
    /// first order is its action; a second is Refused ("one action per round") after its turn; orders from anyone
    /// outside the order are Refused at the end. A foe that yielded, or anyone not here, is Skipped. When the whole
    /// party yields, the foes accept: their turns are Skipped and the round ends the fight Surrendered (no XP). Every die on a turn comes from the turn-taker's stream (`streamOf`;
    /// `streams` in play, fixed rolls per id in tests). `dodging`: who dodged last round (`lastDodgers`), still
    /// protected until their own turn. Round end is `endRound`.
    /// `round` with or without death saves (#154): without them (Gentle), anyone dying is made Stable before each
    /// turn and at the round's end (`Decide.stabiliseDying`), so a downed party member's turn is Skipped "stable".
    let roundAnswered
        (answers: RulingAnswers)
        (deathSaves: bool)
        (streamOf: CharacterId -> Rng)
        (dodging: Set<CharacterId>)
        (world: World)
        (orders: PlannedAction list)
        =
        let stabilised (state: State) =
            if deathSaves then
                state
            else
                let events = Decide.stabiliseDying state.Outcome.World

                { state with
                    Outcome =
                        { state.Outcome with
                            World = Evolve.fold state.Outcome.World events
                            Events = state.Outcome.Events @ events } }

        let empty =
            { Outcome =
                { World = world
                  Rolls = []
                  Events = []
                  Fallbacks = [] }
              Dodgers = Set.empty
              Stood = Set.empty
              Answers = answers }

        match world.Combat with
        | None ->
            orders
            |> List.fold (fun state order -> add state (Refused(order.Actor, "there is no fight")) []) empty
            |> _.Outcome
        | Some start ->
            let inOrder id = start.Order |> List.exists (fun combatant -> combatant.Id = id)

            // A combatant's action is their first order that is not a Bonus Action feature (#27); `bonusOf` is the
            // Bonus Action played beside it.
            let first =
                orders
                |> List.filter (fun order -> inOrder order.Actor && not (isBonusFeature order.Kind))
                |> List.distinctBy _.Actor

            let bonusOf id = orders |> List.tryFind (fun order -> order.Actor = id && isBonusFeature order.Kind)

            // Flurry of Blows with no foe named strikes the foe of the member's attack.
            let aimFlurry (action: PlannedAction option) (order: PlannedAction) =
                match order.Kind, action |> Option.map _.Kind with
                | UseFeature(feature, None), Some(Attack(target, _)) ->
                    { order with
                        Kind = UseFeature(feature, Some target) }
                | _ -> order

            let strikes (order: PlannedAction) =
                usableOf order.Kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

            let standingAtStart = start.Order |> List.map _.Id |> List.filter (standing world) |> Set.ofList

            let leaving = fleeing world start first
            let surrender = yielding world start first

            let played =
                start.Order
                |> List.fold
                    (fun (state: State) combatant ->
                        // The start of a turn ends the combatant's last Dodge, whether or not it can act now (a
                        // Patient Defense's too: its `Dodging` ends here).
                        let ended =
                            match state.Outcome.World.Characters.TryFind combatant.Id with
                            | Some character when Active.has Dodging character ->
                                [ FeatureEnded(combatant.Id, Dodging, "their next turn began") ]
                            | _ -> []

                        let state =
                            { state with
                                Outcome =
                                    { state.Outcome with
                                        World = Evolve.fold state.Outcome.World ended
                                        Events = state.Outcome.Events @ ended }
                                Dodgers = state.Dodgers.Remove combatant.Id }
                            |> stabilised

                        // An order for a party member who could not act as the round began (a first round's
                        // exploration Interpreter can give one, #115) is refused after their lost turn, with the reason
                        // from their state: the page records it (Mechanics.hideFallen keeps it from the Resolver).
                        let refuseFallen (state: State) =
                            match
                                world.Characters.TryFind combatant.Id,
                                first |> List.exists (fun order -> order.Actor = combatant.Id)
                            with
                            | Some atStart, true when atStart.Kind = PlayerCharacter && not (Sheet.canAct atStart) ->
                                add state (Refused(combatant.Id, Mechanics.fallenReason atStart)) []
                            | _ -> state

                        let afterTurn =
                            match state.Outcome.World.Characters.TryFind combatant.Id with
                            | None -> add state (Skipped(combatant.Id, "gone")) []
                            // A downed party member's turn is a death save (#26), even if they fell this round.
                            | Some character when DeathSaves.rolling character ->
                                let roll, events = Decide.deathSave (streamOf combatant.Id) character
                                add state roll events |> refuseFallen
                            | Some character when character.Kind = PlayerCharacter && character.Life = Down ->
                                add state (Skipped(combatant.Id, "stable")) [] |> refuseFallen
                            | Some character when not (Sheet.canAct character) ->
                                add state (Skipped(combatant.Id, lostTurn character)) [] |> refuseFallen
                            | Some _ ->
                                match outOfFight state.Outcome.World combatant with
                                | Some reason -> add state (Skipped(combatant.Id, reason)) []
                                | None when surrender.IsOk && combatant.Side = FoeSide ->
                                    add state (Skipped(combatant.Id, "the party yields")) []
                                | None ->
                                    let action = first |> List.tryFind (fun order -> order.Actor = combatant.Id)

                                    // A Bonus Action feature, then the action; Flurry of Blows after the action, so
                                    // its strikes land on the foe the action closed with (#27).
                                    let after, before = bonusOf combatant.Id |> Option.toList |> List.partition strikes

                                    match before @ Option.toList action @ (after |> List.map (aimFlurry action)) with
                                    | [] -> add state (Skipped(combatant.Id, "no order")) []
                                    | plays ->
                                        plays
                                        |> List.fold
                                            (fun state order ->
                                                turn
                                                    streamOf
                                                    start
                                                    standingAtStart
                                                    leaving
                                                    surrender
                                                    state
                                                    combatant
                                                    order)
                                            state

                        // Anything past one action and one Bonus Action is refused, in the order given.
                        let _, _, extras =
                            orders
                            |> List.filter (fun order -> order.Actor = combatant.Id)
                            |> List.fold
                                (fun (bonusSeen, actionSeen, spare) order ->
                                    if isBonusFeature order.Kind then
                                        true,
                                        actionSeen,
                                        (if bonusSeen then spare @ [ order, "one bonus action per round" ] else spare)
                                    else
                                        bonusSeen,
                                        true,
                                        (if actionSeen then spare @ [ order, "one action per round" ] else spare))
                                (false, false, [])

                        extras
                        |> List.fold
                            (fun state (order, reason) -> add state (Refused(order.Actor, reason)) [])
                            afterTurn)
                    { empty with
                        Dodgers =
                            start.Order
                            |> List.map _.Id
                            |> List.filter (fun id ->
                                dodging.Contains id
                                || world.Characters.TryFind id |> Option.exists (Active.has Dodging))
                            |> Set.ofList }

            let played =
                match leaving, surrender with
                | Ok toward, _ -> leave streamOf start played toward
                | _, Ok() ->
                    let ended = Decide.endFight played.Outcome.World FightEnd.Surrendered

                    { played with
                        Outcome =
                            { played.Outcome with
                                World = Evolve.fold played.Outcome.World ended
                                Events = played.Outcome.Events @ ended } }
                | Error _, Error _ -> played

            orders
            |> List.filter (fun order -> not (inOrder order.Actor))
            |> List.fold (fun state order -> add state (Refused(order.Actor, "not in the fight")) []) played
            |> stabilised
            |> _.Outcome

    /// `roundWith` death saves: the SRD's rule, and every difficulty's but Gentle.
    let roundWith deathSaves streamOf dodging world orders =
        roundAnswered RulingAnswers.none deathSaves streamOf dodging world orders

    let round streamOf dodging world orders = roundWith true streamOf dodging world orders

    /// The timers that are up when `combat.Round` ends: those ending after this round or earlier (#103). For each,
    /// the condition goes (if the character still has it; a downed character's Unconscious and Prone stay,
    /// as in `Decide.expiries`) and the timer is cleared.
    let timerExpiries (world: World) (combat: Combat) =
        [ for timer in combat.Timers do
              if timer.EndsAfterRound <= combat.Round then
                  let stillHeld =
                      world.Characters.TryFind timer.Who
                      |> Option.exists (fun character ->
                          character.Conditions.ContainsKey timer.Condition
                          && not ((timer.Condition = Unconscious || timer.Condition = Prone) && character.Life = Down))

                  if stillHeld then
                      ConditionRemoved(timer.Who, timer.Condition)

                  RoundTimerCleared(timer.Who, timer.Condition) ]

    /// Concentration and class features started in the fight whose rounds are up when `combat.Round` ends. The clock
    /// does not move during rounds, so their minute ends (`Decide.expiries`) cannot fire here.
    let durationExpiries (world: World) (combat: Combat) =
        let upBy (endsAfter: int option) = endsAfter |> Option.exists (fun round -> round <= combat.Round)

        [ for character in world.Characters.Values do
              match character.Concentration with
              | Some held when upBy held.EndsAfterRound ->
                  yield! Spellcasting.endConcentration world character "its duration ended"
              | _ -> ()

              for held in Active.all character do
                  if upBy held.EndsAfterRound then
                      FeatureEnded(character.Id, held.Feature, "its time ran out") ]

    /// The round's end: timers, spells and features that are up expire, then the next page plays the next round.
    /// Fight endings (ticket 6) join here.
    let endRound (world: World) =
        match world.Combat with
        | Some combat -> timerExpiries world combat @ durationExpiries world combat @ [ RoundBegan(combat.Round + 1) ]
        | None -> []

    // ---------- round pages in play (#99, ticket 5a) ----------

    /// At most this many combatants in a fight (§6): every role list stays well under the schema's 16-item cap.
    let maxCombatants = 8

    /// The party members' attacks on this page that pass every guard (`Mechanics.run` on a throwaway stream, so no
    /// die of the page moves): the characters they strike. Empty: the page starts no fight (a refused attack, on a
    /// companion or someone not here, starts none).
    let partyAttacks (storySeed: uint64) (page: int) (world: World) (actions: PlannedAction list) =
        let party (action: PlannedAction) = world.Party |> List.contains action.Actor

        // An attack, a feature that may harm (#27: Divine Spark at a foe, Flurry of Blows), or a harmful cast (#119).
        let aggressive (action: PlannedAction) =
            action.Kind.IsAttack || action.Kind.IsUseFeature || (harmfulCast action.Kind).IsSome

        if not (actions |> List.exists (fun action -> party action && aggressive action)) then
            []
        else
            let dry = Mechanics.run (Rng.forKey storySeed page "fight-start") world (actions |> List.filter party)

            let struck =
                dry.Rolls
                |> List.choose (function
                    | Attacked(_, target, _, _, _, _, _, _) -> Some target
                    | _ -> None)
                |> List.distinct

            // Those a harmful cast or feature hurt with no attack roll (a save spell, Divine Spark), after those struck.
            struck @ (dry.Attacked |> Set.toList |> List.filter (fun id -> not (List.contains id struck)))

    /// The foes a party attack brings into the fight (§3.1): the attacked first, Close (they were within reach), then
    /// every other present, living, Hostile NonPlayer, Near; cut to `maxCombatants` with the party. Nobody attacked:
    /// no foes (attitude alone never starts a fight).
    let startingFoes (world: World) (attacked: CharacterId list) =
        let room = max 0 (maxCombatants - (partyEntrants world).Length)

        let others =
            World.present world
            |> List.filter (fun character ->
                character.Kind = NonPlayer
                && character.Life = Alive
                && character.Attitude = Hostile
                && not (List.contains character.Id attacked))
            |> List.sortBy (fun character -> Id.character character.Id)
            |> List.map (fun character -> character.Id, Near)

        if attacked.IsEmpty then
            []
        else
            (attacked |> List.map (fun id -> id, Close)) @ others |> List.truncate room

    /// Who dodged last round (its orders), still protected until their own turn this round.
    let lastDodgers (lastRound: PlannedAction list) =
        lastRound
        // A Bonus Action feature is played beside the action (#27); Patient Defense's Dodge is carried as `Dodging`.
        |> List.filter (fun order -> not (isBonusFeature order.Kind))
        |> List.distinctBy _.Actor // a second order was refused, never played
        |> List.filter _.Kind.IsDodge
        |> List.map _.Actor
        |> Set.ofList

    /// Play a round page: on round 1 (`world` has no fight and `foes` is not empty) the fight starts first, with
    /// initiative; then every combatant without an order gets code's default (`withDefaults`; `lastRound` is the
    /// previous round page's Actions) and the round runs. None if there is no fight to play.
    let playRoundAnswered
        (answers: RulingAnswers)
        (difficulty: StoryDifficulty option)
        (storySeed: uint64)
        (page: int)
        (world: World)
        (foes: (CharacterId * Zone) list)
        (lastRound: PlannedAction list)
        (orders: PlannedAction list)
        =
        let started =
            match world.Combat, foes with
            | Some _, _ -> Some([], [])
            | None, [] -> None
            | None, foes ->
                // The attacked turn Hostile as the fight begins (a named bystander, §3.1), so none starts yielded.
                let hostile =
                    foes
                    |> List.choose (fun (id, _) -> world.Characters.TryFind id)
                    |> List.filter (fun foe -> foe.Kind = NonPlayer && foe.Attitude <> Hostile)
                    |> List.map (fun foe -> AttitudeChanged(foe.Id, Hostile))

                let angered = Evolve.fold world hostile
                let began, rolls = start storySeed page angered false foes
                Some(hostile @ began :: atInitiative storySeed page angered, rolls)

        started
        |> Option.bind (fun (startEvents, initiative) ->
            let begun = Evolve.fold world startEvents

            begun.Combat
            |> Option.map (fun fight ->
                // One set of streams for the page: the foes' choices draw first, then their turns go on from there.
                let streamOf = streams storySeed page fight
                let chosen = foeOrders streamOf begun fight lastRound orders
                let all, defaulted = withDefaults begun fight lastRound (orders @ chosen)
                let deathSaves = StoryDifficulty.rollsDeathSaves difficulty
                let played = roundAnswered answers deathSaves streamOf (lastDodgers lastRound) begun all
                let saves, broke = moraleWith difficulty streamOf begun played.World

                let outcome =
                    { played with
                        World = Evolve.fold played.World broke
                        Rolls = played.Rolls @ saves
                        Events = played.Events @ broke }

                let position id =
                    fight.Order
                    |> List.tryFindIndex (fun combatant -> combatant.Id = id)
                    |> Option.defaultValue fight.Order.Length

                let sideOf id = combatantOf fight id |> Option.map _.Side

                { Round = fight.Round
                  Fight = fight
                  Orders = all |> List.sortBy (fun order -> position order.Actor)
                  Defaulted = defaulted |> List.filter (fun id -> sideOf id = Some PartySide)
                  FoeFallbacks = outcome.Fallbacks |> List.filter (fun id -> sideOf id = Some FoeSide) |> List.length
                  Outcome =
                    { outcome with
                        Rolls = initiative @ outcome.Rolls
                        Events = startEvents @ outcome.Events } }))

    /// `playRoundAnswered` with no answers: the rulings' words decide (#181).
    let playRoundWith difficulty storySeed page world foes lastRound orders =
        playRoundAnswered RulingAnswers.none difficulty storySeed page world foes lastRound orders

    /// The Resolver's ops a round page does not take (§7), each dropped and counted, never rejected: Damage to a
    /// combatant (harm in a fight comes from the dice; a Fall stays, for a shove off a ledge) and AwardXp (code awards
    /// the fight's XP when it is won). Returns the kept ops, the harm dropped and the XP dropped.
    let dropResolverOps (fight: Combat) (ops: Op list) =
        let inFight id = fight.Order |> List.exists (fun combatant -> combatant.Id = id)

        let harm, rest =
            ops
            |> List.partition (function
                | Damage(who, _, _, _) -> inFight who
                | _ -> false)

        let xp, kept = rest |> List.partition _.IsAwardXp
        kept, harm, xp

    /// The Resolver's Prone a round page does not take (#117), dropped and counted, never rejected: code owns Prone in
    /// a fight. A combatant falls Prone when they go down (Decide.damage) and stands as part of their turn
    /// (Mechanics.standUp); a hit does not knock anyone down. Kept only for one who lost a contest this round (a won
    /// shove may knock them down). Returns the kept ops and the Prone dropped.
    let dropResolverProne (fight: Combat) (rolls: RollResult list) (ops: Op list) =
        let losers =
            rolls
            |> List.choose (function
                | Contested(_, _, opponent, _, true) -> Some opponent
                | _ -> None)
            |> Set.ofList

        let inFight id = fight.Order |> List.exists (fun combatant -> combatant.Id = id)

        let prone, kept =
            ops
            |> List.partition (function
                | AddCondition(who, Prone, _) -> inFight who && not (losers.Contains who)
                | _ -> false)

        kept, prone

    /// How the fight has ended, if it has (§3.2). While a foe in the order is alive, Hostile and here, the fight goes
    /// on unless no party member is alive and here (PartyFell: D3, Ryan's call). Every foe gone from the order (they
    /// fled, #100): Routed. With none here: Routed if a
    /// foe is still alive and Hostile somewhere else, else Won (every foe Down, Dead or yielded: a truce counts). A
    /// party that flees or yields ends the fight in the round itself (`round`: Fled, Surrendered).
    let ending (world: World) (fight: Combat) =
        let fighting =
            fight.Order
            |> List.filter (fun combatant -> combatant.Side = FoeSide)
            |> List.choose (fun combatant -> world.Characters.TryFind combatant.Id)
            |> List.filter (fun foe -> foe.Life = Alive && foe.Attitude = Hostile)

        if fight.Order |> List.forall (fun combatant -> combatant.Side = PartySide) then
            // Every foe left the fight alive (#100: they fled): Routed (XP for those that fled, #136).
            Some FightEnd.Routed
        elif fighting |> List.exists (fun foe -> foe.Location = world.PartyLocation) then
            if standingOn world fight PartySide |> List.isEmpty then Some FightEnd.PartyFell else None
        elif fighting.IsEmpty then
            Some FightEnd.Won
        else
            Some FightEnd.Routed

    /// The events that close a round page, after the Resolver's ops: the fight's end, with code's fight XP
    /// (`Decide.awardFightXp`), or the next round. A won fight pays for every foe in the order (defeated) and every
    /// foe that fled; a routed one for the foes that fled (#136, §9).
    let close (world: World) =
        match world.Combat with
        | None -> []
        | Some fight ->
            let fled = fight.Fled |> Option.defaultValue []

            match ending world fight with
            | Some FightEnd.Won ->
                let defeated = fight.Order |> List.filter (fun combatant -> combatant.Side = FoeSide) |> List.map _.Id

                Decide.endFight world FightEnd.Won @ Decide.awardFightXp world (defeated @ fled)
            | Some FightEnd.Routed -> Decide.endFight world FightEnd.Routed @ Decide.awardFightXp world fled
            // D3: a beaten party is captured or left for dead, not finished off, so the dying become stable.
            | Some FightEnd.PartyFell ->
                [ for character in world.Party |> List.choose world.Characters.TryFind do
                      if DeathSaves.rolling character then
                          DeathSaveRolled(character.Id, DeathSaves.stable)
                  yield! Decide.endFight world FightEnd.PartyFell ]
            | Some other -> Decide.endFight world other
            | None -> endRound world

    // ---------- endings the Resolver may ask for (#101, §3.1, §3.2) ----------

    let private socialSkills = set [ Persuasion; Deception; Intimidation ]

    /// The foes with a cause to stop fighting this round (§3.2), for `Decide.Ctx.MayStopFighting`: every foe in the
    /// fight when a party member's Persuasion, Deception or Intimidation check or contest succeeded; otherwise each
    /// foe whose own order was Yield or Flee. Empty when no fight runs.
    let stopCauses (world: World) (orders: PlannedAction list) (rolls: RollResult list) =
        match world.Combat with
        | None -> Set.empty
        | Some fight ->
            let party id = world.Party |> List.contains id

            let social (actor: CharacterId) =
                orders
                |> List.exists (fun order ->
                    order.Actor = actor
                    && (match order.Kind with
                        | Contest(SkillCheck skill, _, _) -> socialSkills.Contains skill
                        | _ -> false))

            let persuaded =
                rolls
                |> List.exists (function
                    | Checked(actor, SkillCheck skill, _, _, true) -> party actor && socialSkills.Contains skill
                    | Contested(actor, _, _, _, true) -> party actor && social actor
                    | _ -> false)

            let foes = fight.Order |> List.filter (fun combatant -> combatant.Side = FoeSide) |> List.map _.Id

            if persuaded then
                Set.ofList foes
            else
                orders
                |> List.filter (fun order ->
                    List.contains order.Actor foes && (order.Kind.IsYield || order.Kind.IsFlee))
                |> List.map _.Actor
                |> Set.ofList

    /// A fight the Resolver starts on a page that has none (§3.1, `StartFight`, accepted ops only): the foes it names
    /// that are still present, alive, Hostile NPCs after the page's ops, Near, cut to `maxCombatants` with the party;
    /// the party is surprised if any StartFight says so. The FightBegan event (then `atInitiative`'s) and the initiative
    /// rolls, rolled at commit; round 1 is the next page. Nothing when a fight runs or no foe qualifies.
    let ambush (storySeed: uint64) (page: int) (world: World) (ops: Op list) =
        let starts =
            ops
            |> List.choose (function
                | StartFight(foes, surprised, _) -> Some(foes, surprised)
                | _ -> None)

        let room = max 0 (maxCombatants - (partyEntrants world).Length)

        let foes =
            starts
            |> List.collect fst
            |> List.distinct
            |> List.filter (fun id ->
                world.Characters.TryFind id
                |> Option.exists (fun foe ->
                    foe.Kind = NonPlayer
                    && foe.Location = world.PartyLocation
                    && foe.Life = Alive
                    && foe.Attitude = Hostile))
            |> List.truncate room

        if world.Combat.IsSome || foes.IsEmpty then
            [], []
        else
            let began, rolls =
                start storySeed page world (starts |> List.exists snd) (foes |> List.map (fun id -> id, Near))

            began :: atInitiative storySeed page world, rolls
