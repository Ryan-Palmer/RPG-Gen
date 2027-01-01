/// The state slice: the stable prefix of the Interpreter, Resolver and Narrator prompts (the world, the party, the story so far), and the facts and rolls the Narrator is told.
module RPGGen.Engine.Slice

open System
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core

/// What every writer of prices or prose is told of money (#329, docs/design/gold-only.md). Silver a player offers is
/// good money, at the worth `Rulings` counts it; told that there is none, healers refused it.
let goldOnly =
    "Every sum is in gold, in whole pieces, and the least is 1 gold. Silver or copper coins the player offers are good money: count them as gold, 10 silver or 100 copper to 1 gold, rounded up."

let private clock (GameTime minutes) =
    let day = minutes / 1440 + 1
    let hour = (minutes % 1440) / 60
    let minute = minutes % 60
    $"day {day}, {hour:D2}:{minute:D2}"

let private conditions (character: Character) =
    [ match character.Life with
      | Down -> "DOWN at 0 HP"
      | Dead -> "DEAD"
      | Alive -> ()
      for KeyValue(condition, _) in character.Conditions do
          string condition
      if character.Exhaustion > 0 then
          $"Exhaustion {character.Exhaustion}" ]
    |> function
        | [] -> "none"
        | parts -> String.Join(", ", parts)

/// After a name, so every reader of the slice has the same pronouns (#311); nothing in a log before #311. How to use them is
/// said only to the steps that write prose (`pronounLine`): told so, the Interpreter wrote "she" where a name belongs.
let bracket (pronouns: Pronouns option) =
    pronouns |> Option.map (fun known -> $" ({Pronouns.written known})") |> Option.defaultValue ""

let private live (item: Item) = not (item.Tags.Contains "destroyed")

/// What is in a thing, by name and id.
let private inside (shows: ItemId -> bool) (world: World) (container: Item) =
    world.Items.Values
    |> Seq.filter (fun content -> live content && content.Holder = InContainer container.Id && shows content.Id)
    |> Seq.map (fun content -> $"{content.Name} [{Id.item content.Id}]")
    |> Seq.toList

/// `shows`: which things a line may name (every thing, or the players' view's, #239).
let private itemLine (shows: ItemId -> bool) (world: World) (owner: Character option) (item: Item) =
    let equipped = owner |> Option.exists (fun character -> character.Equipped.Contains item.Id)
    let quantity = if item.Quantity > 1 then $" x{item.Quantity}" else ""

    let kind =
        match item.Kind with
        | Weapon key -> $" (weapon: {key})"
        | Armor key -> $" (armour: {key})"
        | Treasure worth -> $" (worth {Gold.words worth})"
        | Gear -> ""

    let contents =
        match inside shows world item @ Packs.told world item with
        | [] -> ""
        | things -> $"""; contains {String.Join(", ", things)}"""

    let tags = if item.Tags.IsEmpty then "" else $""" <{String.Join(", ", item.Tags)}>"""
    $"""{item.Name} [{Id.item item.Id}]{quantity}{kind}{(if equipped then " equipped" else "")}{tags}{contents}"""

/// What a shut way's line says after what is seen there (#567).
let private noWayThrough =
    "Nobody gets through it on this page, whatever they try, and nothing here tells what would open it."

let private tags (tagSet: Set<string>) = if tagSet.IsEmpty then "" else $""" <{String.Join(", ", tagSet)}>"""

/// How someone given to the arc talks (#331): their own way, whatever a page has made of them since. Nothing for the dead.
let private talk (world: World) (character: Character) =
    StoryArc.given world character.Name
    |> Option.filter (fun _ -> character.Life <> Dead)
    |> Option.bind _.Talk
    |> Option.map (fun words -> $"; how they talk, answering in their own quoted words when spoken to: {words}")
    |> Option.defaultValue ""

let private sheet (shows: ItemId -> bool) (world: World) (character: Character) =
    let classLevel =
        character.Class
        |> Option.bind Srd.tryClass
        |> Option.map (fun classInfo -> $"{classInfo.Name} {character.Level}")
        |> Option.defaultWith (fun () -> if World.isAnimal character then "an animal: it cannot talk" else "NPC")

    let abilities = character.Abilities

    let held =
        World.itemsHeldBy character.Id world
        |> List.filter live
        |> List.map (itemLine shows world (Some character))

    let skills =
        character.SkillProficiencies
        |> Seq.map (fun skill -> $"{skill} +{Sheet.skillBonus character skill}")
        |> fun parts -> String.Join(", ", parts)

    // The dead are only dead (#290): what they had on them when they died (Unconscious, Prone) and their last description
    // read as someone who may still wake.
    let state, now =
        match character.Life with
        | Dead -> "DEAD", "dead."
        | Alive
        | Down -> conditions character, character.Description

    $"""- {character.Name} [{Id.character character.Id}]{bracket character.Pronouns}: {character.Concept}; {classLevel}; HP {character.Hp.Current}/{character.Hp.Max}; AC {character.ArmorClass}; conditions: {state}{tags character.Tags}
  Str {abilities.Str} Dex {abilities.Dex} Con {abilities.Con} Int {abilities.Int} Wis {abilities.Wis} Cha {abilities.Cha}; skilled: {skills}; {Gold.words character.Purse}
  Looks: {character.Visual}. Now: {now}{talk world character}
  Carrying: {(if held.IsEmpty then "nothing" else String.Join("; ", held))}"""

/// `concept`: whether the line shows the person's Concept (never an arc-made person's in the players' view: it is the
/// arc's secret role, #238).
let private npcLine (shows: ItemId -> bool) (concept: bool) (world: World) (character: Character) =
    let held =
        World.itemsHeldBy character.Id world
        |> List.filter (fun item -> live item && shows item.Id)
        |> List.map (fun item ->
            match inside shows world item with
            | [] -> item.Name
            | things -> $"""{item.Name} (in it: {String.Join(", ", things)})""")

    let carrying = if held.IsEmpty then "" else $"""; carrying {String.Join(", ", held)}"""
    let concept = if concept then $"{character.Concept}; " else ""

    // Restrained alone does not say who holds them (docs/design/bound.md).
    let ropes = if World.isBound world character then "; tied up, the party's prisoner" else ""

    $"- {character.Name} [{Id.character character.Id}]{bracket character.Pronouns}: {concept}{character.Attitude}; HP {character.Hp.Current}/{character.Hp.Max}; AC {character.ArmorClass}; conditions: {conditions character}{ropes}{tags character.Tags}{carrying}. {character.Description}{talk world character}"

/// The latest page with a chronicle entry (#29), and the entry.
let latestChronicle (pages: Page list) : (Page * Chronicle) option =
    pages
    |> List.choose (fun page -> page.Chronicle |> Option.map (fun chronicle -> page, chronicle))
    |> List.tryLast

