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

let private character id f (w: World) =
    match w.Characters.TryFind id with
    | Some c -> { w with Characters = w.Characters.Add(id, f c) }
    | None -> w

let private item id f (w: World) =
    match w.Items.TryFind id with
    | Some i -> { w with Items = w.Items.Add(id, f i) }
    | None -> w

let private location id f (w: World) =
    match w.Locations.TryFind id with
    | Some l -> { w with Locations = w.Locations.Add(id, f l) }
    | None -> w

let private quest id f (w: World) =
    match w.Quests.TryFind id with
    | Some q -> { w with Quests = w.Quests.Add(id, f q) }
    | None -> w

let private tags target f (w: World) =
    match target with
    | Character id -> w |> character id (fun c -> { c with Tags = f c.Tags })
    | Item id -> w |> item id (fun i -> { i with Tags = f i.Tags })
    | Location id -> w |> location id (fun l -> { l with Tags = f l.Tags })
    | Quest _ -> w // quests carry no tags

let evolve (w: World) (e: Event) : World =
    match e with
    | StoryBegan(bible, start) -> { w with Bible = bible; PartyLocation = start }
    | CharacterCreated c ->
        { w with
            Characters = w.Characters.Add(c.Id, c)
            Party = if c.Kind = PlayerCharacter then w.Party @ [ c.Id ] else w.Party }
    | ItemCreated i -> { w with Items = w.Items.Add(i.Id, i) }
    | LocationCreated l -> { w with Locations = w.Locations.Add(l.Id, l) }
    | ExitAdded(from, exit) -> w |> location from (fun l -> { l with Exits = l.Exits @ [ exit ] })
    | CharacterMoved(who, toward) -> w |> character who (fun c -> { c with Location = toward })
    | PartyMoved(toward, members) ->
        let moved =
            members |> List.fold (fun w id -> w |> character id (fun c -> { c with Location = toward })) w

        { moved with PartyLocation = toward }
    | ItemTransferred(id, holder) -> w |> item id (fun i -> { i with Holder = holder })
    | ItemDestroyed(id, _) -> w |> item id (fun i -> { i with Tags = i.Tags.Add "destroyed" })
    | Damaged(who, _, _, _, hp)
    | Healed(who, _, hp) -> w |> character who (fun c -> { c with Hp = hp })
    | LifeChanged(who, life) -> w |> character who (fun c -> { c with Life = life })
    | ConditionAdded(who, cond, until) ->
        w |> character who (fun c -> { c with Conditions = c.Conditions.Add(cond, until) })
    | ConditionRemoved(who, cond) -> w |> character who (fun c -> { c with Conditions = c.Conditions.Remove cond })
    | ExhaustionSet(who, level) -> w |> character who (fun c -> { c with Exhaustion = level })
    | AttitudeChanged(who, a) -> w |> character who (fun c -> { c with Attitude = a })
    | TagSet(target, tag) -> w |> tags target (Set.add tag)
    | TagRemoved(target, tag) -> w |> tags target (Set.remove tag)
    | FactSet(key, value) -> { w with Facts = w.Facts.Add(key, value) }
    | LoreAdded text -> { w with Lore = w.Lore @ [ text ] }
    | QuestStarted q -> { w with Quests = w.Quests.Add(q.Id, q) }
    | QuestNoted(id, note) -> w |> quest id (fun q -> { q with Notes = q.Notes @ [ note ] })
    | QuestEnded(id, status) -> w |> quest id (fun q -> { q with Status = status })
    | TimeAdvanced minutes -> { w with Clock = GameTime(World.minutes w.Clock + minutes) }
    | WeatherSet weather -> { w with Weather = weather }
    | XpGained(who, amount) -> w |> character who (fun c -> { c with Xp = c.Xp + amount })
    | LevelGained(who, level, hpGain) ->
        w
        |> character who (fun c ->
            { c with
                Level = level
                Hp = { c.Hp with Max = c.Hp.Max + hpGain; Current = c.Hp.Current + hpGain }
                HitDice = { c.HitDice with Max = level; Current = c.HitDice.Current + 1 } })
    | Equipped(who, id) -> w |> character who (fun c -> { c with Equipped = c.Equipped.Add id })
    | Unequipped(who, id) -> w |> character who (fun c -> { c with Equipped = c.Equipped.Remove id })
    | ArmorClassSet(who, ac) -> w |> character who (fun c -> { c with ArmorClass = ac })
    | ResourceSet(who, name, current) ->
        w
        |> character who (fun c ->
            match c.Resources.TryFind name with
            | Some r -> { c with Resources = c.Resources.Add(name, { r with Current = current }) }
            | None -> c)
    | HitDiceSet(who, remaining) ->
        w |> character who (fun c -> { c with HitDice = { c.HitDice with Current = remaining } })
    | GoldChanged(who, cp) -> w |> character who (fun c -> { c with Gold = c.Gold + cp })
    | DescriptionUpdated(target, text) ->
        match target with
        | Character id -> w |> character id (fun c -> { c with Description = text })
        | Item id -> w |> item id (fun i -> { i with Description = text })
        | Location id -> w |> location id (fun l -> { l with Description = text })
        | Quest id -> w |> quest id (fun q -> { q with Goal = text })
    | NotebookUpdated nb -> { w with Notebook = nb }
    | CombatSet combat -> { w with Combat = combat }

let fold (w: World) (events: Event seq) = Seq.fold evolve w events

/// The world after a list of pages (the whole story, or up to the page being viewed).
let ofPages (pages: Page seq) =
    pages |> Seq.collect _.Events |> fold empty
