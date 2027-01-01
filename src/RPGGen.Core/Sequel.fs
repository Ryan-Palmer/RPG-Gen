/// The next book (#223, docs/design/sequel-books.md): a closed book's world and party carried into a new story. Pure:
/// the new story's page 0 makes the carried world from nothing with ordinary events, so the fold is the state.
module RPGGen.Core.Sequel

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// The events that make `world` from nothing. `secrets`: what the players do not know. `unnamed`: whose name they do not know.
let private making (secrets: Set<EntityRef>) (unnamed: UnnamedPerson list) (world: World) : Event list =
    let party, others =
        world.Characters.Values
        |> Seq.toList
        |> List.partition (fun character -> character.Kind = PlayerCharacter)

    [ yield StoryBegan(world.Bible, world.PartyLocation)
      yield SecretsCarried(Set.toList secrets)
      if not unnamed.IsEmpty then
          yield StrangersCarried unnamed
      yield! world.Scale |> Option.map ScaleKept |> Option.toList
      if not world.KeptPeople.IsEmpty then
          yield PeopleKept world.KeptPeople
      yield! world.Locations.Values |> Seq.map LocationCreated
      yield! world.Ways |> List.map WayMeasured
      yield! world.Stops |> List.map RoadStopped
      // In sheet order: each one made joins the end of the party.
      yield!
          party
          |> List.sortBy (fun character -> world.Party |> List.findIndex ((=) character.Id))
          |> List.map CharacterCreated
      yield! others |> List.map CharacterCreated
      yield! world.Bands |> List.map BandGathered
      yield! world.Waiting |> Map.toList |> List.map (fun (who, place) -> WaitSet(who, Some place))
      yield! world.Items.Values |> Seq.map ItemCreated
      yield!
          world.PackUsed
          |> Map.toList
          |> List.map (fun ((pack, thing), used) -> PackUsed(pack, thing, used.Count))
      yield! world.Quests.Values |> Seq.map QuestStarted
      yield! world.Facts |> Map.toList |> List.map FactSet
      yield! world.Lore |> List.map LoreAdded
      // With the part paid of it, so that the rest still settles the whole (Promises.paidFrom).
      for promise in world.Promises do
          match world.PaidHere.TryFind promise.Id with
          | Some paid ->
              yield
                  PromiseMade
                      { promise with
                          Amount = promise.Amount + paid }

              yield PromisePaid(promise.Id, paid)
          | None -> yield PromiseMade promise
      yield! world.Judged |> Map.toList |> List.map PlaceJudged
      yield! world.Hubs |> Map.toList |> List.map HubJudged
      yield! world.Kinds |> Map.toList |> List.map KindJudged
      yield! world.Regions |> List.map RegionOpened
      if not world.Residents.IsEmpty then
          yield ResidentsKnown world.Residents
      yield! world.Factions.Values |> Seq.map FactionFounded
      yield! world.Links |> List.map (fun record -> LinkChanged(record, LinkCause.Made))
      yield TimeAdvanced(World.minutes world.Clock)
      yield! world.LastLongRest |> Option.map LongRestEnded |> Option.toList
      yield! world.Shops |> Map.toList |> List.map ShopSet
      if not world.PaidFoes.IsEmpty then
          yield FoesPaid(Set.toList world.PaidFoes)
      yield WeatherSet world.Weather ]

/// Another book begun after the same one, by its page 0.
type Begun =
    {
        /// The kind of threat code picked for it. None if it was begun before that was kept.
        Threat: string option
        /// Where it starts.
        Place: string
    }

/// What a new book begins from.
type Sequel =
    {
        /// The finished book's title.
        Title: string
        /// The world as the new book finds it.
        World: World
        /// What of it the players do not know.
        Secrets: Set<EntityRef>
        /// Who else of it goes by a look: no page has told whose name it is.
        Unnamed: UnnamedPerson list
        /// The finished book's arc: for the question that names its kinds of threat, and nothing else.
        Finished: Arc
        /// The party members who died in it: each one's name, and that of the place they lie.
        Fallen: (string * string) list
        /// Whom the party had left tied up as it ended, by name, or by their look while no page has told the name. They are free by
        /// now (the ropes hold a night).
        Freed: string list
        /// The finished book in short, a line of lore each. Page 0 adds them after its words are written, so the later
        /// pages know them and nothing that shapes the new story does (§9).
        Tale: string list
        /// The kinds of threat code knows the books so far had, newest first: the finished one's own, then those before it.
        Known: string list
        /// Who or which quest of the earlier books has come back in one already, the latest first.
        Back: EntityRef list
        /// The other books already begun after this one: the new one is told apart from them too.
        Others: Begun list
    }

    /// Page 0's events that make the world: `Evolve.fold Evolve.empty Setup` is `World`.
    member sequel.Setup = making sequel.Secrets sequel.Unnamed sequel.World

/// Whether another book may follow: this one has closed, and someone in the party is alive.
let mayFollow (world: World) = StoryArc.closed world && not (World.partyDead world) && not world.Party.IsEmpty

/// The most page summaries told after the latest chronicle entry (an entry is due every few pages).
let private maxSummaries = 12

