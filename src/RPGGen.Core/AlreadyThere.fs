/// "We are already there" (#589, docs/design/already-there.md): the page has the party at a place and the log has them where they
/// were. No sign in code or on the page is sure of that (log-behind-2.md, page-place-2.md), so the player says it: on the map, to the
/// DM, or as the line for the next page, which then begins there. It sets the party's place: no time, no dice.
module RPGGen.Core.AlreadyThere

open System
open System.Text.RegularExpressions

/// What a player's words say of where the party is.
type Said =
    | At of LocationId
    /// More than one place that the players know fits the name.
    | OneOf of LocationId list

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private dm = @"(?:gm|dm|(?:game|dungeon)[ -]?master|narrator|storyteller)"

let private said =
    let soft = @"(?:(?:already|still|now|actually|really|all|both|in fact|right|back)\s+)*"
    let opening = @"(?:(?:hey|hi|ok|okay|oh|wait|sorry|no|but|please|actually|look)\b[\s,.!]*)*"

    let is = $@"{soft}(?:are|is|was\s+already|were\s+already|were\s+still)\s+{soft}(?:at|in|on|inside|by)"

    let came =
        $@"{soft}(?:have\s+|has\s+)?{soft}(?:(?:arrived|come|got|gotten)\s+{soft}(?:at|in|on|to|into)|reached|entered)"

    Regex(
        $@"^\W*{opening}(?:{dm}\b[\s,:;.!–—-]*)?{opening}(?:we|the party|all of us|both of us)\s+(?:{is}|{came})\s+(?<place>[^?]+?)(?:,?\s+(?:already|now|again))?(?<tail>,?\s+(?:together\s+|along\s+)?with\s+[^?.!]+?)?(?:,?\s+(?:and\s+)?not\s+(?:at|in|on|inside|by)\s[^.!]+)?(?:,?\s+{dm})?[\s.!]*$",
        options
    )

let private wordsOf (name: string) =
    (Slug.ofName (StoryArc.bareName name)).Split('-', StringSplitOptions.RemoveEmptyEntries)
    |> List.ofArray

/// The places that the players know and mean by this name: the whole name, else its last words ("the landing"). Not
/// others of its words: "we are in the dark" is no Dark Hollow.
let private named (pages: Page list) (world: World) (name: string) : LocationId list =
    let spoken = wordsOf name
    let unknown = (Road.known pages world).Unknown

    let places =
        world.Locations.Values
        |> Seq.filter (fun place -> not (unknown.Contains place.Id))
        |> Seq.map (fun place -> place.Id, wordsOf place.Name)
        |> List.ofSeq

    let endsSo (words: string list) =
        words.Length > spoken.Length && List.skip (words.Length - spoken.Length) words = spoken

    if spoken.IsEmpty then
        []
    else
        [ (=) spoken; endsSo ]
        |> List.map (fun fits -> places |> List.filter (snd >> fits) |> List.map fst)
        |> List.tryFind (List.isEmpty >> not)
        |> Option.defaultValue []

let private saidOf (places: LocationId list) =
    match places with
    | [] -> None
    | [ place ] -> Some(At place)
    | places -> Some(OneOf places)

/// An act after the place: "and Mira lights a torch", ", we look around".
let private acts =
    Regex(@",|\band\s+(?:we|I|they|he|she|\w+\s+\w+s\s+(?:the|an?|his|her|their|to|at)|\w+(?:s|es))\b", options)

let private spelledOut (input: string) =
    let words = Regex.Replace(input.Trim(), @"['’](?=re\b)", " a", options)
    Regex.Replace(words, @"['’](?=ve\b)", " ha", options)

/// The words say where the party is, and nothing else.
let private readWhole (pages: Page list) (world: World) (input: string) : Said option =
    let found = said.Match(spelledOut input)

    if not found.Success then
        None
    else
        let place, tail = found.Groups["place"].Value, found.Groups["tail"].Value

        // A place may have "with" in its name. "We are at the mill with Tam" is at the mill; an act after it is not (`said`).
        let places =
            match named pages world (place + tail) with
            | [] when tail <> "" && not (acts.IsMatch tail) -> named pages world place
            | [] when Regex.IsMatch(tail, @"^,\s+(?:together\s+|along\s+)?with\s+[^,]+$", options) ->
                named pages world place
            | places -> places

        saidOf places

