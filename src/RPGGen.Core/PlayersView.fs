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
/// On a sequel's page 0 also what the earlier book's arc made and no page named (#223, `SecretsCarried`).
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

            let carried =
                page.Events
                |> List.collect (fun event ->
                    match event with
                    | SecretsCarried entities -> entities
                    | _ -> [])
                |> Set.ofList

            (page.Events |> List.choose created |> List.filter (fst >> carried.Contains))
            @ (afterDraft |> List.choose created |> List.filter (fun (entity, _) -> bound.Contains entity))

    opening @ (page.Arced |> Option.defaultValue [] |> List.choose created)

let private arcMade (pages: Page list) = pages |> List.collect arcMadeOn

/// `world` with the Concept of everyone the arc made, which is the arc's secret role, replaced by their public look: for
/// a reader that asks who someone is and must not learn the role (the Interpreter's questions, the pictures, #258).
let roleless (pages: Page list) (world: World) : World =
    let made = arcMade pages |> List.map fst |> Set.ofList

    { world with
        Characters =
            world.Characters
            |> Map.map (fun id character ->
                if made.Contains(EntityRef.Character id) then
                    { character with
                        Concept = character.Visual }
                else
                    character) }

/// Is `event` one of page `page`'s own events that makes something for the DM's arc (the opening's people)? The DM
/// screen shows it only behind its spoiler toggle.
let makesForArc (page: Page) (event: Event) =
    match created event with
    | Some(entity, _) -> arcMadeOn page |> List.exists (fun (made, _) -> made = entity)
    | None -> false

/// Does `text` mean someone or something known by `name` (for a secret name see `gives`): one of its identifying words (Cues.namingWords) as a whole word, written as the name writes
/// it? "Wenna" or "Saltgrave" names Wenna Saltgrave, "the Salt Ledger" the ledger; "a common seal" does not name the
/// Brass Seal (Illustrate's shot rule takes a name's last word in any case, but a thing's or a place's last word is
/// often a common noun), nor "Ann" "annual".
let named (name: string) (text: string) =
    Cues.namingWords name
    |> List.exists (fun word -> Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" word))

/// The page's narration without what code wrote about the last book at the top of a sequel's first page (#223): "The
/// Drowned Bell" there does not name this book's Drowned Ledger.
let private ownWords (page: Page) =
    page.Events
    |> List.tryPick (fun event ->
        match event with
        | SequelBegan(_, _, recall) when page.Narration.StartsWith(recall, StringComparison.Ordinal) ->
            Some(page.Narration.Substring recall.Length)
        | _ -> None)
    |> Option.defaultValue page.Narration

/// The words a page puts before the players: its narration, its margin summary (the journal), its picture's shot (the
/// picture's prompt) and the answers given at the table while it was the latest page.
let private shown (page: Page) =
    ownWords page :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList)
    @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

/// Is the item in a party member's hands, or in something that is (a pack, a chest they carry)?
[<TailCall>]
let rec private held (world: World) (seen: Set<ItemId>) (id: ItemId) =
    match world.Items.TryFind id |> Option.map _.Holder with
    | Some(HeldBy holder) -> List.contains holder world.Party
    | Some(InContainer container) when not (seen.Contains container) -> held world (seen.Add id) container
    | _ -> false

// ---------- Does a page give a secret name? (#432, docs/design/secret-names.md) ----------
// One shared word gives nobody away: "the Saltmarsh guild" is not the Saltmarsh Smugglers, "a low angle" not the Low Tide
// Wharf. A place or a thing is given by its whole name; a person also by the one word people call them.

/// A word on its own: not a part of "Silt-Walker".
let private alone = Cues.boundedPattern "A-Za-z0-9-"

let private startsUpper (word: string) = word <> "" && Char.IsUpper word[0]

/// A name without its article, in words: "The Silt-Eater Scout" gives "Silt-Eater" and "Scout", "the-deep-stairs" "deep" and
/// "stairs". And whether it had an article.
let private nameWords (name: string) =
    let straight = Text.straighten name
    let bare = Regex.Replace(straight, @"^(the|an?)[\s-]+", "", RegexOptions.IgnoreCase)
    // A name written as an id has no capitals and a "-" for each space.
    let separators = if bare = bare.ToLowerInvariant() then [| ' '; '-' |] else [| ' ' |]

    match List.ofArray (bare.Split(separators, StringSplitOptions.RemoveEmptyEntries)) with
    | [] -> [ straight ], false
    | words -> words, bare <> straight