/// The finished book in short, from what the players have read: the latest chronicle entry's whole story (#29), then
/// the summaries of the pages after it. One line for each sentence of the first and each of the second, so a line that
/// must be left out for a name in it (`PlayersView.namesHidden`) takes only itself.
let private tale (pages: Page list) =
    let chronicled =
        pages
        |> List.choose (fun page -> page.Chronicle |> Option.map (fun chronicle -> page.Number, chronicle.WholeStory))
        |> List.tryLast

    let after = chronicled |> Option.map fst |> Option.defaultValue -1

    let summaries =
        pages
        |> List.filter (fun page -> page.Number > after && (BookCaption.ofSummary page.Summary).Trim() <> "")
        |> List.map (_.Summary >> BookCaption.ofSummary)

    (chronicled
     |> Option.map (fun (_, story) -> Regex.Split(story.Trim(), @"(?<=[.!?]""?)\s+") |> Array.toList)
     |> Option.defaultValue []
     // Sentence by sentence: a note may run to the end of the text that it is looked for in.
     |> List.map BookCaption.ofSummary
     |> List.filter (fun sentence -> sentence <> ""))
    @ (summaries |> List.skip (max 0 (summaries.Length - maxSummaries)))

/// What an entity cannot be without: a person's place, what they wear or wield and what they fight with, a thing's holder.
let private needs (world: World) (entity: EntityRef) =
    match entity with
    | Character id ->
        World.tryCharacter id world
        |> Option.map (fun character ->
            [ yield Location character.Location
              yield! character.Equipped |> Seq.map Item
              match character.FightsWith with
              | Some(OwnThing.Thing id) when
                  world.Items.TryFind id |> Option.exists (fun it -> it.Holder = HeldBy character.Id)
                  ->
                  yield Item id
              | _ -> () ])
        |> Option.defaultValue []
    | Item id ->
        World.tryItem id world
        |> Option.map (fun item ->
            match item.Holder with
            | InLocation place -> Location place
            | HeldBy who -> Character who
            | InContainer container -> Item container)
        |> Option.toList
    | Location _
    | Quest _ -> []

/// `kept` with each of `entities` and everything it needs.
[<TailCall>]
let rec private withNeeds (world: World) (kept: Set<EntityRef>) (entities: EntityRef list) =
    match entities with
    | [] -> kept
    | entity :: rest when kept.Contains entity -> withNeeds world kept rest
    | entity :: rest -> withNeeds world (kept.Add entity) (needs world entity @ rest)

let private entityName (world: World) (entity: EntityRef) =
    match entity with
    | Character id -> World.tryCharacter id world |> Option.map _.Name
    | Item id -> World.tryItem id world |> Option.map _.Name
    | Location id -> World.tryLocation id world |> Option.map _.Name
    | Quest id -> World.tryQuest id world |> Option.map _.Title

/// Everyone as they were first seen, or by the look written for them since (#243), which lasts. What a page said of them
/// later ("prone in the mud") was that moment's, also where the written look kept a page's words.
let private firstLooks (pages: Page list) =
    pages
    |> List.collect Evolve.pageEvents
    |> List.choose (fun event ->
        match event with
        | DescriptionUpdated(Character _, _) -> None
        | LookWritten(Character id, visual, _) -> Some(LookWritten(Character id, visual, visual))
        | _ -> Some event)
    |> Evolve.fold Evolve.empty
    |> _.Characters
    |> Map.map (fun _ character -> character.Description)

/// The longest look that says how somebody looks. A longer one tells what they did on a page ("hunches over a bloodied,
/// empty crate near the ferry landing"), and the new book's first page would have them at it still.
let private longestLook = 100

/// How somebody outside the party is described in the new book: by their look alone. Their description says where they
/// stood and what they were about in the last one.
let private described (character: Character) =
    if character.Visual.Trim().Length <= longestLook then character.Visual else ""

/// Rested between the books: whole, with every pool full and nothing in effect. The dead are in their graves.
let private rested (character: Character) =
    if character.Life = Dead then
        { character with
            Conditions = Map.empty
            Description = "dead since the earlier book, and buried here" }
    else
        { character with
            Hp =
                { character.Hp with
                    Current = character.Hp.Max
                    Temp = 0 }
            HitDice =
                { character.HitDice with
                    Current = character.HitDice.Max }
            Resources = character.Resources |> Map.map (fun _ pool -> { pool with Current = pool.Max })
            Conditions = Map.empty
            Exhaustion = 0
            Life = Alive
            Concentration = None
            Active = None
            DeathSaves = None }

/// About a week later, at 08:00.
let private nextMorning (clock: GameTime) = GameTime((World.minutes clock / 1440 + 7) * 1440 + 8 * 60)

/// How each line of a finished book's tale begins.
let taleOf = "In the earlier book \""

/// Is this line of lore from an earlier book's tale?
let isTale (lore: string) = lore.StartsWith(taleOf, System.StringComparison.Ordinal)

/// How the Concept ends of somebody whom the players do not know of.
let private neverMet = " the party never met"

/// The promises that go on, one of a job's pay as any other debt: its id is that of the job's number, and the next book counts
/// its jobs from one again (`JobPayment.isPayOf`). Each with the id it had.
let private debts (world: World) (promises: Promise list) : (PromiseId * Promise) list =
    let isPay (promise: Promise) =
        world.Hooks |> List.exists (fun hook -> JobPayment.isPayOf promise.From hook promise.Id)

    let folder (made: World) (promise: Promise) =
        let kept =
            if isPay promise then
                { promise with
                    Id = Promises.nextId made promise.From }
            else
                promise

        (promise.Id, kept),
        { made with
            Promises = made.Promises @ [ kept ] }

    // Those with an id of their own first, so that no new one takes it.
    let pay, others = promises |> List.partition isPay

    let renamed = List.mapFold folder { world with Promises = [] } (others @ pay) |> fst |> Map.ofList

    promises |> List.map (fun promise -> promise.Id, renamed[promise.Id])

