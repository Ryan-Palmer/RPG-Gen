/// What the players may see of the world (#238): one rule for every players'-view reader (the quill's commands, the
/// asker, the book, the picture's cast), so a new reader cannot leak by default. Two layers: what is hidden in the world
/// itself (people and things tagged hidden, hidden exits; Commands and Ask.visible already skip those), and what the
/// DM's arc made (#211) that no page has named yet.
module RPGGen.Core.PlayersView

open System
open System.Runtime.CompilerServices
open System.Text.RegularExpressions

/// The entity an event creates, with its name.
let private created (event: Event) =
    match event with
    | CharacterCreated character -> Some(EntityRef.Character character.Id, character.Name)
    | LocationCreated location -> Some(EntityRef.Location location.Id, location.Name)
    | ItemCreated item -> Some(EntityRef.Item item.Id, item.Name)
    | _ -> None

/// Whoever a long rest brought from the arc's cast (#338, Night.rest), among a page's own events.
let private visitors (events: Event list) =
    events
    |> List.pairwise
    |> List.choose (fun (event, next) ->
        match event with
        | NightTold _ -> created next
        | _ -> None)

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

    opening @ visitors page.Events @ (page.Arced |> Option.defaultValue [] |> List.choose created)

let private arcMade (pages: Page list) = pages |> List.collect arcMadeOn

/// The people whom a page's own answer made while the arc's cast, or a side quest's, had their name (#489). The DM's note
/// offers a cast member with their secret role, and the answer mostly copies it as the new person's Concept. What binds the
/// entry later, or that nothing does (a fight's page has no plot step; "The Gulls" were made as "Gulls"), changes nothing.
/// Not somebody made before the cast named them: their Concept came first. Page 0 is `arcMadeOn`'s.
let private broughtIn (pages: Page list) (events: Event list) : EntityRef list =
    let named (entries: CastEntry list) (cast: Set<string>) =
        entries |> List.fold (fun (cast: Set<string>) entry -> cast.Add(Names.nameKey entry.Name)) cast

    let folder (isOpening: bool) (cast: Set<string>, people: EntityRef list) (event: Event) =
        match event with
        | ArcDrafted arc -> named arc.Cast cast, people
        | ActDetailed(_, _, added) -> named added cast, people
        | ArcEdited(AddCast entry, _) -> named [ entry ] cast, people
        | ArcEdited(ReplaceCast(_, name, _, _), _) -> cast.Add(Names.nameKey name), people
        | SideQuestDrafted side -> named side.Cast cast, people
        | CharacterCreated person when
            not isOpening && person.Kind = NonPlayer && cast.Contains(Names.nameKey person.Name)
            ->
            cast, EntityRef.Character person.Id :: people
        | _ -> cast, people

    let ofPage known (page: Page) =
        List.fold (folder (page.Number = 0)) known (page.Events @ (page.Arced |> Option.defaultValue []))

    List.fold (folder pages.IsEmpty) (List.fold ofPage (Set.empty, []) pages) events |> snd

/// Everything the arc made, and everyone a page brought in from its cast: a person's Concept is then the arc's secret role.
let ofArc (pages: Page list) : Set<EntityRef> = (arcMade pages |> List.map fst) @ broughtIn pages [] |> Set.ofList

/// `world` with the Concept of everyone the arc made or a page brought in from its cast, which is the arc's secret role,
/// replaced by their public look: for a reader that asks who someone is and must not learn the role (the Interpreter's
/// questions, the pictures, #258). No look says it (`StoryArc.withPublicLook`, #505).
let roleless (pages: Page list) (world: World) : World =
    let made = ofArc pages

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

/// Does `text` mean someone or something the players know as `name` (for a secret name see `opens`)? One of its identifying
/// words (Cues.ownNamingWords) as a whole word, written as the name writes it: "Wenna" or "Saltgrave" names Wenna Saltgrave; "a
/// common seal" does not name the Brass Seal (Illustrate's shot rule takes a name's last word in any case, but a thing's or a
/// place's last word is often a common noun), nor "Ann" "annual".
let named (name: string) (text: string) =
    Cues.ownNamingWords name
    |> List.exists (fun word -> Regex.IsMatch(text, Cues.boundedPattern @"\p{L}0-9" word))
    // "Vane's clerk" is Vane's Clerk, though "the clerk" may be anybody's.
    || (Cues.owner.IsMatch name
        && Regex.IsMatch(text, Cues.boundedPattern @"\p{L}0-9" name, RegexOptions.IgnoreCase))

