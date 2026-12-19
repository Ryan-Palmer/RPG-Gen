/// What the players may see of the world (#238): one rule for every players'-view reader (the quill's commands, the
/// asker, the book, the picture's cast), so a new reader cannot leak by default. Two layers: what is hidden in the world
/// itself (people and things tagged hidden, hidden exits; Commands and Ask.visible already skip those), and what the
/// DM's arc made (#211) that no page has named yet.
module RPGGen.Core.PlayersView

open System
open System.Text.RegularExpressions

/// The entity an event creates, with its name.
let private created (event: Event) =
    match event with
    | CharacterCreated character -> Some(EntityRef.Character character.Id, character.Name)
    | LocationCreated location -> Some(EntityRef.Location location.Id, location.Name)
    | ItemCreated item -> Some(EntityRef.Item item.Id, item.Name)
    | _ -> None

/// What the DM's arc made, with names: everything its events created (a page's `Arced`: `ArcStep.siteRoutes`), and the
/// opening's people (`ArcStep.openingPeople`): page 0's own events after `ArcDrafted` that the arc binds on page 0. A
/// scenario's setup ops also land after it (`Samples.withSetup`), but nothing binds them, so they stay the players'.
let private arcMadeOn (page: Page) =
    let opening =
        if page.Number <> 0 then
            []
        else
            let afterDraft =
                page.Events
                |> List.skipWhile (fun event ->
                    match event with
                    | ArcDrafted _ -> false
                    | _ -> true)

            let bound =
                afterDraft
                |> List.choose (fun event ->
                    match event with
                    | CastBound(_, entity, 0) -> Some entity
                    | _ -> None)
                |> Set.ofList

            afterDraft |> List.choose created |> List.filter (fun (entity, _) -> bound.Contains entity)

    opening @ (page.Arced |> Option.defaultValue [] |> List.choose created)

let private arcMade (pages: Page list) = pages |> List.collect arcMadeOn

/// Is `event` one of page `page`'s own events that makes something for the DM's arc (the opening's people)? The DM
/// screen shows it only behind its spoiler toggle.
let makesForArc (page: Page) (event: Event) =
    match created event with
    | Some(entity, _) -> arcMadeOn page |> List.exists (fun (made, _) -> made = entity)
    | None -> false

/// Does `text` name `name`: one of its identifying words (Cues.namingWords) as a whole word, written as the name writes
/// it? "Wenna" or "Saltgrave" names Wenna Saltgrave, "the Salt Ledger" the ledger; "a common seal" does not name the
/// Brass Seal (Illustrate's shot rule takes a name's last word in any case, but a thing's or a place's last word is
/// often a common noun), nor "Ann" "annual".
let named (name: string) (text: string) =
    Cues.namingWords name
    |> List.exists (fun word -> Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" word))

/// The words a page puts before the players: its narration, its margin summary (the journal), its picture's shot (the
/// picture's prompt) and the answers given at the table while it was the latest page.
let private shown (page: Page) =
    page.Narration :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList)
    @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

/// Is the item in a party member's hands, or in something that is (a pack, a chest they carry)?
[<TailCall>]
let rec private held (world: World) (seen: Set<ItemId>) (id: ItemId) =
    match world.Items.TryFind id |> Option.map _.Holder with
    | Some(HeldBy holder) -> List.contains holder world.Party
    | Some(InContainer container) when not (seen.Contains container) -> held world (seen.Add id) container
    | _ -> false

/// What the arc made that the players do not know yet: no page's words name it (`writing`: the words of a page being
/// written and not stored yet, "" if none), it is not in the party or in their hands (`world`), and for a place, the
/// party has never been there.
let unrevealed (pages: Page list) (writing: string) (world: World) : Set<EntityRef> =
    let texts = writing :: (pages |> List.collect shown)
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    arcMade pages
    |> List.filter (fun (entity, name) ->
        let seen =
            match entity with
            | EntityRef.Location place -> visited.Contains place
            | EntityRef.Character id -> List.contains id world.Party
            | EntityRef.Item id -> held world Set.empty id
            | EntityRef.Quest _ -> false

        not seen && not (texts |> List.exists (named name)))
    |> List.map fst
    |> Set.ofList