/// The world the next book finds after `pages`, the pages of the book `title`; of it, what the finished arc made and no
/// page named, kept because something known needs it; and the book's tale, in lines of lore.
let private carried (title: string) (pages: Page list) : World * Set<EntityRef> * string list =
    let world =
        let last = Evolve.ofPages pages
        // A weapon thrown on the last page comes back to its owner as the next page begins, and here there is none.
        Evolve.fold last (Throws.returned last)

    // What the world was written with. The facts, the lore and the places' tags that pages added were that story's (§9).
    let written = Evolve.ofPages (List.truncate 1 pages)
    let seen = PlayersView.seen pages "" world
    let unnamed = PlayersView.unrevealed pages "" world

    // What someone the players know wears or wields is no secret, though no page named it.
    let worn =
        world.Characters.Values
        |> Seq.filter (fun character -> not (unnamed.Contains(Character character.Id)))
        |> Seq.collect _.Equipped
        |> Set.ofSeq

    let unmet =
        unnamed
        |> Set.filter (fun entity ->
            match entity with
            | Item id -> not (worn.Contains id)
            | _ -> true)

    let everything =
        [ yield! world.Characters.Keys |> Seq.map Character
          yield! world.Items.Keys |> Seq.map Item
          yield! world.Locations.Keys |> Seq.map Location ]

    // Whoever's danger the heroes ended stays in the tale of that book (docs/design/deed-turns.md), with what they have on them.
    // Not one who goes with the party, or whom it holds.
    let beaten =
        Deeds.beaten world
        |> Set.filter (fun id ->
            not (List.contains id world.Party)
            && not (world.Bound.ContainsKey id)
            && World.tryCharacter id world |> Option.exists (World.isAway world >> not))
        |> Set.map Character

    let isBeatens (entity: EntityRef) =
        beaten.Contains entity
        || (entity.IsItem && not (Set.intersect beaten (withNeeds world Set.empty [ entity ])).IsEmpty)

    let kept =
        everything
        |> List.filter (fun entity -> not (unmet.Contains entity) && not (isBeatens entity))
        |> withNeeds world Set.empty

    let secrets =
        unmet
        |> Set.toList
        |> List.choose (fun entity -> entityName world entity |> Option.map (fun name -> entity, name))

    let tells (text: string) = not (secrets |> List.exists (fun secret -> PlayersView.mayTell secret text))

    let looks = firstLooks pages
    let asKnown = PlayersView.asKnown world pages

    /// In the party, or a companion who waits for it (#582): of it as much.
    let isOurs (character: Character) = character.Kind = PlayerCharacter || World.isAway world character

    let person (character: Character) =
        let character =
            rested
                { character with
                    Description = if isOurs character then looks[character.Id] else described character }

        { character with
            Kind = if character.Life = Dead then NonPlayer else character.Kind
            Tags =
                // Only pages tag people ("soaked", "fled"): that was the moment's, as their description was. A foe who ran or is
                // held stays no danger.
                if isOurs character then Set.empty
                elif character.Attitude = Hostile then character.Tags
                else Set.intersect character.Tags (set [ "hidden" ])
            Concept =
                // A companion of the arc's own has the arc's word for them (#582): only what a page told goes along.
                // Someone given to the arc is who the player says (#331).
                // Else what they are may be what no page told: the next book shows it as the players know it.
                if character.Joined.IsSome then
                    asKnown(character).Concept
                // Kept from the book before, whose title it has.
                elif
                    unmet.Contains(Character character.Id)
                    && World.tryCharacter character.Id written
                       |> Option.exists (fun first -> first.Concept.EndsWith neverMet)
                then
                    written.Characters[character.Id].Concept
                elif unmet.Contains(Character character.Id) then
                    $"someone from \"{title}\"{neverMet}"
                elif (StoryArc.given world character.Name).IsSome then
                    character.Concept
                elif seen.ArcMade.Contains(Character character.Id) then
                    $"someone the party knows from \"{title}\""
                else
                    character.Concept }

    let place (location: Location) =
        { location with
            Tags =
                World.tryLocation location.Id written
                |> Option.map _.Tags
                |> Option.defaultValue Set.empty
                |> Set.add World.roadside
                |> Set.intersect location.Tags
            Exits =
                location.Exits
                |> List.filter (fun way -> kept.Contains(Location way.To))
                // What would open a shut way is gone with its book (#567).
                |> List.map (fun way ->
                    if world.Shut |> List.exists (fun shut -> shut.Has location.Id && shut.Has way.To) then
                        { way with
                            Tags = way.Tags.Remove "locked" }
                    else
                        way)
                |> List.map (fun way ->
                    if seen.Used.Contains(location.Id, way.To) then
                        { way with
                            Tags = way.Tags.Remove "hidden" }
                    else
                        way) }

    let clock = nextMorning world.Clock

    // The tales of the books before this one began their lore as this one's will the next's.
    let earlier, lore = written.Lore |> List.partition _.StartsWith(taleOf)

    let promises =
        Promises.opened world
        |> List.filter (fun promise ->
            not (unmet.Contains(Character promise.From))
            && not (beaten.Contains(Character promise.From))
            && promise.Item |> Option.forall (fun item -> not (unmet.Contains(Item item)))
            && tells promise.For)
        |> debts world

    let next =
        { Evolve.empty with
            Bible = world.Bible
            Characters =
                world.Characters
                |> Map.filter (fun id _ -> kept.Contains(Character id))
                |> Map.map (fun _ character -> person character)
            Items = world.Items |> Map.filter (fun id _ -> kept.Contains(Item id))
            Locations =
                world.Locations
                |> Map.filter (fun id _ -> kept.Contains(Location id))
                |> Map.map (fun _ location -> place location)
            Quests =
                world.Quests
                |> Map.filter (fun _ quest -> quest.Status = Active && tells $"{quest.Title}. {quest.Goal}")
                |> Map.map (fun _ quest ->
                    { quest with
                        Notes = quest.Notes |> List.filter tells })
            Party =
                world.Party
                |> List.filter (fun id -> World.tryCharacter id world |> Option.exists (fun who -> who.Life <> Dead))
            PartyLocation = world.PartyLocation
            // A companion told to wait waits on (#582).
            Waiting =
                world.Waiting
                |> Map.filter (fun id place ->
                    kept.Contains(Character id)
                    && kept.Contains(Location place)
                    && World.tryCharacter id world |> Option.exists (World.isAway world))
            Facts =
                world.Facts
                |> Map.filter (fun key value -> written.Facts.TryFind key = Some value && tells $"{key} {value}")
            Lore = lore |> List.filter tells
            Clock = clock
            // Up at eight, their eight hours were over at four, as after any night (#338): they may go to bed at eight.
            LastLongRest = Some(GameTime(World.minutes clock - 4 * 60))
            Weather = world.Weather
            Judged = world.Judged |> Map.filter (fun id _ -> kept.Contains(Location id))
            Hubs = world.Hubs |> Map.filter (fun id _ -> kept.Contains(Location id))
            Kinds = world.Kinds |> Map.filter (fun id _ -> kept.Contains(Location id))
            Regions =
                world.Regions
                |> List.map (fun region ->
                    { region with
                        Places = region.Places |> Set.filter (fun id -> kept.Contains(Location id)) })
                |> List.filter (_.Places.IsEmpty >> not)
            // Not those of the first book, for the dead of it are not carried over.
            Residents = Residents.unmet world
            Promises = promises |> List.map snd
            PaidHere =
                promises
                |> List.choose (fun (was, promise) ->
                    world.PaidHere.TryFind was |> Option.map (fun paid -> promise.Id, paid))
                |> Map.ofList
            Factions = world.Factions
            // As they were left, but a week's trade has put a new shop's least in the till. Nobody who was not met tells of one.
            Shops =
                world.Shops
                |> Map.filter (fun trader _ ->
                    kept.Contains(Character trader) && not (unmet.Contains(Character trader)))
                |> Map.map (fun _ shop ->
                    { shop with
                        Till = max shop.Till (fst (Trade.tills world))
                        Goods = shop.Goods |> List.filter (fun id -> kept.Contains(Item id)) })
            Bands =
                world.Bands
                |> List.filter (fun band -> kept.Contains(Character band.Leader))
                |> List.map (fun band ->
                    { band with
                        Others = band.Others |> List.filter (Character >> kept.Contains) })
            // What has gone from a pack is gone, and what burnt then is out.
            PackUsed =
                world.PackUsed
                |> Map.filter (fun (pack, _) used -> used.Count > 0 && kept.Contains(Item pack))
                |> Map.map (fun _ used -> { used with At = Evolve.empty.Clock })
            // Each foe pays XP once (#360), in the next book too.
            PaidFoes = world.PaidFoes |> Set.filter (fun id -> kept.Contains(Character id))
            KeptPeople =
                world.Given @ world.KeptPeople
                |> List.filter (fun person ->
                    world.Characters.Values
                    |> Seq.exists (fun character ->
                        StoryArc.sameName character.Name person.Name
                        && not (unmet.Contains(Character character.Id))
                        && not (beaten.Contains(Character character.Id)))
                    // Whoever may still be met in a land keeps their card (#640).
                    || Residents.unmet world
                       |> List.exists (fun resident -> StoryArc.sameName resident.Name person.Name))
            Ways =
                world.Ways
                |> List.filter (fun way -> kept.Contains(Location way.One) && kept.Contains(Location way.Other))
            Stops =
                world.Stops
                |> List.filter (fun stop ->
                    [ stop.Place; stop.From; stop.Next ] |> List.forall (Location >> kept.Contains))
                |> List.map (fun stop ->
                    { stop with
                        Goal = if kept.Contains(Location stop.Goal) then stop.Goal else stop.Next
                        Kind =
                            match stop.Kind with
                            | RoadKind.News(Some about) when not (kept.Contains(Location about)) -> RoadKind.News None
                            | kind -> kind })
            Scale = world.Scale }

    // Without the finished arc's secrets, and what was left out: a link with an end missing from the new world.
    let links =
        world.Links
        |> List.filter (fun record -> (Links.faults next record.Link).IsEmpty)
        |> List.map (fun record ->
            { record with
                KnownBy = record.KnownBy |> Set.filter next.Characters.ContainsKey
                Supposed =
                    record.Supposed
                    |> Set.filter (fun pair ->
                        next.Characters.ContainsKey pair.Holder && next.Characters.ContainsKey pair.Other) })

    // What was in effect may have counted in a member's Armour Class.
    { next with
        Links = links
        Characters =
            next.Characters
            |> Map.map (fun _ character ->
                if character.Kind = PlayerCharacter || World.isAway next character then
                    { character with
                        ArmorClass = Sheet.armorClass next character }
                else
                    character) },
    Set.intersect unmet kept,
    earlier @ (tale pages |> List.map (fun line -> $"{taleOf}{title}\": {line}")) |> List.filter tells