/// The page's narration without what code wrote about the last book at the top of a sequel's first page (#223): "The
/// Drowned Bell" there does not name this book's Drowned Ledger.
let ownWords (page: Page) =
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

// ---------- What the players know of a person (docs/design/no-thoughts.md) ----------

let private littleWords =
    set (
        ("the and with his her their its for from that this into onto over under who whom which was were are has have had "
         + "but not now out off one two very still just while when then than them they him she you your been being like "
         + "wear wears wearing carries carrying "
         + "looks look looking seems appears stands standing")
            .Split
            ' '
    )

/// The words that say something, each by its first letters: "tremble" is "trembling".
let private meaning (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"\p{L}{3,}")
    |> Seq.map _.Value
    |> Seq.filter (littleWords.Contains >> not)
    |> Seq.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofSeq

/// The sentences of a description: a new one may be added to what it was (`Ask.opOf`).
let private sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?])\s+") |> List.ofArray |> List.filter ((<>) "")

/// What of `text` the players know of a person: its sentences that they do. The storyteller writes down who somebody is as it pleases,
/// also what the party has yet to find out ("a member of the gang, acting under duress"). So a sentence is known only when each of its
/// words stands on one page (what the players read, or were answered at the table) or in the person's name and look. Not in what they typed:
/// a guess that is right would tell them so. Nor in what an answer wrote down, which holds the old description too. Not on several
/// pages together: a long story has used every word somewhere.
let knownPart (pages: Page list) : Character -> string -> string =
    let read =
        lazy
            (pages
             |> List.map (fun page ->
                 ownWords page :: (page.Asides |> Option.defaultValue [] |> List.map _.Answer)
                 |> String.concat "\n"
                 |> meaning))

    fun person text ->
        let seen = meaning $"{person.Name} {person.Visual}"

        let isKnown sentence =
            let rest = meaning sentence - seen
            rest.IsEmpty || read.Value |> List.exists (Set.isSubset rest)

        match sentences text with
        | all when List.forall isKnown all -> text
        | all -> all |> List.filter isKnown |> String.concat " "

/// What a companion is, while no page has told more. The log keeps who they are (#582): this is only what the players see.
let joined = "someone who joined the party"

/// A person as the players know them: for every view that shows one. A description that they do not know (`knownPart`) gives way to the
/// person's look, a hero's to the one they were made with, and what a companion is to plain words. Never for a prompt that writes a page: the
/// storyteller must have a new description to tell of it.
let asKnown (world: World) (pages: Page list) : Character -> Character =
    let known = knownPart pages

    let made =
        lazy
            (pages
             |> List.collect _.Events
             |> List.choose (function
                 | CharacterCreated hero when hero.Kind = PlayerCharacter && hero.Joined.IsNone ->
                     Some(hero.Id, hero.Description)
                 | _ -> None)
             |> Map.ofList)

    // What the last book's form showed or the player wrote there (`Sequel`), and whom the player gave to the arc (#331).
    let isPlayers (person: Character) =
        (StoryArc.given world person.Name |> Option.exists (fun given -> given.Role = person.Concept))
        // Code's own words for an animal (`Companions`).
        || Regex.IsMatch(person.Concept, @"^a [\w ]{1,30} that joined the party$")
        || (pages
            |> List.tryHead
            |> Option.exists (fun first ->
                first.Events
                |> List.exists (function
                    | CharacterCreated one ->
                        // A companion who waits somewhere is made as nobody of the party (#582).
                        one.Id = person.Id
                        && one.Concept = person.Concept
                        && (one.Kind = PlayerCharacter || one.Joined.IsSome)
                    | _ -> false)))

    fun person ->
        let isHero = person.Kind = PlayerCharacter && person.Joined.IsNone
        let own = if isHero then made.Value.TryFind person.Id else None

        { person with
            Description =
                if own = Some person.Description then
                    person.Description
                else
                    match known person person.Description with
                    | "" when person.Description <> "" -> own |> Option.defaultValue person.Visual
                    | told -> told
            Concept =
                if isHero || isPlayers person || known person person.Concept = person.Concept then
                    person.Concept
                else
                    // Who goes about with a hull reader knows that much (#582), and not what became of them.
                    (if person.Joined.IsSome then Arms.plainWork person else None) |> Option.defaultValue joined }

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

