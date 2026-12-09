namespace RPGGen.Core

// The pure round runner (docs/combat-rounds.md §4-§8, #96): initiative, default orders, and one round's turns in
// initiative order. Nothing in the Engine calls it yet (ticket 5a wires it into the turn pipeline). Orders are
// stored actions (`PlannedAction`); a Dodge is `ActionKind.Dodge`, hidden from the model's exploration schema (#98).
// Foes act with `Attack(target, None)`, which uses their first stat-block line, until `Strike` arrives.

/// Someone entering a fight, before initiative is rolled.
type Entrant =
    { Id: CharacterId
      Side: Side
      Zone: Zone option } // None for party members

type RoundOutcome =
    { World: World // after the round's events
      Rolls: RollResult list // in initiative order
      Events: Event list
      /// Combatants whose order code changed during the round: a target that had fallen or was not on the other
      /// side was swapped, or a foe with nobody to fight dodged (counted later as `foefallbacks`).
      Fallbacks: CharacterId list }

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

        fun id ->
            built.TryFind id
            |> Option.defaultWith (fun () -> Rng.forKey storySeed page (streamKey id))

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
                    Checks.test (rngFor (initiativeKey group)) world world.Characters[leader.Id] (AbilityCheck Dexterity) asked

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

        let position id =
            order |> List.findIndex (fun combatant -> combatant.Id = id)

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
        |> List.map (fun character -> { Id = character.Id; Side = PartySide; Zone = None })

    /// A fight begins: initiative rolled for the party and the given foes. Round 1 is the page that plays it.
    let start (storySeed: uint64) (page: int) (world: World) (partySurprised: bool) (foes: (CharacterId * Zone) list) =
        let entrants =
            partyEntrants world
            @ (foes |> List.map (fun (id, zone) -> { Id = id; Side = FoeSide; Zone = Some zone }))

        let order, rolls =
            rollInitiative (Rng.forKey storySeed page) world partySurprised entrants

        FightBegan
            { Round = 1
              Order = order
              Timers = []
              DeathSaves = Map.empty
              StartedOnPage = page },
        rolls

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

    /// The standing combatants on one side, in initiative order.
    let private standingOn (world: World) (combat: Combat) (side: Side) =
        combat.Order |> List.filter (fun combatant -> combatant.Side = side && standing world combatant.Id)

    // ---------- who the round's orders may name (§5, §6; Engine `Schema.Ids.forFight`) ----------

    /// The combatants on one side who can act this round, in initiative order: standing (alive and here) and able
    /// to act. The downed are left out: their turn is code's (a death save).
    let actors (world: World) (combat: Combat) (side: Side) =
        standingOn world combat side
        |> List.filter (fun combatant -> world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct)
        |> List.map _.Id

    /// Whom an order from `side` may target: the standing combatants on the other side, in initiative order. For
    /// the foes' orders that leaves out downed party members (D2, as `foeTarget` does).
    let targets (world: World) (combat: Combat) (side: Side) =
        standingOn world combat (otherSide side) |> List.map _.Id

    /// The names of the attack lines of every foe in the fight, in initiative order, each once.
    let attackNames (world: World) (combat: Combat) =
        combat.Order
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.choose (fun combatant -> world.Characters.TryFind combatant.Id)
        |> List.collect (fun character -> character.Attacks |> List.map _.Name)
        |> List.distinct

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

    /// Fill in an order for every combatant who can act and has none. A party member repeats last round's attack
    /// (same target and weapon) if that target still stands, else Dodges (D1, Ryan's call). A foe attacks the
    /// party's weakest standing member with its first line (`foeTarget`), else Dodges. Those who cannot act get
    /// nothing (their turn is Skipped). Returns the orders (given first, then the defaults in initiative order) and
    /// who was defaulted, party and foes alike (a page's `Defaulted` keeps the party members).
    let withDefaults (world: World) (combat: Combat) (lastRound: PlannedAction list) (orders: PlannedAction list) =
        let ordered = orders |> List.map _.Actor |> Set.ofList

        let name id =
            world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

        let defaults =
            combat.Order
            |> List.filter (fun combatant ->
                not (ordered.Contains combatant.Id)
                && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct)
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
                            combatantOf combat target |> Option.exists (fun foe -> foe.Side = FoeSide)
                            && standing world target)
                        |> Option.map (fun (target, weapon) -> $"{name combatant.Id} keeps attacking {name target}", Attack(target, weapon))
                    | FoeSide ->
                        foeTarget world combat
                        |> Option.map (fun target -> $"{name combatant.Id} attacks {name target}", Attack(target, None)))
                    |> Option.defaultValue ($"{name combatant.Id} keeps on guard", Dodge "no order given")

                ({ Actor = combatant.Id
                   Intent = fst act
                   Kind = snd act }
                : PlannedAction))

        orders @ defaults, defaults |> List.map _.Actor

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
        { Outcome: RoundOutcome
          /// Who declared a Dodge this round (an order, or a foe left with nobody to fight).
          Dodgers: Set<CharacterId>
          /// Who stood up from Prone at the start of their turn this round (#87): half their movement is spent.
          Stood: Set<CharacterId> }

    let private add (state: State) roll events =
        { state with
            Outcome =
                { state.Outcome with
                    World = Evolve.fold state.Outcome.World events
                    Rolls = state.Outcome.Rolls @ [ roll ]
                    Events = state.Outcome.Events @ events } }

    let private fallback (state: State) (id: CharacterId) =
        { state with Outcome = { state.Outcome with Fallbacks = state.Outcome.Fallbacks @ [ id ] } }

    let private currentCombat (state: State) (start: Combat) =
        state.Outcome.World.Combat |> Option.defaultValue start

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
    let private attackTarget (rng: Rng) (start: Combat) (state: State) (attacker: Combatant) (targetId: CharacterId) weapon =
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
            | PartySide ->
                standingOn world combat FoeSide
                |> List.exists (fun combatant -> combatant.Zone = Some Close)

        let dodging = state.Dodgers.Contains targetId && Sheet.canAct target

        let strike (state: State) moved sources =
            let world = state.Outcome.World

            match Mechanics.strike rng world world.Characters[attacker.Id] world.Characters[targetId] weapon sources with
            | Error reason -> add state (Refused(attacker.Id, reason)) []
            | Ok(roll, events) -> add state roll (moved @ events)

        let sources =
            [ if dodging then Disadvantage
              if line.Ranged && zone = Far then Disadvantage
              if line.Ranged && closeEnemy then Disadvantage ]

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
            // A foe strikes only a standing combatant on the other side; otherwise code picks its target.
            let valid =
                combatantOf combat targetId |> Option.exists (fun target -> target.Side = PartySide)
                && standing world targetId

            if valid then
                attackTarget rng start state attacker targetId weapon
            else
                match foeTarget world combat with
                | Some other -> attackTarget rng start (fallback state attacker.Id) attacker other weapon
                | None ->
                    let state = fallback state attacker.Id
                    { add state (Unrolled attacker.Id) [] with Dodgers = state.Dodgers.Add attacker.Id }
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
                    target.Attitude <> Hostile
                    && not (Cues.namesSomeone target.Name (Id.character target.Id) intent)
                    ->
                    refuse $"there is no such foe here ({target.Name} is not hostile)"
                | Some _ -> attackTarget rng start state attacker targetId weapon

    let private takeTurn
        (streamOf: CharacterId -> Rng)
        (start: Combat)
        (standingAtStart: Set<CharacterId>)
        (state: State)
        (attacker: Combatant)
        (order: PlannedAction)
        =
        let world = state.Outcome.World
        let actor = world.Characters[attacker.Id]
        let rng = streamOf attacker.Id

        match order.Kind with
        | Dodge _
        // Leaving and giving up are fight endings (ticket 6); until then the turn is spent and nothing rolls.
        | Flee _
        | Yield _
        | NoRoll _ -> add state (Unrolled actor.Id) []
        | Impossible reason -> add state (Refused(actor.Id, reason)) []
        | TakeRest _ -> add state (Refused(actor.Id, "there is no resting in a fight")) []
        | Check(_, check, difficulty, advantage) -> add state (Checks.check rng world actor check difficulty advantage) []
        | Contest(check, opponentId, opposing) ->
            match world.Characters.TryFind opponentId with
            | Some opponent when opponent.Location = actor.Location && opponent.Life = Alive ->
                // A dodger's Dexterity save has Advantage; every die of the turn comes from the actor's stream.
                let asked =
                    if opposing = SavingThrow Dexterity && state.Dodgers.Contains opponentId && Sheet.canAct opponent then
                        Advantage
                    else
                        Normal

                add state (Checks.contestWith rng world actor check opponent opposing asked) []
            | _ -> add state (Refused(actor.Id, "the opponent is not here")) []
        | Attack(targetId, weapon) -> attackTurn rng start standingAtStart state attacker actor order.Intent targetId weapon

    /// A Prone combatant who can act stands up first, as part of the turn (#87, `Mechanics.standUp`); standing costs
    /// half its movement (`attackTarget`). A refused turn leaves it lying where it was.
    let private turn
        (streamOf: CharacterId -> Rng)
        (start: Combat)
        (standingAtStart: Set<CharacterId>)
        (state: State)
        (attacker: Combatant)
        (order: PlannedAction)
        =
        let world = state.Outcome.World

        match Mechanics.standUp world.Characters[attacker.Id] order.Kind with
        | [] -> takeTurn streamOf start standingAtStart state attacker order
        | standing ->
            let stood =
                { state with
                    Outcome =
                        { state.Outcome with
                            World = Evolve.fold world standing
                            Events = state.Outcome.Events @ standing }
                    Stood = state.Stood.Add attacker.Id }

            let taken = takeTurn streamOf start standingAtStart stood attacker order

            match List.tryLast taken.Outcome.Rolls with
            | Some(Refused(who, _) as refused) when who = attacker.Id -> add state refused []
            | _ -> taken

    /// Play one round: every combatant in the order at the round's start takes its turn in initiative order, against
    /// the world the turns before it left. Someone Down, Dead or unable to act at their turn (even if they fell
    /// earlier this round) is Skipped, never Refused; Down party members' death saves arrive with #26. A combatant's
    /// first order is its action; a second is Refused ("one action per round") after its turn; orders from anyone
    /// outside the order are Refused at the end. Every die on a turn comes from the turn-taker's stream (`streamOf`;
    /// `streams` in play, fixed rolls per id in tests). Round end is `endRound`.
    let round (streamOf: CharacterId -> Rng) (world: World) (orders: PlannedAction list) =
        let empty =
            { Outcome =
                { World = world
                  Rolls = []
                  Events = []
                  Fallbacks = [] }
              Dodgers = Set.empty
              Stood = Set.empty }

        match world.Combat with
        | None ->
            orders
            |> List.fold (fun state order -> add state (Refused(order.Actor, "there is no fight")) []) empty
            |> _.Outcome
        | Some start ->
            let inOrder id =
                start.Order |> List.exists (fun combatant -> combatant.Id = id)

            let first =
                orders |> List.filter (fun order -> inOrder order.Actor) |> List.distinctBy _.Actor

            let dodgers =
                first
                |> List.filter _.Kind.IsDodge
                |> List.map _.Actor
                |> Set.ofList

            let standingAtStart =
                start.Order |> List.map _.Id |> List.filter (standing world) |> Set.ofList

            let played =
                start.Order
                |> List.fold
                    (fun (state: State) combatant ->
                        let afterTurn =
                            match state.Outcome.World.Characters.TryFind combatant.Id with
                            | None -> add state (Skipped(combatant.Id, "gone")) []
                            | Some character when not (Sheet.canAct character) ->
                                add state (Skipped(combatant.Id, lostTurn character)) []
                            | Some _ ->
                                match first |> List.tryFind (fun order -> order.Actor = combatant.Id) with
                                | None -> add state (Skipped(combatant.Id, "no order")) []
                                | Some order -> turn streamOf start standingAtStart state combatant order

                        let extras =
                            match orders |> List.filter (fun order -> order.Actor = combatant.Id) with
                            | [] -> []
                            | _ :: rest -> rest

                        extras
                        |> List.fold (fun state order -> add state (Refused(order.Actor, "one action per round")) []) afterTurn)
                    { empty with Dodgers = dodgers }

            orders
            |> List.filter (fun order -> not (inOrder order.Actor))
            |> List.fold (fun state order -> add state (Refused(order.Actor, "not in the fight")) []) played
            |> _.Outcome

    /// The timers that are up when `combat.Round` ends: those ending after this round or earlier (#103). For each,
    /// the condition goes (if the character still has it; a downed character's Unconscious stays, as in
    /// `Decide.expiries`) and the timer is cleared.
    let timerExpiries (world: World) (combat: Combat) =
        [ for timer in combat.Timers do
              if timer.EndsAfterRound <= combat.Round then
                  let stillHeld =
                      world.Characters.TryFind timer.Who
                      |> Option.exists (fun character ->
                          character.Conditions.ContainsKey timer.Condition
                          && not (timer.Condition = Unconscious && character.Life = Down))

                  if stillHeld then
                      ConditionRemoved(timer.Who, timer.Condition)

                  RoundTimerCleared(timer.Who, timer.Condition) ]

    /// The round's end: timers that are up expire, then the next page plays the next round. Fight endings (ticket 6)
    /// join here.
    let endRound (world: World) =
        match world.Combat with
        | Some combat -> timerExpiries world combat @ [ RoundBegan(combat.Round + 1) ]
        | None -> []