let private hidden (tags: Set<string>) = Set.add "hidden" tags

/// The world as the players may see it, with the words of a page being written (`writing`; "" if none): what the arc
/// made and no page named is tagged hidden, as are the ways to such places, so every reader that skips hidden things
/// skips it too. Only to read choices and names from: never fold or decide against it.
let worldWith (pages: Page list) (writing: string) (world: World) : World =
    let unknown = unrevealed pages writing world

    if unknown.IsEmpty then
        world
    else
        { world with
            Characters =
                world.Characters
                |> Map.map (fun id character ->
                    if unknown.Contains(EntityRef.Character id) then
                        { character with
                            Tags = hidden character.Tags }
                    else
                        character)
            Items =
                world.Items
                |> Map.map (fun id item ->
                    if unknown.Contains(EntityRef.Item id) then { item with Tags = hidden item.Tags } else item)
            Locations =
                world.Locations
                |> Map.map (fun _ location ->
                    { location with
                        Exits =
                            location.Exits
                            |> List.map (fun exit ->
                                if unknown.Contains(EntityRef.Location exit.To) then
                                    { exit with Tags = hidden exit.Tags }
                                else
                                    exit) }) }

/// The world after `pages` as the players may see it (`worldWith` with no page being written).
let world (pages: Page list) (world: World) = worldWith pages "" world

/// The people with the party whom the players can see: present (World.present), the party itself always (as
/// Ask.visible: a member hiding is still theirs), anyone else not hidden.
let present (world: World) =
    World.present world
    |> List.filter (fun character -> List.contains character.Id world.Party || not (character.Tags.Contains "hidden"))

/// Places the players have not found (#77): never visited (`visited`), and every way to them hidden.
let unfound (world: World) (visited: Set<LocationId>) : Set<LocationId> =
    let waysTo (place: LocationId) =
        world.Locations.Values
        |> Seq.collect _.Exits
        |> Seq.filter (fun exit -> exit.To = place)
        |> Seq.toList

    world.Locations.Values
    |> Seq.filter (fun location ->
        let ways = waysTo location.Id

        not (visited.Contains location.Id)
        && not ways.IsEmpty
        && ways |> List.forall (fun exit -> exit.Tags.Contains "hidden"))
    |> Seq.map _.Id
    |> Set.ofSeq

/// What a prompt written from the players' view may show (#239: the Narrator's), with the words of the page being
/// written. `World`: `worldWith`, so what the arc made and no words named is tagged hidden, as are the ways to it.
/// `ArcMade`: everything the arc made, named or not; its people's Concept is the arc's secret role, so such a prompt
/// never shows it. `Unknown`: places the players do not know, never shown, nor anyone or anything there: what the arc
/// made and no words named, and places never visited whose every way in is hidden. `Used`: the ways the party has gone
/// (both directions), shown even when hidden: the players found them by going.
type Seen =
    { World: World
      ArcMade: Set<EntityRef>
      Unknown: Set<LocationId>
      Used: Set<LocationId * LocationId> }

/// The ways the party went, both directions, from the start and every move.
let private usedWays (events: Event seq) =
    events
    |> Seq.fold
        (fun (here: LocationId option, used: Set<LocationId * LocationId>) event ->
            match event, here with
            | StoryBegan(_, start), _ -> Some start, used
            | PartyMoved(toward, _), Some from when from <> toward ->
                Some toward, used |> Set.add (from, toward) |> Set.add (toward, from)
            | PartyMoved(toward, _), _ -> Some toward, used
            | _ -> here, used)
        (None, Set.empty)
    |> snd

/// `Seen` for a page being written: `pages` stored before it, `events` its own (not stored yet: a place entered or a
/// way gone on this page counts), `writing` its words, `world` the world it is told in.
let seenOn (pages: Page list) (events: Event list) (writing: string) (world: World) : Seen =
    let players = worldWith pages writing world
    let all = Seq.append (pages |> Seq.collect _.Events) events
    let visited = Evolve.visited all |> Set.add world.PartyLocation

    let unnamedPlaces =
        unrevealed pages writing world
        |> Seq.choose (fun entity ->
            match entity with
            | EntityRef.Location place when not (visited.Contains place) -> Some place
            | _ -> None)
        |> Set.ofSeq

    { World = players
      ArcMade = arcMade pages |> List.map fst |> Set.ofList
      Unknown = Set.union unnamedPlaces (unfound players visited)
      Used = usedWays all }