/// What page 0 of a sequel says was picked for it: its kind of threat, and the kinds the books before it had.
let private pickedOn (opening: Page) =
    opening.Events
    |> List.tryPick (fun event ->
        match event with
        | SequelBegan(threat, earlier, _) -> Some(threat, earlier)
        | _ -> None)

/// The next book after the closed book `title`, or why there is none.
let ofBook (title: string) (pages: Page list) : Result<Sequel, string> =
    result {
        let finished = Evolve.ofPages pages
        do! StoryArc.closed finished |> Result.requireTrue "the book has not closed yet"
        do! mayFollow finished |> Result.requireTrue "nobody in the party is alive to go on"

        let! arc = finished.Arc |> Result.requireSome "the book has no arc"

        let world, secrets, tale = carried title pages
        let strangers = Strangers.ofPages pages

        return
            { Title = title
              World = world
              Secrets = secrets
              Unnamed =
                Strangers.unnamed pages
                |> List.filter (fun one ->
                    world.Characters.ContainsKey one.Who && not (secrets.Contains(Character one.Who)))
              Finished = arc
              Fallen =
                finished.Party
                |> List.filter (fun id -> not (List.contains id world.Party))
                |> List.map (fun id ->
                    let who = finished.Characters[id]
                    who.Name, World.placeName finished who.Location)
              Freed =
                [ for who in finished.Characters.Values do
                      if
                          World.isBound finished who
                          && world.Characters.ContainsKey who.Id
                          && not (secrets.Contains(Character who.Id))
                      then
                          strangers.Called.TryFind who.Id |> Option.defaultValue who.Name ]
              Tale = tale
              Known = pages |> List.tryHead |> Option.bind pickedOn |> Option.map List.Cons |> Option.defaultValue []
              Back =
                pages
                |> List.tryHead
                |> Option.map _.Events
                |> Option.defaultValue []
                |> List.collect (fun event ->
                    match event with
                    | CameBack matters -> matters
                    | _ -> [])
              Others = [] }
    }