/// The pattern for the last word of a name. A gang's gives one of them too: "Silt-Skulker" for the Silt-Skulkers.
let private lastPattern (word: string) =
    if word.Length > 3 && word.EndsWith 's' && not (word.EndsWith "ss") then
        Regex.Escape(word[.. word.Length - 2]) + "s?"
    else
        Regex.Escape word

/// Whose it is: "Vane's" of Vane's Thugs.
let private isOwner (word: string) =
    word.EndsWith("'s", StringComparison.Ordinal) || word.EndsWith("s'", StringComparison.Ordinal)

/// The whole name. In any case for three words or more ("the wreckage of the Gull") and for a name written as an id; for
/// someone's, the last word ("Vane's thugs"); else as the name writes it, for "the low tide" is not the Low Tide.
let private givesWhole (words: string list) (text: string) =
    // The Markdown marks of a ship's name ("the *Gull*") count as a space.
    let anyCase = words.Length >= 3 || not (words |> List.exists startsUpper)
    let last = List.last words

    // "Smuggler" is not the Smugglers: only a name of more words is given by one of its many.
    let one = if words.Length >= 2 || last.Contains '-' then lastPattern last else Regex.Escape last

    let pattern =
        [ yield! words |> List.truncate (words.Length - 1) |> List.map Regex.Escape
          if words |> List.exists isOwner then $"(?i:{one})" else one ]
        |> String.concat @"[\s*_-]+"

    let options = if anyCase then RegexOptions.IgnoreCase else RegexOptions.None
    Regex.IsMatch(Text.straighten text, @"(?<![A-Za-z0-9-])" + pattern + @"(?![A-Za-z0-9-])", options)

/// A first name standing as a name does: "beside Silas", never after an article, a "his" or a word of place, and never before
/// another name ("the Saltmarsh guild", "back in Saltmarsh", "a weary Customs Watchman").
let private givesFirst (word: string) (text: string) =
    let before =
        @"(?<!\b(?:the|an?|his|her|their|its|our|your|my|this|that|some|each|every)\s+(?:[\w-]+\s+)?)"

    let place = @"(?<!\b(?:in|at|of|into|through|across|beyond|outside|around|near)\s+)"
    Regex.IsMatch(text, $"(?i:{before}{place}){alone word}(?!\\s+[A-Z])")

/// Does `text` give the person of this name to the players? `others`: everybody else's names. A word two people share names
/// neither of them.
let private givesPerson (others: string list) (name: string) (text: string) =
    let words, hasArticle = nameWords name

    let ofSomeone = words |> List.exists isOwner

    let shared =
        lazy
            (others
             |> List.map (nameWords >> fst)
             |> List.filter (List.exists isOwner >> not)
             |> List.concat
             |> Set.ofList)

    let own (word: string) = not (shared.Value.Contains word)

    givesWhole words text
    || (words.Length >= 2
        && (let last = List.last words

            // "the Sentinel" for the Silent Sentinel; "the ferryman" for Joss the ferryman.
            let byLast =
                if startsUpper last then
                    Regex.IsMatch(text, @"(?<![A-Za-z0-9-])" + lastPattern last + @"(?![A-Za-z0-9-])")
                else
                    Regex.IsMatch(text, @"\b[Tt]he\s+" + Regex.Escape last + @"(?![A-Za-z0-9-])")

            own last && byLast)
        || (words.Length >= 2
            && not hasArticle
            && not ofSomeone
            && startsUpper words.Head
            && not (Cues.describes words.Head)
            && own words.Head
            && givesFirst words.Head text))

/// Does `text` give the place or the thing of this name to the players? Its whole name, without a describing word before two
/// or more others ("the Ferry Landing" for the Old Ferry Landing), or "the" and its last word written as a name ("the Foundry")
/// when no other place or thing (`others`) ends in it.
let private givesThing (others: string list) (name: string) (text: string) =
    let words, _ = nameWords name
    let last = List.last words

    givesWhole words text
    || (words.Length >= 3 && Cues.describes words.Head && givesWhole words.Tail text)
    || (words.Length >= 2
        && startsUpper last
        && Regex.IsMatch(text, @"\b[Tt]he\s+" + Regex.Escape last + @"(?![A-Za-z0-9-]|\s+[A-Z])")
        && not (others |> List.exists (fun other -> List.last (fst (nameWords other)) = last)))

