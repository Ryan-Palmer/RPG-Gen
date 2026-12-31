/// Somebody whom a page shows ("a gaunt man in a wool coat") and whose name no page has told (#582): the state names them at
/// once, and the players know only what their heroes know. Every place that the players see shows them by their look until a
/// page they are on tells their name. For what is shown and for what the players type; never for a storyteller's prompt, which
/// would then have no name to tell. docs/design/unnamed-people.md.
module RPGGen.Core.Strangers

open System
open System.Runtime.CompilerServices
open System.Text.RegularExpressions

// ---------- Is there a name to tell? ----------

let private lowerWords (text: string) =
    Regex.Matches(Text.straighten text, @"(?<![A-Za-z'-])[a-z][a-z'-]*") |> Seq.map _.Value |> Set.ofSeq

/// Work that neither the table of trades nor `PlayersView.isRole` has, from the names in saved runs.
let private otherWork =
    set
        [ "landlord"
          "landlady"
          "barkeep"
          "barkeeper"
          "bartender"
          "barmaid"
          "tapster"
          "innkeep"
          "dockhand"
          "trader"
          "tollman"
          "porter"
          "actor"
          "creditor" ]

/// The last word of each trade that code gives: "innkeeper", "digger" of a well digger.
let private trades =
    Tables.Trades.trades
    |> List.map (fun one -> one.Trade.Split ' ' |> Array.last |> _.ToLowerInvariant())
    |> Set.ofList
    |> Set.union otherWork

/// The words of somebody's name that nothing the players know of them tells: "Silas", "Holt" of Captain Holt. None for a name that says
/// what they are ("Harbour Guard", or "Pig Trainer" of one who looks like "a pig trainer"), and for no creature: a wolf is a wolf.
/// `known`: what of their description the players know (`PlayersView.knownPart`); the rest would show them a name that says it.
let private secretWords (known: Character -> string -> string) (person: Character) : Set<string> =
    let isPerson = person.StatBlock |> Option.forall Creatures.isPeoples
    let last = person.Name.Split ' ' |> Array.last

    // "Silas the Smuggler" has a name to tell.
    let isTrade =
        let isListed (word: string) = trades.Contains(word.ToLowerInvariant().TrimEnd 's')

        // Jon Carter and Mira Cooper have a name: these trades count only with nothing else that may be one.
        let isOnlyTrade () = isListed last && PlayersView.ownNames person.Name |> Set.forall isListed

        not (person.Name.Contains " the ") && (PlayersView.isRole last || isOnlyTrade ())

    // Whoever is described by the name alone has no look to go by.
    if not isPerson || isTrade || person.Visual = person.Name then
        Set.empty
    else
        // Judged without the name: its own words would make themselves known.
        let known = known { person with Name = "" }

        let told =
            [ person.Visual; known person.Description; known person.Concept ]
            |> List.map lowerWords
            |> Set.unionMany

        PlayersView.ownNames person.Name - told

// ---------- What to call them ----------

/// Words that go on with a look, each a place where a long one may end.
let private joints =
    set
        [ "in"
          "with"
          "and"
          "of"
          "on"
          "at"
          "by"
          "from"
          "to"
          "wearing"
          "whose"
          "who"
          "that"
          "like"
          "as"
          "over"
          "under"
          "for" ]

let private plain (word: string) = word.Trim ','

let private endsPart (word: string) = word.EndsWith ','

/// Does this word go on from who somebody is: "in a coat", "clutching a sack", "slumped against a crate"?
let private goesOn (word: string) = joints.Contains word || word.EndsWith "ing" || word.EndsWith "ed"

let private maxTail = 8

/// The words cut before the last joint; one word left over ("wrapped") says nothing.
let private cutBack (words: string list) =
    words
    |> List.tryFindIndexBack joints.Contains
    |> Option.map (fun joint -> List.truncate joint words)
    |> Option.filter (fun left -> left.Length > 1)
    |> Option.defaultValue []

/// What follows who they are, up to its first comma and no longer than `maxTail`. A comma may stand between two words that
/// describe one thing ("in dark, wet leather"): then that thing is left out.
let private tail (words: string list) =
    let part = words |> List.takeWhile (endsPart >> not)
    let isCut = part.Length < words.Length
    let whole = part @ (words |> List.skip part.Length |> List.truncate 1 |> List.map plain)

    let isLame (words: string list) =
        let last =
            words
            |> List.rev
            |> List.takeWhile (joints.Contains >> not)
            |> List.filter (fun word -> not (List.contains word [ "a"; "an"; "the"; "his"; "her"; "their" ]))

        last.Length < 2

    if whole.IsEmpty || not (goesOn whole.Head) then []
    elif whole.Length > maxTail then cutBack (List.truncate maxTail whole)
    elif isCut && isLame whole then cutBack whole
    else whole