/// What the player says of a hero for the new book: their own line (Concept) reworded, and their pronouns, which a hero from
/// a book before #311 has none of.
type HeroLine =
    { Id: CharacterId
      Concept: string option
      Pronouns: Pronouns option }

/// The heroes as the player sets them for the new book (Ryan, 22 Dec: a line the first book settled goes stale). What is
/// left out or blank, or is for somebody not in the party, changes nothing.
let withLines (lines: HeroLine list) (sequel: Sequel) : Sequel =
    let reword (world: World) (line: HeroLine) =
        match World.tryCharacter line.Id world with
        | Some hero when List.contains line.Id world.Party ->
            let concept = line.Concept |> Option.map _.Trim() |> Option.filter ((<>) "")

            { world with
                Characters =
                    world.Characters.Add(
                        line.Id,
                        { hero with
                            Concept = concept |> Option.defaultValue hero.Concept
                            Pronouns = line.Pronouns |> Option.orElse hero.Pronouns }
                    ) }
        | _ -> world

    { sequel with
        World = lines |> List.fold reword sequel.World }

// ---------- What code picks before the model writes (§9) ----------

/// The sequel, told apart from the books `openings` are page 0 of: those already begun after the same book. A player may
/// begin another when one feels like the last book again (Ryan, 22 Dec).
let besides (openings: Page list) (sequel: Sequel) : Sequel =
    let begun (opening: Page) =
        let world = Evolve.ofPages [ opening ]

        { Threat = pickedOn opening |> Option.map fst
          Place = World.tryLocation world.PartyLocation world |> Option.map _.Name |> Option.defaultValue "" }

    { sequel with
        Others = openings |> List.map begun }

/// The kinds of threat a story may have.
let threats =
    [ "a theft or a smuggling scheme"
      "a debt or a bargain come due"
      "a curse or the restless dead"
      "a forbidden rite"
      "a dangerous beast"
      "a sickness"
      "a feud between two families or guilds"
      "a disappearance"
      "a disputed claim to a title, land or an inheritance"
      "raiders or an invading force"
      "a natural disaster on its way"
      "an impostor" ]

let stakes =
    [ "one person's life"
      "a place people live in"
      "a thing that many want"
      "a bond between two people"
      "someone's good name" ]

/// The one thing of the earlier books that comes back.
type Thread =
    /// Someone the party knows, and what of them.
    | Person of CharacterId * known: string
    | Errand of Quest

type Picks =
    {
        Threat: string
        Stake: string
        Thread: Thread option
        /// The kinds of threat the books before had, newest first, for the books after this one.
        Earlier: string list
    }

/// What a thread is about, as page 0 keeps it. A promise is its maker's: its own id may be another in the next book.
let private matterOf (thread: Thread) =
    match thread with
    | Person(id, _) -> Character id
    | Errand quest -> Quest quest.Id

