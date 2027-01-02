/// The world as a fold over events. Rule-free: every event already carries its consequences
/// (who moved, HP after, the new level), so this only copies values in. Decide.fs owns the rules.
module RPGGen.Core.Evolve

let emptyBible =
    { Title = ""
      Genre = ""
      Tone = ""
      Magic = ""
      Limits = ""
      ArtStyle = "" }

let empty: World =
    { Bible = emptyBible
      Characters = Map.empty
      Items = Map.empty
      Locations = Map.empty
      Quests = Map.empty
      Party = []
      PartyLocation = LocationId ""
      Facts = Map.empty
      Lore = []
      Clock = GameTime 0
      Seconds = 0
      LastLongRest = None
      Weather = ""
      Notebook = DmNotebook.Empty
      Combat = None
      Mercy = false
      FoeAims = Map.empty
      Bands = []
      Ransom = None
      Bribed = Map.empty
      Lying = Map.empty
      PackUsed = Map.empty
      Dcs = []
      Arc = None
      Menaces = Map.empty
      Raided = Set.empty
      Judged = Map.empty
      Hubs = Map.empty
      Kinds = Map.empty
      Parts = Map.empty
      Regions = []
      Land = None
      Residents = []
      Promises = []
      PaidHere = Map.empty
      PaidFoes = Set.empty
      Refusals = Map.empty
      Parted = Map.empty
      Waiting = Map.empty
      Bound = Map.empty
      Brief = None
      Trouble = None
      Given = []
      KeptPeople = []
      Scale = None
      Hooks = []
      Seeded = Map.empty
      Serving = None
      Sides = []
      Nights = Map.empty
      WaysFound = Set.empty
      Due = None
      Tellings = []
      Moment = None
      Weighed = Set.empty
      Faced = []
      Factions = Map.empty
      Links = []
      Shops = Map.empty
      Shopless = Set.empty
      Ways = []
      Shut = []
      Stops = []
      Ride = None
      Going = None
      Passed = Set.empty
      March = None }

/// `place`, in no region yet, belongs to the one of `beside`. Not where a sequel starts (`Sequel.startingAt`): a week's road
/// joins it to a land that it is not in, and a stop on that road does not put it there.
let private joinRegion (beside: LocationId) (place: LocationId) (world: World) =
    let isApart =
        World.isRoadside world beside
        && World.tryLocation place world
           |> Option.exists (
               _.Exits >> List.exists (fun exit -> exit.To <> beside && (World.regionOf exit.To world).IsSome)
           )

    if (World.regionOf place world).IsSome || isApart then
        world
    else
        { world with
            Regions =
                world.Regions
                |> List.map (fun region ->
                    if region.Places.Contains beside then
                        { region with
                            Places = region.Places.Add place }
                    else
                        region) }

let private updateCharacter id update (world: World) =
    match world.Characters.TryFind id with
    | Some character ->
        { world with
            Characters = world.Characters.Add(id, update character) }
    | None -> world

/// Companions who waited where the party now is, or who came to it, are of it again (#582).
let private together (world: World) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        World.isAway world person && person.Location = world.PartyLocation && person.Life <> Dead)
    |> Seq.fold
        (fun (world: World) person ->
            { world with
                Party = world.Party @ [ person.Id ]
                Waiting = world.Waiting.Remove person.Id }
            |> updateCharacter person.Id (fun character ->
                { character with
                    Kind = PlayerCharacter }))
        world

/// Gold between a robber and the heroes (#531): to them (1) or from them (-1).
let private moveShares sign robber shares (world: World) =
    let pay who gold = updateCharacter who (fun one -> { one with Purse = one.Purse + gold })

    shares
    |> List.fold (fun world (hero, gold) -> world |> pay hero (sign * gold) |> pay robber (-sign * gold)) world

let private updateNight key update (world: World) =
    { world with
        Nights =
            world.Nights
            |> Map.map (fun _ nights ->
                nights |> List.map (fun night -> if night.Key = key then update night else night)) }

/// The tags of a way's exits, from both its ends.
let private updateWay (one: LocationId) (other: LocationId) (change: Set<string> -> Set<string>) (world: World) =
    { world with
        Locations =
            world.Locations
            |> Map.map (fun from location ->
                if from <> one && from <> other then
                    location
                else
                    { location with
                        Exits =
                            location.Exits
                            |> List.map (fun exit ->
                                if (from = one && exit.To = other) || (from = other && exit.To = one) then
                                    { exit with Tags = change exit.Tags }
                                else
                                    exit) }) }

let private updateItem id update (world: World) =
    match world.Items.TryFind id with
    | Some item ->
        { world with
            Items = world.Items.Add(id, update item) }
    | None -> world

let private updateLocation id update (world: World) =
    match world.Locations.TryFind id with
    | Some location ->
        { world with
            Locations = world.Locations.Add(id, update location) }
    | None -> world

let private updateJobPlace (key: HookKey) (update: JobPlace -> JobPlace) (world: World) =
    { world with
        Hooks =
            world.Hooks
            |> List.map (fun hook ->
                if hook.Key = key then
                    { hook with
                        Place = hook.Place |> Option.map update }
                else
                    hook) }

let private updateQuest id update (world: World) =
    match world.Quests.TryFind id with
    | Some quest ->
        { world with
            Quests = world.Quests.Add(id, update quest) }
    | None -> world