/// The pattern standing alone, not a part of "Silt-Walker".
let private alone (pattern: string) = $"(?<![A-Za-z0-9-]){pattern}(?![A-Za-z0-9-])"

let private startsUpper (word: string) = word <> "" && Char.IsUpper word[0]

/// A name without its article, in words: "The Silt-Eater Scout" gives "Silt-Eater" and "Scout", "the-deep-stairs" "deep" and
/// "stairs". And whether it had an article. No words for an empty name.
let private nameWords (name: string) =
    let straight = Text.straighten name
    let bare = Regex.Replace(straight, @"^(the|an?)[\s-]+", "", RegexOptions.IgnoreCase)
    // A name written as an id has no capitals and a "-" for each space.
    let separators = if bare = bare.ToLowerInvariant() then [| ' '; '-' |] else [| ' ' |]

    bare.Split(separators, StringSplitOptions.RemoveEmptyEntries)
    |> Seq.map _.Trim(',', '.', '(', ')', '"')
    |> Seq.filter ((<>) "")
    |> List.ofSeq,
    bare <> straight

let private isPlural (word: string) = word.Length > 3 && word.EndsWith 's' && not (word.EndsWith "ss")

/// A word, or one of the many it stands for: "Silt-Skulker" for the Silt-Skulkers.
let private orOne (word: string) =
    if isPlural word then Regex.Escape(word[.. word.Length - 2]) + "s?" else Regex.Escape word

/// Whose it is: "Vane's" of Vane's Thugs.
let private isOwner (word: string) =
    word.EndsWith("'s", StringComparison.Ordinal) || word.EndsWith("s'", StringComparison.Ordinal)

/// Words before a name that are said to many: they name nobody alone ("Captain!").
let address =
    Targets.titles
    + set
        [ "sister"
          "brother"
          "father"
          "mother"
          "uncle"
          "aunt"
          "master"
          "mistress"
          "sir"
          "dame"
          "man"
          "woman" ]

/// Trades and groups that end a name which is no person's own ("Saltmarsh Smugglers", "Blackwood Crew"), beside the kinds and roles
/// of `Names.isGeneric`. From the names the saved eval stories gave.
let private trades =
    set
        [ "accomplice"
          "agent"
          "assassin"
          "assistant"
          "boatman"
          "boy"
          "brawler"
          "butcher"
          "caretaker"
          "child"
          "citizen"
          "clerk"
          "collector"
          "company"
          "contact"
          "courier"
          "crew"
          "crewman"
          "debt"
          "dreg"
          "drifter"
          "enforcer"
          "ferryman"
          "fishermen"
          "fishmonger"
          "fishwife"
          "follower"
          "fugitive"
          "gang"
          "girl"
          "guild"
          "hand"
          "hauler"
          "informant"
          "laborer"
          "labourer"
          "men"
          "messenger"
          "mob"
          "oarsman"
          "observer"
          "occupant"
          "official"
          "passenger"
          "patrol"
          "patrolman"
          "pilot"
          "preacher"
          "pursuer"
          "rower"
          "runner"
          "scribe"
          "sergeant"
          "skiffman"
          "smuggler"
          "spy"
          "survivor"
          "syndicate"
          "thieve"
          "traveler"
          "traveller"
          "urchin"
          "vendor"
          "victim"
          "voice"
          "wanderer"
          "watch"
          "watchman"
          "watchmen"
          "women" ]

/// Does this name end in a role, a kind or a group? Then its other words describe, and no one is called by them.
let isRole (last: string) =
    let word = last.ToLowerInvariant()
    let single = if isPlural word then word[.. word.Length - 2] else word
    // "Saltmarsh Silt-Walkers" too.
    let final = single.Split '-' |> Array.last

    [ word; single; final ]
    |> List.exists (fun word -> Names.isGeneric word || trades.Contains word || address.Contains word)

