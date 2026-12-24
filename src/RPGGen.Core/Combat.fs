namespace RPGGen.Core

// The pure round runner (docs/combat-rounds.md §4-§8, #96): initiative, default orders, and one round's turns in
// initiative order. The Engine's fight turns call it (`Pipeline.fs`). Orders are
// stored actions (`PlannedAction`); a Dodge is `ActionKind.Dodge`, hidden from the model's exploration schema (#98).
// Foes act with `Attack(target, None)`, which uses their first stat-block line, until `Strike` arrives. Code picks the
// foes' targets and their morale by temperament (#100, `foeOrders`, `moraleWith`); no model call.

[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Combat =

    open RPGGen.Core.Initiative
    open RPGGen.Core.CombatOrders
    open RPGGen.Core.FoeAi
    open RPGGen.Core.Round

    // ---------- round pages in play (#99, ticket 5a) ----------

    /// At most this many combatants in a fight (§6): every role list stays well under the schema's 16-item cap.
    let private maxCombatants = 8

    /// Whether an attack is made from a distance (#360): a weapon that shoots, a spell with a range in feet or more
    /// (not Self or Touch: Burning Hands starts at the caster's hands), or Divine Spark (30 feet).
    let private fromRange (world: World) (action: PlannedAction) =
        match action.Kind with
        | Attack(_, weapon) ->
            world.Characters.TryFind action.Actor
            |> Option.exists (fun actor -> (Sheet.attackWith world actor weapon).Ranged)
        // A spell that lands with a weapon's hit goes as far as the weapon (#405).
        | Cast(SpellId(Spells.Carried carried), target :: _) ->
            world.Characters.TryFind action.Actor
            |> Option.exists (fun actor ->
                match Mechanics.readySwing world actor action.Intent carried [] (Some target) with
                | Ok weapon -> (Sheet.attackWith world actor weapon).Ranged
                | Error _ -> false)
        | Cast(spell, _) ->
            Spells.tryFind (Id.spell spell)
            |> Option.exists (fun data -> data.Range <> Spells.Self && data.Range <> Spells.Touch)
        | UseFeature(feature, _) -> feature = FeatureId "divine-spark"
        | _ -> false

    /// The party members' attacks on this page that pass every guard (`Mechanics.run` on a throwaway stream, so no
    /// die of the page moves): the characters they strike, and where each stands as the fight starts (#360): Close when
    /// anyone struck or touched it, Near when it was only shot at. Empty: the page starts no fight (a refused attack, on
    /// a companion or someone not here, starts none).
    let partyAttacks (storySeed: uint64) (page: int) (world: World) (actions: PlannedAction list) =
        let party (action: PlannedAction) = world.Party |> List.contains action.Actor

        // An attack, a feature that may harm (#27: Divine Spark at a foe, Flurry of Blows), or a harmful cast (#119).
        let aggressive (action: PlannedAction) =
            action.Kind.IsAttack || action.Kind.IsUseFeature || (harmfulCast action.Kind).IsSome

        let struckBy (tried: PlannedAction list) =
            let dry = Mechanics.run (Rng.forKey storySeed page "fight-start") world tried

            let struck =
                dry.Rolls
                |> List.choose (function
                    | Attacked(_, target, _, _, _, _, _, _) -> Some target
                    | _ -> None)
                |> List.distinct

            // Those a harmful cast or feature hurt with no attack roll (a save spell, Divine Spark), after those struck.
            struck @ (dry.Attacked |> Set.toList |> List.filter (fun id -> not (List.contains id struck)))

        let tried = actions |> List.filter party

        if not (tried |> List.exists aggressive) then
            []
        else
            let hand = tried |> List.filter (fun action -> not (fromRange world action)) |> struckBy
            struckBy tried |> List.map (fun id -> id, (if List.contains id hand then Close else Near))

    /// The foes a party attack brings into the fight (§3.1): the attacked first, where `partyAttacks` puts them, then
    /// every other present, living, Hostile NonPlayer, Near; cut to `maxCombatants` with the party. Nobody attacked:
    /// no foes (attitude alone never starts a fight).
    let startingFoes (world: World) (attacked: (CharacterId * Zone) list) =
        let room = max 0 (maxCombatants - (partyEntrants world).Length)

        let others =
            World.present world
            |> List.filter (fun character ->
                character.Kind = NonPlayer
                && character.Life = Alive
                && character.Attitude = Hostile
                && not (attacked |> List.exists (fun (id, _) -> id = character.Id)))
            |> List.sortBy (fun character -> Id.character character.Id)
            |> List.map (fun character -> character.Id, Near)

        if attacked.IsEmpty then [] else attacked @ others |> List.truncate room

    /// Who dodged last round (its orders), still protected until their own turn this round.
    let lastDodgers (lastRound: PlannedAction list) =
        lastRound
        // A Bonus Action feature is played beside the action (#27); Patient Defense's Dodge is carried as `Dodging`.
        |> List.filter (fun order -> not (isBonusFeature order.Kind))
        |> List.distinctBy _.Actor // a second order was refused, never played
        |> List.filter _.Kind.IsDodge
        |> List.map _.Actor
        |> Set.ofList

    /// The members who got ready among these actions and can still act, if a living Hostile was with the party as their
    /// page opened (after `pages`) and the party has not left that place.
    let private gotReady (pages: Page list) (now: World) (actions: PlannedAction list) =
        match actions |> List.filter _.Kind.IsReady with
        | [] -> Set.empty
        | ready ->
            let before = Evolve.ofPages pages

            let foeThere =
                before.Characters.Values
                |> Seq.exists (fun character ->
                    character.Kind = NonPlayer
                    && character.Location = before.PartyLocation
                    && character.Life = Alive
                    && character.Attitude = Hostile)

            ready
            |> List.map _.Actor
            |> List.filter (fun id ->
                foeThere
                && now.PartyLocation = before.PartyLocation
                && now.Characters.TryFind id |> Option.exists Sheet.canAct)
            |> Set.ofList

    /// Who has Advantage on Initiative if a fight begins now (#322): who got ready for a foe on this page (`actions`,
    /// after `pages`) or on the last one. It lasts no longer: a danger the party was warned of (#286) strikes at the
    /// earliest as the page after their answer closes.
    let readied (pages: Page list) (now: World) (actions: PlannedAction list) =
        let onLast =
            match List.rev pages with
            | last :: earlier when not earlier.IsEmpty -> gotReady (List.rev earlier) now last.Actions
            | _ -> Set.empty

        Set.union onLast (gotReady pages now actions)

    /// The page's actions as round 1's orders. A member who got ready has given none, so code's default keeps them on
    /// guard (a Dodge, `withDefaults`); talk or a step beside it does not take that guard away.
    let private openingOrders (actions: PlannedAction list) =
        let ready = actions |> List.filter _.Kind.IsReady |> List.map _.Actor |> Set.ofList

        actions
        |> List.filter (fun action ->
            not action.Kind.IsReady && not (action.Kind.IsNoRoll && ready.Contains action.Actor))

    /// What the difficulty adds as a fight begins: Gentle's mercy (#402).
    let private mercy (difficulty: StoryDifficulty option) =
        [ if StoryDifficulty.sparesOnce difficulty then
              MercyBegan ]

    /// Play a round page: on round 1 (`world` has no fight and `foes` is not empty) the fight starts first, with
    /// initiative; then every combatant without an order gets code's default (`withDefaults`; `lastRound` is the
    /// previous round page's Actions) and the round runs. `ready`: who has Advantage as the fight starts (`readied`).
    /// None if there is no fight to play.
    let playRoundAnswered
        (answers: RulingAnswers)
        (difficulty: StoryDifficulty option)
        (storySeed: uint64)
        (page: int)
        (world: World)
        (foes: (CharacterId * Zone) list)
        (ready: Set<CharacterId>)
        (lastRound: PlannedAction list)
        (orders: PlannedAction list)
        =
        let orders = if world.Combat.IsSome then orders else openingOrders orders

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
                let began, rolls = start storySeed page angered false ready foes
                Some(hostile @ began :: mercy difficulty @ atInitiative storySeed page angered, rolls)

        started
        |> Option.bind (fun (startEvents, initiative) ->
            let begun = Evolve.fold world startEvents

            begun.Combat
            |> Option.map (fun fight ->
                // One set of streams for the page: the foes' choices draw first, then their turns go on from there.
                let streamOf = streams storySeed page fight
                let chosen = foeOrders streamOf begun fight lastRound orders
                let all, defaulted = withDefaults begun fight lastRound (orders @ chosen)
                let played = roundAnswered answers difficulty streamOf (lastDodgers lastRound) begun all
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
                  Orders = all @ outcome.Added |> List.sortBy (fun order -> position order.Actor)
                  Defaulted =
                    defaulted @ (outcome.Added |> List.map _.Actor)
                    |> List.filter (fun id -> sideOf id = Some PartySide)
                  FoeFallbacks = outcome.Fallbacks |> List.filter (fun id -> sideOf id = Some FoeSide) |> List.length
                  Outcome =
                    { outcome with
                        Rolls = initiative @ outcome.Rolls
                        Events = startEvents @ outcome.Events } }))

    /// `playRoundAnswered` with no answers (the rulings' words decide, #181) and nobody ready.
    let playRoundWith difficulty storySeed page world foes lastRound orders =
        playRoundAnswered RulingAnswers.none difficulty storySeed page world foes Set.empty lastRound orders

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
    /// a fight. A combatant falls Prone when they go down (Harm.damage) and stands as part of their turn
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
    /// (`Xp.endOfFight`: the foes beaten and those that fled, #136, #360, §9), or the next round.
    let close (world: World) =
        match world.Combat with
        | None -> []
        | Some fight ->
            match ending world fight with
            // D3: a beaten party is captured or left for dead, not finished off, so the dying become stable.
            | Some FightEnd.PartyFell ->
                [ for character in world.Party |> List.choose world.Characters.TryFind do
                      if DeathSaves.rolling character then
                          DeathSaveRolled(character.Id, DeathSaves.stable)
                  yield! Clock.endFight world FightEnd.PartyFell
                  yield! Xp.endOfFight world fight ]
            | Some other -> Clock.endFight world other @ Xp.endOfFight world fight
            | None -> endRound world

    // ---------- endings the Resolver may ask for (#101, §3.1, §3.2) ----------

    let private socialSkills = set [ Persuasion; Deception; Intimidation ]

    /// The foes with a cause to stop fighting this round (§3.2), for `Decide.Context.MayStopFighting`: every foe in the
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
    /// rolls, rolled at commit; round 1 is the next page. `ready`: who has Advantage (`readied`). Nothing when a
    /// fight runs or no foe qualifies.
    let ambushWith
        (difficulty: StoryDifficulty option)
        (storySeed: uint64)
        (page: int)
        (world: World)
        (ready: Set<CharacterId>)
        (ops: Op list)
        =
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
                start storySeed page world (starts |> List.exists snd) ready (foes |> List.map (fun id -> id, Near))

            began :: mercy difficulty @ atInitiative storySeed page world, rolls

    /// `ambushWith` a story that has no difficulty.
    let ambush storySeed page world ready ops = ambushWith None storySeed page world ready ops
