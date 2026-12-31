/// Who goes along when the party moves, though not of it (#483), and who waits where they were told to (#604). Every move of the
/// party asks here: a walk, a journey and a flight.
module RPGGen.Core.Escorted

open System
open System.Text.RegularExpressions

/// Does a quest give the party the job of bringing this person somewhere: "Escort the weaver", "Bring Old Tam home"? Not
/// "Bring Tam the letter", "Help Old Tam to move the crate", nor "Bring Vane to justice".
let private isToBring (person: Character) (others: Character list) (quest: Quest) =
    // "the weaver" is the Cheerful Weaver, unless another weaver is here.
    let short (one: Character) = one.Name.Split ' ' |> Array.last
    let full = Regex.Replace(person.Name, "^The ", "")

    let names =
        if
            others
            |> List.exists (fun other -> String.Equals(short other, short person, StringComparison.OrdinalIgnoreCase))
        then
            [ full ]
        else
            [ full; short person ]

    let name = names |> List.map Regex.Escape |> String.concat "|" |> sprintf "(?:%s)"

    Regex.IsMatch(
        $"{quest.Title}. {quest.Goal}",
        @"\b(?:(?:escort|accompany)\s+(?:the\s+)?"
        + name
        + @"\b(?!['’]s)|(?:bring|take|walk|guide|lead)\s+(?:the\s+)?"
        + name
        + @"\s+(?:(?:back|home|safely|safe|across|through)\b|to\b(?!\s+(?:justice|task|heel)\b)))",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Is the party at the place that a quest leads to?
let private isAtItsEnd (world: World) (quest: Quest) =
    let place = Regex.Escape(Regex.Replace(world.Locations[world.PartyLocation].Name, "^The ", ""))

    Regex.IsMatch(
        $"{quest.Title}. {quest.Goal}",
        @"\b(?:to|into|reach|reaches)\s+(?:the\s+)?" + place + @"\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Is this person where they were told to wait, with the party not back since?
let isWaiting (world: World) (person: Character) = world.Waiting.TryFind person.Id = Some person.Location

/// Those outside the party who travel with it (#483): somebody here whom an open quest gives it to bring, by name, until it
/// is at the place that the quest leads to. A companion is of the party and moves as a member. Anybody else stays: words
/// alone ("we will walk you to the ford") are no mark that code can trust, and a wrong one drags a stranger along. So does
/// whoever is held or cannot act, and whoever was told to wait. The party's own prisoner is led along (docs/design/bound.md).
let along (world: World) : Character list =
    let jobs =
        world.Quests.Values
        |> Seq.filter (fun quest -> quest.Status = Active && not (isAtItsEnd world quest))
        |> Seq.toList

    let here =
        [ for person in world.Characters.Values do
              if
                  person.Location = world.PartyLocation
                  && person.Kind = NonPlayer
                  && person.Life = Alive
                  && person.Attitude <> Hostile
                  && not (List.contains person.Id world.Party)
              then
                  person ]

    here
    |> List.filter (fun person ->
        let others = here |> List.filter (fun other -> other.Id <> person.Id)

        not (isWaiting world person)
        && (World.isBound world person
            || (Sheet.canAct person && not (Sheet.held person) && jobs |> List.exists (isToBring person others))))

/// Can they be left alone here: no foe who is up stands by?
let private isQuiet (world: World) =
    not (
        world.Characters.Values
        |> Seq.exists (fun other ->
            other.Location = world.PartyLocation
            && other.Attitude = Hostile
            && Sheet.canAct other
            && not (Sheet.held other))
    )

/// The companions who stay when the party goes, for they were told to wait here (#582). Nobody stays who is down, nor with
/// foes, nor when nobody else could go on.
let staying (world: World) : Character list =
    let told, others =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.partition (fun person -> person.Joined.IsSome && person.Life = Alive && isWaiting world person)

    let canGoOn (person: Character) = Sheet.canAct person && not (World.isAnimal person)

    if isQuiet world && List.exists canGoOn others then told else []

/// What a page's facts say of a companion who waited, once they are together.
let isBack = "had waited as they were asked, and is with the party again"

/// These events, and what a companion missed whom they bring together with the party.
let reunited (world: World) (events: Event list) : Event list =
    let after = Evolve.fold world events

    events
    @ (after.Party
       |> List.filter (fun id -> not (List.contains id world.Party))
       |> List.collect (Companions.caughtUp after))

/// The shortest walk to `place` from where the party is, over ways that are not shut and places that `isOpen` allows, with its
/// start and its end; nothing but the start when no way leads there.
let private walkOver (world: World) (isOpen: Exit -> bool) (place: LocationId) : LocationId list =
    let next (path: LocationId list) =
        world.Locations.TryFind path.Head
        |> Option.map _.Exits
        |> Option.defaultValue []
        |> List.filter (fun way -> not (way.Tags.Contains "locked") && isOpen way)
        |> List.map (fun way -> way.To :: path)

    let rec search (seen: Set<LocationId>) (paths: LocationId list list) =
        match paths |> List.tryFind (fun path -> path.Head = place) with
        | Some path -> List.rev path
        | None ->
            match
                paths
                |> List.collect next
                |> List.distinctBy List.head
                |> List.filter (fun path -> not (seen.Contains path.Head))
            with
            | [] -> [ world.PartyLocation ]
            | further -> search (Set.union seen (further |> List.map List.head |> Set.ofList)) further

    search (Set.singleton world.PartyLocation) [ [ world.PartyLocation ] ]

/// The walk that code knows they took: the shortest one, by a hidden way only when no other leads there, without the places that
/// another walk of the same length goes round.
let private walkTo (world: World) (place: LocationId) : LocationId list =
    let isFound (path: LocationId list) = List.last path = place
    let isShown (way: Exit) = not (way.Tags.Contains "hidden")

    let isOpen = if isFound (walkOver world isShown place) then isShown else (fun _ -> true)

    let path = walkOver world isOpen place

    let isSure passed =
        passed = world.PartyLocation
        || passed = place
        || (let other = walkOver world (fun way -> isOpen way && way.To <> passed) place
            not (isFound other) || other.Length > path.Length)

    path |> List.filter isSure

/// The companions who wait on this walk, at a place on it or at a stop beside one of its roads.
let private passedOn (world: World) (path: LocationId list) : Character list =
    let ways = List.pairwise path

    let isBeside place =
        world.Stops
        |> List.exists (fun stop ->
            stop.Place = place
            && ways |> List.exists (fun way -> way = (stop.From, stop.Next) || way = (stop.Next, stop.From)))

    world.Characters.Values
    |> Seq.filter (fun person ->
        World.isAway world person
        && person.Life <> Dead
        && (List.contains person.Location path || isBeside person.Location))
    |> Seq.toList

/// `moves` over the path that the party takes, its start and its end with it: whoever waits on it is taken along (#582).
let movesOver (path: LocationId list) (ops: Op list) (world: World) (place: LocationId) : Event list =
    let isMovedBy person =
        ops
        |> List.exists (function
            | MoveCharacter(who, _) -> who = person
            | _ -> false)

    let stays = staying world |> List.map _.Id

    PartyMoved(place, world.Party |> List.filter (fun id -> not (List.contains id stays)))
    :: [ for person in along world do
             if person.Location <> place && not (isMovedBy person.Id) then
                 CharacterMoved(person.Id, place)
         for person in passedOn world path do
             if person.Location <> place then
                 CharacterMoved(person.Id, place) ]
    @ Prisoners.gone world place
    |> reunited world

/// The party's move by the shortest walk, with those who go along and without those who stay. `ops`: the answer's, which may
/// say itself where one of them goes.
let moves (ops: Op list) (world: World) (place: LocationId) : Event list =
    movesOver (walkTo world place) ops world place

// ---------- Told to wait ----------

let private waits = set [ "wait"; "waits"; "stay"; "stays"; "remain"; "remains" ]
let private leaves = set [ "leave"; "leaves"; "leaving" ]
let private denials = set [ "not"; "never"; "t"; "cannot"; "nobody"; "without" ]
let private us = set [ "us"; "me"; "them" ]

let private takes =
    set
        [ "walk"
          "walks"
          "take"
          "takes"
          "bring"
          "brings"
          "lead"
          "leads"
          "guide"
          "guides"
          "fetch"
          "fetches" ]

let private escorts = set [ "escort"; "escorts"; "accompany"; "accompanies" ]
let private carries = Set.unionMany [ takes; escorts; set [ "see"; "sees" ] ]

let private goes =
    Set.union carries (set [ "go"; "goes"; "travel"; "travels"; "ride"; "rides"; "return"; "returns" ])

let private comes = set [ "come"; "comes"; "follow"; "follows" ]
let private setsOut = Set.union goes (set [ "set"; "sets"; "head"; "heads" ]) - carries

/// Between a name and what is done, these say that somebody else does it: "Tobin, we stay here".
let private others = set [ "we"; "i"; "and" ]

/// Before a name, these say that it is not the one who waits: "wait here until Tobin wakes".
let private beside = set [ "until"; "with"; "for"; "while"; "by" ]

/// What follows somebody who is taken along: "take Tobin to Kiln", not "take Tobin's hand" nor "bring Tobin a cup".
let private onward =
    set [ "to"; "home"; "along"; "back"; "with"; "into"; "across"; "through"; "on"; "out"; "and"; "safely" ]

/// The words of each sentence in order, lower case. A question tells nobody anything, nor does an "if" or a "should".
let private sentences (text: string) =
    text.ToLowerInvariant().Split([| '.'; '!'; ';' |])
    |> Array.toList
    |> List.map (fun sentence ->
        // Only what comes after the last question mark is no question.
        sentence.Split '?'
        |> Array.last
        |> String.map (fun letter -> if Char.IsLetterOrDigit letter then letter else ' ')
        |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> List.ofArray)
    |> List.filter (fun words -> not (List.contains "if" words || List.contains "should" words))

/// What follows each word that passes the test, `count` words at most.
let private after count test (words: string list) =
    words
    |> List.indexed
    |> List.filter (snd >> test)
    |> List.map (fun (index, _) -> words |> List.skip (index + 1) |> List.truncate count)

/// What may follow "stay behind", for it to be an order: not "behind Mira".
let private behindAlone =
    set [ "and"; "while"; "here"; "with"; "then"; "until"; "for"; "when"; "we"; "i"; "to" ]

/// "[Tobin] and Mira [wait here]", "[Tobin] and the others": more people who are here, and nobody else's doing.
let private isList (isHere: string -> bool) (between: string list) =
    match List.tryHead between, List.tryLast between with
    | Some "and", Some last ->
        last <> "and"
        && between |> List.forall (fun word -> word = "and" || word = "the" || word = "others" || isHere word)
    | _ -> false

/// Do these words bid somebody to wait where the party is now? Only a plain order counts, with "here", "behind", "until" or
/// "for us" straight after the waiting: "the weaver waits here", "Tobin, stay behind", "we leave him here". "Stay close to
/// us", "wait there" and any no in the sentence do not. A miss leaves all as it was; a wrong yes leaves somebody behind.
/// `isHere`: a word for somebody who is here, for "Tobin and Mira, wait here".
let private bids (isThem: string -> bool) (isHere: string -> bool) (words: string list) =
    // "Take the weaver to Kiln and ask her to wait for us": not here.
    let hasGone = lazy (words |> List.takeWhile (waits.Contains >> not) |> List.exists goes.Contains)

    let isOrder rest =
        match rest with
        | "behind" :: "with" :: next :: _ when us.Contains next -> false
        // "Tobin stays behind Mira as we go": he goes too.
        | "behind" :: next :: _ -> behindAlone.Contains next
        | "here" :: "with" :: next :: _ when us.Contains next -> false
        | ("here" | "behind") :: _ -> true
        // "He waits until the guard has passed, then we slip in": all of them do.
        | "until" :: ("we" | "they" | "i") :: _
        | "until" :: "the" :: "party" :: _ -> not hasGone.Value
        | "for" :: next :: _ -> us.Contains next && not hasGone.Value
        | _ -> false

    let waitsNext (next: string list) =
        match next |> List.tryFindIndex waits.Contains with
        | Some found ->
            let between = List.take found next

            isOrder (List.skip (found + 1) next)
            && ((found < 3 && not (between |> List.exists others.Contains)) || isList isHere between)
        | None -> false

    let isLeft (next: string list) =
        match next with
        | "behind" :: rest -> rest |> List.truncate 3 |> List.exists isThem
        | _ ->
            match next |> List.truncate 4 |> List.tryFindIndex isThem with
            // "We leave with Tobin close behind."
            | Some found when not (List.take found next |> List.contains "with") ->
                next
                |> List.skip (found + 1)
                |> List.truncate 2
                |> List.exists (fun word -> word = "here" || word = "behind")
            | _ -> false

    let isNamed (rest: string list) =
        match rest |> List.truncate 4 |> List.tryFindIndex isThem with
        | Some found ->
            List.take found rest
            |> List.filter ((<>) "the")
            |> List.tryLast
            |> Option.forall (beside.Contains >> not)
        | None -> false

    let isCalled =
        match words with
        | first :: rest when waits.Contains first -> isOrder rest && isNamed rest
        | _ -> false

    not (words |> List.exists denials.Contains)
    && (isCalled
        || words |> after 9 isThem |> List.exists waitsNext
        || words |> after 7 leaves.Contains |> List.exists isLeft)

/// They are the one who comes: "we ask Tobin to come", "come with us, Tobin". Not "we nod to Tobin and follow the tracks".
let private isComing (isThem: string -> bool) (words: string list) =
    words
    |> after 4 isThem
    |> List.exists (fun next ->
        match next |> List.tryFindIndex comes.Contains with
        | Some found -> not (List.take found next |> List.exists others.Contains)
        | None -> false)
    || (words |> List.tryHead |> Option.exists comes.Contains
        && words |> List.truncate 5 |> List.exists isThem)

/// Do these words take somebody along, from where they were to wait: "Tobin, come along", "we escort Tobin to Kiln", "we set
/// out with Tobin"? Not "Mira talks with Tobin".
let private fetches (isThem: string -> bool) (words: string list) =
    let isTaken next =
        match next |> List.tryFindIndex isThem with
        | Some found when found < 3 -> next |> List.skip (found + 1) |> List.tryHead |> Option.forall onward.Contains
        | _ -> false

    let isWith next = next |> after 3 ((=) "with") |> List.exists (List.exists isThem)

    // "Tobin, let's go": he is spoken to.
    let isCalled =
        words |> List.windowed 3 |> List.contains [ "let"; "s"; "go" ]
        && (isThem (List.head words) || isThem (List.last words))

    /// "We leave Tobin and follow the path", "Tobin waits while we follow it".
    let stays =
        words
        |> after 4 leaves.Contains
        |> List.exists (fun next ->
            match next |> List.tryFindIndex isThem with
            | Some found -> not (List.take found next |> List.contains "with")
            | None -> false)
        || words |> after 3 isThem |> List.exists (List.exists waits.Contains)

    let leavesWith =
        words
        |> after 4 leaves.Contains
        |> List.exists (fun next -> List.tryHead next = Some "with" && List.exists isThem next)

    List.exists isThem words
    && not (words |> List.exists denials.Contains)
    && ((not stays && (isCalled || isComing isThem words || leavesWith))
        || words |> after 3 escorts.Contains |> List.exists (List.exists isThem)
        || words |> after 4 takes.Contains |> List.exists isTaken
        || words |> after 12 setsOut.Contains |> List.exists isWith)

/// The words that name somebody: their own names, and the last word ("weaver" for the Cheerful Weaver); an animal's kind.
let private namesOf (person: Character) =
    let last = person.Name.ToLowerInvariant().Split ' ' |> Array.last

    let kind =
        match person.StatBlock with
        | Some "mastiff" -> [ "dog" ]
        | Some key when World.isAnimal person -> [ key.Split '-' |> Array.last ]
        | _ -> []

    PlayersView.ownNames person.Name
    |> Set.map _.ToLowerInvariant()
    |> Set.add last
    |> Set.union (Set.ofList kind)

/// Do the words take somebody along to where they part: "we walk Hilde home and say goodbye there"?
let partsThere (person: Character) (input: string) =
    let names = namesOf person

    sentences input
    |> List.exists (fun words ->
        List.contains "there" words
        || words |> after 3 carries.Contains |> List.exists (List.exists names.Contains))

/// The living who are where the party is.
let private besideParty (world: World) =
    world.Characters.Values
    |> Seq.filter (fun person -> person.Location = world.PartyLocation && person.Life = Alive)
    |> Seq.toList

/// Do the words name this person, by the whole name or by any part of it that nobody else here has: "ferryman" for the Silent
/// Ferryman, unless another ferryman stands by? A word that only describes is no such part: "Mira is silent". It only means being
/// asked about.
let isMeant (world: World) (input: string) (person: Character) : bool =
    let partsOf (one: Character) =
        namesOf one
        + (Cues.ownNamingWords one.Name
           |> List.map _.ToLowerInvariant()
           |> List.filter PlayersView.address.Contains
           |> Set.ofList)

    let others =
        besideParty world
        |> List.filter (fun other -> other.Id <> person.Id)
        |> List.map partsOf
        |> Set.unionMany

    PlayersView.named person.Name input
    || not (Set.intersect (partsOf person - others) (Cues.words input)).IsEmpty

/// Is a word one for this person? "She" is somebody only when nobody else here may be meant, a hero neither.
let private isWordFor (world: World) (person: Character) =
    let isShared =
        besideParty world
        |> List.exists (fun other -> other.Id <> person.Id && other.Pronouns = person.Pronouns)

    match person.Pronouns with
    | Some Pronouns.She when not isShared -> (namesOf person + set [ "she"; "her" ]).Contains
    | Some Pronouns.He when not isShared -> (namesOf person + set [ "he"; "him" ]).Contains
    | _ -> (namesOf person).Contains

/// "Cut Rook loose", "hand Rook over", "leave Rook": they are no longer led.
let private partings =
    Set.union
        leaves
        (set
            [ "let"
              "lets"
              "cut"
              "cuts"
              "free"
              "frees"
              "release"
              "releases"
              "untie"
              "unties"
              "hand"
              "hands"
              "give"
              "gives" ])

/// Where the words let somebody go, hand them over or leave them, on a page that goes from `here` to `there`: true for there, None
/// when they do not say. "We take Rook to the mill and cut him loose" is there, "we cut Rook loose and walk to the mill" here.
let private saysThere (world: World) (person: Character) (here: string) (there: string) (text: string) : bool option =
    let told = sentences text

    // "Leave him behind": whom else would they leave, tie up or hand over? "He" may be a hero.
    let isThem word =
        isWordFor world person word
        || person.Pronouns
           |> Option.exists (fun pronouns -> (Pronouns.written pronouns).Split '/' |> Array.last = word)

    let words = List.concat told

    /// Where in the words each naming of the place begins.
    let namings (place: string) =
        let name = StoryArc.bareName place |> sentences |> List.concat

        words
        |> List.windowed (max 1 name.Length)
        |> List.indexed
        |> List.filter (snd >> (=) name)
        |> List.map fst

    let theirs = words |> List.indexed |> List.filter (snd >> isThem) |> List.map fst

    match namings there, theirs with
    | goal :: _, first :: _ ->
        let isBehind =
            words |> List.skip goal |> List.contains "behind"
            || namings here |> List.exists (fun index -> index > goal)

        let before = List.take goal words

        /// "We cut Rook loose and walk to the mill": whatever is said of him later.
        let isParted = before |> after 4 partings.Contains |> List.exists (List.exists isThem)

        /// "Let Rook go at the mill", and not "let Rook go and sleep in the mill".
        let isAt () =
            let between = before |> List.skip (List.findBack ((>) goal) theirs + 1)

            between.Length <= 5
            && not (List.contains "and" between)
            && between |> List.exists (set [ "at"; "in"; "inside"; "outside"; "near" ]).Contains

        /// "We take Rook up to the mill."
        let isTaken () =
            told
            |> List.exists (
                List.filter (fun word -> not (List.contains word [ "up"; "down"; "over" ])) >> fetches isThem
            )

        Some(
            not isBehind
            && ((first < goal && isAt ()) || (not isParted && (List.last theirs > goal || isTaken ())))
        )
    | _ -> None

/// Whether somebody whom a travelling page frees, hands over or leaves was left where the party has come to: as the player's
/// line has it, else the beat, else the order of the answer's own ops. Else it was where the page began, or where the words had
/// already walked to (`walked`) when the rest of them was done. `before`: as the page began.
let leftThere
    (before: World)
    (after: World)
    (walked: bool)
    (ops: Op list)
    (input: string)
    (beat: string)
    (who: CharacterId)
    : bool =
    let here = World.placeName before before.PartyLocation
    let there = World.placeName after after.PartyLocation

    let isFirstGoing () =
        let freed = ops |> List.tryFindIndex ((=) (RemoveCondition(who, Restrained)))

        let gone =
            ops
            |> List.tryFindIndex (function
                | MoveParty _ -> true
                | CreateLocation place -> place.PartyEntersNow
                | _ -> false)

        Option.map2 (<) gone freed |> Option.defaultValue walked

    before.PartyLocation <> after.PartyLocation
    && (before.Characters.TryFind who
        |> Option.bind (fun person ->
            let says = saysThere before person here there
            says input |> Option.orElseWith (fun () -> says beat))
        |> Option.defaultWith isFirstGoing)

/// Whom the player's words tell to wait here, and whom they fetch again; a companion too: one may part on this very page.
/// In a fight "stay behind" is no farewell.
let toldToWait (world: World) (input: string) : Event list =
    if world.Combat.IsSome then
        []
    else
        let told = sentences input
        let here = besideParty world |> List.map namesOf |> Set.unionMany

        [ for person in besideParty world do
              if person.Kind = NonPlayer || person.Joined.IsSome then
                  let isThem = isWordFor world person

                  if told |> List.exists (bids isThem here.Contains) then
                      WaitSet(person.Id, Some person.Location)
                  elif isWaiting world person && told |> List.exists (fetches isThem) then
                      WaitSet(person.Id, None) ]

let private firstSentence = Regex @"^[^.!;?]*[.!;]\s*"

/// The player's words after the sentences they begin with that only tell somebody here to wait: "Weaver, wait here. We go into the
/// barn" goes into the barn. "While we search" tells of an act too, so it stays.
[<TailCall>]
let rec afterOrders (world: World) (input: string) : string =
    let first = firstSentence.Match input
    let here = besideParty world |> List.map namesOf |> Set.unionMany

    let isOrder (words: string list) =
        not (List.contains "while" words)
        && besideParty world
           |> List.exists (fun person ->
               (person.Kind = NonPlayer || person.Joined.IsSome)
               && bids (isWordFor world person) here.Contains words)

    match sentences first.Value |> List.filter (List.isEmpty >> not) with
    | [ words ] when first.Success && isOrder words -> afterOrders world (input.Substring first.Length)
    | _ -> input

/// Do the words call them over: "Magnus, come up to us!", "come here, Magnus", "we call to Magnus to come"? Not "come on, Magnus
/// needs us", where the party goes to him.
let private callsOver (isThem: string -> bool) (words: string list) =
    let between = set [ "to"; "please"; "now"; "and"; "you"; "can"; "over"; "back"; "up"; "down"; "here" ]
    let beforeName = between + set [ "along"; "us"; "with" ]
    let afterName = between + set [ "we"; "quick"; "quickly" ]

    let isBidden (next: string list) =
        match next |> List.tryFindIndex (fun word -> word = "come" || word = "comes") with
        | Some found -> List.take found next |> List.forall between.Contains
        | None -> false

    let isCalled =
        match words with
        | "come" :: rest ->
            match rest |> List.skipWhile beforeName.Contains with
            | name :: next when isThem name ->
                next |> List.tryHead |> Option.forall (fun word -> isThem word || afterName.Contains word)
            | _ -> false
        | _ -> false

    not (
        words
        |> List.exists (fun word ->
            denials.Contains word || waits.Contains word || beside.Contains word && word <> "with")
    )
    && (isCalled || words |> after 5 isThem |> List.exists isBidden)

/// What may follow "come" in a sentence that only calls somebody over.
let private calling =
    set
        [ "come"
          "here"
          "over"
          "to"
          "us"
          "me"
          "back"
          "up"
          "down"
          "along"
          "with"
          "now"
          "quick"
          "quickly"
          "please" ]

/// Are they spoken to and then called, in two sentences: "Ferryman, on your feet! Come here, come to us!"? The second names nobody.
let private isBeckoned (isThem: string -> bool) (input: string) =
    let wordsOf (text: string) = Regex.Matches(text, @"[\p{L}0-9]+") |> Seq.map _.Value |> Seq.toList

    /// "Ferryman, on your feet", "the ferryman", "up with you, ferryman".
    let isAddress (sentence: string) =
        let parts = sentence.Split ',' |> Array.map wordsOf |> Array.filter (List.isEmpty >> not)

        let isName (part: string list) =
            match part |> List.filter ((<>) "the") with
            | [ name ] -> isThem name
            | _ -> false

        [ Array.tryHead parts; Array.tryLast parts ] |> List.choose id |> List.exists isName

    let isCall (sentence: string) =
        match wordsOf sentence with
        | "come" :: next :: rest -> next :: rest |> List.forall calling.Contains
        | _ -> false

    Regex.Split(input.ToLowerInvariant(), "[.!?;\"“”]+")
    |> Array.filter (wordsOf >> List.isEmpty >> not)
    |> Array.pairwise
    |> Array.exists (fun (first, second) -> isAddress first && isCall second)

let private isCalled (world: World) (input: string) : Character list =
    let told = sentences input

    world.Characters.Values
    |> Seq.filter (fun person ->
        World.isAway world person
        && Sheet.canAct person
        && (told |> List.exists (callsOver (namesOf person).Contains)
            || isBeckoned (namesOf person).Contains input))
    |> Seq.toList

/// The companions waiting elsewhere whom the words call to the party (#582).
let called (world: World) (input: string) : Character list = if world.Combat.IsSome then [] else isCalled world input

/// Why those whom the words call into a fight do not come: one sentence each.
let calledToFight (world: World) (input: string) : string list =
    if world.Combat.IsNone then
        []
    else
        isCalled world input
        |> List.map (fun person ->
            $"{person.Name} waits at {World.placeName world person.Location} and is too far off to come into this fight.")

/// Whom one closed question is asked about (#582): somebody who travels with the party or waits here, whom the words name (`isMeant`), or
/// mean by "all", and of whom code cannot tell whether they stay or go.
let unsure (world: World) (input: string) : Character list =
    if world.Combat.IsSome || input.TrimStart().StartsWith '/' then
        []
    else
        let words =
            input.ToLowerInvariant()
            |> String.map (fun letter -> if Char.IsLetterOrDigit letter then letter else ' ')
            |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            |> Set.ofArray

        let isSure person =
            toldToWait world input
            |> List.exists (function
                | WaitSet(who, _) -> who = person
                | _ -> false)

        let isAll = [ "all"; "everyone"; "everybody" ] |> List.exists words.Contains
        // Somebody whom a quest has the party bring, though told to wait.
        let travels = along { world with Waiting = Map.empty } |> List.map _.Id

        besideParty world
        |> List.filter (fun person ->
            (person.Joined.IsSome || List.contains person.Id travels)
            && not (isSure person.Id)
            && (isMeant world input person || (isAll && isWaiting world person)))

/// What the answer changes: whether they stay here, or come. Nothing when it is so already.
let answered (world: World) (person: Character) (stays: bool) : Event list =
    if stays = isWaiting world person then []
    elif stays then [ WaitSet(person.Id, Some person.Location) ]
    else [ WaitSet(person.Id, None) ]

/// Whose waiting is over because the party never left them (#604). A companion's is not: they wait until a word fetches them
/// (#582). Nor is that of somebody tied up and left (docs/design/bound.md). It holds for the line after the one that told them, for
/// that line may be the walk itself: "Weaver, wait here", then "we go into the barn". What lasts only "while Mira looks
/// into the barn" is over with its page. Who waits elsewhere waits until the party is back (`Evolve`).
let waitsOver (pages: Page list) (world: World) : Event list =
    let last = List.tryLast pages

    /// "While we look": the party has not gone yet.
    let isWhile isThem (words: string list) =
        bids isThem (fun _ -> false) words
        && match words |> List.skipWhile ((<>) "while") with
           | _ :: ("we" | "they") :: _
           | _ :: "the" :: "party" :: _
           | [] -> false
           | _ -> true

    let isJustTold (person: Character) =
        last
        |> Option.exists (fun page -> List.contains (WaitSet(person.Id, Some person.Location)) page.Events)

    let isForThatPage (person: Character) =
        isJustTold person
        && last
           |> Option.exists (fun page -> sentences page.Input |> List.exists (isWhile (isWordFor world person)))

    besideParty world
    |> List.filter (fun person ->
        isWaiting world person
        && not (World.isBound world person)
        && (isForThatPage person || (person.Joined.IsNone && not (isJustTold person))))
    |> List.map (fun person -> WaitSet(person.Id, None))

/// Who waits from this line on, and who no longer: every page begins with these. `asked`: what `answered` made of the answers
/// about those of whom the words are not plain.
let waiting (pages: Page list) (world: World) (input: string) (asked: Event list) : Event list =
    let isIn (events: Event list) =
        function
        | WaitSet(who, _) ->
            events
            |> List.exists (function
                | WaitSet(other, _) -> other = who
                | _ -> false)
        | _ -> false

    // An answer goes before what code reads.
    let told = asked @ (toldToWait world input |> List.filter (isIn asked >> not))

    told @ (waitsOver pages world |> List.filter (isIn told >> not))
    |> List.filter (function
        | WaitSet(who, None) -> world.Waiting.ContainsKey who
        | _ -> true)