/// `seenOn` with no events of the page's own.
let seen (pages: Page list) (writing: string) (world: World) : Seen = seenOn pages [] writing world

/// Whether a players'-view prompt may show this way out of `from`: not hidden, or gone by the party, and never to an
/// unknown place.
let showsExit (seen: Seen) (from: LocationId) (way: Exit) =
    not (seen.Unknown.Contains way.To)
    && (not (way.Tags.Contains "hidden") || seen.Used.Contains(from, way.To))

/// Whether a players'-view prompt may show this person: a party member or anyone in the fight always; anyone else
/// not hidden (in `Seen.World`) and not in an unknown place.
let showsCharacter (seen: Seen) (id: CharacterId) =
    let world = seen.World

    List.contains id world.Party
    || world.Combat
       |> Option.exists (fun fight -> fight.Order |> List.exists (fun combatant -> combatant.Id = id))
    || match world.Characters.TryFind id with
       | Some character -> not (character.Tags.Contains "hidden") && not (seen.Unknown.Contains character.Location)
       | None -> false

/// Shown unless hidden, and then only where it is: lying in a known place, held by someone shown, or in a container
/// that is shown (`inside`: the containers already followed, so a loop ends).
[<TailCall>]
let rec private shownWhere (seen: Seen) (inside: Set<ItemId>) (id: ItemId) =
    match seen.World.Items.TryFind id with
    | Some item when not (item.Tags.Contains "hidden") ->
        match item.Holder with
        | InLocation place -> not (seen.Unknown.Contains place)
        | HeldBy character -> showsCharacter seen character
        | InContainer container -> not (inside.Contains container) && shownWhere seen (inside.Add id) container
    | _ -> false

/// Whether a players'-view prompt may show this thing: in a party member's hands (or their pack) always; anything else
/// not hidden, and lying in a known place, held by someone shown or inside something shown.
let showsItem (seen: Seen) (id: ItemId) = held seen.World Set.empty id || shownWhere seen Set.empty id

/// The names a players'-view prompt may not use: the places it does not know, and what the arc made that it may not
/// show (only the arc's names: a hidden guard's Club is no reason to drop a line about clubs).
let private hiddenNames (seen: Seen) =
    let world = seen.World

    [ for place in seen.Unknown do
          match world.Locations.TryFind place with
          | Some location -> location.Name
          | None -> ()
      for character in world.Characters.Values do
          if seen.ArcMade.Contains(EntityRef.Character character.Id) && not (showsCharacter seen character.Id) then
              character.Name
      for item in world.Items.Values do
          if seen.ArcMade.Contains(EntityRef.Item item.Id) && not (showsItem seen item.Id) then
              item.Name ]

/// Whether `text` names something a players'-view prompt may not show (a quest note, a fact, a line of lore).
let namesHidden (seen: Seen) (text: string) = hiddenNames seen |> List.exists (fun name -> named name text)

// ---------- The revealed look (#243, docs/design/revealed-look.md) ----------

/// How an arc-made person looks until their look is written (#238): nothing of their secret role.
let publicLook = "an ordinary-looking person in everyday clothes"