/// The whole name, as the name writes it ("the low tide" is not the Low Tide), but in any case when asked or when it is
/// written as an id, and someone's or a role's
/// with its last word in any case ("Vane's thugs", "the Saltmarsh messenger").
let private givesWhole (anyCase: bool) (words: string list) (text: string) =
    let last = List.last words
    // "Smuggler" is not the Smugglers: only a name of more words is given by one of its many.
    let one = if words.Length >= 2 || last.Contains '-' then orOne last else Regex.Escape last

    // The Markdown marks of a ship's name ("the *Gull*") count as a space.
    let pattern =
        [ yield! words |> List.truncate (words.Length - 1) |> List.map Regex.Escape
          if words |> List.exists isOwner || (words.Length >= 2 && isRole last) then $"(?i:{one})" else one ]
        |> String.concat @"[\s*_-]+"

    let options =
        if anyCase || not (words |> List.exists startsUpper) then
            RegexOptions.IgnoreCase
        else
            RegexOptions.None

    Regex.IsMatch(text, alone pattern, options)

/// What people may call someone for short: by a first name (Silas the Mute, Captain Mirelle Voss) and by the last word.
type private ShortNames =
    {
        /// Every written word before the last that does not only describe: they may mean this one.
        Before: string list
        /// Those of `Before` that are a person's own name.
        First: string list
        Last: string
    }

let private shortNames (name: string) =
    let words, hasArticle = nameWords name

    match List.rev words with
    | last :: _ :: _ ->
        let before =
            words
            |> List.truncate (words.Length - 1)
            |> List.takeWhile startsUpper
            |> List.filter (fun word -> not (Cues.describes word || address.Contains(word.ToLowerInvariant())))

        // "Silas the Smuggler" is Silas; "Saltmarsh Smugglers" is nobody called Saltmarsh.
        let isOwn = words |> List.exists (startsUpper >> not) || not (isRole last)

        { Before = before
          First = if isOwn && not hasArticle && not (words |> List.exists isOwner) then before else []
          Last = last }
    | [ only ] ->
        { Before = [ only ]
          First = [ only ]
          Last = only }
    | [] -> { Before = []; First = []; Last = "" }

/// The words of this name that are somebody's own, in small letters: the first and last names, and no title, no word that
/// describes, no number, no trade, and nothing after a small word ("Osk the Miller", "Oswin of the Vale").
let ownNames (name: string) : Set<string> =
    let words, hasArticle = nameWords name

    let isPlain (word: string) =
        Cues.describes word
        || address.Contains(word.ToLowerInvariant())
        || isRole word
        || isOwner word
        || (Text.numberOf word).IsSome

    if hasArticle then
        Set.empty
    else
        words
        |> List.takeWhile startsUpper
        |> List.filter (isPlain >> not)
        |> List.map _.ToLowerInvariant()
        |> Set.ofList

/// How sure the words must be. To open a name to the players they must mean this one; to keep a line from a prompt it is
/// enough that they may.
type private Reading =
    /// Everybody and everything else with a name, when the words were written.
    | Opens of others: (EntityRef * string) list
    | MayTell

/// A first name standing as a name does: never right after an article or before another name, and to open it, not after a word
/// of place ("the Saltmarsh guild", "a weary Customs Watchman", "back in Saltmarsh").
let private givesFirst (reading: Reading) (word: string) (text: string) =
    let places =
        match reading with
        | MayTell -> ""
        | Opens _ -> "|in|into|through|across|outside|beyond"

    let notAfter = $@"(?<!\b(?i:the|an?{places})\s+)"
    let wordAlone = alone (Regex.Escape word)
    Regex.IsMatch(text, $@"{notAfter}{wordAlone}(?!\s+[A-Z])")

let private givesPerson (reading: Reading) (name: string) (text: string) =
    let words, hasArticle = nameWords name
    let short = shortNames name

    let isShared (pick: ShortNames -> string list) (word: string) =
        match reading with
        | MayTell -> false
        | Opens others ->
            others
            |> List.exists (fun (entity, other) ->
                entity.IsCharacter
                && not (fst (nameWords other) |> List.exists isOwner)
                && List.contains word (pick (shortNames other)))

    // "They sail for Saltmarsh", with a Saltmarsh Quay on the map.
    let isPlaces (word: string) =
        match reading with
        | MayTell -> false
        | Opens others ->
            others
            |> List.exists (fun (entity, other) -> entity.IsLocation && List.contains word (fst (nameWords other)))

    // "the Sentinel" for the Silent Sentinel; "the ferryman" for Joss the ferryman; one of the Silt-Walkers, never one Reeve; not "the
    // Saltgrave Foundry" for Wenna Saltgrave.
    let last =
        if not (startsUpper short.Last) then
            $@"\b[Tt]he\s+{alone (Regex.Escape short.Last)}"
        elif hasArticle || short.Last.Contains '-' then
            alone (orOne short.Last)
        elif reading.IsOpens && not short.First.IsEmpty then
            alone (Regex.Escape short.Last) + @"(?!\s+[A-Z])"
        else
            alone (Regex.Escape short.Last)

    givesWhole false words text
    || (words.Length >= 2
        && ((Regex.IsMatch(text, last) && not (isShared (fun other -> [ other.Last ]) short.Last))
            || (if reading.IsOpens then short.First else short.Before)
               |> List.exists (fun word ->
                   givesFirst reading word text && not (isShared _.First word) && not (isPlaces word))))