/// An owed promise, else an open quest, else a living person the party knows who is no foe, a friend first: one that has not come back
/// yet, and when all have, the one that did so longest ago. Never someone
/// of the party: a companion who owes is no one from the past (#324), nor is one who waits for it: the plan would
/// have them on the first page, and they stay where they were told to (`ArcStep.openingArrivals`).
let private threadOf (sequel: Sequel) : Thread option =
    let world = sequel.World
    let isOfParty (who: Character) = List.contains who.Id world.Party || World.isAway world who

    let promised () =
        world.Promises
        |> List.choose (fun promise ->
            World.tryCharacter promise.From world
            |> Option.filter (isOfParty >> not)
            |> Option.map (fun who ->
                let owed =
                    promise.Item
                    |> Option.bind (fun item -> World.tryItem item world)
                    |> Option.map _.Name
                    |> Option.defaultValue (Gold.words promise.Amount)

                Person(who.Id, $"who still owes the party {owed}")))

    let known () =
        world.Characters.Values
        |> Seq.filter (fun who ->
            who.Life = Alive
            && who.Attitude <> Hostile
            && not (isOfParty who)
            && not (who.Tags.Contains "hidden")
            && not (sequel.Secrets.Contains(Character who.Id))
            // Nobody they know, for no page has told the name; some were made out of sight.
            && not (sequel.Unnamed |> List.exists (fun one -> one.Who = who.Id)))
        |> Seq.sortBy (fun who -> who.Attitude <> Friendly)
        |> Seq.map (fun who -> Person(who.Id, "whom the party has met"))
        |> Seq.toList

    // The first way that each matter is known by: a debtor is one before they are a friend.
    let all =
        promised () @ (world.Quests.Values |> Seq.map Errand |> Seq.toList) @ known ()
        |> List.distinctBy matterOf

    let lastBack thread = sequel.Back |> List.tryFindIndex ((=) (matterOf thread))

    all
    |> List.tryFind (lastBack >> Option.isNone)
    |> Option.orElseWith (fun () ->
        match all with
        | [] -> None
        | all -> Some(all |> List.maxBy lastBack))

/// Kinds that make much the same story: after a curse, a rite to raise the dead is no new one.
let private alike = [ set [ "a curse or the restless dead"; "a forbidden rite" ] ]

/// `kinds`, and those alike to one of them.
let private withAlike (kinds: string list) =
    kinds
    @ (alike |> List.filter (fun group -> kinds |> List.exists group.Contains) |> List.collect Set.toList)

// ---------- Another story in the same world (#482, docs/design/another-story.md) ----------

/// The stories already told in a world, for the pick of a new one's trouble.
type Told =
    {
        /// The kinds of trouble code knows that they had, newest first.
        Known: string list
        /// The arcs of those whose kinds nobody has asked about yet, newest first.
        Unknown: Arc list
    }

let noneTold = { Known = []; Unknown = [] }

/// At most this many arcs are asked about before a story begins (12 short questions each).
let private maxUnknown = 3

/// `stories`: page 0 of each story told in the world, newest first, and how to read its arc. One begun with a picked trouble
/// carries the kinds of all before it, so nothing older is read.
let told (stories: (Page * (unit -> Arc option)) list) : Told =
    let picked (opening: Page) =
        opening.Events
        |> List.tryPick (fun event ->
            match event with
            | TroublePicked(trouble, earlier) -> Some(trouble :: earlier)
            | _ -> None)

    let newer = stories |> List.takeWhile (fst >> picked >> Option.isNone)
    let sequels, others = newer |> List.partition (fst >> pickedOn >> Option.isSome)

    { Known =
        (sequels |> List.choose (fst >> pickedOn) |> List.map fst)
        @ (stories |> List.tryPick (fst >> picked) |> Option.defaultValue [])
        |> List.distinct
      Unknown = others |> Seq.choose (fun (_, arc) -> arc ()) |> Seq.truncate maxUnknown |> Seq.toList }

/// A kind of trouble that is none of `had` (newest first) nor alike to one, by the seed, and what the story after it must
/// know. When every kind has been told, the one told longest ago may come back.
let pickTrouble (seed: uint64) (had: string list) : string * string list =
    let had = List.distinct had

    let kinds =
        [ had.Length .. -1 .. 0 ]
        |> List.map (fun newest -> List.except (withAlike (List.truncate newest had)) threats)
        |> List.find (List.isEmpty >> not)

    kinds[int (seed % uint64 kinds.Length)], had

/// The new story's picks, by its seed. `old`: the finished book's kinds of threat, as the questions found them. None of them
/// is picked again, nor one alike, nor that of a book before it or of another begun after the same one. When no kind is
/// left, the books before the finished one count no more, then the others.
let pick (seed: uint64) (old: string list) (sequel: Sequel) : Picks =
    // The first of the known is the finished book's own.
    let old = old @ List.truncate 1 sequel.Known
    let others = sequel.Others |> List.choose _.Threat

    let kinds =
        [ withAlike (old @ sequel.Known) @ others; withAlike old @ others; withAlike old; others ]
        |> List.map (fun ruledOut -> List.except ruledOut threats)
        |> List.tryFind (List.isEmpty >> not)
        |> Option.defaultValue threats

    let count = uint64 kinds.Length

    { Threat = kinds[int (seed % count)]
      Stake = stakes[int (seed / count % uint64 stakes.Length)]
      Thread = threadOf sequel
      Earlier = List.distinct (List.truncate 1 sequel.Known @ old @ sequel.Known) }

/// What page 0 of the new book keeps of how it began, after the events that make its world (`Setup`).
let began (picks: Picks) (recall: string) (sequel: Sequel) : Event list =
    [ match picks.Thread with
      | Some thread ->
          let now = matterOf thread
          CameBack(now :: List.except [ now ] sequel.Back)
      | None when not sequel.Back.IsEmpty -> CameBack sequel.Back
      | None -> ()
      SequelBegan(picks.Threat, picks.Earlier, recall)
      yield! sequel.Tale |> List.map LoreAdded ]

/// Names the model gives a place in every world (step 1: 8 of 24 stories began in an "Oakhaven").
let private stockWords = set [ "oakhaven" ]

