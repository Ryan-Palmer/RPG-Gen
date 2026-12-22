/// The next book (#223, docs/design/sequel-books.md): a closed book's world and party carried into a new story. Pure:
/// the new story's page 0 makes the carried world from nothing with ordinary events, so the fold is the state.
module RPGGen.Core.Sequel

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// What a new book begins from.
type Sequel =
    {
        /// The world as the new book finds it.
        World: World
        /// Page 0's events that make it: `Evolve.fold Evolve.empty Setup` is `World`.
        Setup: Event list
        /// The finished book's throughline and ending question, for the arc writer only.
        Throughline: string
        Ending: string
        /// The names of the party members who died in it.
        Fallen: string list
    }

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
        |> List.filter (fun page -> page.Number > after && page.Summary.Trim() <> "")
        |> List.map _.Summary.Trim()

    (chronicled
     |> Option.map (fun (_, story) -> Regex.Split(story.Trim(), @"(?<=[.!?]""?)\s+") |> Array.toList)
     |> Option.defaultValue []
     |> List.filter (fun sentence -> sentence <> ""))
    @ (summaries |> List.skip (max 0 (summaries.Length - maxSummaries)))

/// What an entity cannot be without: a person's place and what they wear or wield, a thing's holder.
let private needs (world: World) (entity: EntityRef) =
    match entity with
    | Character id ->
        World.tryCharacter id world
        |> Option.map (fun character ->
            Location character.Location :: (character.Equipped |> Seq.map Item |> Seq.toList))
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

/// The world the next book finds after `pages`, the pages of the book `title`; and of it, what the finished arc made and
/// no page named, kept because something known needs it.
let private carried (title: string) (pages: Page list) : World * Set<EntityRef> =
    let world = Evolve.ofPages pages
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

    let kept = everything |> List.filter (unmet.Contains >> not) |> withNeeds world Set.empty

    let secretNames = unmet |> Set.toList |> List.choose (entityName world)

    let tells (text: string) = not (secretNames |> List.exists (fun name -> PlayersView.named name text))

    let looks = firstLooks pages

    // Nobody still stands over the party after a week: a hostile one is at the first known place a way leads to.
    let elsewhere =
        world.Locations[world.PartyLocation].Exits
        |> List.filter (fun way -> kept.Contains(Location way.To) && not (unmet.Contains(Location way.To)))
        |> List.map _.To
        |> List.tryHead
        |> Option.defaultValue world.PartyLocation

    let person (character: Character) =
        let character =
            rested
                { character with
                    Description = looks[character.Id] }

        let threatens =
            character.Life = Alive
            && character.Attitude = Hostile
            && character.Location = world.PartyLocation
            && not (List.contains character.Id world.Party)

        { character with
            Location = if threatens then elsewhere else character.Location
            Kind = if character.Life = Dead then NonPlayer else character.Kind
            Tags = if List.contains character.Id world.Party then character.Tags.Remove "hidden" else character.Tags
            Concept =
                if unmet.Contains(Character character.Id) then $"someone from \"{title}\" the party never met"
                elif seen.ArcMade.Contains(Character character.Id) then $"someone the party knows from \"{title}\""
                else character.Concept }

    let place (location: Location) =
        { location with
            Exits =
                location.Exits
                |> List.filter (fun way -> kept.Contains(Location way.To))
                |> List.map (fun way ->
                    if seen.Used.Contains(location.Id, way.To) then
                        { way with
                            Tags = way.Tags.Remove "hidden" }
                    else
                        way) }

    let clock = nextMorning world.Clock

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
            Facts = world.Facts |> Map.filter (fun key value -> tells $"{key} {value}")
            Lore =
                world.Lore @ (tale pages |> List.map (fun line -> $"In the earlier book \"{title}\": {line}"))
                |> List.filter tells
            Clock = clock
            LastLongRest = Some clock
            Weather = world.Weather
            Judged = world.Judged |> Map.filter (fun id _ -> kept.Contains(Location id))
            Promises =
                Promises.opened world
                |> List.filter (fun promise ->
                    not (unmet.Contains(Character promise.From))
                    && promise.Item |> Option.forall (fun item -> not (unmet.Contains(Item item)))
                    && tells promise.For)
            Factions = world.Factions
            Shapes =
                world.Shapes
                @ (world.Arc
                   |> Option.map (_.Beats >> List.choose (_.SetPiece >> Option.bind _.Shape))
                   |> Option.defaultValue [])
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
                if character.Kind = PlayerCharacter then
                    { character with
                        ArmorClass = Sheet.armorClass next character }
                else
                    character) },
    Set.intersect unmet kept

/// The events that make `world` from nothing. `secrets`: what the players do not know.
let private making (secrets: Set<EntityRef>) (world: World) : Event list =
    let party, others =
        world.Characters.Values
        |> Seq.toList
        |> List.partition (fun character -> character.Kind = PlayerCharacter)

    [ yield StoryBegan(world.Bible, world.PartyLocation)
      yield SecretsCarried(Set.toList secrets)
      yield! world.Scale |> Option.map ScaleKept |> Option.toList
      if not world.Shapes.IsEmpty then
          yield ShapesCarried world.Shapes
      yield! world.Locations.Values |> Seq.map LocationCreated
      // In sheet order: each one made joins the end of the party.
      yield!
          party
          |> List.sortBy (fun character -> world.Party |> List.findIndex ((=) character.Id))
          |> List.map CharacterCreated
      yield! others |> List.map CharacterCreated
      yield! world.Items.Values |> Seq.map ItemCreated
      yield! world.Quests.Values |> Seq.map QuestStarted
      yield! world.Facts |> Map.toList |> List.map FactSet
      yield! world.Lore |> List.map LoreAdded
      yield! world.Promises |> List.map PromiseMade
      yield! world.Judged |> Map.toList |> List.map PlaceJudged
      yield! world.Factions.Values |> Seq.map FactionFounded
      yield! world.Links |> List.map (fun record -> LinkChanged(record, LinkCause.Made))
      yield TimeAdvanced(World.minutes world.Clock)
      yield! world.LastLongRest |> Option.map LongRestEnded |> Option.toList
      yield WeatherSet world.Weather ]

/// The next book after the closed book `title`, or why there is none.
let ofBook (title: string) (pages: Page list) : Result<Sequel, string> =
    result {
        let finished = Evolve.ofPages pages
        do! StoryArc.closed finished |> Result.requireTrue "the book has not closed yet"
        do! mayFollow finished |> Result.requireTrue "nobody in the party is alive to go on"

        let! arc = finished.Arc |> Result.requireSome "the book has no arc"

        let world, secrets = carried title pages

        return
            { World = world
              Setup = making secrets world
              Fallen =
                finished.Party
                |> List.filter (fun id -> not (List.contains id world.Party))
                |> List.map (fun id -> finished.Characters[id].Name)
              Throughline = arc.Throughline
              Ending = arc.Ending }
    }