/// A place or a thing: by its whole name, in any case for three words or more ("the wreckage of the Gull"); without a describing
/// word before two or more others ("the Ferry Landing" for the Old Ferry Landing); or by "the" and its last word written as a
/// name ("the Foundry") when no other place or thing ends in it.
let private givesThing (reading: Reading) (name: string) (text: string) =
    let words, _ = nameWords name
    let last = List.last words
    let isLong = words.Length >= 3

    let isShared () =
        match reading with
        | MayTell -> false
        | Opens others ->
            others
            |> List.exists (fun (entity, other) ->
                not entity.IsCharacter && List.tryLast (fst (nameWords other)) = Some last)

    givesWhole isLong words text
    || (isLong && Cues.describes words.Head && givesWhole true words.Tail text)
    || (words.Length >= 2
        && startsUpper last
        && Regex.IsMatch(text, $@"\b[Tt]he\s+{alone (Regex.Escape last)}(?!\s+[A-Z])")
        && not (isShared ()))

/// Can these words hold this name at all: is one of its own words in them, in any case, one of many or whole? Without one no
/// rule above says yes, and most pages have none. A long story is read against every secret at each request (the book's map
/// does it for each page), so the full rules are kept for the few texts that have one. Give it the name, then the texts.
let private mayHold (name: string) =
    let stems =
        fst (nameWords name)
        |> List.map (fun word -> if isPlural word then word[.. word.Length - 2] else word)

    fun (text: string) ->
        let text = Text.straighten text
        stems |> List.exists (fun stem -> text.Contains(stem, StringComparison.OrdinalIgnoreCase))

let private gives (reading: Reading) (entity: EntityRef, name: string) (text: string) =
    mayHold name text
    && (let text = Text.straighten text

        match entity with
        | EntityRef.Character _ -> givesPerson reading name text
        | _ -> givesThing reading name text)

/// Do these words open this name to the players? `others`: every other name in the story when they were written; a word that
/// two people share names neither.
let opens (others: (EntityRef * string) list) (named: EntityRef * string) (text: string) =
    gives (Opens others) named text

/// May these words tell a player this name? Wider than `opens`: for keeping a line that names a secret out of a prompt.
let mayTell (named: EntityRef * string) (text: string) = gives MayTell named text

/// Everybody and everything in the world, with their names.
let private names (world: World) =
    [ for character in world.Characters.Values do
          EntityRef.Character character.Id, character.Name
      for location in world.Locations.Values do
          EntityRef.Location location.Id, location.Name
      for item in world.Items.Values do
          EntityRef.Item item.Id, item.Name ]

/// Do these words, told in this world, open the name of someone in it (`opens`)?
let opensPerson (world: World) (person: Character) (text: string) =
    let entity = EntityRef.Character person.Id

    mayHold person.Name text
    && opens (names world |> List.filter (fun (other, _) -> other <> entity)) (entity, person.Name) text

/// The words the players have read, each with the names there were when they were written: a page's own events come before its
/// words, its arc's after. So somebody they know stays known when a second Silas turns up later.
let private written (pages: Page list) : (string list * (EntityRef * string) list) list =
    let folder (names: (EntityRef * string) list, _) (page: Page) =
        let there = (page.Events |> List.choose created) @ names
        (page.Arced |> Option.defaultValue [] |> List.choose created) @ there, (shown page, there)

    pages |> List.scan folder ([], ([], [])) |> List.tail |> List.map snd

/// Roles of one word that are things as well: "her trembling hand" is not The Hand.
let private thingsToo =
    set [ "cloak"; "company"; "customs"; "debt"; "hand"; "shadow"; "voice"; "watch" ]