/// Does `text` give the name of this entity to the players?
let gives (world: World) (entity: EntityRef, name: string) (text: string) =
    match entity with
    | _ when String.IsNullOrWhiteSpace name -> false
    | EntityRef.Character id ->
        let others =
            [ for character in world.Characters.Values do
                  if character.Id <> id then
                      character.Name ]

        givesPerson others name text
    | _ ->
        let others =
            [ for location in world.Locations.Values do
                  if entity <> EntityRef.Location location.Id then
                      location.Name
              for item in world.Items.Values do
                  if entity <> EntityRef.Item item.Id then
                      item.Name ]

        givesThing others name text

/// What the arc made that the players do not know yet: no page's words give its name (`givesPerson`,
/// `givesThing`; `writing`: the words of a page being written and not stored yet, "" if none), it is not in the party or in
/// their hands (`world`), and for a place, the party has never been there.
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

        not seen && not (texts |> List.exists (gives world (entity, name))))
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

/// The names on a sequel's page 0 (#223) that the players do not know: the secrets carried from the earlier book, whoever
/// and whatever is tagged hidden, and the places not found. [] for any other page. `world`: after the page's events.
let carriedNames (page: Page) (world: World) : string list =
    let sequel =
        page.Events
        |> List.exists (fun event ->
            match event with
            | SecretsCarried _ -> true
            | _ -> false)

    if not sequel then
        []
    else
        [ yield! arcMadeOn page |> List.map snd
          for character in world.Characters.Values do
              if character.Tags.Contains "hidden" && not (List.contains character.Id world.Party) then
                  character.Name
          for item in world.Items.Values do
              if item.Tags.Contains "hidden" then
                  item.Name
          for place in unfound world (Evolve.visited page.Events) do
              world.Locations[place].Name ]

/// What a prompt written from the players' view may show (#239: the Narrator's), with the words of the page being
/// written. `World`: `worldWith`, so what the arc made and no words named is tagged hidden, as are the ways to it.
/// `ArcMade`: everything the arc made, named or not; its people's Concept is the arc's secret role, so such a prompt
/// never shows it (but for those given to the arc, #331: theirs is the player's own words). `Unknown`: places the players do not know, never shown, nor anyone or anything there: what the arc
/// made and no words named, and places never visited whose every way in is hidden. `Used`: the ways the party has gone
/// (both directions), shown even when hidden: the players found them by going.
type Seen =
    { World: World
      ArcMade: Set<EntityRef>
      Unknown: Set<LocationId>
      Used: Set<LocationId * LocationId> }

