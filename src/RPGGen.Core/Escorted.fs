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
/// whoever is held or cannot act, and whoever was told to wait.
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

        Sheet.canAct person
        && not (Sheet.held person)
        && not (isWaiting world person)
        && jobs |> List.exists (isToBring person others))

/// The party's move, with those who go along. `ops`: the answer's, which may say itself where one of them goes.
let moves (ops: Op list) (world: World) (place: LocationId) : Event list =
    let isMovedBy person =
        ops
        |> List.exists (function
            | MoveCharacter(who, _) -> who = person
            | _ -> false)

    PartyMoved(place, world.Party)
    :: [ for person in along world do
             if person.Location <> place && not (isMovedBy person.Id) then
                 CharacterMoved(person.Id, place) ]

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

/// Do these words bid somebody to wait where the party is now? Only a plain order counts, with "here", "behind", "until" or
/// "for us" straight after the waiting: "the weaver waits here", "Tobin, stay behind", "we leave him here". "Stay close to
/// us", "wait there" and any no in the sentence do not. A miss leaves all as it was; a wrong yes leaves somebody behind.
let private bids (isThem: string -> bool) (words: string list) =
    // "Take the weaver to Kiln and ask her to wait for us": not here.
    let hasGone = lazy (words |> List.takeWhile (waits.Contains >> not) |> List.exists goes.Contains)

    let isOrder rest =
        match rest with
        | "behind" :: next :: _ when us.Contains next -> false
        | "here" :: "with" :: next :: _ when us.Contains next -> false
        | ("here" | "behind") :: _ -> true
        | "until" :: _ -> not hasGone.Value
        | "for" :: next :: _ -> us.Contains next && not hasGone.Value
        | _ -> false

    let waitsNext (next: string list) =
        match next |> List.tryFindIndex waits.Contains with
        | Some found when found < 3 ->
            isOrder (List.skip (found + 1) next) && not (List.take found next |> List.exists others.Contains)
        | _ -> false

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
        || words |> after 6 isThem |> List.exists waitsNext
        || words |> after 7 leaves.Contains |> List.exists isLeft)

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

    // He is the one who comes: "we ask Tobin to come", "come with us, Tobin". Not "we nod to Tobin and follow the tracks".
    let isComing =
        words
        |> after 4 isThem
        |> List.exists (fun next ->
            match next |> List.tryFindIndex comes.Contains with
            | Some found -> not (List.take found next |> List.exists others.Contains)
            | None -> false)
        || (words |> List.tryHead |> Option.exists comes.Contains
            && words |> List.truncate 5 |> List.exists isThem)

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
    && ((not stays && (isCalled || isComing || leavesWith))
        || words |> after 3 escorts.Contains |> List.exists (List.exists isThem)
        || words |> after 4 takes.Contains |> List.exists isTaken
        || words |> after 12 setsOut.Contains |> List.exists isWith)

/// The words that name somebody: their own names, and the last word ("weaver" for the Cheerful Weaver).
let private namesOf (person: Character) =
    let last = person.Name.ToLowerInvariant().Split ' ' |> Array.last
    PlayersView.ownNames person.Name |> Set.map _.ToLowerInvariant() |> Set.add last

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

/// Is a word one for this person? "She" is somebody only when nobody else here may be meant, a hero neither.
let private isWordFor (world: World) (person: Character) =
    let isShared =
        besideParty world
        |> List.exists (fun other -> other.Id <> person.Id && other.Pronouns = person.Pronouns)

    match person.Pronouns with
    | Some Pronouns.She when not isShared -> (namesOf person + set [ "she"; "her" ]).Contains
    | Some Pronouns.He when not isShared -> (namesOf person + set [ "he"; "him" ]).Contains
    | _ -> (namesOf person).Contains

/// Whom the player's words tell to wait here, and whom they fetch again; a companion too: one may part on this very page.
/// In a fight "stay behind" is no farewell.
let toldToWait (world: World) (input: string) : Event list =
    if world.Combat.IsSome then
        []
    else
        let told = sentences input

        [ for person in besideParty world do
              if person.Kind = NonPlayer || person.Joined.IsSome then
                  let isThem = isWordFor world person

                  if told |> List.exists (bids isThem) then
                      WaitSet(person.Id, Some person.Location)
                  elif isWaiting world person && told |> List.exists (fetches isThem) then
                      WaitSet(person.Id, None) ]

let private firstSentence = Regex @"^[^.!;?]*[.!;]\s*"

/// The player's words after the sentences they begin with that only tell somebody here to wait: "Weaver, wait here. We go into the
/// barn" goes into the barn. "While we search" tells of an act too, so it stays.
let rec afterOrders (world: World) (input: string) : string =
    let first = firstSentence.Match input

    let isOrder (words: string list) =
        not (List.contains "while" words)
        && besideParty world
           |> List.exists (fun person ->
               (person.Kind = NonPlayer || person.Joined.IsSome) && bids (isWordFor world person) words)

    match sentences first.Value |> List.filter (List.isEmpty >> not) with
    | [ words ] when first.Success && isOrder words -> afterOrders world (input.Substring first.Length)
    | _ -> input

/// Whose waiting is over because the party never left them (#604). It holds for the line after the one that told them, for
/// that line may be the walk itself: "Weaver, wait here", then "we go into the barn". What lasts only "while Mira looks
/// into the barn" is over with its page. Who waits elsewhere waits until the party is back (`Evolve`).
let waitsOver (pages: Page list) (world: World) : Event list =
    let last = List.tryLast pages

    /// "While we look": the party has not gone yet.
    let isWhile isThem (words: string list) =
        bids isThem words
        && match words |> List.skipWhile ((<>) "while") with
           | _ :: ("we" | "they") :: _
           | _ :: "the" :: "party" :: _
           | [] -> false
           | _ -> true

    let isJustTold (person: Character) =
        last
        |> Option.exists (fun page ->
            List.contains (WaitSet(person.Id, Some person.Location)) page.Events
            && not (sentences page.Input |> List.exists (isWhile (isWordFor world person))))

    besideParty world
    |> List.filter (fun person -> isWaiting world person && not (isJustTold person))
    |> List.map (fun person -> WaitSet(person.Id, None))

/// Who waits from this line on, and who no longer: every page begins with these.
let waiting (pages: Page list) (world: World) (input: string) : Event list =
    let told = toldToWait world input

    let isTold =
        function
        | WaitSet(who, _) ->
            told
            |> List.exists (function
                | WaitSet(other, _) -> other = who
                | _ -> false)
        | _ -> false

    told @ (waitsOver pages world |> List.filter (isTold >> not))