/// "A gaunt man in a wool coat, clutching a sack" -> "the gaunt man in a wool coat". A look that does not begin with who it
/// is ("Clad in linen", "His eyes are wide") gives none.
let private ofLook (look: string) : string option =
    let sentence = Regex.Split((Text.straighten look).Trim(), "[.;:(]")[0]
    let bare = Regex.Replace(sentence, @"^(the|an?|one)\s+", "", RegexOptions.IgnoreCase)
    let words = bare.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

    let isWho (word: string) =
        let word = (plain word).ToLowerInvariant()
        PlayersView.isRole word && not (Cues.describes word || Names.isLook word)

    // By a word that says who they are: "a gaunt MAN in a wool coat", "a brawny dwarf SMUGGLER".
    let byWho =
        words
        |> List.tryFindIndex isWho
        |> Option.filter (fun index -> words |> List.truncate index |> List.forall (plain >> joints.Contains >> not))
        |> Option.map (fun index ->
            let before, rest = List.splitAt index words
            let who = rest |> List.takeWhile isWho
            before @ who, if who |> List.exists endsPart then [] else tail (List.skip who.Length rest))

    // Else by the article: "a chimney sweep as thin as his brush", "a tiny, translucent spirit drifting".
    let byArticle () =
        if bare = sentence then
            None
        else
            let who = words |> List.takeWhile (fun word -> not (joints.Contains(plain word)))

            let who =
                match who |> List.tryFindIndex (endsPart >> not) with
                | Some first ->
                    let more = List.skip first who
                    let part = more |> List.takeWhile (endsPart >> not)
                    let whole = part @ (more |> List.skip part.Length |> List.truncate 1)

                    List.truncate first who
                    @ List.truncate 1 whole
                    @ (whole |> List.skip 1 |> List.takeWhile (goesOn >> not))
                | None -> who

            if who.IsEmpty then None else Some(who |> List.truncate 5, [])

    byWho
    |> Option.orElseWith byArticle
    |> Option.map (fun (who, more) ->
        let first =
            match who with
            | first :: others when first.Length > 1 && not (Char.IsUpper first[1]) ->
                first.Substring(0, 1).ToLowerInvariant() + first.Substring 1 :: others
            | all -> all

        "the " + (String.concat " " (first @ more)).TrimEnd(',', ' '))

let private stranger = "the stranger"

/// What the players may call this person until they are told the name.
let look (person: Character) = ofLook person.Visual |> Option.defaultValue stranger

/// A name as a heading or a line begins with it: "The gaunt man", but "de Ville" as it is.
let heading (name: string) = if name.StartsWith("the ", StringComparison.Ordinal) then Text.capital name else name

let private ordinals = [ "second"; "third"; "fourth"; "fifth"; "sixth"; "seventh"; "eighth"; "ninth" ]

/// Two of one look are told apart: "the hooded man", "the second hooded man".
let private apart (people: Character list) : Map<CharacterId, string> =
    people
    |> List.groupBy look
    |> List.collect (fun (called, alike) ->
        alike
        |> List.mapi (fun index person ->
            let ordinal = if index = 0 then None else List.tryItem (index - 1) ordinals

            person.Id,
            match ordinal with
            | None -> called
            | Some ordinal -> $"the {ordinal} {called.Substring 4}"))
    |> Map.ofList

// ---------- Has a page told the name? ----------

