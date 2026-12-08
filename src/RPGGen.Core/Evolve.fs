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
      Weather = ""
      Notebook =
        { Secrets = []
          Agendas = Map.empty
          Clocks = [] }
      Combat = None }

let private character id update (world: World) =
    match world.Characters.TryFind id with
    | Some person -> { world with Characters = world.Characters.Add(id, update person) }
    | None -> world

let private item id update (world: World) =
    match world.Items.TryFind id with
    | Some thing -> { world with Items = world.Items.Add(id, update thing) }
    | None -> world

let private location id update (world: World) =
    match world.Locations.TryFind id with
    | Some site -> { world with Locations = world.Locations.Add(id, update site) }
    | None -> world

let private quest id update (world: World) =
    match world.Quests.TryFind id with
    | Some mission -> { world with Quests = world.Quests.Add(id, update mission) }
    | None -> world

let private tags target update (world: World) =
    match target with
    | Character id -> world |> character id (fun person -> { person with Tags = update person.Tags })
    | Item id -> world |> item id (fun thing -> { thing with Tags = update thing.Tags })
    | Location id -> world |> location id (fun site -> { site with Tags = update site.Tags })
    | Quest _ -> world // quests carry no tags

let evolve (world: World) (event: Event) : World =
    match event with
    | StoryBegan(bible, start) -> { world with Bible = bible; PartyLocation = start }
    | CharacterCreated person ->
        { world with
            Characters = world.Characters.Add(person.Id, person)
            Party = if person.Kind = PlayerCharacter then world.Party @ [ person.Id ] else world.Party }
    | ItemCreated thing -> { world with Items = world.Items.Add(thing.Id, thing) }
    | LocationCreated site -> { world with Locations = world.Locations.Add(site.Id, site) }
    | ExitAdded(from, exit) -> world |> location from (fun site -> { site with Exits = site.Exits @ [ exit ] })
    | CharacterMoved(who, toward) -> world |> character who (fun person -> { person with Location = toward })
    | PartyMoved(toward, members) ->
        let moved =
            members
            |> List.fold
                (fun movedSoFar id -> movedSoFar |> character id (fun person -> { person with Location = toward }))
                world

        { moved with PartyLocation = toward }
    | ItemTransferred(id, holder) -> world |> item id (fun thing -> { thing with Holder = holder })
    | ItemDestroyed(id, _) -> world |> item id (fun thing -> { thing with Tags = thing.Tags.Add "destroyed" })
    | Damaged(who, _, _, _, hp)
    | Healed(who, _, hp) -> world |> character who (fun person -> { person with Hp = hp })
    | LifeChanged(who, life) -> world |> character who (fun person -> { person with Life = life })
    | ConditionAdded(who, condition, until) ->
        world
        |> character who (fun person -> { person with Conditions = person.Conditions.Add(condition, until) })
    | ConditionRemoved(who, condition) ->
        world
        |> character who (fun person -> { person with Conditions = person.Conditions.Remove condition })
    | ExhaustionSet(who, level) -> world |> character who (fun person -> { person with Exhaustion = level })
    | AttitudeChanged(who, attitude) -> world |> character who (fun person -> { person with Attitude = attitude })
    | TagSet(target, tag) -> world |> tags target (Set.add tag)
    | TagRemoved(target, tag) -> world |> tags target (Set.remove tag)
    | FactSet(key, value) -> { world with Facts = world.Facts.Add(key, value) }
    | LoreAdded text -> { world with Lore = world.Lore @ [ text ] }
    | QuestStarted mission -> { world with Quests = world.Quests.Add(mission.Id, mission) }
    | QuestNoted(id, note) -> world |> quest id (fun mission -> { mission with Notes = mission.Notes @ [ note ] })
    | QuestEnded(id, status) -> world |> quest id (fun mission -> { mission with Status = status })
    | TimeAdvanced minutes -> { world with Clock = GameTime(World.minutes world.Clock + minutes) }
    | WeatherSet weather -> { world with Weather = weather }
    | XpGained(who, amount) -> world |> character who (fun person -> { person with Xp = person.Xp + amount })
    | LevelGained(who, level, hp) ->
        world
        |> character who (fun person ->
            { person with
                Level = level
                Hp = hp
                HitDice = { person.HitDice with Max = level; Current = person.HitDice.Current + 1 } })
    | Equipped(who, id) -> world |> character who (fun person -> { person with Equipped = person.Equipped.Add id })
    | Unequipped(who, id) ->
        world |> character who (fun person -> { person with Equipped = person.Equipped.Remove id })
    | ArmorClassSet(who, ac) -> world |> character who (fun person -> { person with ArmorClass = ac })
    | ResourceSet(who, name, current) ->
        world
        |> character who (fun person ->
            match person.Resources.TryFind name with
            | Some resource ->
                { person with Resources = person.Resources.Add(name, { resource with Current = current }) }
            | None -> person)
    | HitDiceSet(who, remaining) ->
        world
        |> character who (fun person -> { person with HitDice = { person.HitDice with Current = remaining } })
    | GoldChanged(who, cp) -> world |> character who (fun person -> { person with Gold = person.Gold + cp })
    | DescriptionUpdated(target, text) ->
        match target with
        | Character id -> world |> character id (fun person -> { person with Description = text })
        | Item id -> world |> item id (fun thing -> { thing with Description = text })
        | Location id -> world |> location id (fun site -> { site with Description = text })
        | Quest id -> world |> quest id (fun mission -> { mission with Goal = text })
    | NotebookUpdated notebook -> { world with Notebook = notebook }
    | CombatSet combat -> { world with Combat = combat }

let fold (world: World) (events: Event seq) = Seq.fold evolve world events

/// The world after a list of pages (the whole story, or up to the page being viewed).
let ofPages (pages: Page seq) =
    pages |> Seq.collect _.Events |> fold empty