/// The words of a name that can make two names sound alike.
let private tellingWords (name: string) =
    StoryArc.nameWords name |> List.filter (fun word -> word.Length > 3) |> Set.ofList

/// The dangers of a book and those who own them, by name.
let private dangerNames (arc: Arc) : string list =
    [ for act in arc.Acts do
          act.Front.Name

          yield!
              act.Front.Owner
              |> Option.bind (fun key -> StoryArc.tryCast key arc)
              |> Option.map _.Name
              |> Option.toList ]
    |> List.distinct

/// Whether a place's name shares no word with anybody or any place of the earlier books, nor with a place another book
/// after the same one starts at, and is no stock one.
let private unheard (sequel: Sequel) : ArcDraft.NewPlace -> bool =
    let heard =
        [ yield! sequel.World.Locations.Values |> Seq.map _.Name
          yield! sequel.World.Characters.Values |> Seq.map _.Name
          yield! dangerNames sequel.Finished
          yield! sequel.Others |> List.map _.Place ]
        |> List.map tellingWords
        |> Set.unionMany
        |> Set.union stockWords

    fun place -> (Set.intersect heard (tellingWords place.Name)).IsEmpty

/// Where the new story starts, of the places offered: one with words and a name of its own (`unheard`). Which one, by the
/// seed.
let choosePlace
    (seed: uint64)
    (sequel: Sequel)
    (offered: ArcDraft.NewPlace list)
    : Result<ArcDraft.NewPlace, string list> =
    let isNew = unheard sequel

    let fits (place: ArcDraft.NewPlace) =
        Slug.ofName place.Name <> ""
        && place.Description.Trim() <> ""
        && place.Visual.Trim() <> ""
        && isNew place

    match offered |> List.filter fits with
    | [] -> Error [ "every place needs a name of its own, unlike the others in this world, a description and a look" ]
    | places -> Ok places[int (seed % uint64 places.Length)]

let private inns: ArcDraft.NewPlace list =
    [ "The Wayside Inn"; "The Halfway House"; "The Milestone Inn"; "The Waggoner's Rest" ]
    |> List.map (fun name ->
        { Name = name
          Description = "An old inn where two roads cross, full of travellers and their news."
          Visual = "a long low timber inn at a crossroads, lamplight in its windows, carts in the yard" })

/// Where it starts when no offered place would do: the first inn whose name no book has had yet.
let wayside (sequel: Sequel) : ArcDraft.NewPlace =
    inns |> List.tryFind (unheard sequel) |> Option.defaultValue inns.Head

/// The weather a new book may open in: it is a week later and somewhere else. Each fits any place, under the ground too.
let private weathers =
    [ "dry and still"; "a light wind"; "cool, with a high thin cloud"; "mild and grey" ]

/// A week's march on an open road (#348): 24 miles a day.
let private weekAway = 7 * 24

/// The party at `place`, about a week's travel from where the earlier book ended, with a road back.
let startingAt (place: ArcDraft.NewPlace) (sequel: Sequel) : Sequel =
    let world = sequel.World
    let id = LocationId(Slug.unique (World.idTaken world) (Slug.ofName place.Name))

    // From an end of the road that the players know, if the book ended at a stop on it (#348).
    let last =
        let here = world.Locations[world.PartyLocation]

        if World.isRoadside world here.Id then
            here.Exits
            |> List.tryFind (fun exit -> not (sequel.Secrets.Contains(Location exit.To)))
            |> Option.map (fun exit -> world.Locations[exit.To])
            |> Option.defaultValue here
        else
            here

    let way toward label =
        { To = toward
          Label = label
          Tags = Set.empty }

    let start: Location =
        { Id = id
          Name = place.Name.Trim()
          Description = place.Description.Trim()
          Visual = place.Visual.Trim()
          Exits = [ way last.Id $"the long road back to {last.Name}" ]
          Tags = Set.empty }

    let last =
        { last with
            Exits = last.Exits @ [ way id $"the long road to {start.Name}" ] }

    { sequel with
        World =
            { world with
                PartyLocation = id
                Ways =
                    world.Ways
                    @ [ { One = last.Id
                          Other = id
                          Miles = weekAway
                          Terrain = Terrain.Open } ]
                Weather = weathers[(World.minutes world.Clock / 1440 + place.Name.Length) % weathers.Length]
                Locations = world.Locations.Add(id, start).Add(last.Id, last)
                Characters =
                    world.Characters
                    |> Map.map (fun who character ->
                        if List.contains who world.Party then { character with Location = id } else character) } }

// ---------- The arc writer's drafts, held to the picks (§9) ----------

/// A name's words without its articles: the writer adds or drops a "The".
let private bareWords (name: string) = StoryArc.nameWords name |> List.except [ "the"; "a"; "an" ]

let private sameBareName (first: string) (second: string) =
    let words = bareWords first
    not words.IsEmpty && words = bareWords second

/// Whether `given` is the person `name`, perhaps in short ("Rocco" for "Gondolier Rocco").
let private isShortFor (name: string) (given: string) =
    let given = Set.ofList (bareWords given)
    not given.IsEmpty && Set.isSubset given (Set.ofList (bareWords name))

/// The one who comes back, by the exact name.
let private returning (picks: Picks) (sequel: Sequel) =
    match picks.Thread with
    | Some(Person(id, _)) -> World.tryCharacter id sequel.World |> Option.map _.Name
    | _ -> None