/// Change the fight in progress; outside a fight a combat event changes nothing.
let private updateCombat update (world: World) =
    match world.Combat with
    | Some combat ->
        { world with
            Combat = Some(update combat) }
    | None -> world

/// The rounds that a spell or a feature still has when the fight ends, counted from round 1 of the next one, where
/// rounds start again (#324). Between the fights its minute on the clock ends it.
let private carryRounds (fought: int) (character: Character) =
    let left = Option.map (fun round -> round - fought)

    { character with
        Concentration =
            character.Concentration
            |> Option.map (fun held ->
                { held with
                    EndsAfterRound = left held.EndsAfterRound })
        Active =
            character.Active
            |> Option.map (
                List.map (fun held ->
                    { held with
                        EndsAfterRound = left held.EndsAfterRound })
            ) }

/// No spell holds this condition any more.
let private letGo (hold: HeldCondition) (world: World) =
    { world with
        Characters =
            world.Characters
            |> Map.map (fun _ character ->
                match character.Concentration with
                | Some held when held.Holds |> List.contains hold ->
                    { character with
                        Concentration =
                            Some
                                { held with
                                    Holds = held.Holds |> List.filter ((<>) hold) } }
                | _ -> character) }

let private sameTimer who condition (timer: RoundTimer) = timer.Who = who && timer.Condition = condition

/// A fight's edges without the one of this kind on this combatant (#398).
let private withoutEdge who kind (combat: Combat) =
    combat.Edges
    |> Option.defaultValue []
    |> List.filter (fun edge -> not (edge.On = who && edge.Kind = kind))

let private withoutHiding who (combat: Combat) =
    { combat with
        Edges =
            combat.Edges
            |> Option.map (List.filter (fun edge -> not (edge.On = who && edge.Kind = EdgeKind.Hidden))) }

let private tags target update (world: World) =
    match target with
    | Character id ->
        world
        |> updateCharacter id (fun character ->
            { character with
                Tags = update character.Tags })
    | Item id -> world |> updateItem id (fun item -> { item with Tags = update item.Tags })
    | Location id ->
        world
        |> updateLocation id (fun location ->
            { location with
                Tags = update location.Tags })
    | Quest _ -> world // quests carry no tags

// ---------- The story arc (#211): copied in with no checks (Arc.fs checks every change before its event is made) ----------

let private updateArc update (world: World) =
    { world with
        Arc = world.Arc |> Option.map update }

let private updateBeat key update (arc: Arc) =
    { arc with
        Beats = arc.Beats |> List.map (fun beat -> if beat.Key = key then update beat else beat) }

let private updateAct number update (arc: Arc) =
    { arc with
        Acts = arc.Acts |> List.map (fun act -> if act.Number = number then update act else act) }

let private updateCast key update (arc: Arc) =
    { arc with
        Cast = arc.Cast |> List.map (fun entry -> if entry.Key = key then update entry else entry) }

/// The arc after an edit, copied in. Arc.fs decides whether the edit is allowed before any event carries it.
let applyEdit (edit: ArcEdit) (arc: Arc) : Arc =
    match edit with
    | RecastBeat(key, from, toward)
    | HandBeat(key, from, toward) ->
        arc
        |> updateBeat key (fun beat ->
            { beat with
                Needs = beat.Needs |> List.map (fun need -> if need = from then toward else need)
                // What a campaign file's beat waited for is lost for good (`StoryArc.refusal`): nothing tells the heroes to
                // bring another, so the beat waits for no other, and can happen again (#515).
                Waits = beat.Waits |> Option.map (List.filter ((<>) from))
                Lost = None
                Routes =
                    beat.Routes
                    |> List.map (fun route ->
                        if route.Via = Some from then { route with Via = Some toward } else route) })
    | ReplaceCast(key, name, role, wants) ->
        arc
        |> updateCast key (fun entry ->
            { entry with
                Name = name
                Role = role
                Wants = wants
                // Somebody else has no pronouns yet: whoever makes them on a page chooses (#323).
                Pronouns = if Names.nameKey entry.Name = Names.nameKey name then entry.Pronouns else None })
    | NewFrontOwner(number, owner) ->
        arc
        |> updateAct number (fun act ->
            { act with
                Front = { act.Front with Owner = owner } })
    | AddRoute(key, route) ->
        arc
        |> updateBeat key (fun beat ->
            { beat with
                Routes = beat.Routes @ [ route ] })
    | RewordBeat(key, what) -> arc |> updateBeat key (fun beat -> { beat with What = what })
    | MoveBeat(key, number) -> arc |> updateBeat key (fun beat -> { beat with Act = number })
    | AddBeat beat ->
        { arc with
            Beats = arc.Beats @ [ beat ] }
    | RewordThroughline(throughline, ending) ->
        { arc with
            Throughline = throughline
            Ending = ending }
    | MakeTurn key -> arc |> updateBeat key (fun beat -> { beat with Turn = true })
    | AddCast entry -> { arc with Cast = arc.Cast @ [ entry ] }

// ---------- Side quests (#227): copied in with no checks (SideQuests.fs checks before an event is made) ----------

let private updateSide key update (world: World) =
    { world with
        Sides = world.Sides |> List.map (fun side -> if side.Key = key then update side else side) }

/// A beat of the main arc or of a side quest: their keys never meet ("a1", "s1b1").
let private moveBeat key update (world: World) =
    { updateArc (updateBeat key update) world with
        Sides =
            world.Sides
            |> List.map (fun side ->
                { side with
                    Beats = side.Beats |> List.map (fun beat -> if beat.Key = key then update beat else beat) }) }

