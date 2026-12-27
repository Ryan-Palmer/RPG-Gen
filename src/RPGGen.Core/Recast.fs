/// She, he and they among the people of a plan (#323, docs/design/plan-people.md). The arc's writer makes nine men in ten and
/// gives them the same few names, and it does not follow a line that asks for others. So code changes them after the plan is
/// written and before it is stored: a new name and dealt pronouns, in every line that speaks of them. A person is changed
/// whole or not at all: where a line leaves any doubt who is meant, they stay as they were written.
module RPGGen.Core.Recast

open System
open System.Text.RegularExpressions
open RPGGen.Core.Tables

/// A line of the plan. `Of`: whose own line it is (a role, a want, the front they own).
type private Line = { Of: CastKey option; Text: string }

let private any words = Regex($@"\b(?:{words})\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private masculine = any "he|him|his|himself"
let private heAlone = any "he"
let private feminine = any "she|her|hers|herself"

/// Words that say a sex, titles too. A word too many ("shaman") only leaves somebody as they were.
let private sexed =
    any
        @"\w*man|\w*boys?|\w*girls?|(?:grand|god|step)?(?:father|mother|son|daughter)s?|dad|mum|brothers?|sisters?|husbands?|wife|wives|widow(?:er)?s?|brides?|groom|uncles?|aunts?|nephews?|nieces?|lords?|lady|ladies|lad|lads|lass|sirs?|dames?|madam|kings?|queens?|princes?|dukes?|barons?|counts?|emperors?|monks?|nuns?|friars?|abbots?|masters?|mistress|matrons?|m(?:at|p)riarchs?|patriarchs?|mr|mrs|miss|males?|females?|bearded|beard|pregnant|\w+(?:tress|stess|ncess|chess|roness|bess|oddess|eress)"

/// One other person in a line, whose "his" it may be. Several people are never "he".
let private somebody =
    any
        @"some(?:one|body)|any(?:one|body)|whoever|person|child|stranger|messenger|guard|buyer|seller|collector|owner|thief|rival|captain|leader|partner|friend|merchant|noble|apprentice|assistant|victim|prisoner|witness|spirit|ghost|saint|heir|hero|debtor|creditor|traveller|traveler|smuggler|sailor|priest|cleric|hermit|informant|servant|enforcer|gondolier|bandit|scavenger|broker|official|officer|innkeeper|keeper|watcher|hunter|killer|assassin|spy|wizard|mage|witch|druid|warrior|soldier|knight|villager|farmer|miner|smith|healer|elder|chief|boss|commander|warden|judge|magistrate|mayor|governor|ruler|tyrant|god|demon|devil|dragon|beast|creature|monster|wolf|bear|horse|dog|goblin|dwarf|elf|orc|giant|corpse|body|baby|infant|orphan|urchin|youth|twin|sibling|cousin|parent|ancestor|founder|inventor|maker|navigator|clerk|scribe|scholar|notary|doge|trader|dealer|courier|carter|driver|pilot|guide|scout|sentry|student|teacher|mentor|singer|actor|poet|painter|cook|baker|butcher|tailor|weaver|miller|shepherd|trapper|thug|cultist|necromancer|ally|enemy|foe|traitor|impostor|usurper|patron|client|employer"

/// Words that could be anybody, so the person asked about too: "a man was seen".
let private anybody =
    set
        [ "someone"
          "somebody"
          "anyone"
          "anybody"
          "whoever"
          "person"
          "stranger"
          "youth"
          "body"
          "corpse"
          "victim"
          "owner"
          "traveller"
          "traveler" ]

/// Somebody else's: "the Doge's law" says nothing of the sex of who fears it.
let private anothers = Regex(@"\b\w+['’]s\b", RegexOptions.CultureInvariant)

/// More than one person under one name.
let private band =
    any
        @"group|gang|band|crew|guild|syndicate|cabal|ring|faction|collection|network|cult|sect|order|society|organi[sz]ation|family|patrol|pack|swarm|collective|company|clan|tribe|cartel|squad|team|circle|coven|crowd|pair|trio|members|people|men|women|\w+(?:ers|ors|ists|its|ards|ants|ials|ins|ates)"

// ---------- Names ----------

/// Every word that the tables write with a small letter: a name made of such words says what somebody is ("Debt Collector").
let private ordinary =
    lazy
        ([ yield! Threats.threats |> List.collect (fun row -> [ row.What; row.Driver ])
           yield! Wants.wants |> List.map _.Text
           yield! Secrets.secrets |> List.map _.Text
           yield! Places.places |> List.collect (fun row -> row.See :: row.Ask :: row.Trades)
           yield! OnTheRoad.met |> List.collect (fun row -> row.Text :: (row.People |> List.map _.Look))
           yield! Camp.seeds |> List.map _.Text
           yield! Rumours.rumours |> List.map _.Text
           yield! Things.things |> List.collect (fun row -> [ row.Nature; row.Past ])
           yield! Trades.trades |> List.map _.Trade ]
         |> List.collect (fun text -> [ for found in Regex.Matches(text, @"\b[a-z]+\b") -> found.Value ])
         |> Set.ofList)

/// Said of somebody, and not in the tables or in `Names`.
let private callings =
    set
        [ "captain"
          "elder"
          "doctor"
          "professor"
          "sergeant"
          "boss"
          "capo"
          "magistrate"
          "magister"
          "quartermaster"
          "drunken"
          "inspector"
          "chief"
          "commander"
          "warden"
          "overseer"
          "broker"
          "smuggler"
          "enforcer"
          "official"
          "tollkeeper"
          "gondolier"
          "alchemist"
          "scribe"
          "archivist"
          "librarian"
          "apprentice"
          "assassin"
          "informant"
          "urchin"
          "figure"
          "silt"
          "tide"
          "canal" ]

let private isOwn (word: string) =
    let lower = word.ToLowerInvariant()

    Char.IsUpper word[0]
    && word.Length > 2
    && not (Names.isGeneric lower || callings.Contains lower || ordinary.Value.Contains lower)

/// The part of a name that is theirs alone, as it is written: "Silas Vane" of "Captain Silas Vane the Lame". None: they are called
/// by what they are ("The Toll-Keeper", "Silt-Eye"), and that name stays.
let private ownName (name: string) : string option =
    // "the Lame", "of Saltmarsh": what is said of them.
    let front = Regex.Split(name, @"\s+(?:the|of|from)\s+")[0]
    let words = front.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

    let own =
        words
        |> List.skipWhile (isOwn >> not)
        |> List.takeWhile (fun word -> isOwn word && not (word.Contains '-'))

    if own.IsEmpty || name.StartsWith "The " then None else Some(String.concat " " own)

let private wordsOf (name: string) =
    [ for found in Regex.Matches(name, @"[\p{L}]+") -> found.Value.ToLowerInvariant() ]
    |> List.filter (fun word -> word.Length > 2 && not (List.contains word [ "the"; "and"; "old"; "von"; "van" ]))

/// Does the text name them: by any word that is theirs alone, or when they are called by what they are, by the whole of that?
let private names (name: string) (text: string) =
    match wordsOf name |> List.filter (fun word -> isOwn (string (Char.ToUpperInvariant word[0]) + word[1..])) with
    | [] -> StoryArc.repeats (Regex.Replace(name, @"^(?:the|an?)\s+", "", RegexOptions.IgnoreCase)) text
    | own ->
        let found = set (wordsOf text)
        own |> List.exists found.Contains

// ---------- The plan's lines ----------

/// Every text of the plan through `change`, with whose own line it is.
let private through (change: CastKey option -> string -> string) (events: Event list) : Event list =
    let entry (entry: CastEntry) =
        { entry with
            Role = change (Some entry.Key) entry.Role
            Wants = entry.Wants |> Option.map (change (Some entry.Key)) }

    let beat (beat: Beat) =
        { beat with
            What = change None beat.What
            Lead = change None beat.Lead
            Routes =
                beat.Routes
                |> List.map (fun route ->
                    { route with
                        Text = change None route.Text }) }

    let act (act: Act) =
        { act with
            Question = change None act.Question
            Front =
                { act.Front with
                    Name = change None act.Front.Name
                    Wants = change act.Front.Owner act.Front.Wants
                    Steps = act.Front.Steps |> List.map (change act.Front.Owner) } }

    events
    |> List.map (function
        | ArcDrafted arc ->
            ArcDrafted
                { arc with
                    Throughline = change None arc.Throughline
                    Ending = change None arc.Ending
                    Opening =
                        { arc.Opening with
                            Situation = change None arc.Opening.Situation }
                    Acts = arc.Acts |> List.map act
                    Beats = arc.Beats |> List.map beat
                    Cast = arc.Cast |> List.map entry }
        | ActDetailed(number, beats, cast) -> ActDetailed(number, beats |> List.map beat, cast |> List.map entry)
        | other -> other)

let private castOf (events: Event list) =
    events
    |> List.collect (function
        | ArcDrafted arc -> arc.Cast
        | ActDetailed(_, _, cast) -> cast
        | _ -> [])

let private arcLines (arc: Arc) =
    [ yield arc.Throughline
      yield arc.Ending
      yield arc.Opening.Situation
      for act in arc.Acts do
          yield! act.Question :: act.Front.Name :: act.Front.Wants :: act.Front.Steps
      for beat in arc.Beats do
          yield! beat.What :: beat.Lead :: (beat.Routes |> List.map _.Text)
      for entry in arc.Cast do
          yield! entry.Name :: entry.Role :: Option.toList entry.Wants ]

let private linesOf (events: Event list) : Line list =
    [ for event in events do
          match event with
          | ArcDrafted arc ->
              for text in [ arc.Throughline; arc.Ending; arc.Opening.Situation ] do
                  { Of = None; Text = text }

              for act in arc.Acts do
                  { Of = None; Text = act.Question }
                  { Of = None; Text = act.Front.Name }

                  for text in act.Front.Wants :: act.Front.Steps do
                      { Of = act.Front.Owner; Text = text }
          | _ -> ()

          let beats, cast =
              match event with
              | ArcDrafted arc -> arc.Beats, arc.Cast
              | ActDetailed(_, beats, cast) -> beats, cast
              | _ -> [], []

          for beat in beats do
              for text in beat.What :: beat.Lead :: (beat.Routes |> List.map _.Text) do
                  { Of = None; Text = text }

          for entry in cast do
              for text in entry.Role :: Option.toList entry.Wants do
                  { Of = Some entry.Key; Text = text } ]

/// Everything the story has said so far, or the player has asked for: whoever is named here is not code's to change.
let private known (world: World) (pages: Page list) : string =
    [ yield! [ world.Bible.Title; world.Bible.Genre; world.Bible.Magic; world.Bible.Limits; world.Bible.Tone ]
      for character in world.Characters.Values do
          yield! [ character.Name; character.Description; character.Concept ]
      for place in world.Locations.Values do
          yield! [ place.Name; place.Description ]
      for item in world.Items.Values do
          yield! [ item.Name; item.Description ]
      for quest in world.Quests.Values do
          yield! [ quest.Title; quest.Goal ]
      yield! world.Lore
      for brief in Option.toList world.Brief do
          yield! [ brief.Premise; brief.MainQuest ]

          for person in brief.People do
              yield! [ person.Name; person.Nature ]

          for place in brief.Places do
              yield! [ place.Name; place.About ]
      for person in world.Given @ world.KeptPeople do
          yield! [ person.Name; person.Role ]
      for hook in world.Hooks do
          yield! [ hook.Title; hook.Goal ]
      yield! world.Arc |> Option.map arcLines |> Option.defaultValue []
      for page in pages do
          yield! [ page.Input; page.Narration ] ]
    |> String.concat "\n"

// ---------- Who may be changed, and to what ----------

/// What the lines leave open for this person: nothing (they stay), a new name only, or pronouns too, also "they" when no
/// line says "he".
type private Freedom =
    | Stays
    | NameOnly
    | AnyPronouns of mayBeThey: bool

let private freedom
    (heroes: string list)
    (cast: CastEntry list)
    (lines: Line list)
    (known: string)
    (person: CastEntry)
    =
    let isBand (entry: CastEntry) =
        entry.Pronouns = Some Pronouns.They && (band.IsMatch entry.Role || entry.Name.EndsWith 's')

    let rest = cast |> List.filter (fun entry -> entry.Key <> person.Key)

    // A band or an animal is never "he".
    let others =
        heroes
        @ (rest
           |> List.filter (fun entry ->
               StoryArc.canAct entry.Kind && not (isBand entry) && entry.Pronouns <> Some Pronouns.It)
           |> List.map _.Name)

    let shared = heroes @ (rest |> List.map _.Name) |> List.exists (names person.Name)

    // "Saint Orla's Steps" is no saint.
    let sites =
        rest
        |> List.filter (fun entry -> not (StoryArc.canAct entry.Kind))
        |> List.map (_.Name >> Regex.Escape)
        |> List.sortByDescending _.Length

    let withoutSites (text: string) =
        if sites.IsEmpty then
            text
        else
            Regex.Replace(text, String.concat "|" sites, "", RegexOptions.IgnoreCase)

    let peopleIn (text: string) = [ for found in somebody.Matches(withoutSites text) -> found.Value.ToLowerInvariant() ]

    let mine = lines |> List.filter (fun line -> line.Of = Some person.Key || names person.Name line.Text)

    let saysSex (line: Line) = sexed.IsMatch(anothers.Replace(withoutSites line.Text, ""))

    /// The line has a "he", "him" or "his" that may be another's.
    let isOpen (line: Line) =
        masculine.IsMatch line.Text
        && (others |> List.exists (fun other -> names other line.Text)
            || (line.Of.IsSome && line.Of <> Some person.Key)
            || sexed.IsMatch(withoutSites line.Text)
            // Their role says once what they are themselves ("A scarred gondolier").
            || (peopleIn line.Text).Length > (if line.Text = person.Role then 1 else 0))

    /// A line that does not name them has a "he", and nothing in it says that it is somebody else.
    let mayBeTheirs (line: Line) =
        let ownWords = wordsOf person.Role

        masculine.IsMatch line.Text
        && line.Of.IsNone
        && not (names person.Name line.Text)
        && not (others |> List.exists (fun other -> names other line.Text))
        && not (
            peopleIn line.Text
            |> List.exists (fun word -> not (anybody.Contains word || List.contains word ownWords))
        )

    if
        person.Kind <> CastPerson
        || person.Bound.IsSome
        || person.Pronouns.IsNone
        || person.Pronouns = Some Pronouns.It
        || isBand person
        || shared
        || names person.Name known
    then
        Stays
    elif person.Pronouns <> Some Pronouns.He then
        // The writer's own slip stays the writer's: "Gilly (she): to prove he can".
        if mine |> List.exists (fun line -> line.Of = Some person.Key && masculine.IsMatch line.Text) then
            Stays
        else
            NameOnly
    elif
        sexed.IsMatch person.Name
        || mine |> List.exists (fun line -> saysSex line || feminine.IsMatch line.Text || isOpen line)
        || lines |> List.exists mayBeTheirs
    then
        Stays
    else
        AnyPronouns(mine |> List.forall (fun line -> not (heAlone.IsMatch line.Text)))

/// "he" as somebody else is spoken of; "his" with nothing after it is "hers" or "theirs".
let private spoken (pronouns: Pronouns) (text: string) =
    let she = pronouns = Pronouns.She

    Regex.Replace(
        text,
        @"\b(?:himself|him|he|his(?<alone>(?=\s*(?:[.,;:!?]|$)))?)\b",
        (fun (found: Match) ->
            let word =
                match found.Value.ToLowerInvariant() with
                | "he" -> if she then "she" else "they"
                | "him" -> if she then "her" else "them"
                | "himself" -> if she then "herself" else "themselves"
                | _ when found.Groups["alone"].Success -> if she then "hers" else "theirs"
                | _ -> if she then "her" else "their"

            if Char.IsUpper found.Value[0] then string (Char.ToUpperInvariant word[0]) + word[1..] else word),
        RegexOptions.IgnoreCase
    )

/// Their name wherever the text has it: whole, or by one word of it.
let private renamed (own: string) (name: string) (text: string) =
    let whole = Regex.Escape own
    let words = own.Split ' ' |> Array.filter (fun word -> word.Length > 2) |> Array.map Regex.Escape
    let pattern = String.concat "|" (Array.append [| whole |] words)
    // "Silas' debts" are "Ruvaro's debts".
    Regex.Replace(
        text,
        $@"(?<![\p{{L}}\p{{N}}])(?:{pattern})(?:(?<=s)(?<mark>['’])(?![\p{{L}}]))?(?![\p{{L}}\p{{N}}])",
        (fun (found: Match) -> if found.Groups["mark"].Success then name + found.Groups["mark"].Value + "s" else name)
    )

/// The same story changes the same people in the same way.
let private rng (world: World) (events: Event list) =
    let story =
        [ yield! world.Party |> List.map Id.character
          yield Id.location world.PartyLocation
          yield! linesOf events |> List.map _.Text ]

    Rng.forKey 323UL 0 (String.concat "|" story)

/// Names of one sound that nothing in the story is like, each with a first letter of its own.
let private newNames (rng: Rng) (taken: string) =
    let used = wordsOf taken |> List.map (fun word -> word[..2]) |> Set.ofList
    let shuffled rows = rows |> List.map (fun row -> rng.Next 1_000_000, row) |> List.sortBy fst |> List.map snd

    (shuffled PeopleNames.families).Head
    |> Rows.names
    |> List.filter (fun name -> not (used.Contains(name.ToLowerInvariant()[..2])))
    |> shuffled
    |> List.distinctBy Seq.head

/// Pronouns for the men that may be changed, from the hands of nine: where they cannot be "they", the next card.
let rec private dealt (cards: Pronouns list) (free: (CastKey * bool) list) =
    match free with
    | [] -> []
    | (key, mayBeThey) :: rest ->
        let card = cards |> List.find (fun card -> mayBeThey || card <> Pronouns.They)
        let at = cards |> List.findIndex ((=) card)
        (key, card) :: dealt (List.removeAt at cards) rest

/// The events of a plan just written (the arc, or a later act's detail), with the people whom nobody has met yet changed.
/// `world`: as it was before them.
let people (world: World) (pages: Page list) (events: Event list) : Event list =
    let cast = castOf events
    let lines = linesOf events
    let known = known world pages
    let heroes = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name

    let earlier = world.Arc |> Option.map _.Cast |> Option.defaultValue []

    match
        cast
        |> List.map (fun person -> person, freedom heroes (earlier @ cast) lines known person)
        |> List.filter (fun (_, freedom) -> freedom <> Stays)
    with
    | [] -> events
    | free ->
        let rng = rng world events
        let hands = List.init (1 + free.Length / 4) (fun _ -> Pronouns.deal rng) |> List.concat

        let pronouns =
            free
            |> List.choose (fun (person, freedom) ->
                match freedom with
                | AnyPronouns mayBeThey -> Some(person.Key, mayBeThey)
                | _ -> None)
            |> dealt hands
            |> Map.ofList

        let taken = known :: (lines |> List.map _.Text) @ (cast |> List.map _.Name) |> String.concat "\n"

        let changes =
            (free |> List.map fst, newNames rng taken)
            ||> Seq.zip
            |> Seq.map (fun (person, name) ->
                let own = ownName person.Name
                let theirs = pronouns.TryFind person.Key |> Option.orElse person.Pronouns

                person,
                {| Rename = own |> Option.map (fun own -> renamed own name) |> Option.defaultValue id
                   Pronouns = theirs
                   Speak =
                    match theirs with
                    | Some(Pronouns.She | Pronouns.They as known) when person.Pronouns = Some Pronouns.He ->
                        spoken known
                    | _ -> id |})
            |> List.ofSeq

        let change (owner: CastKey option) (text: string) =
            // Who is meant is asked of the line as it was written.
            (text, changes)
            ||> List.fold (fun line (person, change) ->
                if owner = Some person.Key || names person.Name text then
                    line |> change.Speak |> change.Rename
                else
                    line)

        let entry (entry: CastEntry) =
            match changes |> List.tryFind (fun (person, _) -> person.Key = entry.Key) with
            | Some(_, change) ->
                { entry with
                    Name = change.Rename entry.Name
                    Pronouns = change.Pronouns }
            | None -> entry

        events
        |> through change
        |> List.map (function
            | ArcDrafted arc ->
                ArcDrafted
                    { arc with
                        Cast = arc.Cast |> List.map entry }
            | ActDetailed(number, beats, cast) -> ActDetailed(number, beats, cast |> List.map entry)
            | other -> other)