let private exactName (back: string option) (given: string) =
    back |> Option.filter (fun name -> isShortFor name given) |> Option.defaultValue given

/// The cast without anybody or anything of the earlier books but the one who comes back, who has the exact name.
let private newCast (back: string option) (sequel: Sequel) (cast: ArcDraft.Cast list) : ArcDraft.Cast list =
    let world = sequel.World

    let old =
        [ yield! world.Characters.Values |> Seq.filter (fun who -> who.Kind = NonPlayer) |> Seq.map _.Name
          yield! world.Items.Values |> Seq.map _.Name
          // Whoever was beaten is not in the world any more.
          yield! dangerNames sequel.Finished
          yield!
              world.Locations.Values
              |> Seq.filter (fun place -> place.Id <> world.PartyLocation)
              |> Seq.map _.Name ]

    cast
    |> List.map (fun entry ->
        if entry.Kind = ArcDraft.Person then
            { entry with
                Name = exactName back entry.Name }
        else
            entry)
    |> List.filter (fun entry ->
        back |> Option.exists (StoryArc.sameName entry.Name)
        || not (old |> List.exists (sameBareName entry.Name)))

/// The story's shape held to the picks: the one who comes back is in the cast once, by the exact name, and there as the
/// book opens; nobody else of the earlier books is; and act 1's front is not theirs.
let heldSpine (picks: Picks) (sequel: Sequel) (spine: ArcDraft.Spine) : ArcDraft.Spine =
    let back = returning picks sequel
    let exact = exactName back
    let isBack given = back |> Option.exists (StoryArc.sameName (exact given))
    let cast = newCast back sequel spine.Cast

    let missing: ArcDraft.Cast list =
        back
        |> Option.filter (fun name -> not (cast |> List.exists (fun entry -> StoryArc.sameName entry.Name name)))
        |> Option.map (fun name ->
            { Name = name
              Kind = ArcDraft.Person
              Role = "someone the party knows from an earlier book"
              Wants = ""
              Safety = ArcDraft.Dangerous
              Hub = ArcDraft.NotHub
              Pronouns = None } // they are in the world: castOf reads theirs
            : ArcDraft.Cast)
        |> Option.toList

    { spine with
        Cast = missing @ cast
        Opening =
            { spine.Opening with
                Present = Option.toList back @ (spine.Opening.Present |> List.filter (isBack >> not)) }
        Acts =
            spine.Acts
            |> List.mapi (fun index act ->
                { act with
                    Front =
                        { act.Front with
                            Owner =
                                if index = 0 && isBack act.Front.Owner then StoryArc.nobody else exact act.Front.Owner }
                    TurningPoint =
                        { act.TurningPoint with
                            Needs = act.TurningPoint.Needs |> List.map exact } }) }

/// Ranks and the like, which any two people may share.
let private commonWords =
    set [ "captain"; "master"; "mistress"; "lord"; "lady"; "elder"; "guild"; "brother"; "sister" ]

/// The dangers of a new plan that sound like one of the finished book's (docs/design/deed-turns.md): each one's name, or its owner's,
/// with the old name that it shares a telling word with. Never the one who comes back.
let echoes (picks: Picks) (sequel: Sequel) (spine: ArcDraft.Spine) : (string * string) list =
    let back = returning picks sequel

    let old = dangerNames sequel.Finished

    let telling name = tellingWords name - commonWords

    [ for act in spine.Acts do
          act.Front.Name

          if
              act.Front.Owner <> StoryArc.nobody
              && not (back |> Option.exists (StoryArc.sameName act.Front.Owner))
          then
              act.Front.Owner ]
    |> List.distinct
    |> List.choose (fun name ->
        old
        |> List.tryFind (fun other -> not (Set.intersect (telling name) (telling other)).IsEmpty)
        |> Option.map (fun other -> name, other))

/// An act's beats held to the picks, as `heldSpine`.
let heldDetail (picks: Picks) (sequel: Sequel) (detail: ArcDraft.Detail) : ArcDraft.Detail =
    let back = returning picks sequel

    { Cast = newCast back sequel detail.Cast
      Beats =
        detail.Beats
        |> List.map (fun beat ->
            { beat with
                Needs = beat.Needs |> List.map (exactName back) }) }

// ---------- The first page (§9) ----------

/// The words code writes at the top of the first page: that a week has passed, who died and where they lie, and that whoever
/// was tied up is free.
let recall (sequel: Sequel) : string =
    String.concat
        " "
        [ yield $"A week had gone by since the events of \"{sequel.Title}\"."
          for name, place in sequel.Fallen do
              yield $"{name} had not lived to see them end, and lay buried at {place}."
          if not sequel.Freed.IsEmpty then
              yield $"The ropes on {Names.joinAnd sequel.Freed} had not held for so long." ]

/// What the storyteller of the first page is shown of `world`: the place, those who are there, and the errand if one
/// comes back. Not the places, people, promises and quests of the earlier books.
let scene (picks: Picks) (world: World) : World =
    let here = world.Locations[world.PartyLocation]

    { world with
        Locations = Map [ here.Id, { here with Exits = [] } ]
        Characters =
            world.Characters
            |> Map.filter (fun _ character -> character.Life <> Dead && character.Location = here.Id)
        Quests =
            world.Quests
            |> Map.filter (fun id _ ->
                match picks.Thread with
                | Some(Errand quest) -> quest.Id = id
                | _ -> false)
        Promises =
            world.Promises
            |> List.filter (fun promise ->
                match picks.Thread with
                | Some(Person(id, _)) -> promise.From = id
                | _ -> false) }