/// The promise closed, paid or lapsed.
let private closed (id: PromiseId) (world: World) =
    { world with
        Promises =
            world.Promises
            |> List.map (fun promise -> if promise.Id = id then { promise with Open = false } else promise) }

/// The coin paid on a promise, with this much more.
let private paidMore (id: PromiseId) (gold: int) (paid: Map<PromiseId, int>) =
    paid.Add(id, gold + (paid.TryFind id |> Option.defaultValue 0))

/// `World.PaidHere` once the party moves on, or a night passes: only what is paid on a promise still open.
let private stillOwed (world: World) =
    world.PaidHere
    |> Map.filter (fun id _ -> world.Promises |> List.exists (fun promise -> promise.Id = id && promise.Open))

let evolve (world: World) (event: Event) : World =
    match event with
    | StoryBegan(bible, start) ->
        { world with
            Bible = bible
            PartyLocation = start }
    | CharacterCreated character ->
        { world with
            // A hero from an older story or file may hold a spell that nobody can cast (#610).
            Characters =
                world.Characters.Add(
                    character.Id,
                    { character with
                        Spells = character.Spells |> Option.map Spells.castable }
                )
            Party = if character.Kind = PlayerCharacter then world.Party @ [ character.Id ] else world.Party }
    | ItemCreated item ->
        { world with
            Items = world.Items.Add(item.Id, item) }
    | LocationCreated location ->
        { world with
            Locations = world.Locations.Add(location.Id, location) }
    | ExitAdded(from, exit) ->
        world
        |> updateLocation from (fun location ->
            { location with
                Exits = location.Exits @ [ exit ] })
        |> joinRegion from exit.To
        |> joinRegion exit.To from
    | CharacterMoved(who, toward) ->
        let isAway = world.Characters.TryFind who |> Option.exists (World.isAway world)

        { world with
            // Wherever a companion is without the party, they wait for it there.
            Waiting = world.Waiting |> Map.change who (fun _ -> if isAway then Some toward else None) }
        |> updateCharacter who (fun character -> { character with Location = toward })
        |> together
    | CompanionJoined character ->
        { world with
            Characters = world.Characters.Add(character.Id, character)
            Party = world.Party @ [ character.Id ]
            // Whoever joins comes along, though told to wait before that.
            Waiting = world.Waiting.Remove character.Id }
    | CompanionLeft(who, attitude, attacks) ->
        { world with
            Party = world.Party |> List.filter ((<>) who)
            Parted = world.Parted.Add(who, world.Clock)
            Refusals =
                world.Refusals.Add(
                    who,
                    { Attitude = attitude
                      ActsEnded = World.turnsOfStory world }
                ) }
        |> updateCharacter who (fun character ->
            { character with
                Kind = NonPlayer
                Joined = None
                Brought = None
                Attitude = attitude
                Attacks = attacks })
    | WaitSet(who, place) ->
        { world with
            Waiting = world.Waiting |> Map.change who (fun _ -> place) }
    | BoundSet(who, true) ->
        { world with
            Bound = world.Bound.Add(who, world.Clock) }
        |> updateCharacter who (fun character ->
            { character with
                Conditions = character.Conditions.Add(Restrained, None) })
        // The ropes hold now, and not the spell that may have.
        |> letGo { Bearer = who; Effect = Restrained }
    | BoundSet(who, false) ->
        { world with
            Bound = world.Bound.Remove who }
        |> updateCharacter who (fun character ->
            { character with
                Conditions = character.Conditions.Remove Restrained })
    | JoinRefused(who, refusal) ->
        { world with
            Refusals = world.Refusals.Add(who, refusal) }
    | PartyMoved(toward, members) ->
        // In another land, by whatever way they came, its own weather (#592). A roadside is on the way still.
        let come =
            World.regionOf toward world
            |> Option.filter (fun region -> not (World.isRoadside world toward) && world.Land <> Some region.Name)

        // The land they leave may be of a story from before #592, with no weather of its own: it keeps what it has now.
        let regions =
            if come |> Option.exists _.Weather.IsSome then
                world.Regions
                |> List.map (fun region ->
                    if Some region.Name = world.Land && region.Weather.IsNone then
                        { region with
                            Weather = Some world.Weather }
                    else
                        region)
            else
                world.Regions

        // A companion who does not go is out of the party until it is back (#582).
        let stays =
            world.Party
            |> List.filter (fun id ->
                not (List.contains id members) && world.Characters.TryFind id |> Option.exists _.Joined.IsSome)

        let moved =
            members
            |> List.fold
                (fun movedSoFar id ->
                    movedSoFar |> updateCharacter id (fun character -> { character with Location = toward }))
                (stays
                 |> List.fold
                     (fun left id -> left |> updateCharacter id (fun character -> { character with Kind = NonPlayer }))
                     world)

        { moved with
            Party = world.Party |> List.filter (fun id -> not (List.contains id stays))
            PartyLocation = toward
            // Nobody watches the prisoners who were there from now on.
            Bound =
                world.Bound
                |> Map.map (fun who since ->
                    // Nobody by that id: the page that made them is damaged (#599).
                    match world.Characters.TryFind who with
                    | Some person when person.Location = world.PartyLocation -> world.Clock
                    | _ -> since)
            // Who waited here has them back.
            Waiting =
                (world.Waiting, stays)
                ||> List.fold (fun waiting id -> waiting.Add(id, world.Characters[id].Location))
                |> Map.filter (fun who place -> place <> toward && not (List.contains who members))
            Parted = (world.Parted, stays) ||> List.fold (fun parted id -> parted.Add(id, world.Clock))
            Regions = regions
            Land = come |> Option.map _.Name |> Option.orElse world.Land
            Weather = come |> Option.bind _.Weather |> Option.defaultValue world.Weather
            Ride = None
            Going = None
            PaidHere = stillOwed world }
        |> together
    | BroughtToo(id, item) ->
        world
        |> updateCharacter id (fun character ->
            { character with
                Brought = character.Brought |> Option.map (Set.add item) })
    | BroughtGiven(id, items) ->
        world
        |> updateCharacter id (fun character ->
            { character with
                Brought = character.Brought |> Option.map (fun brought -> brought - Set.ofList items) })
    | ItemTransferred(id, holder) ->
        let lying =
            match world.Combat, holder, world.Items.TryFind id with
            | Some _, InLocation _, Some({ Holder = HeldBy owner } as item) when
                item.Kind.IsWeapon
                && List.contains owner world.Party
                // Marked as thrown already (#554).
                && not (world.Lying.ContainsKey id)
                ->
                let wasReady = world.Characters.TryFind owner |> Option.exists _.Equipped.Contains(id)

                world.Lying.Add(
                    id,
                    { Owner = owner
                      WasReady = wasReady
                      IsThrown = false }
                )
            // Moved about on the ground, it is still theirs.
            | _, InLocation _, _ -> world.Lying
            | _ -> world.Lying.Remove id

        { world with Lying = lying } |> updateItem id (fun item -> { item with Holder = holder })
    | ItemDestroyed(id, _) ->
        world
        |> updateItem id (fun item ->
            { item with
                Tags = item.Tags.Add "destroyed" })
    | Damaged(who, _, _, _, hp)
    | Healed(who, _, hp) -> world |> updateCharacter who (fun character -> { character with Hp = hp })
    | HealingRolled _
    | DamageRolled _ -> world
    // A death-save tally belongs to one fall: going down starts it at 0/0; waking (healed, a natural 20) or dying
    // ends it.
    | LifeChanged(who, life) ->
        world
        // Nobody who falls is hidden still (#398).
        |> (if life = Alive then id else updateCombat (withoutHiding who))
        |> updateCharacter who (fun character ->
            { character with
                Life = life
                DeathSaves = None })
    // A change to a condition supersedes its round timer (#103); a timed condition in a fight is ConditionAdded
    // followed by RoundTimerSet.
    | ConditionAdded(who, condition, until) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Conditions = character.Conditions.Add(condition, until) })
        |> updateCombat (fun combat ->
            { combat with
                Timers = combat.Timers |> List.filter (not << sameTimer who condition) })
    // A condition that is gone is held by no one: a spell that ends later leaves a new one alone (#344).
    | ConditionRemoved(who, condition) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Conditions = character.Conditions.Remove condition })
        |> (fun world ->
            if condition = Restrained then
                { world with
                    Bound = world.Bound.Remove who }
            else
                world)
        |> letGo { Bearer = who; Effect = condition }
        |> updateCombat (fun combat ->
            { combat with
                Timers = combat.Timers |> List.filter (not << sameTimer who condition) })
    // A fight's round timer carried to the clock (#142): only a condition the character still has.
    | ConditionTimed(who, condition, until) ->
        world
        |> updateCharacter who (fun character ->
            if character.Conditions.ContainsKey condition then
                { character with
                    Conditions = character.Conditions.Add(condition, Some until) }
            else
                character)
        |> updateCombat (fun combat ->
            { combat with
                Timers = combat.Timers |> List.filter (not << sameTimer who condition) })
    | ExhaustionSet(who, level) -> world |> updateCharacter who (fun character -> { character with Exhaustion = level })
    | AttitudeChanged(who, attitude) ->
        world |> updateCharacter who (fun character -> { character with Attitude = attitude })
    | TagSet(target, tag) -> world |> tags target (Set.add tag)
    | TagRemoved(target, tag) -> world |> tags target (Set.remove tag)
    | FactSet(key, value) ->
        { world with
            Facts = world.Facts.Add(key, value) }
    // The same line again adds nothing (#394). Logs from before then hold repeats.
    | LoreAdded text when world.Lore |> List.contains text -> world
    | LoreAdded text ->
        { world with
            Lore = world.Lore @ [ text ] }
    | QuestStarted quest ->
        { world with
            Quests = world.Quests.Add(quest.Id, quest) }
    | QuestNoted(id, note) ->
        world
        |> updateQuest id (fun quest ->
            { quest with
                Notes = quest.Notes @ [ note ] })
    | QuestEnded(id, status) -> world |> updateQuest id (fun quest -> { quest with Status = status })
    | PromiseMade promise ->
        { world with
            Promises = world.Promises @ [ promise ] }
    | PromisePaid(id, gold) ->
        { world with
            Promises =
                world.Promises
                |> List.map (fun promise ->
                    if promise.Id = id then
                        { promise with
                            Amount = max 0 (promise.Amount - gold) }
                    else
                        promise)
            PaidHere = world.PaidHere |> paidMore id gold }
    | PromiseKept id ->
        let rest = world.Promises |> List.filter (fun promise -> promise.Id = id) |> List.sumBy _.Amount

        { closed id world with
            PaidHere = world.PaidHere |> paidMore id rest }
    | PromiseLapsed id ->
        { closed id world with
            PaidHere = world.PaidHere.Remove id }
    | TimeAdvanced minutes ->
        let now = World.minutes world.Clock + minutes
        let isNextDay = now / 1440 > World.minutes world.Clock / 1440

        { world with
            Clock = GameTime now
            PaidHere = if isNextDay then stillOwed world else world.PaidHere }
    | SecondsPassed seconds ->
        let total = world.Seconds + seconds

        { world with
            Clock = GameTime(World.minutes world.Clock + total / 60)
            Seconds = total % 60 }
    | LongRestEnded at ->
        { world with
            LastLongRest = Some at
            PaidHere = stillOwed world
            March = None
            // Temporary Hit Points last "until ... you finish a Long Rest" (#610).
            Characters =
                world.Party
                |> List.fold
                    (fun characters id ->
                        characters
                        |> Map.change
                            id
                            (Option.map (fun (character: Character) ->
                                { character with
                                    Hp = { character.Hp with Temp = 0 } })))
                    world.Characters }
    | WeatherSet weather -> { world with Weather = weather }
    | XpGained(who, amount) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Xp = character.Xp + amount })
    | FoesPaid foes ->
        { world with
            PaidFoes = Set.union world.PaidFoes (Set.ofList foes) }
    | LevelGained(who, level, hp) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Level = level
                Hp = hp
                HitDice =
                    { character.HitDice with
                        Max = level
                        Current = character.HitDice.Current + 1 } })
    | AbilitiesImproved(who, points, abilities, hp) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Abilities = abilities
                Hp = hp
                Improved = Some((character.Improved |> Option.defaultValue []) @ points) })
    | Equipped(who, id) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Equipped = character.Equipped.Add id })
    | TookUp(who, thing) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                FightsWith = Some thing })
    | Unequipped(who, id) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Equipped = character.Equipped.Remove id })
    | ArmorClassSet(who, ac) -> world |> updateCharacter who (fun character -> { character with ArmorClass = ac })
    | ResourceSet(who, name, current) ->
        world
        |> updateCharacter who (fun character ->
            match character.Resources.TryFind name with
            | Some resource ->
                { character with
                    Resources = character.Resources.Add(name, { resource with Current = current }) }
            | None -> character)
    | HitDiceSet(who, remaining) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                HitDice =
                    { character.HitDice with
                        Current = remaining } })
    | PackTaken(pack, thing, count) ->
        let before = world.PackUsed.TryFind(pack, thing)

        { world with
            PackUsed =
                world.PackUsed.Add(
                    (pack, thing),
                    { Count = (before |> Option.map _.Count |> Option.defaultValue 0) + count
                      // Taken out, it does not burn (`Packs.isBurning`).
                      At = before |> Option.map _.At |> Option.defaultValue (GameTime -1440) }
                ) }
    | PackUsed(pack, thing, count) ->
        let before = world.PackUsed.TryFind(pack, thing) |> Option.map _.Count |> Option.defaultValue 0

        { world with
            PackUsed =
                world.PackUsed.Add(
                    (pack, thing),
                    { Count = before + count
                      At = world.Clock }
                ) }
    | QuantitySet(id, count) -> world |> updateItem id (fun item -> { item with Quantity = count })
    // Logs written before the rule open shops for beasts and dangers. One that is open keeps its books: coin goes into its till.
    | ShopSet(trader, _) when
        not (world.Shops.ContainsKey trader)
        && world.Characters.TryFind trader |> Option.exists (World.isNoKeeper world)
        ->
        world
    | ShopSet(trader, shop) ->
        { world with
            Shops = world.Shops.Add(trader, shop) }
    | SellsNothing who ->
        { world with
            Shopless = world.Shopless.Add who }
    | GoldChanged(who, gold) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Purse = character.Purse + gold })
    | DescriptionUpdated(target, text) ->
        match target with
        | Character id -> world |> updateCharacter id (fun character -> { character with Description = text })
        // What a pack from a kit holds is counted (`Packs`): the answers of older pages wrote their own count over it.
        | Item id when world.Items.TryFind id |> Option.exists (fun item -> not (Srd.packContents item.Name).IsEmpty) ->
            world
        | Item id -> world |> updateItem id (fun item -> { item with Description = text })
        | Location id -> world |> updateLocation id (fun location -> { location with Description = text })
        | Quest id -> world |> updateQuest id (fun quest -> { quest with Goal = text })
    | LookWritten(target, visual, description) ->
        match target with
        | Character id ->
            world
            |> updateCharacter id (fun character ->
                { character with
                    Visual = visual
                    Description = description })
        | Item id -> world |> updateItem id (fun item -> { item with Description = description })
        | Location id ->
            world
            |> updateLocation id (fun location ->
                { location with
                    Visual = visual
                    Description = description })
        | Quest _ -> world
    | LookRefused _ -> world
    | NotebookUpdated notebook -> { world with Notebook = notebook }
    | FightBegan combat -> { world with Combat = Some combat }
    | RoundBegan round ->
        // A payment that did not come about in its round is off (#531); the demand is not.
        { world with
            Ransom =
                world.Ransom
                |> Option.map (fun ransom ->
                    { ransom with
                        IsMet = false
                        Named = None }) }
        |> updateCombat (fun combat -> { combat with Round = round })
    | CombatantJoined joiner ->
        world
        |> updateCombat (fun combat ->
            if combat.Order |> List.exists (fun combatant -> combatant.Id = joiner.Id) then
                combat
            else
                // After everyone with the same or a higher total: the order stays highest first, and a newcomer
                // never jumps an equal (FightBegan's order carries the full tie rules).
                let ahead, behind =
                    combat.Order |> List.partition (fun combatant -> combatant.Initiative >= joiner.Initiative)

                { combat with
                    Order = ahead @ [ joiner ] @ behind })
    | CombatantLeft(who, how) ->
        // Robbers who were paid are no longer enemies (#531).
        (if how = LeftHow.Paid then
             world |> updateCharacter who (fun foe -> { foe with Attitude = Indifferent })
         else
             world)
        |> updateCombat (fun combat ->
            // A foe that runs is kept on the fight's record for its XP (#136).
            let ran =
                how = LeftHow.Fled
                && combat.Order |> List.exists (fun combatant -> combatant.Id = who && combatant.Side = FoeSide)

            { combat with
                Order = combat.Order |> List.filter (fun combatant -> combatant.Id <> who)
                Fled =
                    if ran then
                        Some((combat.Fled |> Option.defaultValue [] |> List.filter ((<>) who)) @ [ who ])
                    else
                        combat.Fled })
    | ZoneChanged(who, zone) ->
        world
        |> updateCombat (fun combat ->
            { combat with
                Order =
                    combat.Order
                    |> List.map (fun combatant ->
                        if combatant.Id = who then { combatant with Zone = Some zone } else combatant) })
    | RoundTimerSet timer ->
        world
        |> updateCombat (fun combat ->
            { combat with
                Timers = (combat.Timers |> List.filter (not << sameTimer timer.Who timer.Condition)) @ [ timer ] })
    | RoundTimerCleared(who, condition) ->
        world
        |> updateCombat (fun combat ->
            { combat with
                Timers = combat.Timers |> List.filter (not << sameTimer who condition) })
    | EdgeWon edge ->
        world
        |> updateCombat (fun combat ->
            { combat with
                Edges = Some(withoutEdge edge.On edge.Kind combat @ [ edge ]) })
    | EdgeEnded(who, kind) ->
        world
        |> updateCombat (fun combat ->
            { combat with
                Edges = Some(withoutEdge who kind combat) })
    | DeathSaveRolled(who, tally) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                DeathSaves = Some tally })
    | FightEnded _ ->
        match world.Combat with
        | Some combat ->
            { world with
                Combat = None
                Mercy = false
                FoeAims = Map.empty
                Ransom = None
                Lying = Map.empty
                Characters = world.Characters |> Map.map (fun _ -> carryRounds combat.Round) }
        | None -> world
    | MercyBegan -> { world with Mercy = true }
    | WeaponThrown id ->
        let left =
            match world.Items.TryFind id with
            // With no fight on, the mark comes while the weapon is still in hand (#554).
            | Some { Holder = HeldBy owner } ->
                Some
                    { Owner = owner
                      WasReady = world.Characters.TryFind owner |> Option.exists _.Equipped.Contains(id)
                      IsThrown = true }
            | _ -> world.Lying.TryFind id |> Option.map (fun left -> { left with IsThrown = true })

        { world with
            Lying = world.Lying.Change(id, fun _ -> left) }
    | HeroSpared _ -> { world with Mercy = false }
    | FoeAimed(who, aim) ->
        { world with
            FoeAims = world.FoeAims.Add(who, aim) }
    | BandGathered band ->
        { world with
            Bands = world.Bands @ [ band ] }
        |> updateCharacter band.Leader (fun leader -> { leader with Name = band.LeaderCalled })
    | RansomAsked(by, gold) ->
        { world with
            Ransom =
                Some
                    { By = by
                      Sum = gold
                      IsMet = false
                      Named = None } }
    | RansomMet named ->
        { world with
            Ransom =
                world.Ransom
                |> Option.map (fun ransom ->
                    { ransom with
                        IsMet = true
                        Named = named }) }
    | RansomPaid(robber, gang, shares) ->
        { moveShares -1 robber shares world with
            Ransom = None
            Bribed =
                gang
                |> List.fold (fun bribed foe -> Map.add foe (if foe = robber then shares else []) bribed) world.Bribed }
    | RansomReturned(robber, shares) ->
        { moveShares 1 robber shares world with
            Bribed = world.Bribed.Add(robber, []) }
    | ResourceGranted(who, name, pool) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Resources = character.Resources.Add(name, pool) })
    | SpellsSet(who, spells) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Spells = Some(Spells.castable spells) })
    | ConcentrationStarted(who, concentration) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Concentration = Some concentration })
    | TwoDice _
    | ConcentrationTried _ -> world
    // With it goes what it did to anybody (#610).
    | ConcentrationEnded(who, spell, _) ->
        { world with
            Characters =
                world.Characters
                |> Map.map (fun _ character ->
                    if Active.has (Spelled(spell, who)) character then
                        { character with
                            Active = Some(Active.without (Spelled(spell, who)) character) }
                    else
                        character) }
        |> updateCharacter who (fun character -> { character with Concentration = None })
    | FeatureStarted(who, feature) ->
        world
        |> updateCharacter who (fun character ->
            let others = Active.without feature.Feature character

            { character with
                Active = Some(others @ [ feature ]) })
    | TemporaryHpGained(who, _, hp) -> world |> updateCharacter who (fun character -> { character with Hp = hp })
    | FeatureEnded(who, effect, _) ->
        world
        |> updateCharacter who (fun character ->
            { character with
                Active = Some(Active.without effect character) })
    | DcSet set ->
        let others =
            world.Dcs |> List.filter (fun held -> not (held.Against = set.Against && held.Check = set.Check))

        { world with Dcs = others @ [ set ] }
    | DcsForgotten against ->
        { world with
            Dcs = world.Dcs |> List.filter (fun held -> held.Against <> against) }
    | ArcDrafted arc -> { world with Arc = Some arc }
    | ActDetailed(number, beats, cast) ->
        world
        |> updateArc (fun arc ->
            // A beat already in the arc (the act's turning point, drafted with the spine) is replaced by its routed form.
            let keys = beats |> List.map _.Key

            { (updateAct number (fun act -> { act with Detailed = true }) arc) with
                Beats = (arc.Beats |> List.filter (fun beat -> not (List.contains beat.Key keys))) @ beats
                Cast = arc.Cast @ cast })
    | ActBegan(number, page) -> world |> updateArc (updateAct number (fun act -> { act with Began = Some page }))
    | ActEnded(number, page) ->
        { (world |> updateArc (updateAct number (fun act -> { act with Ended = Some page }))) with
            Moment = world.Moment |> Option.filter (fun moment -> moment.Act <> number) }
    | MomentWeighed(key, what, _) ->
        let world =
            match what with
            | Some what -> world |> moveBeat key (fun beat -> { beat with What = what })
            | None -> world

        { world with
            Weighed = world.Weighed.Add key }
    | MomentFaced(act, page, how) ->
        { world with
            Faced = world.Faced @ [ act, page, how ] }
    | MenaceJudged(who, blocks, attacks) ->
        { world with
            Menaces =
                world.Menaces.Add(
                    who,
                    { Blocks = blocks
                      Attacks = attacks
                      Risen = None }
                ) }
    | MenaceFitted sheet ->
        { world with
            Characters = world.Characters.Add(sheet.Id, sheet) }
    | MenaceRisen(who, page) ->
        { world with
            Menaces = world.Menaces |> Map.change who (Option.map (fun menace -> { menace with Risen = Some page })) }
    | PlaceJudged(place, safe) ->
        { world with
            Judged = world.Judged.Add(place, safe) }
    | HubJudged(place, hub) ->
        { world with
            Hubs = world.Hubs.Add(place, hub) }
    | KindJudged(place, kind) ->
        { world with
            Kinds = world.Kinds.Add(place, kind) }
    | PartJudged(place, whole, isPart) ->
        { world with
            Parts = world.Parts.Add((place, whole), isPart) }
    | RegionOpened region ->
        // Its places were joined to the road there first, and so to the region that the road leaves.
        let others =
            world.Regions
            |> List.map (fun other ->
                { other with
                    Places = other.Places - region.Places })

        { world with
            Regions = others @ [ region ]
            Land = if region.Places.Contains world.PartyLocation then Some region.Name else world.Land }
    | ResidentsKnown residents ->
        { world with
            Residents = world.Residents @ residents }
    | BookClosed page -> world |> updateArc (fun arc -> { arc with Closed = Some page })
    | BeatOpened(key, page) -> world |> moveBeat key (fun beat -> { beat with Opened = Some page })
    | BeatPushed(key, page) -> world |> moveBeat key (fun beat -> { beat with Pushed = Some page })
    | BeatReached(key, page) ->
        let isTurn (beat: Beat) = beat.Key = key && beat.Turn

        // The act's end, where the log has one, comes right after.
        let moment =
            world.Arc
            |> Option.filter (fun arc ->
                // An act that a deed has ended already is not opened again.
                not (
                    arc.Acts
                    |> List.exists (fun act ->
                        act.Ended.IsSome
                        && arc.Beats |> List.exists (fun beat -> isTurn beat && beat.Act = act.Number))
                ))
            |> Option.bind (_.Beats >> List.tryFind isTurn)
            |> Option.map (fun beat ->
                { Act = beat.Act
                  Beat = key
                  Page = page
                  Place = world.PartyLocation })

        { (world |> moveBeat key (fun beat -> { beat with Reached = Some page })) with
            Moment = moment |> Option.orElse world.Moment }
    | BeatGone(key, page) -> world |> updateArc (updateBeat key (fun beat -> { beat with Lost = Some page }))
    | CastBound(key, entity, page) ->
        let bound (entry: CastEntry) =
            { entry with
                Bound = Some(entity, page) }

        { updateArc (updateCast key bound) world with
            Sides =
                world.Sides
                |> List.map (fun side ->
                    { side with
                        Cast = side.Cast |> List.map (fun entry -> if entry.Key = key then bound entry else entry) }) }
    | ArcEdited(edit, _) ->
        { world with
            // Somebody else has their part: what they are in a fight is asked again.
            Menaces =
                match edit with
                | ReplaceCast(key, _, _, _) -> world.Menaces.Remove key
                | _ -> world.Menaces }
        |> updateArc (applyEdit edit)
    | BriefGiven brief ->
        { world with
            Brief = Some brief
            Scale = Some brief.Scale }
    | TroublePicked(trouble, _) -> { world with Trouble = Some trouble }
    | PeopleGiven people -> { world with Given = people }
    // Joined: each land that a story comes to has its own (#640).
    | PeopleKept people ->
        let held = world.KeptPeople |> List.map (_.Name >> Names.nameKey) |> Set.ofList

        { world with
            KeptPeople =
                world.KeptPeople
                @ (people |> List.filter (fun person -> not (held.Contains(Names.nameKey person.Name)))) }
    | ScaleKept scale -> { world with Scale = Some scale }
    | ArcRevised _
    | MapDrawn _
    | SecretsCarried _
    | StrangersCarried _
    | CameBack _
    | SequelBegan _ -> world
    | HooksSeeded(place, page, hooks) ->
        { world with
            Hooks = world.Hooks @ hooks
            Seeded = world.Seeded.Add(place, page) }
    | GoalRefused key -> world |> updateJobPlace key (fun place -> { place with Stood = true })
    | JobDoubted key -> world |> updateJobPlace key (fun place -> { place with Doubted = true })
    | JobTold key -> world |> updateJobPlace key (fun place -> { place with Told = true })
    | HookTaken(key, quest, page) ->
        { world with
            Hooks =
                world.Hooks
                |> List.map (fun hook -> if hook.Key = key then { hook with Taken = Some(quest, page) } else hook) }
    | SideQuestDrafted side ->
        { world with
            Sides = world.Sides @ [ side ] }
    | QuestServed(side, _) -> { world with Serving = side }
    // The road to another land is not yet the way to the event there (#365).
    | WayFound(_, words, _) when words.Contains World.farRoad -> world
    | WayFound(key, _, _) ->
        { world with
            WaysFound = world.WaysFound.Add key }
    | BeatDue(key, page) -> { world with Due = Some(key, page) }
    | BeatGiven(key, page) ->
        { world with
            Due = None
            Tellings = (key, page) :: world.Tellings }
    | SideQuestReturning(key, page) -> world |> updateSide key (fun side -> { side with Stage = SideReturning page })
    | SideQuestEnded(key, how, page) ->
        world
        |> updateSide key (fun side ->
            { side with
                Stage = SideEnded(page, how) })
        |> fun ended ->
            { ended with
                Serving = ended.Serving |> Option.filter ((<>) key) }
    | NightsWritten(act, nights) ->
        { world with
            Nights = world.Nights.Add(act, nights) }
    | NightReady(key, page) ->
        world
        |> updateNight key (fun night ->
            { night with
                Ready = Some page
                Told = None })
    | NightTold(key, morning) -> world |> updateNight key (fun night -> { night with Told = Some morning })
    | WayMeasured way ->
        { world with
            Ways = world.Ways @ [ way ] }
    | CampRaided act ->
        { world with
            Raided = world.Raided.Add act }
    | WayShut way ->
        { world with
            Shut = world.Shut @ [ way ] }
        |> updateWay way.One way.Other (Set.add "locked")
    | WayOpened(one, other, _) ->
        { world with
            Shut = world.Shut |> List.filter (fun way -> not (way.Has one && way.Has other)) }
        |> updateWay one other (Set.remove "locked")
    | RoadStopped stop ->
        { world with
            Stops = world.Stops @ [ stop ]
            Going = if stop.Place = world.PartyLocation then Some stop.Goal else None }
    | RoadTaken(through, marched) ->
        { world with
            Passed = Set.union world.Passed (Set.ofList through)
            March =
                Some
                    { Minutes = marched
                      Until = world.Clock } }
    | RideOffered ride -> { world with Ride = Some ride }
    | FactionFounded faction ->
        { world with
            Factions = world.Factions.Add(faction.Id, faction) }
    | LinkChanged(record, _) ->
        let same (held: LinkRecord) = held.Link = record.Link

        { world with
            Links =
                if world.Links |> List.exists same then
                    world.Links |> List.map (fun held -> if same held then record else held)
                else
                    world.Links @ [ record ] }