/// The slice's account of the story so far, from the pages before the one being written: its lines, or none before
/// the first page. With no chronicle entry: a blank line, the heading and one line per page with the page's number.
/// With one (#29): the latest entry's whole story, a line for each party member who died on its pages (#290: the
/// chronicler may leave a death out), then one line per page since. The continuity quiz (Eval/Quiz.fs)
/// asks from these same lines, so it measures what a turn would see.
let storySoFar (pages: Page list) : string list =
    let lines (pages: Page list) = [ for page in pages -> $"{page.Number}. {page.Summary}" ]

    match pages, latestChronicle pages with
    | [], _ -> []
    | _, None -> [ ""; "STORY SO FAR (one line per page):"; yield! lines pages ]
    | _, Some(chronicled, chronicle) ->
        let since = pages |> List.filter (fun page -> page.Number > chronicled.Number)
        let died = Deaths.ofPages pages |> List.filter (fun (_, number) -> number <= chronicled.Number)

        [ ""
          $"STORY SO FAR (pages 0 to {chronicled.Number}, in short):"
          chronicle.WholeStory
          for character, number in died do
              $"{character.Name} died on page {number}."
          if not since.IsEmpty then
              ""
              "SINCE THEN (one line per page):"
              yield! lines since ]

/// The deals made at a trader's counter since the last page was written (#328), or nothing: the page before does not tell
/// of them, and nobody may charge for them or hand the goods over again.
let private settled (world: World) (pages: Page list) : string list =
    match Trade.settledSince pages with
    | [] -> []
    | deals ->
        [ ""
          "SINCE THE LAST PAGE, bought and sold (settled: paid and handed over, and the purses and packs above already show it):"
          for trader, line in deals do
              let from = world.Characters.TryFind trader |> Option.map _.Name |> Option.defaultValue "a trader"
              // The ledger speaks to the reader: "You paid 1 gold, and Bram came away with some rope."
              let told = if line.StartsWith "You " then "The party " + line.Substring 4 else line
              $"- With {from}: {told}" ]

/// The slice over `world`, everything in it (`seen` None) or only what the players may see (`seen`, #239).
/// The world with each companion of the arc's own as the players know them: the log keeps the arc's word for them (#582), and a line about a
/// member of the party reads as something that everybody knows.
let private asPartyKnows (world: World) (pages: Page list) : World =
    let asKnown = PlayersView.asKnown world pages

    let arcMade =
        lazy
            (world.Arc
             |> Option.map (_.Cast >> List.choose StoryArc.entityOf >> Set.ofList)
             |> Option.defaultValue Set.empty)

    { world with
        Characters =
            world.Characters
            |> Map.map (fun id character ->
                if
                    List.contains id world.Party
                    && character.Joined.IsSome
                    && (arcMade.Value.Contains(EntityRef.Character id) || Companions.inCast world character)
                then
                    { character with
                        Concept = (asKnown character).Concept }
                else
                    character) }

let private slice (seen: PlayersView.Seen option) (world: World) (pages: Page list) =
    let showsCharacter id = seen |> Option.forall (fun seen -> PlayersView.showsCharacter seen id)

    let showsItem id = seen |> Option.forall (fun seen -> PlayersView.showsItem seen id)

    let showsPlace id = seen |> Option.forall (fun seen -> not (seen.Unknown.Contains id))

    let showsExit (way: Exit) = seen |> Option.forall (fun seen -> PlayersView.showsExit seen world.PartyLocation way)

    // A quest, fact or line of lore that names what the players may not know is left out (#239).
    let tells (written: string) = seen |> Option.forall (fun seen -> not (PlayersView.namesHidden seen written))

    let concept (character: Character) =
        seen |> Option.forall (fun seen -> not (seen.ArcMade.Contains(EntityRef.Character character.Id)))
        // Someone the player picked is who the player says, not the arc's secret (#331).
        || (StoryArc.given world character.Name).IsSome

    let bible = world.Bible
    let here = world.Locations[world.PartyLocation]

    let others =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && showsCharacter character.Id)

    let loose = World.itemsAt here.Id world |> List.filter (fun item -> live item && showsItem item.Id)

    let elsewhere =
        world.Locations.Values
        |> Seq.filter (fun location -> location.Id <> here.Id && showsPlace location.Id)
        |> Seq.toList

    let peopleAt (location: Location) =
        world.Characters.Values
        |> Seq.filter (fun character ->
            character.Location = location.Id && character.Kind = NonPlayer && showsCharacter character.Id)
        |> Seq.map (fun character -> $"{character.Name} [{Id.character character.Id}]")
        |> Seq.toList

    let questLine (quest: Quest) =
        let status =
            match quest.Status with
            | Active -> "active"
            | Completed outcome -> $"completed ({outcome})"
            | Failed outcome -> $"failed ({outcome})"

        let shownNotes = quest.Notes |> List.filter tells
        let notes = if shownNotes.IsEmpty then "" else $""" Notes: {String.Join(" ", shownNotes)}"""
        $"- {quest.Title} [{Id.quest quest.Id}], {status}: {quest.Goal}.{notes}"

    let section title (lines: string list) = if lines.IsEmpty then [] else "" :: title :: lines

    // A written world may leave tone, magic or limits empty: those parts are left out, not sent as bare labels.
    let worldLine =
        [ "Tone", bible.Tone; "Magic", bible.Magic; "Never", bible.Limits ]
        |> List.filter (fun (_, value) -> not (String.IsNullOrWhiteSpace value))
        |> List.map (fun (label, value) -> $" {label}: {value}.")
        |> String.concat ""

    let shutHere = world.Shut |> List.filter _.Has(here.Id)

    // A place on another map (#365) has its land's name, which the players know with it, and where the road there ends.
    let land (location: Location) =
        match World.regionOf location.Id world with
        | Some region when not (region.Places.Contains here.Id) ->
            match CastMade.roadBetween world here.Id location.Id with
            | Some road when road.Gate = location.Id ->
                $", in {region.Name}, {Road.onFoot (Road.lengthOf road.Way)}: whoever goes to {region.Name} comes here first"
            | _ -> $", in {region.Name}"
        | _ -> ""

    [ yield $"WORLD: {bible.Title}. Genre: {bible.Genre}.{worldLine}"
      yield $"TIME: {clock world.Clock}. WEATHER: {world.Weather}."
      yield ""
      yield "PARTY:"
      for id in world.Party -> sheet showsItem world world.Characters[id]
      yield ""
      yield $"HERE: {here.Name} [{Id.location here.Id}]{tags here.Tags}. {here.Description}"
      for way in here.Exits |> List.filter showsExit ->
          let destination = world.Locations.TryFind way.To |> Option.map _.Name |> Option.defaultValue "?"

          let shut =
              shutHere
              |> List.tryFind (fun shut -> shut.Has way.To)
              |> Option.map (fun shut -> $". It is shut: {shut.Seen} {noWayThrough}")
              |> Option.defaultValue ""

          $"  Exit: {way.Label} -> {destination} [{Id.location way.To}]{tags way.Tags}{shut}"
      // One to a place that no page has named (#567): what is seen there, and no name.
      for shut in shutHere do
          if here.Exits |> List.exists (fun way -> shut.Has way.To && not (showsExit way)) then
              yield $"  A way out of here is shut: {shut.Seen} {noWayThrough}"
      if not others.IsEmpty then
          yield "  People and creatures here:"
          for character in others -> "  " + npcLine showsItem (concept character) world character
      if not loose.IsEmpty then
          yield "  Things here:"
          for item in loose -> $"  - {itemLine showsItem world None item}"
      yield!
          section
              "OTHER KNOWN PLACES:"
              [ for location in elsewhere ->
                    let people = peopleAt location
                    let who = if people.IsEmpty then "" else $"""; people: {String.Join(", ", people)}"""
                    let look = if location.Description = "" then "" else $": {location.Description}"
                    $"- {location.Name} [{Id.location location.Id}]{tags location.Tags}{land location}{look}{who}" ]
      yield!
          section
              "QUESTS:"
              [ for quest in world.Quests.Values do
                    if tells $"{quest.Title}. {quest.Goal}" then
                        questLine quest ]
      yield!
          section
              "PROMISES (owed to the party):"
              // What the players were told (#239's view, review 19 Dec): the promiser and the promised item seen, the
              // reason not naming anything hidden.
              [ for promise in Promises.opened world do
                    if showsCharacter promise.From && promise.Item |> Option.forall showsItem && tells promise.For then
                        let what =
                            match promise.Item |> Option.bind world.Items.TryFind with
                            | Some found -> found.Name
                            | None -> Gold.words promise.Amount

                        let promiser =
                            world.Characters.TryFind promise.From
                            |> Option.map _.Name
                            |> Option.defaultValue (Id.character promise.From)

                        $"- {promiser} [{Id.character promise.From}]: {what}, for {promise.For} (promise {Id.promise promise.Id})" ]
      yield!
          section
              "WAITING, as the party told them to:"
              [ for KeyValue(who, place) in world.Waiting do
                    match world.Characters.TryFind who, world.Locations.TryFind place with
                    | Some person, Some at when
                        Escorted.isWaiting world person
                        // A hero goes with the party whatever is said; a companion may stay (#582).
                        && (person.Joined.IsSome || not (List.contains who world.Party))
                        && person.Life <> Dead
                        && showsCharacter who
                        && showsPlace place
                        ->
                        let until =
                            if place = here.Id then
                                "stays here if the party goes on"
                            else
                                "stays there until the party is back"

                        let how = if World.isBound world person then "tied up by the party, " else ""

                        $"- {person.Name} [{Id.character who}] {how}waits at {at.Name} and {until}"
                    | _ -> () ]
      yield!
          section
              "FACTS:"
              [ for KeyValue(key, value) in world.Facts do
                    if tells $"{key} {value}" then
                        $"- {key} = {value}" ]
      yield!
          section
              "LORE:"
              [ for lore in world.Lore do
                    if tells lore then
                        $"- {lore}" ]
      yield! storySoFar pages
      yield! settled world pages ]
    // AppendLine's ending after every line, the last included: the prompts (and cassette keys) stay byte-identical.
    |> List.map (fun line -> line + Environment.NewLine)
    |> String.concat ""