/// Do these words say "the smugglers", in small letters and with at most two describing words, for a person whose whole name is
/// one role (The Smugglers)? None for any other name (#542, docs/design/self-roll.md).
let private smallRole (name: string) =
    match nameWords name with
    | [ only ], _ when
        isRole only
        && not (thingsToo.Contains(only.ToLowerInvariant()))
        && not (thingsToo.Contains((only.TrimEnd 's').ToLowerInvariant()))
        ->
        let role = only.ToLowerInvariant()
        let pattern = $@"\b[Tt]he\s+(?:[a-z-]+\s+){{0,2}}{Regex.Escape role}(?![A-Za-z0-9-]|['’]s)"
        // Most pages do not have the word at all.
        Some(fun (text: string) -> text.Contains(role, StringComparison.Ordinal) && Regex.IsMatch(text, pattern))
    | _ -> None

/// Is this person where the party is, and the only one there with that role?
let private aloneInRole (world: World) (person: Character) =
    let role (someone: Character) =
        fst (nameWords someone.Name)
        |> List.tryLast
        |> Option.map (fun word -> (word.TrimEnd 's').ToLowerInvariant())

    person.Life = Alive
    && person.Location = world.PartyLocation
    && not (person.Tags.Contains "hidden")
    && world.Characters.Values
       |> Seq.forall (fun other ->
           other.Id = person.Id || other.Location <> world.PartyLocation || role other <> role person)

/// Each page with the world as its words told it: after its own events, before the arc's (`Arced`), which are made after them.
/// Read only where a page's words may show somebody by their role in small letters (`readAll`), which hardly any do.
let private toldIn (pages: Page list) : (Page * World) list =
    pages
    |> List.mapFold
        (fun world page ->
            let told = Evolve.fold world (Evolve.pageEvents { page with Arced = None })
            (page, told), Evolve.fold told (page.Arced |> Option.defaultValue []))
        Evolve.empty
    |> fst

/// What the arc made, and which of it the players do not know yet: no page's words open its name (`opens`;
/// `shownByRole`), it is not in the party or in their hands, and for a place, the party has never been there. The pages are
/// read once, and then answered for the story as far as any of them: the book's map asks page by page (`Chart.laid`).
/// `count`: the pages that are stored by then; `events` and `writing`: those of a page being written and not stored yet,
/// [] and "" if none; `world`: the world at that point.
let private readAll (pages: Page list) : int -> Event list -> string -> World -> Set<EntityRef> =
    let read = written pages
    let told = lazy (toldIn pages)

    let isOpenedBy (entity: EntityRef, name: string) =
        let mayHold = mayHold name

        fun (texts: string list, names: (EntityRef * string) list) ->
            match List.filter mayHold texts with
            | [] -> false
            | near ->
                let others = names |> List.filter (fun (other, _) -> other <> entity)
                near |> List.exists (opens others (entity, name))

    // The first page that told the players this name, counted from 0.
    let firstTold (entity: EntityRef, name: string) =
        lazy
            (let opened = read |> List.tryFindIndex (isOpenedBy (entity, name))

             let shown =
                 match entity, smallRole name with
                 | EntityRef.Character id, Some says when pages |> List.exists (ownWords >> says) ->
                     told.Value
                     |> List.tryFindIndex (fun (page, there) ->
                         says (ownWords page) && there.Characters.TryFind id |> Option.exists (aloneInRole there))
                 | _ -> None

             List.choose id [ opened; shown ] |> List.sort |> List.tryHead)

    let ofStory = arcMade pages |> List.map (fun made -> made, firstTold made) |> Map.ofList

    fun count events writing world ->
        let before = List.truncate count pages
        let visited = before |> Seq.collect Evolve.pageEvents |> Evolve.visited
        let now = lazy (names world)

        arcMade before @ visitors events
        |> List.filter (fun (entity, name) ->
            let seen =
                match entity with
                | EntityRef.Location place -> visited.Contains place
                | EntityRef.Character id -> List.contains id world.Party
                | EntityRef.Item id -> held world Set.empty id
                | EntityRef.Quest _ -> false

            let isToldBefore () =
                let first = ofStory.TryFind(entity, name) |> Option.defaultWith (fun () -> firstTold (entity, name))

                first.Value |> Option.exists (fun index -> index < count)

            // The words of the page being written, with the names there are now.
            let isBeingTold () =
                isOpenedBy (entity, name) ([ writing ], now.Value)
                || match entity, smallRole name with
                   | EntityRef.Character id, Some says ->
                       says writing && world.Characters.TryFind id |> Option.exists (aloneInRole world)
                   | _ -> false

            not seen && not (isToldBefore ()) && not (isBeingTold ()))
        |> List.map fst
        |> Set.ofList

