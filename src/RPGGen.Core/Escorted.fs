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

let private carries =
    set [ "walk"; "walks"; "take"; "takes"; "bring"; "brings"; "lead"; "leads"; "escort"; "see"; "sees" ]

let private goes =
    Set.union carries (set [ "go"; "goes"; "travel"; "travels"; "ride"; "rides"; "return"; "returns" ])

let private comes = set [ "come"; "comes"; "follow"; "follows"; "along"; "with"; "let" ]

/// The words of each sentence in order, lower case.
let private sentences (text: string) =
    text.ToLowerInvariant().Split([| '.'; '!'; '?'; ';' |])
    |> Array.toList
    |> List.map (fun sentence ->
        sentence
        |> String.map (fun letter -> if Char.IsLetterOrDigit letter then letter else ' ')
        |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> List.ofArray)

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
        | Some found when found < 3 -> isOrder (List.skip (found + 1) next)
        | _ -> false

    let isLeft (next: string list) =
        match next with
        | "behind" :: rest -> rest |> List.truncate 3 |> List.exists isThem
        | _ ->
            match next |> List.truncate 4 |> List.tryFindIndex isThem with
            | Some found ->
                next
                |> List.skip (found + 1)
                |> List.truncate 2
                |> List.exists (fun word -> word = "here" || word = "behind")
            | None -> false

    let isCalled =
        match words with
        | first :: rest when waits.Contains first -> isOrder rest && rest |> List.truncate 4 |> List.exists isThem
        | _ -> false

    not (words |> List.exists denials.Contains)
    && (isCalled
        || words |> after 6 isThem |> List.exists waitsNext
        || words |> after 7 leaves.Contains |> List.exists isLeft)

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

/// Whom the player's words tell to wait here, and whom they fetch again; a companion too: one may part on this very page.
/// "She" is somebody only when nobody else here may be meant, a hero neither. In a fight "stay behind" is no farewell.
let toldToWait (world: World) (input: string) : Event list =
    let here =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Location = world.PartyLocation && person.Life = Alive)
        |> Seq.toList

    let isShared (person: Character) =
        here |> List.exists (fun other -> other.Id <> person.Id && other.Pronouns = person.Pronouns)

    let wordsFor (person: Character) =
        match person.Pronouns with
        | Some Pronouns.She when not (isShared person) -> namesOf person + set [ "she"; "her" ]
        | Some Pronouns.He when not (isShared person) -> namesOf person + set [ "he"; "him" ]
        | _ -> namesOf person

    if world.Combat.IsSome then
        []
    else
        [ for person in here do
              if person.Kind = NonPlayer || person.Joined.IsSome then
                  let isThem = (wordsFor person).Contains
                  let told = sentences input

                  if told |> List.exists (bids isThem) then
                      if not (isWaiting world person) then
                          WaitSet(person.Id, Some person.Location)
                  elif
                      isWaiting world person
                      && told |> List.exists (fun words -> List.exists isThem words && List.exists comes.Contains words)
                  then
                      WaitSet(person.Id, None) ]