/// The words a page tells: its own, and what was said at the table while it was the latest. Not its summary, which is
/// written before the page and by somebody who knows every name.
let private tells (page: Page) =
    PlayersView.ownWords page :: (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

let private isThere (id: CharacterId) (world: World) =
    world.Characters.TryFind id
    |> Option.exists (fun person -> person.Location = world.PartyLocation && not (person.Tags.Contains "hidden"))

/// Every word of the name stands in small letters after an article: "the landlady" is what she is, not what she is called.
let private tellsTrade (words: Set<string>) (text: string) =
    words
    |> Seq.forall (fun word ->
        text.Contains(word, StringComparison.Ordinal)
        && Regex.IsMatch(text, $@"\b(?:[Tt]he|[Aa]n?)\s+(?:[a-z-]+,?\s+){{0,2}}{Regex.Escape word}\b"))

/// Somebody whose name no page has told since the party met them. `Since`: the first page that shows them; None: no page has. `Named`: a page
/// before it has the name: "Find Silas" stays as it is written, and nothing says that this is the man.
type private Unknown =
    { Person: CharacterId
      Since: int option
      Named: bool }

/// Whom a page brings, and whether the plan made them: the players see nothing of those until some word names them.
let private madeOn (page: Page) =
    let made isPlanned (events: Event list) =
        events
        |> List.choose (fun event ->
            match event with
            | CharacterCreated person when person.Kind = NonPlayer -> Some(page.Number, person, isPlanned)
            | _ -> None)

    made (page.Number = 0) page.Events @ made true (page.Arced |> Option.defaultValue [])

let private joined (pages: Page list) =
    pages
    |> Seq.collect _.Events
    |> Seq.choose (fun event ->
        match event with
        | CompanionJoined person -> Some person.Id
        | _ -> None)
    |> Set.ofSeq

/// Whom an earlier book left without a name for the players: strangers from the first
/// page on, met again or not.
let private carried (pages: Page list) : Map<CharacterId, UnnamedPerson> =
    pages
    |> List.truncate 1
    |> List.collect _.Events
    |> List.collect (function
        | StrangersCarried people -> people |> List.map (fun one -> one.Who, one)
        | _ -> [])
    |> Map.ofList

let private read (pages: Page list) : Unknown list =
    // Everybody else on the first page is the players' own, or an earlier book's, but for whom the plan made.
    let plans = PlayersView.ofArc pages
    let carried = carried pages
    let companions = joined pages
    let secretWords = secretWords (PlayersView.knownPart pages)

    let mayBe =
        pages
        |> List.collect madeOn
        |> List.filter (fun (number, person, _) ->
            (number > 0 || carried.ContainsKey person.Id || plans.Contains(EntityRef.Character person.Id))
            && not (companions.Contains person.Id)
            && not (secretWords person).IsEmpty)

    if mayBe.IsEmpty then
        []
    else
        // Each page with the worlds it went through, the last of them as its words told it.
        let all =
            pages
            |> List.mapFold
                (fun world page ->
                    let worlds = Evolve.pageEvents page |> List.scan Evolve.evolve world
                    (page, worlds), List.last worlds)
                Evolve.empty
            |> fst

        mayBe
        |> List.choose (fun (number, person, isPlanned) ->
            let opens words (page: Page, worlds: World list) =
                words page |> List.exists (PlayersView.opensPerson (List.last worlds) person)

            let secret = secretWords person
            let isTold page = opens tells page || tells (fst page) |> List.exists (tellsTrade secret)

            // The plan's people are seen from the first word that has their name, a summary's too (`PlayersView.unrevealed`).
            let shown =
                if isPlanned && not (carried.ContainsKey person.Id) then
                    all
                    |> List.skipWhile (
                        opens (fun page ->
                            page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList) @ tells page)
                        >> not
                    )
                else
                    all

            // Whom the player's own words brought in ("I look for my brother Tomas"). A name typed later is a guess.
            let isPlayers () =
                all
                |> List.takeWhile (fun (page, _) -> page.Number <= number)
                |> List.exists (opens (fun page -> [ page.Input ]))

            // The storyteller often names somebody who stands there a page or two before the state has them: in its own words,
            // at that place. In a speech it is talk of somebody.
            let isSeenBefore (first: Page) place (page: Page, worlds: World list) =
                page.Number < number
                && page.Number < first.Number
                && (List.last worlds).PartyLocation = place
                && opens (PlayersView.ownWords >> Cues.outsideQuotes >> List.singleton) (page, worlds)

            let first = shown |> List.tryFind (snd >> List.exists (isThere person.Id))

            let isToldSince () =
                first
                |> Option.exists (fun (first, _) ->
                    all |> List.skipWhile (fun (page, _) -> page.Number < first.Number) |> List.exists isTold)

            let isKnown =
                isToldSince ()
                || not (carried.ContainsKey person.Id)
                   && (isPlayers ()
                       || first
                          |> Option.exists (fun (first, worlds) ->
                              all |> List.exists (isSeenBefore first (List.last worlds).PartyLocation)))

            if isKnown then
                None
            else
                Some
                    { Person = person.Id
                      Since = first |> Option.map (fst >> _.Number)
                      Named = carried.TryFind person.Id |> Option.exists _.Heard || all |> List.exists isTold })