// ---------- A state that fits (#594) ----------

/// The most letters that a request sends, without its agent's rules. The model's window has 12,288 tokens, of which an
/// answer may use 3,000 (`Llm.maxJsonTokens`); the arc writer's rules take 1,900 letters, and its longest call on record came
/// to 3.8 letters a token.
let longestRequest = 32000

/// The most letters of the state in any request. The Resolver's rules and notes come beside it.
let longestState = 23000

/// The newest letters of the story so far that stay whole while its older sentences are thinned out: as many as a chronicler's
/// own entry may have.
let private storyKept = 1600

let private betweenSentences = Regex(@"(?<=[.!?…][""”’']?)\s+")

/// What is dropped of `things`, in order: every other one from the oldest on, then every other one of those left, until only
/// the first is left.
[<TailCall>]
let rec private everyOther (dropped: 'thing list) (things: 'thing list) =
    match things with
    | []
    | [ _ ] -> dropped
    | _ ->
        let kept, gone = things |> List.indexed |> List.partition (fun (index, _) -> index % 2 = 0)

        everyOther (dropped @ List.map snd gone) (List.map snd kept)

/// `account` shorter and shorter, a sentence at a time. Its newest `kept` letters stay whole, and of what is older every
/// stretch keeps something, its beginning most of all: with the oldest sentences dropped first, a story of 400 pages told only
/// its last hundred (docs/design/long-stories.md).
let private thinner (kept: int) (account: string) : string list =
    let sentences = betweenSentences.Split account |> List.ofArray |> List.indexed

    let old =
        sentences
        |> List.rev
        |> List.scan (fun letters (_, sentence) -> letters + sentence.Length + 1) 0
        |> List.tail
        |> List.rev
        |> List.zip sentences
        |> List.filter (fun (_, lettersFromHere) -> lettersFromHere > kept)
        |> List.map (fst >> fst)

    everyOther [] old
    |> List.scan (fun gone index -> Set.add index gone) Set.empty
    |> List.tail
    |> List.map (fun gone ->
        sentences
        |> List.filter (fun (index, _) -> not (gone.Contains index))
        |> List.map snd
        |> String.concat " ")

/// `account` in `limit` letters, thinned (`thinner`) no more than that needs.
let shortAccount (limit: int) (kept: int) (account: string) =
    if account.Length <= limit then
        account
    else
        let shorter = thinner kept account

        shorter
        |> List.tryFind (fun account -> account.Length <= limit)
        |> Option.orElse (List.tryLast shorter)
        |> Option.defaultValue account

let private withAccount (account: string) (pages: Page list) =
    match latestChronicle pages with
    | None -> pages
    | Some(chronicled, chronicle) ->
        pages
        |> List.map (fun page ->
            if page.Number = chronicled.Number then
                { page with
                    Chronicle = Some { chronicle with WholeStory = account } }
            else
                page)

/// The most letters of the account that a request holds beside other things than the state (`within` cuts the state itself).
let longestAccount = 10000

/// The pages with the account of the story so far thinned to `longestAccount` letters, for a request that is not cut as a state is. Only
/// a story from before #582 has a longer one.
let withShortAccount (pages: Page list) =
    match latestChronicle pages with
    | Some(_, chronicle) when chronicle.WholeStory.Length > longestAccount ->
        withAccount (shortAccount longestAccount storyKept chronicle.WholeStory) pages
    | _ -> pages

/// The story so far without its oldest sentence, and always with its last. With no chronicle entry: without its oldest page.
let private withoutOldestSentence (pages: Page list) =
    match latestChronicle pages with
    | None when pages.Length > 8 -> Some(List.tail pages)
    | None -> None
    | Some(_, chronicle) ->
        match betweenSentences.Split(chronicle.WholeStory, 2) with
        | [| _; newer |] -> Some(withAccount newer pages)
        | _ -> None