/// What `readAll` read of a story, kept as long as that very list of its pages is: a turn asks for the players' view some
/// fifteen times of the same stored pages, and on 150 pages each reading took tens of milliseconds. A list never changes, and
/// what a page being written adds (its events, its words, the world now) is no part of it, so nothing here can go stale.
let private readings =
    ConditionalWeakTable<Page list, int -> Event list -> string -> World -> Set<EntityRef>>()

let private unrevealedIn (pages: Page list) =
    readings.GetValue(pages, ConditionalWeakTable<_, _>.CreateValueCallback readAll)

/// What the arc made that the players do not know yet (`readAll`), with the words of a page being written.
let unrevealed (pages: Page list) (writing: string) (world: World) = unrevealedIn pages pages.Length [] writing world

let private hidden (tags: Set<string>) = Set.add "hidden" tags

/// `world` with what is `unknown` tagged hidden, as are the ways to such places.
let private hiding (unknown: Set<EntityRef>) (world: World) : World =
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

/// The world as the players may see it, with the events and words of a page being written ([] and "" if none): what the arc
/// made and no page named is tagged hidden, as are the ways to such places, so every reader that skips hidden things
/// skips it too. Only to read choices and names from: never fold or decide against it.
let worldWith (pages: Page list) (events: Event list) (writing: string) (world: World) : World =
    hiding (unrevealedIn pages pages.Length events writing world) world

/// The world after `pages` as the players may see it (`worldWith` with no page being written).
let world (pages: Page list) (world: World) = worldWith pages [] "" world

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

/// The names on page 0 that the players do not know from it: on a campaign file's (#515) what the arc made there, its far
/// places and people; on a sequel's (#223) also whoever and whatever is tagged hidden, and the places not found. [] for
/// any other page. `world`: after the page's events.
let openingSecrets (page: Page) (world: World) : string list =
    let sequel =
        page.Events
        |> List.exists (fun event ->
            match event with
            | SecretsCarried _ -> true
            | _ -> false)

    if not sequel then
        if page.Number = 0 && world.Arc |> Option.exists StoryArc.fromFile then
            arcMadeOn page |> List.map snd
        else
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
/// `ArcMade`: everything the arc made, named or not, and whoever a page brought in from its cast (#489); its people's Concept is the arc's secret role, so such a prompt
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

/// `Seen` of the pages up to `count` of them, from what `unrevealedIn` made of them all.
let private seenAt
    (unrevealedAt: int -> Event list -> string -> World -> Set<EntityRef>)
    (pages: Page list)
    (events: Event list)
    (writing: string)
    (world: World)
    : Seen =
    let unknown = unrevealedAt pages.Length events writing world
    let players = hiding unknown world
    let all = Seq.append (pages |> Seq.collect Evolve.pageEvents) events
    let visited = Evolve.visited all |> Set.add world.PartyLocation

    let unnamedPlaces =
        unknown
        |> Seq.choose (fun entity ->
            match entity with
            | EntityRef.Location place when not (visited.Contains place) -> Some place
            | _ -> None)
        |> Set.ofSeq

    let arcMade = (arcMade pages @ visitors events |> List.map fst) @ broughtIn pages events |> Set.ofList

    { World = players
      ArcMade = arcMade
      Unknown = Set.union unnamedPlaces (unfound players visited)
      Used = usedWays all }

/// `Seen` for a page being written: `pages` stored before it, `events` its own (not stored yet: a place entered or a
/// way gone on this page counts), `writing` its words, `world` the world it is told in.
let seenOn (pages: Page list) (events: Event list) (writing: string) (world: World) : Seen =
    seenAt (unrevealedIn pages) pages events writing world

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

/// The arc as the party has met it: whoever and whatever was made on page 0 before a page needed them (a campaign file's,
/// #515) is tied to nothing until the party has been with them and a page has named them. For the readers that take a tied
/// entry as met: the reviser and the night's events. The arc itself stays tied, so nobody is made twice. Any other story's
/// arc is as it is.
let private fileArcAsMet (pages: Page list) (world: World) (arc: Arc) : Arc =
    let hidden = hiddenNames (seen pages "" world) |> List.map fst |> Set.ofList
    let met = StoryArc.met pages |> List.map fst |> Set.ofList

    let early =
        pages
        |> List.filter (fun page -> page.Number = 0)
        |> List.collect arcMadeOn
        |> List.map fst
        |> Set.ofList

    let unmet (entity: EntityRef) =
        early.Contains entity && (hidden.Contains entity || not (entity.IsItem || met.Contains entity))

    { arc with
        Cast =
            arc.Cast
            |> List.map (fun entry ->
                if StoryArc.entityOf entry |> Option.exists unmet then { entry with Bound = None } else entry) }

