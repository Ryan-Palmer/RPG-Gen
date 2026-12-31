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

    /// How many foes there is room for beside the party.
    let private room (world: World) = max 0 (Bands.maxCombatants - (partyEntrants world).Length)

    /// Whether an attack is made from a distance (#360): a weapon that shoots or is thrown (#540), a spell with a range in feet or more
    /// (not Self or Touch: Burning Hands starts at the caster's hands), or Divine Spark (30 feet).
    let private fromRange (world: World) (action: PlannedAction) =
        let isRanged actor weapon = (Throws.lineOf world actor (Throws.blowOf world action weapon)).Ranged

        match action.Kind with
        | Attack(_, weapon) ->
            world.Characters.TryFind action.Actor |> Option.exists (fun actor -> isRanged actor weapon)
        // A spell that lands with a weapon's hit goes as far as the weapon (#405).
        | Cast(SpellId(Spells.Carried carried), target :: _) ->
            world.Characters.TryFind action.Actor
            |> Option.exists (fun actor ->
                match Mechanics.readySwing world actor action.Intent carried [] (Some target) with
                | Ok weapon -> isRanged actor weapon
                | Error _ -> false)
        | Cast(spell, _) ->
            Spells.tryFind (Id.spell spell)
            |> Option.exists (fun data -> data.Range <> Spells.Self && data.Range <> Spells.Touch)
        | UseFeature(FeatureId("divine-spark" | "turn-undead"), _) -> true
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

    /// The page's actions, where a refused blow at a creature that only the encounter budget made Indifferent lands
    /// (#529, `AttackChoice.atCalmed`). A creature that somebody strikes as it is needs no help: it turns Hostile by itself.
    let atCalmed (storySeed: uint64) (page: int) (pages: Page list) (world: World) (actions: PlannedAction list) =
        let calmed = Encounter.calmed pages

        if calmed.IsEmpty then
            actions
        else
            let struck = partyAttacks storySeed page world actions |> List.map fst |> Set.ofList
            actions |> List.map (AttackChoice.atCalmed (Set.difference calmed struck) world)

    /// Whether a turn page made this foe in the place where it stands, and no later page moved it or the party.
    let private standsWhereMade (pages: Page list) (foe: Character) =
        let made (page: Page) =
            page.Number > 0
            && page.Events
               |> List.exists (function
                   | CharacterCreated created -> created.Id = foe.Id && created.Location = foe.Location
                   | _ -> false)

        let moved (page: Page) =
            Evolve.pageEvents page
            |> List.exists (function
                | CharacterMoved(who, _) -> who = foe.Id
                | PartyMoved _ -> true
                | _ -> false)

        pages
        |> List.tryFindIndexBack made
        |> Option.exists (fun index -> pages |> List.skip (index + 1) |> List.exists moved |> not)

    /// The foes that a page made in the next place, where neither they nor the party have moved since (#541,
    /// docs/design/next-door.md): the page most often told them as here. None while a fight runs.
    let madeNextDoor (pages: Page list) (world: World) =
        let nextDoor =
            world.Locations.TryFind world.PartyLocation
            |> Option.map (_.Exits >> List.map _.To)
            |> Option.defaultValue []

        if world.Combat.IsSome then
            []
        else
            world.Characters.Values
            |> Seq.filter (fun foe ->
                foe.Kind = NonPlayer
                && foe.Life = Alive
                && foe.Attitude = Hostile
                && List.contains foe.Location nextDoor
                && standsWhereMade pages foe)
            |> List.ofSeq

    /// Whom an act strikes at: the attack's target, or those a harmful spell is cast on.
    let struckAt (action: PlannedAction) =
        match action.Kind with
        | Attack(target, _) -> [ target ]
        | kind -> harmfulCast kind |> Option.defaultValue []

    /// The foes that a blow or a harmful spell brings to the party (#541): a member strikes at one of `madeNextDoor`. It comes only when the
    /// blow then passes every guard.
    let drawnIn (storySeed: uint64) (page: int) (pages: Page list) (world: World) (actions: PlannedAction list) =
        let struckAt = actions |> List.collect struckAt

        if struckAt.IsEmpty then
            []
        else
            madeNextDoor pages world
            |> List.filter (fun foe -> List.contains foe.Id struckAt)
            |> List.map (fun foe -> foe.Id, CharacterMoved(foe.Id, world.PartyLocation))
            |> List.filter (fun (id, comes) ->
                partyAttacks storySeed page (Evolve.fold world [ comes ]) actions
                |> List.exists (fun (struck, _) -> struck = id))
            |> List.map snd

    /// The foes a party attack brings into the fight (§3.1): the attacked first, where `partyAttacks` puts them, then
    /// every other present, living, Hostile NonPlayer who is no captive, Near; cut to `maxCombatants` with the party. Nobody attacked:
    /// no foes (attitude alone never starts a fight).
    let startingFoes (world: World) (attacked: (CharacterId * Zone) list) =
        let others =
            World.present world
            |> List.filter (fun character ->
                character.Kind = NonPlayer
                && character.Life = Alive
                && character.Attitude = Hostile
                && not (World.isCaptive character)
                && not (attacked |> List.exists (fun (id, _) -> id = character.Id)))
            |> List.sortBy (fun character -> Id.character character.Id)
            |> List.map (fun character -> character.Id, Near)

        // A prisoner can only take the blow (docs/design/bound.md): it is no fight, unless an enemy stands by.
        let isPrisoner (id, _) = World.isBound world world.Characters[id]

        if attacked.IsEmpty || (others.IsEmpty && attacked |> List.forall isPrisoner) then
            []
        else
            attacked @ others |> List.truncate (room world)

    /// A band that the party's blow brings into a fight is several from now on (`Bands.gather`).
    /// `isMadeNow`: this page's blow has made a monster, which the page before told of (`WhomBlow.bringNew`).
    let gathering difficulty (storySeed: uint64) (page: int) (pages: Page list) isMadeNow (world: World) actions =
        if world.Combat.IsSome then
            []
        else
            partyAttacks storySeed page world actions
            |> startingFoes world
            |> List.map fst
            |> Bands.gather
                difficulty
                storySeed
                page
                pages
                (if isMadeNow then pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue "" else "")
                world

    /// An area spell at a band's leader reaches those who have only now come to stand there.
    let atGathered (gathered: Event list) (action: PlannedAction) =
        let bands =
            gathered
            |> List.choose (function
                | BandGathered band -> Some band
                | _ -> None)

        match action.Kind with
        | Cast(SpellId key, targets) when
            Spells.tryFind key |> Option.exists (fun spell -> spell.Targets = Spells.Area && Spells.harms spell)
            ->
            let others =
                bands |> List.filter (fun band -> List.contains band.Leader targets) |> List.collect _.Others

            { action with
                Kind = Cast(SpellId key, targets @ others |> List.distinct) }
        | _ -> action

    /// The rest of a band that had given up, as a hero strikes one of them: hostile again as the round ends, so that they act from
    /// the next one on. Whoever is not in the fight rolls for their place in it. No more than there is room for.
    let private rousing storySeed page (before: World) (events: Event list) (world: World) =
        match world.Combat with
        | None -> [], []
        | Some fight ->
            let ids = Bands.roused before events
            let within, outside = ids |> List.partition (inOrder fight)
            let free = max 0 (Bands.maxCombatants - fight.Order.Length)
            let angry = within @ (outside |> List.truncate free)

            let joined, rolls =
                angry
                |> List.choose (fun id ->
                    join
                        storySeed
                        page
                        world
                        fight
                        { Id = id
                          Side = FoeSide
                          Zone = Some Near })
                |> List.unzip

            (angry |> List.map (fun id -> AttitudeChanged(id, Hostile)))
            @ joined
            @ freshBreaths world (outside |> List.filter (fun id -> List.contains id angry))
            @ Arms.takeUp world angry,
            rolls

    /// Who dodged last round (its orders), still protected until their own turn this round.
    let lastDodgers (lastRound: PlannedAction list) =
        lastRound
        // Patient Defense's Dodge is carried as `Dodging`.
        |> List.filter (isBeside lastRound >> not)
        |> List.distinctBy _.Actor // a second order was refused, never played
        |> List.filter _.Kind.IsDodge
        |> List.map _.Actor
        |> Set.ofList

    /// What the difficulty adds as a fight begins: Gentle's mercy (#402).
    let private mercy (difficulty: StoryDifficulty option) =
        [ if StoryDifficulty.sparesOnce difficulty then
              MercyBegan ]

    /// The Resolver's ops a round page does not take (§7), each dropped and counted, never rejected: Damage to a
    /// combatant (harm in a fight comes from the dice; a Fall stays, for a shove off a ledge) and AwardXp (code awards
    /// the fight's XP when it is won). Returns the kept ops, the harm dropped and the XP dropped.
    let dropResolverOps (fight: Combat) (ops: Op list) =
        let harm, rest =
            ops
            |> List.partition (function
                | Damage(who, _, _, _) -> inOrder fight who
                | _ -> false)

        let xp, kept = rest |> List.partition _.IsAwardXp
        kept, harm, xp

    /// The conditions that the storyteller's answer may not give, for code plays what causes them: any on a hero (#281, #293,
    /// docs/design/condition-sources.md), and in a round Prone on a combatant who lost no contest (#117), and any on a foe on
    /// whom an act won an edge (#398). Anyone else keeps theirs: a foe tied up or knocked out is the players' doing.
    /// Returns the ops to apply, those that the round drops, and the heroes' others.
    let dropConditions
        (world: World)
        (fight: Combat option)
        (rolls: RollResult list)
        (events: Event list)
        (ops: Op list)
        =
        let lostContest who =
            rolls
            |> List.exists (function
                | Contested(_, _, opponent, _, true) -> opponent = who
                | _ -> false)

        let isEdged who =
            events
            |> List.exists (function
                | EdgeWon edge -> edge.On = who && edge.Kind <> EdgeKind.Hidden
                | _ -> false)

        let isRounds op =
            match fight, op with
            | Some fight, AddCondition(who, condition, _) ->
                isEdged who || (condition = Prone && inOrder fight who && not (lostContest who))
            | _ -> false

        let isOnHero op =
            match op with
            | AddCondition(who, _, _) -> List.contains who world.Party
            | _ -> false

        let rounds, rest = ops |> List.partition isRounds
        let heroes, kept = rest |> List.partition isOnHero
        kept, rounds, heroes

    /// How the fight has ended, if it has (§3.2). While a foe in the order is alive, Hostile and here, the fight goes
    /// on unless no party member is alive and here (PartyFell: D3, Ryan's call). Every foe gone from the order (they
    /// fled, #100): Routed. With none here: Routed if a
    /// foe is still alive and Hostile somewhere else, else Won (every foe Down, Dead or yielded: a truce counts). A
    /// party that flees or yields ends the fight in the round itself (`round`: Fled, Surrendered).
    let ending (world: World) (fight: Combat) =
        let fighting =
            allOn fight FoeSide
            |> List.choose (fun combatant -> world.Characters.TryFind combatant.Id)
            |> List.filter (fun foe -> foe.Life = Alive && foe.Attitude = Hostile)

        if (allOn fight FoeSide).IsEmpty then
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
                Harm.stabiliseDying world @ Clock.endFight world FightEnd.PartyFell @ Xp.endOfFight world fight
            | Some other ->
                // Only their animal still stands: no hand is left to tend the dying, so the win itself saves them (#582).
                let isTended =
                    standingOn world fight PartySide
                    |> List.exists (fun member' -> not (World.isAnimal world.Characters[member'.Id]))

                (if isTended then [] else Harm.stabiliseDying world)
                @ Ransom.returned world
                @ Clock.endFight world other
                @ Xp.endOfFight world fight
            | None -> endRound world

    // ---------- a won fight ends (#401, docs/design/clever-acts.md section 3) ----------

    /// One round of a fight under way: the foes' orders, code's defaults, every turn, then morale. Returns every order,
    /// who was defaulted, the round, and the signs of the breaths to come (#443), which are not in it: a won fight that code
    /// ends has none.
    let private playBegun answers difficulty streamOf (world: World) (fight: Combat) lastRound orders =
        let chosen = foeOrders difficulty streamOf world fight lastRound orders
        let all, defaulted = withDefaults world fight lastRound (orders @ chosen)
        let played = roundDefaulted defaulted answers difficulty streamOf (lastDodgers lastRound) world all
        let saves, broke = moraleWith difficulty streamOf played.Demanded world played.World
        let steadied = Evolve.fold played.World broke
        let recharged = recharge difficulty streamOf steadied

        all,
        defaulted,
        { played with
            World = Evolve.fold steadied recharged
            Rolls = played.Rolls @ saves
            Events = played.Events @ broke @ recharged },
        signs difficulty (Evolve.fold steadied recharged)

    /// The tries at playing a fight on, and how many of them must be won with no more heroes down.
    let private tries, private triesWon = 60, 54

    /// The rounds a try may take.
    let private longestTry = 20

    let private heroesUp (world: World) =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun hero -> hero.Life = Alive)
        |> List.length

    /// Every hero who can act strikes the nearest foe with the weapon in hand.
    let private blows (world: World) (fight: Combat) : PlannedAction list =
        let inHand (hero: Character) =
            World.itemsHeldBy hero.Id world
            |> List.tryFind (fun item -> item.Kind.IsWeapon && hero.Equipped.Contains item.Id)
            |> Option.map _.Id

        match partyRetarget world fight with
        | None -> []
        | Some foe ->
            actors world fight PartySide
            |> List.map (fun id ->
                { Actor = id
                  Intent = "attacks"
                  Kind = Attack(foe, inHand world.Characters[id]) })

    /// Whether the fight, played on from the end of a round with these dice, is won with `standing` heroes still up.
    [<TailCall>]
    let rec private wonCleanly difficulty seed page standing (lastRound: PlannedAction list) rounds (world: World) =
        match world.Combat with
        | None -> standing > 0 && heroesUp world >= standing
        | Some _ when rounds = 0 -> false
        | Some fight ->
            let orders, _, played, coming =
                playBegun
                    RulingAnswers.none
                    difficulty
                    (streams seed page fight)
                    world
                    fight
                    lastRound
                    (blows world fight)

            let shown = Evolve.fold played.World coming
            let next = Evolve.fold shown (close shown)
            wonCleanly difficulty seed (page + 1) standing orders (rounds - 1) next

    /// Whether the heroes have won a fight that still runs: the foes that have not fled have half their HP or fewer
    /// between them (the fallen have none), and of `tries` at playing it on, with every hero attacking, at least
    /// `triesWon` are won with no more heroes down. The tries draw from dice of their own, never the story's.
    let decided difficulty (storySeed: uint64) page (world: World) (lastRound: PlannedAction list) =
        match world.Combat with
        | Some fight when (ending world fight).IsNone ->
            let foes = allOn fight FoeSide |> List.choose (fun combatant -> world.Characters.TryFind combatant.Id)

            let left = standingOn world fight FoeSide |> List.sumBy (fun one -> world.Characters[one.Id].Hp.Current)

            let next = Evolve.fold world (close world)

            let failed attempt =
                let seed = storySeed ^^^ (uint64 attempt * 0x9E3779B97F4A7C15UL)
                not (wonCleanly difficulty seed page (heroesUp world) lastRound longestTry next)

            // Stops at the first failure too many.
            2 * left <= (foes |> List.sumBy _.Hp.Max)
            && seq { 1..tries } |> Seq.filter failed |> Seq.truncate (tries - triesWon + 1) |> Seq.length
               <= tries - triesWon
        | _ -> false

    /// The events that finish a won fight on this page (`FoeAi.overcome`); none while it is still a fight.
    let private finishing difficulty storySeed page streamOf (world: World) lastRound =
        match world.Combat with
        | Some fight when decided difficulty storySeed page world lastRound -> overcome streamOf world fight
        | _ -> []

    /// The heroes who won their hiding on the page before the fight's first round, and have not rested since: they are still
    /// hidden as it begins ("hides behind a pine", and on the next page "shoots from her hiding place").
    let hidBefore (pages: Page list) (world: World) : CharacterId list =
        match List.tryLast pages, world.Combat with
        | Some last, fight when
            last.Round.IsNone
            && fight |> Option.forall (fun fight -> fight.Round = 1)
            && not (last.Actions |> List.exists _.Kind.IsTakeRest)
            ->
            let contests who =
                last.Actions
                |> List.exists (fun action ->
                    match action.Kind with
                    | Contest(SkillCheck Stealth, _, _) -> action.Actor = who
                    | _ -> false)

            last.Rolls
            |> List.choose (function
                | Checked(who, SkillCheck Stealth, _, _, true) -> Some who
                | Contested(who, _, _, _, true) when contests who -> Some who
                | _ -> None)
            |> List.distinct
            |> List.filter (fun who ->
                List.contains who world.Party
                && world.Characters.TryFind who
                   |> Option.exists (fun hero -> hero.Location = world.PartyLocation && Sheet.canAct hero))
        | _ -> []

    /// Play a round page: on round 1 (`world` has no fight and `foes` is not empty) the fight starts first, with
    /// initiative; then every combatant without an order gets code's default (`withDefaults`; `lastRound` is the
    /// previous round page's Actions) and the round runs. A check that only leads into a blow gives way to it
    /// (`OneAct.keepBlows`, #562). `wants`: the aims chosen for the foes on this page (#399), if any.
    /// `pays`: the party pays the robbers in this round (`Ransom.paying` wrote the orders), and who by the player's words. The robbers ask for their gold
    /// as the round ends in which the aims were chosen, if the fight goes on.
    /// `hidden`: the heroes who hid on the page before the fight's first round (`hidBefore`).
    /// None if there is no fight to play.
    let playRoundFrom
        (hidden: CharacterId list)
        (pays: Ransom.Payer option)
        (wants: (CharacterId * FoeAim) list)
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
            // What was thrown last round is in hand again (#535).
            | Some _, _ -> Some(Throws.returned world, [])
            | None, [] -> None
            | None, foes ->
                // The attacked turn Hostile as the fight begins (a named bystander, §3.1), so none starts yielded.
                let hostile =
                    foes
                    |> List.choose (fun (id, _) -> world.Characters.TryFind id)
                    |> List.collect (CastSpell.provoked world)

                let angered = Evolve.fold world hostile
                let began, rolls = start storySeed page angered false foes
                let ids = foes |> List.map fst
                let ready = freshBreaths angered ids @ Arms.takeUp angered ids
                Some(hostile @ began :: mercy difficulty @ atInitiative storySeed page angered @ ready, rolls)

        started
        |> Option.bind (fun (startEvents, initiative) ->
            // What the foes want (#399) is known before anybody acts.
            let startEvents =
                startEvents @ List.map FoeAimed wants @ (pays |> Option.map (_.Named >> RansomMet) |> Option.toList)

            let startEvents =
                startEvents
                @ [ for who in hidden do
                        EdgeWon
                            { On = who
                              Kind = EdgeKind.Hidden
                              By = who
                              EndsAfterRound = 1 } ]

            let begun = Evolve.fold world startEvents

            begun.Combat
            |> Option.map (fun fight ->
                // One set of streams for the page: the foes' choices draw first, then their turns go on from there.
                let streamOf = streams storySeed page fight

                let all, defaulted, played, coming =
                    playBegun answers difficulty streamOf begun fight lastRound (OneAct.keepBlows begun orders)

                let roused, places = rousing storySeed page world (startEvents @ played.Events) played.World

                let played =
                    { played with
                        World = Evolve.fold played.World roused
                        Events = played.Events @ roused
                        Rolls = played.Rolls @ places }

                // Those who have just taken up the fight again do not lose it in the same breath.
                let finish =
                    if roused.IsEmpty then
                        finishing difficulty storySeed page streamOf (Evolve.fold played.World coming) all
                    else
                        []

                // Those whom the heroes' last blows would kill: whom a player's melee order strikes is asked about, and one who is to live is not
                // struck down so (#546).
                let finished =
                    finish
                    |> List.choose (function
                        | LifeChanged(foe, Dead) -> Some foe
                        | _ -> None)

                let isSpared = finished |> List.exists (Spare.wanted answers).Contains
                let last = if finish.IsEmpty || isSpared then coming else finish

                let asked =
                    if isSpared then
                        []
                    else
                        all
                        |> List.choose (fun order ->
                            match order.Kind with
                            | Attack(foe, _) when
                                List.contains foe finished
                                && List.contains order.Actor world.Party
                                && Spare.isMelee begun order
                                ->
                                Some(order, foe)
                            | _ -> None)

                let played =
                    { played with
                        Felled = played.Felled @ asked }

                let last =
                    let ended = Evolve.fold played.World last

                    match ended.Combat with
                    | Some current when not wants.IsEmpty && (ending ended current).IsNone ->
                        last @ Ransom.asked ended
                    | _ -> last

                let outcome =
                    { played with
                        World = Evolve.fold played.World last
                        Events = played.Events @ last }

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
                  Lines = Map.empty
                  Speaks = None
                  Outcome =
                    { outcome with
                        Rolls = initiative @ outcome.Rolls
                        Events = startEvents @ outcome.Events } }))

    /// `playRoundFrom` with nobody in hiding.
    let playRoundAnswered pays wants answers difficulty storySeed page world foes lastRound orders =
        playRoundFrom [] pays wants answers difficulty storySeed page world foes lastRound orders

    /// `playRoundAnswered` with no aims and no answers: the rulings' words decide (#181).
    let playRoundWith difficulty storySeed page world foes lastRound orders =
        playRoundAnswered None [] RulingAnswers.none difficulty storySeed page world foes lastRound orders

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

            let foes = allOn fight FoeSide |> List.map _.Id

            if persuaded then
                // One that held when told to give up is not talked down by the Resolver either (#398).
                foes |> List.filter (Edges.steeled fight >> not) |> Set.ofList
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
    let ambushWith (difficulty: StoryDifficulty option) (storySeed: uint64) (page: int) (world: World) (ops: Op list) =
        let starts =
            ops
            |> List.choose (function
                | StartFight(foes, surprised, _) -> Some(foes, surprised)
                | _ -> None)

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
            |> List.truncate (room world)

        if world.Combat.IsSome || foes.IsEmpty then
            [], []
        else
            let began, rolls =
                start storySeed page world (starts |> List.exists snd) (foes |> List.map (fun id -> id, Near))

            began :: mercy difficulty
            @ atInitiative storySeed page world
            @ freshBreaths world foes
            @ Arms.takeUp world foes,
            rolls

    /// `ambushWith`, where a band is several from now on (`Bands.gather`), all of them in the fight. `beat`: the page that is
    /// being written, which may have made it.
    let ambushGathered difficulty storySeed page pages beat (world: World) (ops: Op list) =
        let foes =
            ops
            |> List.collect (function
                | StartFight(foes, _, _) -> foes
                | _ -> [])
            |> List.distinct
            |> List.filter (fun id -> world.Characters.TryFind id |> Option.exists (fun foe -> foe.Attitude = Hostile))

        let gathered = Bands.gather difficulty storySeed page pages beat world foes

        let withOthers =
            match Bands.joining gathered with
            | [] -> ops
            | others -> ops @ [ StartFight(others, false, "the rest of the band") ]

        match ambushWith difficulty storySeed page (Evolve.fold world gathered) withOthers with
        | [], _ -> [], []
        | began, rolls -> gathered @ began, rolls

    /// `ambushWith` a story that has no difficulty.
    let ambush storySeed page world ops = ambushWith None storySeed page world ops