let fold (world: World) (events: Event seq) = Seq.fold evolve world events

/// Everything a page committed to the log, in order: its own events, then the story arc's events of the plot step (#211),
/// then the DM's notebook as the plot step left it (#30), then what happened at a trader's counter (#328), then its asides'
/// (#120: facts told at the table while it was the latest page). The asides come last because the player asks after the
/// plot step: a look it wrote does not wipe what the table was told about it (#341). They may ask about a thing just
/// bought (#479); no deal reads what an aside tells.
let pageEvents (page: Page) =
    page.Events
    @ (page.Arced |> Option.defaultValue [])
    @ (page.Plotted |> Option.map NotebookUpdated |> Option.toList)
    @ (page.Counter |> Option.defaultValue [] |> CounterEntry.standing |> List.collect _.Events)
    @ (page.Asides |> Option.defaultValue [] |> List.collect _.Events)

/// A page's own events and its asides': where the players say that the party is may be told there (#589). Without what the plot
/// step made behind the page.
let toldEvents (page: Page) = page.Events @ (page.Asides |> Option.defaultValue [] |> List.collect _.Events)

/// The world after a list of pages (the whole story, or up to the page being viewed).
let ofPages (pages: Page seq) = pages |> Seq.collect pageEvents |> fold empty

/// Every place the party has stood: where the story began and everywhere it moved to (#91). These are the only
/// events that set PartyLocation, so the set always holds the place the party is in now. Derived from the log,
/// not stored in World.
let visited (events: Event seq) : Set<LocationId> =
    events
    |> Seq.choose (fun event ->
        match event with
        | StoryBegan(_, start) -> Some start
        | PartyMoved(toward, _) -> Some toward
        | _ -> None)
    |> Set.ofSeq