let arcAsMet (pages: Page list) (world: World) (arc: Arc) : Arc =
    if StoryArc.fromFile arc then fileArcAsMet pages world arc else arc

/// Whether `text` names something a players'-view prompt may not show (a quest note, a fact, a line of lore):
/// by the wider reading of a name (`mayTell`), but a line about "iron" stays though the Iron Sentinel is secret.
let namesHidden (seen: Seen) (text: string) = hiddenNames seen |> List.exists (fun hidden -> mayTell hidden text)

/// The people and things that the players have not met: whoever and whatever is in the world, then the casts' that are
/// not made yet, by an id that nobody has.
let private secretNames (seen: Seen) (world: World) =
    [ yield! hiddenNames seen |> List.filter (fun (entity, _) -> not entity.IsLocation)
      for entry in (world.Arc |> Option.toList |> List.collect _.Cast) @ (world.Sides |> List.collect _.Cast) do
          match entry.Bound, entry.Kind with
          | Some _, _
          | None, CastPlace -> ()
          | None, CastThing -> EntityRef.Item(ItemId ""), entry.Name
          | None, _ -> EntityRef.Character(CharacterId ""), entry.Name ]

/// Whether a way to a place may be told by its name (#469): the players know the place already, or the name gives away
/// no person or creature that they have not met ("Oriel's Cellar"). `place`: the place of the world, if it is made.
let mayName (pages: Page list) (world: World) (place: LocationId option) (name: string) =
    let seen = seen pages "" world

    place |> Option.exists (seen.Unknown.Contains >> not)
    || not (
        secretNames seen world
        |> List.exists (fun (entity, secret) -> entity.IsCharacter && mayTell (entity, secret) name)
    )

let private onMap (seen: Seen) (pages: Page list) (world: World) : Seen =
    let visited = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited |> Set.add world.PartyLocation

    let drawn =
        pages
        |> Seq.collect Evolve.pageEvents
        |> Seq.collect (function
            | MapDrawn(spots, _) -> spots |> List.map (fun (place, _, _) -> place)
            | _ -> [])
        |> Set.ofSeq

    let secrets = secretNames seen world

    let tells (place: LocationId) = secrets |> List.exists (fun secret -> mayTell secret world.Locations[place].Name)

    let nextDoor =
        visited
        |> Seq.choose world.Locations.TryFind
        |> Seq.collect _.Exits
        |> Seq.filter (fun way -> not (way.Tags.Contains "hidden"))
        |> Seq.map _.To
        |> Seq.filter (fun place ->
            seen.Unknown.Contains place
            && world.Locations.ContainsKey place
            && (drawn.Contains place || not (tells place)))
        |> Set.ofSeq

    { seen with
        Unknown = seen.Unknown - nextDoor
        // Its ways without the tags that `worldWith` puts on them: `showsExit` leaves out those to an unknown place.
        World =
            { seen.World with
                Locations = world.Locations } }

/// `seen` as the book's map has it (#536, docs/design/map-next-door.md): a place that an open way leads to from where the
/// party has been is known, also one that the arc made and no page named. Only for the map and its button, never for a
/// prompt. A name that may tell of somebody or something of the arc's that the players have not met stays hidden, but what
/// the map has drawn once stays on it.
let seenOnMap (pages: Page list) (world: World) : Seen = onMap (seen pages "" world) pages world

/// `seenOnMap` of the story as far as each of its pages: given how many of `pages` and the world after them. The pages are
/// read once for all the answers (`readAll`).
let seenOnMapAlong (pages: Page list) : int -> World -> Seen =
    let unrevealedAt = unrevealedIn pages

    fun count world ->
        let before = List.truncate count pages
        onMap (seenAt (fun _ -> unrevealedAt count) before [] "" world) before world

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
            |> List.map (fun page -> page |> shown |> List.filter (mayTell (entity, name)) |> String.concat " ")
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