/// What `read` made of a story, kept as long as that very list of its pages is (as `PlayersView.unrevealed` does).
let private readings = ConditionalWeakTable<Page list, Unknown list>()

let private unknown (pages: Page list) =
    if pages.IsEmpty then
        []
    else
        readings.GetValue(pages, ConditionalWeakTable<_, _>.CreateValueCallback read)

/// Those of them whom the party has met, in this book or an earlier one, and of the earlier one's whoever they have not heard of.
/// Somebody they know by name alone keeps it until they meet, as in the book before.
let private met (pages: Page list) : Unknown list =
    match unknown pages with
    | [] -> []
    | all ->
        let carried = carried pages

        all
        |> List.filter (fun one ->
            one.Since.IsSome
            || carried.TryFind one.Person |> Option.exists (fun person -> person.Met || not person.Heard))

// ---------- The world and the words as the players know them ----------

/// One name of a stranger as a text writes it, and what stands for it. `Told`: the players have read it, but not who has
/// it. `Since`: the first page that shows this stranger.
type Name =
    { Written: Regex
      Called: string
      Told: bool
      Since: int }

/// A story's strangers, for what is shown of it.
type Strangers =
    {
        /// What each is called until then.
        Called: Map<CharacterId, string>
        Names: Name list
    }

/// Nobody is a stranger.
let none = { Called = Map.empty; Names = [] }

let private written (world: World) (called: Map<CharacterId, string>) (person: Character) =
    let others =
        [ for other in world.Characters.Values do
              if not (called.ContainsKey other.Id) then
                  other.Name
          for item in world.Items.Values do
              item.Name
          for place in world.Locations.Values do
              place.Name ]
        |> List.map PlayersView.ownNames
        |> Set.unionMany

    // One word of the name alone, unless somebody or something known has it too.
    let single =
        PlayersView.ownNames person.Name
        |> Set.filter (fun word -> not (others.Contains word))
        |> Seq.map (Text.capital >> Regex.Escape)
        |> Seq.toList

    Regex.Escape(Text.straighten person.Name) :: single
    |> List.map (fun words ->
        let either = words.Replace("'", Text.apostrophe)
        Regex $@"(?<![A-Za-z0-9-])(?:[Tt]he\s+)?{either}(?![A-Za-z0-9-])")

/// The strangers after `pages`, in the world as it is then.
let ofStory (pages: Page list) (world: World) : Strangers =
    let strangers =
        met pages
        |> List.filter (fun one -> not (List.contains one.Person world.Party))
        |> List.choose (fun one -> world.Characters.TryFind one.Person |> Option.map (fun person -> one, person))

    let called = strangers |> List.map snd |> apart

    { Called = called
      Names =
        [ for one, person in strangers do
              for name in written world called person do
                  { Written = name
                    Called = called[person.Id]
                    Told = one.Named
                    Since = one.Since |> Option.defaultValue System.Int32.MaxValue } ] }

/// Whose name the players do not know as the book ends, met or not: the next book has them as strangers still.
let unnamed (pages: Page list) : UnnamedPerson list =
    match unknown pages with
    | [] -> []
    | all ->
        let carried = carried pages

        all
        |> List.map (fun one ->
            { Who = one.Person
              Met = one.Since.IsSome || carried.TryFind one.Person |> Option.exists _.Met
              Heard = one.Named })

/// `ofStory` in the world that the pages leave, which is made only when there is a stranger.
let ofPages (pages: Page list) : Strangers = if (met pages).IsEmpty then none else ofStory pages (Evolve.ofPages pages)

/// The strangers while a page is being written: its events so far (the page itself has no words yet), on a story's `pages`.
let whileWriting (pages: Page list) (input: string) (events: Event list) : Strangers =
    match List.tryLast pages with
    | None -> none
    | Some last ->
        ofPages (
            pages
            @ [ { last with
                    Number = pages.Length
                    Input = input
                    Events = events
                    Narration = ""
                    Asides = None
                    Arced = None
                    Counter = None } ]
        )