/// What each page's events say of `choose`'s things, as the last page that has each.
let private lastPagesIn (eventsOf: Page -> Event list) (choose: Event -> 'thing option) (pages: Page list) =
    Map
        [ for page in pages do
              for thing in eventsOf page |> List.choose choose do
                  thing, page.Number ]

let private lastPages choose = lastPagesIn _.Events choose

/// What a cut chooses by, read once: a long state takes hundreds of cuts. The page of the latest of each thing, and the
/// story so far, shorter and shorter (`thinner`).
type private LastPages =
    { Accounts: string list
      Ended: Map<QuestId, int>
      Made: Map<LocationId, int>
      Visited: Map<LocationId, int>
      Set: Map<string, int> }

let private lastPagesOf (pages: Page list) =
    { Accounts =
        latestChronicle pages
        |> Option.map (fun (_, chronicle) -> thinner storyKept chronicle.WholeStory)
        |> Option.defaultValue []
      Ended =
        pages
        |> lastPages (function
            | QuestEnded(quest, _) -> Some quest
            | _ -> None)
      Made =
        pages
        |> lastPages (function
            | LocationCreated place -> Some place.Id
            | _ -> None)
      Visited =
        pages
        |> lastPagesIn Evolve.toldEvents (function
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)
      Set =
        pages
        |> lastPages (function
            | FactSet(key, _) -> Some key
            | _ -> None) }

/// The world without the notes of the quest that ended longest ago. How it ended stays.
let private withoutEndedNotes (last: LastPages) (world: World) =
    world.Quests.Values
    |> Seq.filter (fun quest -> not (quest.Status.IsActive || quest.Notes.IsEmpty))
    |> Seq.sortBy (fun quest -> last.Ended.TryFind quest.Id |> Option.defaultValue -1)
    |> Seq.tryHead
    |> Option.map (fun quest ->
        { world with
            Quests = world.Quests.Add(quest.Id, { quest with Notes = [] }) })

/// The world without the look of one place that the party is not at: the one it left or first heard of longest ago. Last
/// come a place that the plan still needs and one next door to here. Its name, its id and its people stay. `isLeft`: only of
/// those it has been to and is not next door to.
let private plainerPlace (isLeft: bool) (last: LastPages) (world: World) =
    let planned =
        set
            [ for arc in Option.toList world.Arc do
                  for entry in arc.Cast do
                      match entry.Bound with
                      | Some(Location place, _) -> place
                      | _ -> () ]

    let nextDoor = world.Locations[world.PartyLocation].Exits |> List.map _.To |> set

    let need (place: Location) =
        match last.Visited.TryFind place.Id with
        | _ when nextDoor.Contains place.Id -> 2, 0
        | Some page -> 0, page
        | None when planned.Contains place.Id -> 1, 0
        | None -> 0, last.Made.TryFind place.Id |> Option.defaultValue 0

    world.Locations.Values
    |> Seq.filter (fun place ->
        place.Id <> world.PartyLocation
        && place.Description <> ""
        && (not isLeft || last.Visited.ContainsKey place.Id && not (nextDoor.Contains place.Id)))
    |> Seq.sortBy need
    |> Seq.tryHead
    |> Option.map (fun place ->
        { world with
            Locations = world.Locations.Add(place.Id, { place with Description = "" }) })

let private withoutOldestLore (world: World) =
    match world.Lore with
    | [] -> None
    | _ :: newer -> Some { world with Lore = newer }

/// The world without the oldest line of what earlier books told, while those hold more than `longestAccount` letters: else they
/// would push out this book's own story.
let private withoutOldestTale (world: World) =
    let tale = world.Lore |> List.filter Sequel.isTale

    if List.sumBy String.length tale <= longestAccount then
        None
    else
        world.Lore
        |> List.tryFindIndex Sequel.isTale
        |> Option.map (fun index ->
            { world with
                Lore = List.removeAt index world.Lore })

/// The world without the fact that was set longest ago.
let private withoutOldestFact (last: LastPages) (world: World) =
    world.Facts.Keys
    |> Seq.sortBy (fun key -> last.Set.TryFind key |> Option.defaultValue -1)
    |> Seq.tryHead
    |> Option.map (fun key ->
        { world with
            Facts = world.Facts.Remove key })

/// The letters of the facts that stay while anything else can still give. Without this bound a story of 400 pages with a new fact
/// every second or third page sent 126 facts, no lore and two pages of its story (docs/design/long-stories.md).
let private factsKept = 8000

/// The same, while the facts hold more than `factsKept` letters.
let private withoutOldestOfManyFacts (last: LastPages) (world: World) =
    let letters = world.Facts |> Seq.sumBy (fun fact -> fact.Key.Length + fact.Value.Length)

    if letters <= factsKept then None else withoutOldestFact last world

/// The world and the pages without the line that is oldest and least needed: the notes of finished quests, the looks of places
/// left behind, most of what earlier books told, most of many facts, every other sentence of the old story, the looks of the other places, old lore, more of the old story, old facts. None when nothing is left to give: the
/// party, who and what is here, quests, promises, every name and every id always stay.
let private shorter (last: LastPages) (world: World, pages: Page list) =
    let ofStory = Option.map (fun pages -> world, pages)

    let thinnerStory () =
        match latestChronicle pages with
        | None -> withoutOldestSentence pages
        | Some(_, chronicle) ->
            last.Accounts
            |> List.tryFind (fun account -> account.Length < chronicle.WholeStory.Length)
            |> Option.map (fun account -> withAccount account pages)

    let ofWorld = Option.map (fun world -> world, pages)

    withoutEndedNotes last world
    |> ofWorld
    |> Option.orElseWith (fun () -> plainerPlace true last world |> ofWorld)
    |> Option.orElseWith (fun () -> withoutOldestTale world |> ofWorld)
    |> Option.orElseWith (fun () -> withoutOldestOfManyFacts last world |> ofWorld)
    |> Option.orElseWith (thinnerStory >> ofStory)
    |> Option.orElseWith (fun () -> plainerPlace false last world |> ofWorld)
    |> Option.orElseWith (fun () -> withoutOldestLore world |> ofWorld)
    |> Option.orElseWith (fun () -> withoutOldestSentence pages |> ofStory)
    |> Option.orElseWith (fun () -> withoutOldestFact last world |> ofWorld)

/// `render` over the world and the pages, in `room` letters: the whole when it fits, else with as few lines taken out
/// (`shorter`) as will do.
let private within (room: int) (render: World -> Page list -> string) (world: World) (pages: Page list) : string =
    let whole = render world pages

    if whole.Length <= room then
        whole
    else
        let cuts =
            (world, pages)
            |> List.unfold (shorter (lastPagesOf pages) >> Option.map (fun cut -> cut, cut))
            |> Array.ofList

        // Each cut is shorter than the one before it, so the first that fits is found by halves.
        let rec firstFit low high =
            if low >= high then
                low
            else
                let middle = (low + high) / 2

                if (cuts[middle] ||> render).Length <= room then firstFit low middle else firstFit (middle + 1) high

        if cuts.Length = 0 then whole else cuts[firstFit 0 (cuts.Length - 1)] ||> render

/// The state slice: everything the models may rely on, with ids in [brackets], ending with the story so far
/// (storySoFar) over `pages`, the pages before the one being written.
let stateSlice (world: World) (pages: Page list) = slice None world pages

/// The slice for whoever plans the story, with what is asked after it: the state slice, cut to the room that `asked` leaves (#594), without the name of a known land (#516). Told the name, the
/// planner wrote the land's published story, its people by name (docs/design/known-lands.md, section 10).
let planState (world: World) (pages: Page list) (asked: string) =
    let world =
        if World.isKnownLand world then
            { world with
                Bible.Title = "an old land" }
        else
            world

    let state = within (min longestState (longestRequest - asked.Length)) stateSlice world pages
    $"{state.TrimEnd()}\n{asked}"

/// The Narrator's slice (#239): the state slice as the players may see it (`PlayersView.seen`, over the world the page is
/// told in): no one and nothing hidden, no way that is hidden, no place they do not know (nor who is there), and no
/// arc-made person's Concept, which is the arc's secret role (but for those given to the arc, #331).
let playersSlice (seen: PlayersView.Seen) (pages: Page list) = slice (Some seen) (asPartyKnows seen.World pages) pages

/// The players' slice as a request sends it, cut to `longestState` (#594).
let playersState (seen: PlayersView.Seen) (pages: Page list) =
    within longestState (slice (Some seen)) (asPartyKnows seen.World pages) pages

/// After the slice of the steps that write prose (#311): whom to call he, she or they, the party first, then who is here and
/// `shown`. No brackets: told that pronouns come "in brackets after a name", the Narrator wrote the ids that stand there
/// ("Kaelen [kaelen] froze"). Nothing in a log before #311.
let private pronounLine (shown: Character -> bool) (world: World) =
    let party = world.Party |> List.map (fun id -> world.Characters[id])

    let others =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && shown character)
        |> List.except party

    let words (character: Character) =
        character.Pronouns
        |> Option.map (fun known ->
            let forms =
                match known with
                | Pronouns.She -> "she, her"
                | Pronouns.He -> "he, him, his"
                | Pronouns.They when List.contains character.Id world.Party -> "they, them, their, one person"
                | Pronouns.They -> "they, them, their"
                | Pronouns.It -> "it, its"

            $"{character.Name}: {forms}.")

    match party @ others |> List.choose words with
    | [] -> ""
    | lines -> "\nPRONOUNS, always: " + String.concat " " lines + "\n"