/// "We are at ...", however the words go on. Not in somebody's mouth, and not of the past.
let private opensSo =
    let opening = @"(?:(?:hey|hi|ok|okay|oh|wait|sorry|no|but|please|actually|look)\b[\s,.!]*)*"

    let soft = @"(?:(?:already|still|now|actually|really|all|both|in fact|right|back)\s+)*"

    Regex(
        $@"^[\s(]*{opening}(?:{dm}\b[\s,:;.!–—-]*)?{opening}(?:we|the party|all of us|both of us)\s+(?<said>{soft}(?:are|is)\s+{soft}(?:at|in|on|inside|by)|{soft}(?:have|has)\s+{soft}(?:(?:arrived|come|got|gotten)\s+{soft}(?:at|in|on|to|into)|reached|entered))\s+",
        options
    )

let private already = Regex(@"\balready\b", options)

/// What may follow the place's name: else the name is another one ("the cave mouth").
let private goesOn =
    Regex(
        @"^(?:\s*$|\s*[,.;:!)–—-]|\s+(?:and|with|now|again|already|together|so|then|where|when|while|as|standing|sitting|waiting|gathered|before|beside|near|out|outside|inside|under|at|in|on|by|all|both|too|right|just)\b)",
        options
    )

/// Words that take it back, or only wish it.
let private unsure =
    Regex(@"\b(?:almost|nearly|not yet|soon|if|unless|until|pretend|imagine|say that|maybe|perhaps)\b", options)

/// More of where they are, and no act: ", at the gate, with Tam", ", standing before the Mayor".
let private isScene (words: string) =
    Regex.IsMatch(
        words,
        @"^(?:[\s,]*(?:(?:right|just|all|both|now|again|already|together)\s+)*(?:(?:at|in|on|by|out|with|before|near|beside|outside|inside|under|standing|sitting|waiting|gathered|now|again|already|together|too)\b[^,.;!]*))*[\s.!]*$",
        options
    )
    && not (acts.IsMatch(words.Replace(',', ' ')))

/// The words begin by saying plainly that the party is already at a place that the players know: that sentence, the place, and
/// whether there is more in the words than where they are.
let private opens (pages: Page list) (world: World) (input: string) =
    let words = spelledOut input
    let found = opensSo.Match words

    let statement =
        Regex.Match(words.Substring found.Length, @"^(?:\b(?:St|Mr|Mrs|Dr)\.|[^.!?])*[.!?]?").Value

    if not found.Success || statement.EndsWith '?' || unsure.IsMatch statement then
        None
    else
        // The longest name first, so that "the cave mouth" is not the cave.
        let ends =
            Regex.Matches(statement, @"[\w'’-]+") |> Seq.map (fun word -> word.Index + word.Length) |> Seq.rev

        ends
        |> Seq.tryPick (fun stop ->
            match named pages world statement[.. stop - 1] with
            | [] -> None
            | places -> Some(places, statement.Substring stop))
        |> Option.filter (fun (_, after) ->
            goesOn.IsMatch after
            // Said plainly: "already at the mill", "at the mill already".
            && (already.IsMatch found.Groups["said"].Value || Regex.IsMatch(after, @"^,?\s+already\b", options)))
        |> Option.bind (fun (places, after) ->
            let rest = words.Substring(found.Length + statement.Length)

            saidOf places
            |> Option.map (fun said ->
                {| Said = said
                   Sentence = words.Substring(0, found.Length + statement.Length).Trim()
                   IsScene = isScene after
                   HasMore = not (isScene after) || rest.Trim(' ', '.', '!', '\n', '\r') <> "" |}))