let private replaced names (text: string) =
    names
    |> List.fold
        (fun (text: string) (name: Name) ->
            name.Written.Replace(
                text,
                fun (found: Match) ->
                    let before = text.Substring(0, found.Index).TrimEnd()

                    if before = "" || ".!?“\"\n".Contains before[before.Length - 1] then
                        Text.capital name.Called
                    else
                        name.Called
            ))
        text

/// Words somebody wrote, as the players may read them: with no name that nobody told them. A name they have read is left
/// ("Find Silas"): who has it, these words do not say.
let veil (strangers: Strangers) (text: string) = replaced (strangers.Names |> List.filter (_.Told >> not)) text

/// `veil` for the words about one page. Once the stranger has been shown, "Silas steps out" would say who he is.
let veilPage (strangers: Strangers) (number: int) (text: string) =
    replaced (strangers.Names |> List.filter (fun name -> not name.Told || number >= name.Since)) text

/// Words of code about somebody it means by their name ("Silas cannot come along"): as the players know them.
let rename (strangers: Strangers) (text: string) = replaced strangers.Names text

/// One person with no name in it that nobody told: a stranger by their look.
let private hidden (strangers: Strangers) (person: Character) : Character =
    match strangers.Called.TryFind person.Id with
    | Some called ->
        { person with
            Name = called
            Visual = rename strangers person.Visual
            Description = rename strangers person.Description }
    | None ->
        { person with
            Visual = veil strangers person.Visual
            Description = veil strangers person.Description }

/// `world` with every stranger called by their look, and no untold name in what is written of it. Only to show, and to read what the players type: never to fold or
/// decide against.
let hide (strangers: Strangers) (world: World) : World =
    if strangers.Called.IsEmpty then
        world
    else
        let veil = veil strangers

        { world with
            Characters = world.Characters |> Map.map (fun _ person -> hidden strangers person)
            Items =
                world.Items
                |> Map.map (fun _ item ->
                    { item with
                        Name = veil item.Name
                        Description = veil item.Description })
            Locations =
                world.Locations
                |> Map.map (fun _ place ->
                    { place with
                        Name = veil place.Name
                        Description = veil place.Description
                        Exits = place.Exits |> List.map (fun way -> { way with Label = veil way.Label }) })
            Quests =
                world.Quests
                |> Map.map (fun _ quest ->
                    { quest with
                        Title = veil quest.Title
                        Goal = veil quest.Goal
                        Notes = quest.Notes |> List.map veil }) }

/// What the players' typed words became, read against `shown` (`hide`), with the names of `world` again: the storyteller and
/// the log know everybody. What a hero says aloud stays as it was typed.
let named (shown: World) (world: World) (actions: PlannedAction list) : PlannedAction list =
    let names =
        [ for KeyValue(id, person) in shown.Characters do
              match world.Characters.TryFind id with
              | Some known when known.Name <> person.Name -> person.Name, known.Name
              | _ -> () ]

    if names.IsEmpty then
        actions
    else
        // The longest first: "the man in a coat" is not "the man".
        let either =
            names
            |> List.map fst
            |> List.sortByDescending _.Length
            |> List.map Regex.Escape
            |> String.concat "|"

        let name = Map.ofList names

        let write (intent: string) =
            let aloud =
                match intent.IndexOfAny [| '"'; '“' |] with
                | -1 -> intent.Length
                | start -> start

            Regex.Replace(
                intent.Substring(0, aloud),
                $"(?<![A-Za-z0-9-])(?:{either})(?![A-Za-z0-9-])",
                fun (found: Match) -> name[found.Value]
            )
            + intent.Substring aloud

        actions
        |> List.map (fun action ->
            { action with
                Intent = write action.Intent })

/// The world as the players know it: what `PlayersView.world` hides, and its strangers by their look.
let known (pages: Page list) (world: World) : World = hide (ofStory pages world) (PlayersView.world pages world)

/// One person as the players know them, for every view that shows one: called by what they have read (`hide`), and told of only what they
/// have read (`PlayersView.asKnown`). The name goes first, so that an untold one is no word that they know.
let asKnown (strangers: Strangers) (world: World) (pages: Page list) : Character -> Character =
    hidden strangers >> PlayersView.asKnown world pages

/// What of a text about a person the players know (`PlayersView.knownPart`), by the same rule.
let knownPart (strangers: Strangers) (pages: Page list) : Character -> string -> string =
    let known = PlayersView.knownPart pages

    fun person text ->
        let words =
            if strangers.Called.ContainsKey person.Id then rename strangers text else veil strangers text

        known (hidden strangers person) words