/// The last page's words (#393), after its one line in the story so far, so what they told stays true. A page that names
/// what `tells` refuses is left out whole.
let private lastPage (tells: string -> bool) (pages: Page list) =
    match List.tryLast pages |> Option.map (fun page -> page.Number, PlayersView.ownWords page) with
    | Some(number, words) when not (String.IsNullOrWhiteSpace words) && tells words ->
        $"What happened on page {number}, just before this one: {words.Trim()}\n"
    | _ -> ""

/// The Resolver's state: the slice, the last page, then its people's pronouns. A fight's round page (`round`) goes without
/// the last page: shown it, the Narrator wrote 3 of 32 round pages out again almost whole (#393).
let resolversState (round: bool) (world: World) (pages: Page list) =
    within longestState stateSlice world pages
    + (if round then "" else lastPage (fun _ -> true) pages)
    + pronounLine (fun _ -> true) world

/// The Narrator's: the players' slice, the last page unless it names what the players may not know (never on a round
/// page), then the pronouns of the people it shows.
let narratorsState (round: bool) (seen: PlayersView.Seen) (pages: Page list) =
    playersState seen pages
    + (if round then "" else lastPage (PlayersView.namesHidden seen >> not) pages)
    + pronounLine (fun character -> PlayersView.showsCharacter seen character.Id) seen.World

let name (world: World) id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private d20 (roll: D20) =
    let faces =
        match roll.Faces with
        | [ one ] -> string one
        | many -> $"""{String.Join(" and ", many)} ({roll.Advantage}, kept {roll.Kept})"""

    let modifier = if roll.Modifier >= 0 then $"+ {roll.Modifier}" else $"- {-roll.Modifier}"
    $"rolled {faces} {modifier} = {roll.Total}"

/// One dice result, plainly, for the Resolver.
let rollLine (world: World) (result: RollResult) =
    match result with
    | Checked(who, kind, dc, roll, ok) ->
        let what =
            match kind with
            | SkillCheck skill -> $"{skill} check"
            | AbilityCheck ability -> $"{ability} check"
            | SavingThrow ability -> $"{ability} saving throw"

        $"""{name world who}: {what} against DC {dc}: {d20 roll}: {(if ok then "SUCCESS" else "FAILURE")}"""
    | Contested(who, roll, opponent, opposing, wins) ->
        $"{name world who} {d20 roll} against {name world opponent} {d20 opposing}: {(if wins then name world who else name world opponent)} WINS"
    | Attacked(who, target, weapon, roll, ac, hit, critical, damage) ->
        let outcome =
            if critical then $"CRITICAL HIT for {damage} damage"
            elif hit then $"HIT for {damage} damage"
            else "MISS"

        $"{name world who} attacks {name world target} with {weapon}: {d20 roll} against AC {ac}: {outcome}"
    | Unrolled who -> $"{name world who}: no roll needed"
    | Helped(who, whom, ok) ->
        $"""{name world who}: helps {name world whom} with that check: {(if ok then "SUCCESS" else "FAILURE")}"""
    | Refused(who, why) -> $"{name world who}: cannot do this ({why})"
    | Initiative(who, roll, total) ->
        $"""{String.Join(", ", who |> List.map (name world))}: initiative {d20 roll}: {total}"""
    | DeathSave(who, roll, tally) ->
        $"{name world who}: death saving throw {d20 roll}: {tally.Successes} successes, {tally.Failures} failures"
    | Skipped(who, why) -> $"{name world who}: loses the turn ({why})"
    | Closed(who, toward, zone) ->
        $"{name world who} spends the turn closing on {name world toward} (now {Zone.words zone})"

/// The dice results, plainly, for the Resolver.
let rolls (world: World) (results: RollResult list) =
    results
    |> List.map (fun result -> "- " + rollLine world result)
    |> fun lines -> String.Join("\n", lines)

/// `rolls` as the players read them while the page is written: a blow that the last foe did not wait for is held back, not
/// a turn lost (docs/design/honest-noes.md). The page's own badges say the same (`StoryView`).
let rollsShown (world: World) (results: RollResult list) =
    (rolls world results).Replace(": loses the turn (no foe left standing)", ": holds back (no foe left standing)")