/// Where these words to the DM say that the party is: "GM, we are already at the mill". They say that and nothing else: with an act
/// beside it, or a place that the players do not know, they are read as any others.
let read (pages: Page list) (world: World) (input: string) : Said option =
    readWhole pages world input
    |> Option.orElseWith (fun () -> opens pages world input |> Option.filter (_.HasMore >> not) |> Option.map _.Said)

/// Why they cannot be there.
type Bar =
    | AlreadySo
    | InAFight
    | TaleOver
    /// What holds them where they are, in words that the players know.
    | Held of string
    /// Nothing that the players know of leads there and is open.
    | NoWay
    /// More than a day's march.
    | TooFar

/// May the player say that the party is at this place? They have read the page and are believed: a hard way, a long walk, a lost roll
/// and whoever or whatever waits there do not count. What bars it is what no page may pass over: a fight, whoever or whatever holds
/// them where they are, a shut way and a march of days.
let may (pages: Page list) (world: World) (place: LocationId) : Result<unit, Bar> =
    if place = world.PartyLocation then
        Error AlreadySo
    elif World.partyDead world || StoryArc.closed world then
        Error TaleOver
    elif world.Combat.IsSome then
        Error InAFight
    else
        match Road.barred false pages world with
        | Some why -> Error(Held why)
        | None when not (world.Locations.ContainsKey place) -> Error NoWay
        | None when (Road.longMarch pages world place).IsSome -> Error TooFar
        | None when (World.shutBetween world world.PartyLocation place).IsSome || (Road.walkTo pages world place).IsNone ->
            Error NoWay
        | None -> Ok()

/// Whom the plot step took to where the log has the party since it last moved, and from where: the page had the party with them, and the
/// log was behind.
let private taken (pages: Page list) (world: World) : Map<CharacterId, LocationId> =
    let since =
        pages
        |> List.rev
        |> List.takeWhile (fun page -> not (Evolve.pageEvents page |> List.exists _.IsPartyMoved))
        |> List.rev

    let start = Evolve.ofPages (List.truncate (pages.Length - since.Length) pages)

    ((start, Map.empty), since)
    ||> List.fold (fun (before, found) page ->
        let told = Evolve.fold before page.Events

        let found =
            page.Arced
            |> Option.defaultValue []
            |> List.choose (function
                | CharacterMoved(who, place) when place = world.PartyLocation ->
                    told.Characters.TryFind who |> Option.map (fun person -> who, person.Location)
                | _ -> None)
            |> List.fold
                (fun (found: Map<_, _>) (who, from) -> if found.ContainsKey who then found else found.Add(who, from))
                found

        Evolve.fold before (Evolve.pageEvents page), found)
    |> snd

/// The party at the place, with those who always go along and whom the player's words name as with them. Whom the plot step took
/// from that very place is there again; from another, they stay, for the page may have met them where the log has the party. `words`: the player's, as far as they say where they are.
let private moves (pages: Page list) (world: World) (words: string) (place: LocationId) : Event list =
    let party = Escorted.moves [] world place
    let taken = taken pages world
    let named = Regex.Match(words, @"\bwith\s.*$", options).Value

    let goes (person: Character) =
        Cues.namesSomeone person.Name (Id.character person.Id) named || taken.TryFind person.Id = Some place

    let isMoved (person: Character) =
        party
        |> List.exists (function
            | CharacterMoved(who, _) -> who = person.Id
            | _ -> false)

    party
    @ (World.present world
       |> List.filter (fun person ->
           person.Kind = NonPlayer
           && not (List.contains person.Id world.Party)
           && person.Life <> Dead
           && person.Attitude <> Hostile
           && not (Sheet.held person)
           && not (isMoved person)
           && goes person)
       |> List.map (fun person -> CharacterMoved(person.Id, place)))