/// The ways the party went, both directions, from the start and every move.
let usedWays (events: Event seq) =
    events
    |> Seq.fold
        (fun (here: LocationId option, used: Set<LocationId * LocationId>) event ->
            match event, here with
            | StoryBegan(_, start), _ -> Some start, used
            | PartyMoved(toward, _), Some from when from <> toward ->
                Some toward, used |> Set.add (from, toward) |> Set.add (toward, from)
            // A journey past other places (#348) went each way between them, not one from end to end.
            | RoadTaken(through, _), Some from ->
                Some(List.last (from :: through)),
                List.pairwise (from :: through)
                |> List.fold (fun used (one, other) -> used |> Set.add (one, other) |> Set.add (other, one)) used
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

/// Whether `waysOut` leads on from the `frontier` to a place.
[<TailCall>]
let rec leads
    (waysOut: LocationId -> Exit list)
    (toward: LocationId)
    (past: Set<LocationId>)
    (frontier: LocationId list)
    =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next = waysOut here |> List.map _.To |> List.distinct |> List.filter (past.Contains >> not)
        leads waysOut toward (Set.union past (Set.ofList next)) (rest @ next)

/// The ways out of `from` that the players know. Only a place they have been to (`visited`) shows its ways. The log says
/// where a move ended, not by which way: a hidden way shows only when no open ones lead to the same place.
let waysFrom (seen: Seen) (visited: Set<LocationId>) (from: LocationId) : Exit list =
    let hidden (way: Exit) = way.Tags.Contains "hidden"

    let waysOut place =
        if visited.Contains place then
            seen.World.Locations.TryFind place
            |> Option.map _.Exits
            |> Option.defaultValue []
            |> List.filter (fun way -> seen.World.Locations.ContainsKey way.To && showsExit seen place way)
        else
            []

    waysOut from
    |> List.filter (fun way ->
        not (hidden way)
        || not (leads (waysOut >> List.filter (hidden >> not)) way.To (Set.singleton from) [ from ]))

/// Whether a page's words name a place in full, but for a "The" before it. One word of a name (`named`) is not enough
/// here, as the map then shows the whole name.
let told (pages: Page list) (name: string) =
    let bare = if name.StartsWith("The ", StringComparison.Ordinal) then name.Substring 4 else name

    bare <> ""
    && pages
       |> List.exists (shown >> List.exists (fun text -> Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" bare)))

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

/// The names a players'-view prompt may not use: the places it does not know, any person it may not show (arc-made or
/// tagged hidden, #255), and what the arc made that it may not show (only the arc's names for things: a hidden guard's
/// Club is no reason to drop a line about clubs).
let private hiddenNames (seen: Seen) =
    let world = seen.World

    [ for place in seen.Unknown do
          match world.Locations.TryFind place with
          | Some location -> EntityRef.Location place, location.Name
          | None -> ()
      for character in world.Characters.Values do
          if
              (seen.ArcMade.Contains(EntityRef.Character character.Id) || character.Tags.Contains "hidden")
              && not (showsCharacter seen character.Id)
          then
              EntityRef.Character character.Id, character.Name
      for item in world.Items.Values do
          if seen.ArcMade.Contains(EntityRef.Item item.Id) && not (showsItem seen item.Id) then
              EntityRef.Item item.Id, item.Name ]

/// Whether `text` names something a players'-view prompt may not show (a quest note, a fact, a line of lore):
/// by the rule that opens a name to the players (`gives`), so a line about "iron" stays though the Iron Sentinel is secret.
let namesHidden (seen: Seen) (text: string) =
    hiddenNames seen |> List.exists (fun hidden -> gives seen.World hidden text)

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

/// How often the writer is asked for one look; after that its plain look stays (`lookJobs`).
let lookAttempts = 3

/// The refusals and failures so far for each entity (LookRefused).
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
      Pronouns: Pronouns option // a person's (#311)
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
            |> List.map (fun page -> page |> shown |> List.filter (gives world (entity, name)) |> String.concat " ")
            |> List.filter (String.IsNullOrWhiteSpace >> not)
            |> List.rev
            |> List.truncate lookPages
            |> List.rev

        { Kind = kind
          Name = name
          Pronouns = World.pronounsOf world entity
          Words = words })

/// The event that gives `entity` the look `look`. A person's or a place's `Visual`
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

/// The event that gives `entity` the look `look` (#243), or why not: blank, only its name or the plain look (either
/// would leave it plain and asked again), or it no longer wears its plain look. No word check: the writer is never told
/// the role (`lookAsk`), which is what keeps it out; a word check could only catch coincidences, and on the first live
/// check refused only a place's appearance words (docs/design/revealed-look.md §3).
let lookWritten (pages: Page list) (world: World) (entity: EntityRef) (look: string) : Result<Event, string> =
    let look = look.Trim()

    match lookAsk pages world entity with
    | None -> Error "it is not in the world"
    | Some _ when look = "" -> Error "the look is blank"
    | Some ask when String.Equals(look.TrimEnd('.'), ask.Name, StringComparison.OrdinalIgnoreCase) || look = publicLook ->
        Error "the look is only its name or the plain look"
    | Some _ when not (wearsPlain world entity) -> Error "it has a look already"
    | Some _ when entity.IsQuest -> Error "a quest has no look"
    | Some _ -> Ok(givesLook world entity look)

/// The looks to ask for after the last of `pages` (#243): `plain`'s entities refused fewer than `lookAttempts` times,
/// at most `looksPerStep`, each with what the writer may read. One refused that often keeps its plain look: it is not
/// asked again.
let lookJobs (pages: Page list) (world: World) : (EntityRef * LookAsk) list =
    let refused = refusals pages

    plain pages world
    |> List.filter (fun entity -> (refused.TryFind entity |> Option.defaultValue 0) < lookAttempts)
    |> List.truncate looksPerStep
    |> List.choose (fun entity -> lookAsk pages world entity |> Option.map (fun ask -> entity, ask))