/// Events rendered as plain facts. `own`: other words for an event than the usual ones; an empty list leaves it out.
let private factsWith (own: Event -> string list option) (before: World) (after: World) (events: Event list) =
    let characterName id = name after id
    let locationName id = after.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)
    let itemName id = after.Items.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.item id)

    let holder =
        function
        | InLocation location -> $"left at {locationName location}"
        | HeldBy character -> $"now with {characterName character}"
        | InContainer container -> $"put inside {itemName container}"

    let isFight = before.Combat.IsSome || events |> List.exists _.IsFightBegan

    let letGo id =
        match before.Items.TryFind id with
        | Some { Kind = Weapon _; Holder = HeldBy who } -> List.contains who before.Party
        // Thrown on the page before, back in hand and thrown again.
        | Some _ -> before.Lying.ContainsKey id
        | _ -> false

    // What a companion who leaves takes besides their own, so that the player may ask for it (#604).
    let taken who =
        let own = before.Characters.TryFind who |> Option.bind _.Brought

        match
            World.itemsHeldBy who after
            |> List.filter (fun item ->
                own |> Option.exists (_.Contains(item.Id) >> not)
                && not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden"))
        with
        | [] -> ""
        | things -> $""", and takes away {things |> List.map _.Name |> String.concat ", "}"""

    // A pool's use spent on this page (#197): its count went down from the page's start. A rest's refill raises it.
    let spent who pool current =
        before.Characters.TryFind who
        |> Option.bind _.Resources.TryFind(pool)
        |> Option.exists (fun resource -> resource.Current > current)

    // Each event beside the one after it: a Second Wind's own spend is followed by its heal (`UseFeature.useFeature`).
    let withNext =
        match events with
        | [] -> []
        | _ :: rest -> List.zip events ((rest |> List.map Some) @ [ None ])

    // The sleep of a long rest that ends at 06:00 (#338): the page says that it is morning, never the hours.
    let untilMorning =
        events
        |> List.tryFindIndex _.IsLongRestEnded
        |> Option.map (fun ended -> List.take ended events)
        |> Option.filter (fun rest -> World.minutes (Evolve.fold before rest).Clock % 1440 = 6 * 60)
        |> Option.bind (List.tryFindIndexBack _.IsTimeAdvanced)

    // A pile that was divided (#582): its number is set, and what stays is made right after, where the pile was. A sale over the
    // counter makes what goes.
    let stays =
        events
        |> List.pairwise
        |> List.choose (function
            | QuantitySet(id, _), ItemCreated rest when
                itemName id = rest.Name
                && before.Items.TryFind id |> Option.forall (fun pile -> pile.Holder = rest.Holder)
                ->
                Some(id, rest.Id)
            | _ -> None)

    let isPiece id = stays |> List.exists (fst >> (=) id)
    let isRest id = stays |> List.exists (snd >> (=) id)

    // Several levels at once are told once, by the last.
    let levels =
        events
        |> List.choose (function
            | LevelGained(who, level, _) -> Some(who, level)
            | _ -> None)
        |> Map.ofList

    /// Who stays behind at each event, and who is with the party again after it (#582).
    let companyAt =
        let worlds = events |> List.scan Evolve.evolve before |> List.pairwise

        let changed (these: World) (those: World) what =
            these.Party
            |> List.filter (fun id ->
                not (List.contains id those.Party)
                && these.Characters[id].Joined.IsSome
                && those.Characters |> Map.tryFind id |> Option.exists _.Joined.IsSome)
            |> List.map (fun id -> $"; {characterName id} {what}")
            |> String.concat ""

        fun index ->
            let was, now = worlds[index]

            changed was now "stays behind, waiting as the party asked, and is not with them"
            + changed now was Escorted.isBack

    let growth who =
        match before.Characters.TryFind who, after.Characters.TryFind who with
        | Some was, Some now -> Powers.growth was now |> String.concat "; "
        | _ -> ""

    let itemName id = if isPiece id then $"{after.Items[id].Quantity} of the {itemName id}" else itemName id

    [ for index, (change, next) in List.indexed withNext do
          match change with
          | _ when (own change).IsSome ->
              for line in own change |> Option.defaultValue [] do
                  line
          | CharacterCreated character -> $"{character.Name} appears: {character.Description}"
          | ItemCreated rest when isRest rest.Id ->
              // Some of it, or all, may have gone to somebody else after.
              match rest.Holder with
              | HeldBy who when after.Items[rest.Id].Holder = rest.Holder ->
                  $"{characterName who} keeps {after.Items[rest.Id].Quantity} of the {rest.Name}"
              | _ -> ()
          | Equipped(_, item) when isRest item -> ()
          | ItemCreated item -> $"there is {item.Name}: {item.Description}"
          | LocationCreated location -> $"a place: {location.Name}, {location.Description}"
          | ExitAdded(from, way) -> $"from {locationName from}, {way.Label} leads to {locationName way.To}"
          | CharacterMoved(who, _) when Prisoners.hasGone events who -> ()
          | CharacterMoved(who, toward) -> $"{characterName who} goes to {locationName toward}{companyAt index}"
          | PartyMoved(toward, _) -> $"the party goes to {locationName toward}{companyAt index}"
          | CompanionJoined joined -> $"{joined.Name} joins the party and goes with them from now on"
          | CompanionLeft(who, Hostile, _) ->
              $"{characterName who} turns on the party and is no longer one of them{taken who}"
          | CompanionLeft(who, _, _) ->
              $"{characterName who} parts from the party and no longer goes with them{taken who}"
          | JoinRefused(who, _) -> $"{characterName who} will not join the party"
          // Thrown or laid down in a fight (#535): "left at" would leave it behind.
          | ItemTransferred(item, InLocation _) when (isFight || List.contains (WeaponThrown item) events) && letGo item ->
              $"{itemName item}: now on the ground here, out of their hand"
          | ItemTransferred(item, toward) -> $"{itemName item}: {holder toward}"
          | ItemDestroyed(_, why) when List.contains why [ Promises.paidOut; Lookup.joined; FoundCoin.takenOut ] -> ()
          | ItemDestroyed(item, why) -> $"{itemName item} is destroyed ({why})"
          | QuantitySet(item, _) when
              isPiece item
              || next
                 |> Option.exists (function
                     | ItemDestroyed(_, why) -> why = Lookup.joined
                     | _ -> false)
              ->
              ()
          | PackUsed(pack, thing, count) -> Packs.toldUse "used up" after pack thing count
          | PackTaken(pack, thing, count) -> Packs.toldUse "taken out" after pack thing count
          | QuantitySet(item, count) -> $"{itemName item}: one is used up, {count} left"
          | Damaged(who, 0, _, why, _) -> $"{characterName who} is not hurt by {why}"
          | Damaged(who, amount, damageType, why, hp) ->
              let state =
                  if hp.Current = 0 then "and falls"
                  elif hp.Current * 2 < hp.Max then "and is badly hurt"
                  else "and is hurt"

              // A reason with a clause of its own ("a blade, which should have felled it") is closed before the state.
              let pause = if why.Contains ',' then "," else ""
              $"{characterName who} takes {damageType} damage from {why}{pause} {state}"
          | Healed(who, 0, _) -> $"{characterName who} is already unhurt, and nothing heals"
          | Healed(who, _, _) -> $"{characterName who} recovers some strength"
          | LifeChanged(who, Down) -> $"{characterName who} is down, unconscious"
          | LifeChanged(who, Dead) -> $"{characterName who} dies"
          | LifeChanged(who, Alive) -> $"{characterName who} is conscious again"
          | ConditionAdded(who, condition, _) -> $"{characterName who} is now {condition}"
          | ConditionRemoved(who, condition) -> $"{characterName who} is no longer {condition}"
          | ExhaustionSet(who, level) -> $"{characterName who} is exhausted (level {level})"
          | AttitudeChanged(who, attitude) -> $"{characterName who} is now {attitude} toward the party"
          | FactSet(key, value) -> $"{key}: {value}"
          | LoreAdded text -> text
          | QuestStarted quest -> $"a new purpose: {quest.Title} ({quest.Goal})"
          | QuestNoted(quest, note) -> note
          | QuestEnded(quest, Completed outcome) -> $"{after.Quests[quest].Title} is done: {outcome}"
          | QuestEnded(quest, Failed outcome) -> $"{after.Quests[quest].Title} has failed: {outcome}"
          | TimeAdvanced _ when untilMorning = Some index -> "the party sleeps until morning"
          | TimeAdvanced minutes when minutes >= 120 -> $"{minutes / 60} hours pass"
          | TimeAdvanced minutes when minutes >= 60 -> "1 hour passes"
          | NightTold _ ->
              match Night.told after [ change ] |> Option.map _.Moment with
              | Some InTheNight -> "the party's sleep is broken in the dark, and it is still night"
              | _ -> "the party has slept, and wakes"
          | CampRaided _ -> "the party's sleep is broken in the dark, and it is still night"
          | WeatherSet weather -> $"the weather turns: {weather}"
          | LevelGained(who, level, _) when levels[who] <> level -> ()
          | LevelGained(who, level, _) ->
              match growth who with
              | "" -> $"{characterName who} grows stronger (level {level})"
              | brought -> $"{characterName who} grows stronger (level {level}): {brought}"
          // Given to an older story's hero, with no new level (#600).
          | AbilitiesImproved(who, _, _, _) when not (levels.ContainsKey who) ->
              match growth who with
              | "" -> ()
              | brought -> $"{characterName who} has grown: {brought}"
          | Equipped(who, item) -> $"{characterName who} readies {itemName item}"
          // Somebody made on this page may have their thing from the start (#467): told only when they fight at once.
          | TookUp(who, _) when
              not (before.Characters.ContainsKey who)
              && not (after.Combat |> Option.exists (_.Order >> List.exists (fun fighter -> fighter.Id = who)))
              ->
              ()
          | TookUp(who, OwnThing.Thing item) -> $"{characterName who} fights with {itemName item}"
          | TookUp(who, OwnThing.BareHands) -> $"{characterName who} fights with bare hands"
          | GoldChanged(who, gold) when gold > 0 -> $"{characterName who} gains {Gold.words gold}"
          // Taken from a body (`FoundCoin`): the page tells who has it.
          | GoldChanged(who, _) when after.Characters.TryFind who |> Option.exists (fun person -> person.Life = Dead) ->
              ()
          | GoldChanged(who, gold) -> $"{characterName who} pays {Gold.words -gold}"
          | DescriptionUpdated(_, text) -> text
          // Combat (#95); nothing emits these yet. Timers show as ConditionAdded/Removed.
          | FightBegan combat ->
              $"""a fight begins: {String.Join(", ", combat.Order |> List.map (fun combatant -> characterName combatant.Id))}"""
          | RoundBegan round -> $"round {round} of the fight"
          | CombatantJoined combatant -> $"{characterName combatant.Id} joins the fight"
          | CombatantLeft(who, LeftHow.Fled) -> $"{characterName who} flees the fight"
          | CombatantLeft(who, LeftHow.Yielded) -> $"{characterName who} yields"
          | CombatantLeft(who, LeftHow.Paid) -> $"{characterName who} fights no more: the gold is paid"
          | RansomAsked(by, gold) ->
              $"{characterName by} asks the party for {Gold.words gold}, and will leave once it is paid"
          | RansomPaid(robber, _, shares) ->
              for payer, gold in shares do
                  $"{characterName payer} pays {characterName robber} {Gold.words gold}"
          | RansomReturned(robber, shares) ->
              for owner, gold in shares do
                  $"{characterName owner} takes back the {Gold.words gold} that was paid to {characterName robber}"
          | ZoneChanged(who, zone) -> $"{characterName who} is now {Zone.words zone}"
          | EdgeWon edge ->
              match edge.Kind with
              | EdgeKind.Open ->
                  $"{characterName edge.On} is open to the party's blows, thanks to {characterName edge.By}"
              | EdgeKind.Hindered -> $"{characterName edge.On} is hampered by {characterName edge.By} and strikes badly"
              | EdgeKind.Unbalanced ->
                  $"{characterName edge.On} is thrown off by {characterName edge.By}: its next blow goes badly"
              | EdgeKind.Hidden -> $"{characterName edge.On} is out of the foes' sight"
              | EdgeKind.Steeled -> $"{characterName edge.On} refuses to give up"
          | DeathSaveRolled(who, tally) when tally.Successes >= 3 -> $"{characterName who} is stable"
          | DeathSaveRolled(who, tally) ->
              $"{characterName who} clings to life ({tally.Successes} successes, {tally.Failures} failures)"
          // Gentle's mercy (#402), with no hit points for the page to repeat.
          | HeroSpared who -> $"{characterName who} is all but felled, and is still in the fight"
          | FightEnded FightEnd.Won -> "the fight is won"
          | FightEnded FightEnd.Fled -> "the party escapes the fight"
          | FightEnded FightEnd.Surrendered -> "the party surrenders"
          | FightEnded FightEnd.PartyFell -> "the whole party has fallen"
          | FightEnded FightEnd.BoughtOff -> "the fight is over: the robbers have their gold"
          | FightEnded FightEnd.Routed -> "the foes break off and are gone; the fight is over, but they live"
          // Class features in effect (#27). A Dodge's end is not news.
          | FeatureStarted(who, held) ->
              match held.Feature with
              | Raging -> $"{characterName who} is in a battle rage"
              | Inspired(_, from) -> $"{characterName who} is inspired by {characterName from}"
              | Dodging -> $"{characterName who} is on guard, hard to hit"
              | InnateSorcery -> $"{characterName who}'s magic flares"
              | HalvedBlow -> $"{characterName who} sees the blow coming and rolls with it: it does half its harm"
              | TurnedBlow -> $"{characterName who} turns the blow aside with bare hands, and most of its force is gone"
              | Reckless -> $"{characterName who} strikes with no thought of defence, and is open to blows"
              | Turned -> $"{characterName who} is turned: it shrinks away and does nothing until it is hurt"
              | Spelled(spell, by) ->
                  let name = Spells.tryFind spell |> Option.map _.Name |> Option.defaultValue spell
                  $"{characterName who} is under {characterName by}'s {name}"
              | Stunning foe -> $"{characterName who}'s blow leaves {characterName foe} stunned"
          | FeatureEnded(who, Spelled("sanctuary", _), _) -> $"the ward on {characterName who} is gone"
          | FeatureEnded(who, Raging, why) -> $"{characterName who}'s rage ends ({why})"
          | FeatureEnded(who, Inspired _, "spent on a failed roll") ->
              $"{characterName who} draws on the inspiration and it is spent"
          | FeatureEnded(who, Inspired _, _) -> $"{characterName who}'s inspiration fades"
          // Tactical Mind (#197): a Second Wind use spent with no heal after it turned a failed check or contest.
          | ResourceSet(who, pool, current) when
              pool = Features.Pools.secondWind
              && spent who pool current
              && not (
                  match next with
                  | Some(Healed(healed, _, _)) -> healed = who
                  | _ -> false
              )
              ->
              $"{characterName who}'s quick thinking turns the attempt"
          // A breath to come (#443). It is held, so that the page does not tell the breath itself a round early.
          | ResourceGranted(who, Srd.BreathSign, _) -> $"{characterName who} draws in a long, deep breath and holds it"
          // Uncanny Metabolism (#197): its use refills Focus; its heal, if any, is a Healed line of its own.
          | ResourceSet(who, pool, current) when pool = Features.Pools.uncannyMetabolism && spent who pool current ->
              $"{characterName who}'s breath steadies and focus returns"
          | ResourceSet(who, pool, current) when pool = Features.Pools.actionSurge && spent who pool current ->
              $"{characterName who} finds the strength to act twice in the same moment"
          | _ -> () ]
    // A repeated fact is told where it last came true: knocked down, up again, down again ends on "is now Prone" (#346).
    |> List.rev
    |> List.distinct
    |> List.rev

/// Events rendered as plain facts (for the Resolver after mechanics, and for the Narrator).
let facts (before: World) (after: World) (events: Event list) = factsWith (fun _ -> None) before after events

/// Whether the Narrator may be told an event (#239): not one about a person or thing the players may not see, nor one
/// that names a place they do not know (`PlayersView.seen`).
let private shownEvent (seen: PlayersView.Seen) (event: Event) =
    let person = PlayersView.showsCharacter seen
    let thing = PlayersView.showsItem seen
    let place id = not (seen.Unknown.Contains id)
    let tells (written: string) = not (PlayersView.namesHidden seen written)

    let holder =
        function
        | InLocation location -> place location
        | HeldBy character -> person character
        | InContainer container -> thing container

    match event with
    | CharacterCreated character
    | CompanionJoined character -> person character.Id
    | ItemCreated item -> thing item.Id
    | LocationCreated location -> place location.Id
    | ExitAdded(from, way) -> place from && PlayersView.showsExit seen from way
    | CharacterMoved(who, toward) -> person who && place toward
    | ItemTransferred(item, toward) -> thing item && holder toward
    | ItemDestroyed(item, _)
    | PackUsed(item, _, _)
    | PackTaken(item, _, _)
    | QuantitySet(item, _) -> thing item
    | DescriptionUpdated(EntityRef.Character id, _) -> person id
    | DescriptionUpdated(EntityRef.Item id, _) -> thing id
    | DescriptionUpdated(EntityRef.Location id, _) -> place id
    | Damaged(who, _, _, _, _)
    | Healed(who, _, _)
    | LifeChanged(who, _)
    | ConditionAdded(who, _, _)
    | ConditionRemoved(who, _)
    | ExhaustionSet(who, _)
    | AttitudeChanged(who, _)
    | LevelGained(who, _, _)
    | AbilitiesImproved(who, _, _, _)
    | Equipped(who, _)
    | TookUp(who, _)
    | GoldChanged(who, _)
    | CombatantLeft(who, _)
    | RansomAsked(who, _)
    | RansomPaid(who, _, _)
    | RansomReturned(who, _)
    | CompanionLeft(who, _, _)
    | JoinRefused(who, _)
    | ZoneChanged(who, _)
    | DeathSaveRolled(who, _)
    | HeroSpared who
    | FeatureStarted(who, _)
    | FeatureEnded(who, _, _)
    | ResourceSet(who, _, _)
    | ResourceGranted(who, _, _) -> person who
    | CombatantJoined combatant -> person combatant.Id
    | EdgeWon edge -> person edge.On && person edge.By
    | FactSet(key, value) -> tells $"{key} {value}"
    | LoreAdded text -> tells text
    | QuestStarted quest -> tells $"{quest.Title}. {quest.Goal}"
    | QuestNoted(_, note) -> tells note
    | QuestEnded(_, Completed outcome)
    | QuestEnded(_, Failed outcome) -> tells outcome
    | _ -> true

/// The facts the Narrator is told (#239): `facts` over the events it may be told (`shownEvent`).
let playersFacts (seen: PlayersView.Seen) (before: World) (after: World) (events: Event list) =
    facts before after (events |> List.filter (shownEvent seen))

/// What the usual words of a fact leave out (#582, docs/design/told-facts.md): that a hero has lost the thing, who has a
/// thing made on this page, and that nothing is left to heal. A thing that ends the page where it began is no news.
let private settledWords (seen: PlayersView.Seen) (before: World) (after: World) (thrown: ItemId list) (event: Event) =
    let person id =
        if PlayersView.showsCharacter seen id then
            World.tryCharacter id after |> Option.map _.Name
        else
            None

    let thing id = after.Items.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.item id)

    let holderOf (world: World) id = world.Items.TryFind id |> Option.map _.Holder

    match event with
    | ItemTransferred(id, _) when not (List.contains id thrown) && (holderOf before id).IsSome ->
        match holderOf before id, holderOf after id with
        | was, now when was = now -> Some []
        | Some(HeldBy giver), Some(HeldBy taker) when
            List.contains giver before.Party && event = ItemTransferred(id, HeldBy taker)
            ->
            match person giver, person taker with
            | Some giver, Some taker -> Some [ $"{thing id}: no longer with {giver}, now with {taker}" ]
            | _ -> None
        | _ -> None
    | ItemCreated item ->
        match holderOf after item.Id with
        | Some(HeldBy holder) ->
            person holder
            |> Option.map (fun holder ->
                let look = if item.Description = "" then "" else $": {item.Description.TrimEnd '.'}"
                [ $"there is {item.Name}{look}; {holder} has it" ])
        | _ -> None
    // By how the page leaves them: a cure in two parts is one line, and a wound after a full cure is not hidden by it.
    | Healed(who, amount, _) when
        amount > 0
        && World.tryCharacter who after |> Option.exists (fun healed -> healed.Hp.Current = healed.Hp.Max)
        ->
        person who |> Option.map (fun healed -> [ $"{healed} is wholly healed: no wound is left" ])
    | _ -> None

/// The Narrator's facts on a page outside a fight: `playersFacts` with `settledWords`.
let settledFacts (seen: PlayersView.Seen) (before: World) (after: World) (events: Event list) =
    let thrown =
        events
        |> List.choose (function
            | WeaponThrown item -> Some item
            | _ -> None)

    events
    |> List.filter (shownEvent seen)
    |> factsWith (settledWords seen before after thrown) before after