/// The DM's answer to a place, with what it changes: nothing when the party cannot be there. `words`: the player's.
let answer (pages: Page list) (world: World) (words: string) (place: LocationId) : Aside =
    let name = World.placeName world place
    let here = World.placeName world world.PartyLocation

    let told, events =
        match may pages world place with
        | Ok() ->
            $"You are at {name}, then. The map has it so now, and no time has passed.", moves pages world words place
        | Error AlreadySo -> $"You are at {name}. The map has it so too.", []
        | Error InAFight -> "Not while the fight goes on.", []
        | Error TaleOver -> "The tale has ended.", []
        | Error(Held why) -> $"""Not now: {why.Replace(" them", " you")}.""", []
        | Error NoWay ->
            $"The story has you at {here} still, and no way that you know of leads from there to {name} and is open.",
            []
        | Error TooFar ->
            $"The story has you at {here} still, and {name} is more than a day's march away. You have yet to go there: by the map, or in your own words.",
            []

    { Question = words.Trim()
      Answer = told
      Requested = []
      Rejected = []
      Events = events }

/// A line for the next page that is the DM's to answer, as it says where the party is: with nothing else in it; or when they cannot be
/// there, or more than one place fits. Then only that sentence is put, no page is written and the words are there to send again.
let put (pages: Page list) (world: World) (isToDm: bool) (input: string) : SheetTalk.PutToDm option =
    if isToDm && (read pages world input).IsSome then
        Some(SheetTalk.whole input)
    else
        opens pages world input
        |> Option.bind (fun opened ->
            if not opened.HasMore then
                Some(SheetTalk.whole input)
            else
                match opened.Said with
                | At place ->
                    match may pages world place with
                    | Ok()
                    | Error AlreadySo -> None
                    | Error _ ->
                        Some(
                            SheetTalk.whole (
                                if opened.IsScene then
                                    opened.Sentence
                                else
                                    $"We are already at {World.placeName world place}."
                            )
                        )
                | OneOf _ when opened.IsScene -> Some(SheetTalk.whole opened.Sentence)
                | OneOf _ -> None)

/// The words say first that the party is already at a place, and then what they do there: the page begins there. What the DM would say
/// to the first, with its moves.
let begins (pages: Page list) (world: World) (input: string) : Aside option =
    opens pages world input
    |> Option.bind (fun opened ->
        match opened.Said with
        | At place when opened.HasMore && (may pages world place).IsOk ->
            Some(answer pages world opened.Sentence place)
        | _ -> None)

/// The DM's question when more than one place fits.
let which (world: World) (places: LocationId list) : string =
    match places |> List.map (World.placeName world) |> List.distinct with
    | [ name ] -> $"There is more than one {name}. Press the right one on the map, then \"We are already there\"."
    | names ->
        let all = String.concat ", " (List.take (names.Length - 1) names)
        $"Which do you mean: {all} or {List.last names}? Tell me its whole name, or press it on the map, then \"We are already there\"."

/// Another place that the last page names, where the party may be by it: where it has them come, else what the player's words or the
/// page name outside speech. Only one that the player would be believed of.
let private namedElsewhere (pages: Page list) (world: World) : Location option =
    let here = StoryArc.bareName (World.placeName world world.PartyLocation)
    let isIn (text: string) (name: string) = Regex.IsMatch(text, $@"\b{Regex.Escape name}\b", options)

    match List.tryLast pages with
    | None -> None
    | Some page ->
        let unknown = (Road.known pages world).Unknown
        let told = Cues.outsideQuotes page.Narration

        let places =
            world.Locations.Values
            |> Seq.filter (fun place ->
                let name = StoryArc.bareName place.Name

                place.Id <> world.PartyLocation
                && not (isIn here name || isIn name here)
                && not (unknown.Contains place.Id)
                && not (World.isRoadside world place.Id))
            |> Seq.sortByDescending _.Name.Length
            |> List.ofSeq

        let signs: (Location -> bool) list =
            [ fun place -> PageAndLog.arrives world place.Id told
              fun place -> isIn (Cues.outsideQuotes page.Input) (StoryArc.bareName place.Name)
              fun place -> isIn told (StoryArc.bareName place.Name) ]

        let mayBe (place: Location) = (may pages world place.Id).IsOk

        // "Back at the yard, Tam climbs ...", and the page after it names no place: the player's words since the log last moved.
        let earlier =
            pages
            |> List.rev
            |> List.takeWhile (fun page -> not (Evolve.pageEvents page |> List.exists _.IsPartyMoved))
            |> List.truncate 4
            |> List.map (_.Input >> Cues.outsideQuotes)

        signs
        |> List.tryPick (fun isNamed -> places |> List.tryFind (fun place -> isNamed place && mayBe place))
        |> Option.orElseWith (fun () ->
            earlier
            |> List.tryPick (fun words ->
                places |> List.tryFind (fun place -> isIn words (StoryArc.bareName place.Name) && mayBe place)))