/// Does the arc-made entity still wear the plain look it was made with (ArcStep's creation, #238): a person's `Visual`
/// is `publicLook`, a place's `Visual` its name, a thing's `Description` its name.
let private wearsPlain (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id ->
        world.Characters.TryFind id |> Option.exists (fun character -> character.Visual = publicLook)
    | EntityRef.Location id ->
        world.Locations.TryFind id |> Option.exists (fun location -> location.Visual = location.Name)
    | EntityRef.Item id -> world.Items.TryFind id |> Option.exists (fun item -> item.Description = item.Name)
    | EntityRef.Quest _ -> false

/// Gone from the story: a person dead, a thing destroyed. Nobody needs their look.
let private gone (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> world.Characters.TryFind id |> Option.exists (fun character -> character.Life = Dead)
    | EntityRef.Item id -> world.Items.TryFind id |> Option.exists (fun item -> item.Tags.Contains "destroyed")
    | _ -> false

/// The most looks one plot step writes.
let looksPerStep = 4

/// How often the writer is asked for one look before Core builds it (`lookJobs`).
let lookAttempts = 3

/// The writer's refusals so far for each entity (LookRefused).
let private refusals (pages: Page list) =
    pages
    |> List.collect Evolve.pageEvents
    |> List.choose (fun event ->
        match event with
        | LookRefused(target, _) -> Some target
        | _ -> None)
    |> List.countBy id
    |> Map.ofList

/// What needs its look written (#243): what the arc made that still wears its plain look and that a page has named
/// (not `unrevealed`: what #243 asks, and the look then has the page's words to keep to), not dead or destroyed. The
/// fewest refusals first, then in the order made, so a few that keep failing never hold the rest back.
let plain (pages: Page list) (world: World) : EntityRef list =
    let unknown = unrevealed pages "" world
    let refused = refusals pages

    arcMade pages
    |> List.map fst
    |> List.distinct
    |> List.filter (fun entity -> wearsPlain world entity && not (gone world entity) && not (unknown.Contains entity))
    |> List.sortBy (fun entity -> refused.TryFind entity |> Option.defaultValue 0)

/// The page words kept for a look: the newest pages that name it.
let lookPages = 2

/// What the look writer may read about an arc-made entity (#243): only what the players have read. Its kind, its name,
/// and the words of the newest `lookPages` pages that name it. Never its role: the writer cannot leak what it is never
/// told, and nothing is guessed from it.
type LookAsk =
    { Kind: CastKind
      Name: string
      Words: string list }

let private kindAndName (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> world.Characters.TryFind id |> Option.map (fun character -> CastPerson, character.Name)
    | EntityRef.Location id -> world.Locations.TryFind id |> Option.map (fun location -> CastPlace, location.Name)
    | EntityRef.Item id -> world.Items.TryFind id |> Option.map (fun item -> CastThing, item.Name)
    | EntityRef.Quest _ -> None

/// The look writer's `LookAsk` for an entity, None if it is not in the world.
let lookAsk (pages: Page list) (world: World) (entity: EntityRef) : LookAsk option =
    kindAndName world entity
    |> Option.map (fun (kind, name) ->
        let words =
            pages
            |> List.map (fun page -> page |> shown |> List.filter (named name) |> String.concat " ")
            |> List.filter (String.IsNullOrWhiteSpace >> not)
            |> List.rev
            |> List.truncate lookPages
            |> List.rev

        { Kind = kind
          Name = name
          Words = words })

/// The secret lines about an entity: the roles and aims of the cast entries bound to it, and a person's Concept (the
/// arc writes the role there, #238).
let private secretsOf (world: World) (entity: EntityRef) =
    let cast =
        world.Arc
        |> Option.map _.Cast
        |> Option.defaultValue []
        |> List.filter (fun entry -> entry.Bound |> Option.exists (fun (bound, _) -> bound = entity))
        |> List.collect (fun entry -> entry.Role :: Option.toList entry.Wants)

    let concept =
        match entity with
        | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Concept |> Option.toList
        | _ -> []

    cast @ concept

/// Common words of five letters or more that say nothing of a role.
let private stopwords =
    set
        [ "about"
          "above"
          "after"
          "again"
          "against"
          "along"
          "among"
          "around"
          "because"
          "before"
          "behind"
          "below"
          "beneath"
          "beside"
          "besides"
          "between"
          "beyond"
          "could"
          "every"
          "their"
          "theirs"
          "there"
          "these"
          "those"
          "through"
          "under"
          "until"
          "where"
          "which"
          "while"
          "whose"
          "would"
          "should"
          "other"
          "another"
          "being"
          "still"
          "something"
          "someone"
          "within"
          "without"
          "toward"
          "towards"
          "himself"
          "herself"
          "itself"
          "themselves"
          "never"
          "always"
          "often"
          "since"
          "though"
          "although" ]

/// A word's stem, for comparing forms of one word: the first of these endings is cut while four letters stay
/// ("smuggled", "smuggler" and "smuggling" are all "smuggl"; "forge" and "forges" are "forg"; "lighthouse" is never
/// "light").
let private stem (word: string) =
    [ "ings"; "ing"; "ers"; "er"; "ed"; "es"; "s"; "ly"; "e" ]
    |> List.tryFind (fun ending -> word.EndsWith ending && word.Length - ending.Length >= 4)
    |> Option.map (fun ending -> word.Substring(0, word.Length - ending.Length))
    |> Option.defaultValue word

/// The stems of a text's words that may tell something: five letters or more, not a stopword.
let private telling (text: string) =
    Cues.words text
    |> Set.filter (fun word -> word.Length >= 5 && not (stopwords.Contains word))
    |> Set.map stem

/// The words of the secret lines a look may not use (#243): the telling stems they share with the look, unless the
/// players have read them (`known`: the name and the pages' words).
let private leaks (secrets: string list) (known: string list) (look: string) : string list =
    let knownStems = known |> List.map telling |> Set.unionMany
    let secretStems = secrets |> List.map telling |> Set.unionMany

    Cues.words look
    |> Set.filter (fun word ->
        let stemmed = stem word

        word.Length >= 5
        && not (stopwords.Contains word)
        && secretStems.Contains stemmed
        && not (knownStems.Contains stemmed))
    |> Set.toList

/// The event that gives `entity` the look `look`, already checked to say no secret. A person's or a place's `Visual`
/// becomes the look, and its `Description` too while that is still the plain one (a page that described it since keeps
/// its words); a thing's `Description` becomes the look.
let private givesLook (world: World) (entity: EntityRef) (look: string) =
    match entity with
    | EntityRef.Character id ->
        let description = world.Characters[id].Description
        LookWritten(entity, look, (if description = publicLook then look else description))
    | EntityRef.Location id ->
        let location = world.Locations[id]
        LookWritten(entity, look, (if location.Description = location.Name then look else location.Description))
    | _ -> LookWritten(entity, look, look)

/// The event that gives `entity` the look `look` (#243), or why not: blank, only its name or the plain look, it no
/// longer wears its plain look, or the look uses a word of its secret role (`leaks`).
let lookWritten (pages: Page list) (world: World) (entity: EntityRef) (look: string) : Result<Event, string> =
    let look = look.Trim()

    match lookAsk pages world entity with
    | None -> Error "it is not in the world"
    | Some _ when look = "" -> Error "the look is blank"
    | Some ask when String.Equals(look.TrimEnd('.'), ask.Name, StringComparison.OrdinalIgnoreCase) || look = publicLook ->
        Error "the look is only its name or the plain look"
    | Some _ when not (wearsPlain world entity) -> Error "it has a look already"
    | Some _ when entity.IsQuest -> Error "a quest has no look"
    | Some ask ->
        match leaks (secretsOf world entity) (ask.Name :: ask.Words) look with
        | [] -> Ok(givesLook world entity look)
        | words -> Error $"""the look uses its secret role's words: {String.concat ", " words}"""

/// What the plot step does for one entity that needs its look (`plain`): ask the writer, or, after `lookAttempts`
/// refusals, give it the look Core builds: the newest sentence of the pages that names it, which the players have read.
type LookJob =
    | Ask of entity: EntityRef * ask: LookAsk
    | Built of Event

let private sentences (text: string) =
    Regex.Split(text, @"(?<=[.!?])\s+") |> Array.map _.Trim() |> Array.filter ((<>) "") |> Array.toList

/// The look jobs after the last of `pages` (#243): Core's own look for everything refused `lookAttempts` times (no call,
/// so no cap), then at most `looksPerStep` asks, in `plain`'s order.
let lookJobs (pages: Page list) (world: World) : LookJob list =
    let refused = refusals pages

    let spent, asked =
        plain pages world
        |> List.partition (fun entity -> (refused.TryFind entity |> Option.defaultValue 0) >= lookAttempts)

    let built =
        spent
        |> List.choose (fun entity ->
            lookAsk pages world entity
            |> Option.bind (fun ask ->
                ask.Words
                |> List.collect sentences
                |> List.filter (named ask.Name)
                |> List.tryLast
                |> Option.map (fun sentence -> Built(givesLook world entity sentence))))

    let asks =
        asked
        |> List.truncate looksPerStep
        |> List.choose (fun entity -> lookAsk pages world entity |> Option.map (fun ask -> Ask(entity, ask)))

    built @ asks