/// The far place for which the last page's words took the road, when the log has the party where they were: the plain going, which sets
/// them on it.
let private roadTaken (pages: Page list) (world: World) : string option =
    pages
    |> List.tryLast
    |> Option.filter (fun page ->
        Regex.IsMatch(page.Input, @"\b(?:roads?|journey|travel\w*|set (?:off|out)|walk|camp\w*)\b", options)
        && not (Evolve.pageEvents page |> List.exists _.IsPartyMoved))
    |> Option.bind (fun page ->
        let words = Cues.outsideQuotes page.Input

        Seq.append (world.Regions |> Seq.map _.Name) (world.Locations.Values |> Seq.map _.Name)
        |> Seq.filter (fun name -> Regex.IsMatch(words, $@"\b{Regex.Escape(StoryArc.bareName name)}\b", options))
        |> Seq.sortByDescending _.Length
        |> Seq.tryFind (fun name -> (PartyMove.travelsTo pages world $"We go to {name}.").IsSome))

/// The answer to "Where are we?": where the log has them, and, when the last page names another place, what to say if they are there.
let whereText (pages: Page list) (world: World) : string =
    let here = $"You are at {World.placeName world world.PartyLocation}."

    match namedElsewhere pages world with
    | Some place -> $"{here} If the page has you at {place.Name}, say \"We are already at {place.Name}\"."
    | None ->
        match roadTaken pages world with
        | Some name -> $"{here} If the page has you on the road to {name}, say \"We go to {name}\"."
        | None -> here

/// The DM's answer, unless it has the party at a place where the log has not: "You are standing on Upturned Street" to somebody who says or
/// asks so. Then what is told is where the log has them, and how the player puts it right.
let corrected (pages: Page list) (world: World) (aside: Aside) : Aside =
    let isIn (text: string) (name: string) = Regex.IsMatch(text, $@"\b{Regex.Escape name}\b", options)

    let here = World.placeName world world.PartyLocation

    let asksWhere =
        Regex.IsMatch(aside.Question, @"\bwhere (?:are|exactly are) (?:we|the party)\b", options)

    let saysWhere =
        Regex.IsMatch(aside.Question, @"\b(?:we|the party)(?: \w+)? (?:are|is|have)\b|\bwe['’](?:re|ve)\b", options)

    let unknown = lazy (Road.known pages world).Unknown

    let isTold (place: Location) =
        let name = StoryArc.bareName place.Name

        place.Id <> world.PartyLocation
        && not (isIn here name)
        && (asksWhere || (saysWhere && isIn aside.Question name))
        && Regex.IsMatch(
            aside.Answer,
            $@"\b(?:you|the party)(?: are|['’]re| stand| is| have (?:arrived|come|reached))(?: \w+ly| already| now| still| both| all)*(?: standing| back| gathered| sitting| waiting)?(?: right| just)? (?:at|in|on|inside|to|by)? ?(?:the )?{Regex.Escape name}\b",
            options
        )
        && not (unknown.Value.Contains place.Id)

    match world.Locations.Values |> Seq.tryFind isTold with
    | None -> aside
    | Some place ->
        // Only what will be believed: else the two answers send the player round in a circle.
        let way =
            if (may pages world place.Id).IsOk then
                $"If you are at {place.Name} already, say just that, \"We are already at {place.Name}\", or press it on the map."
            else
                $"You have yet to go to {place.Name}: by the map, or in your own words."

        { aside with
            Answer = $"The story has you at {here}. {way}"
            Requested = []
            Events = [] }
