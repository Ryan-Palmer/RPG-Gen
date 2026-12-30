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
let private places = set [ "here"; "there"; "behind" ]

let private comes =
    set [ "come"; "comes"; "follow"; "follows"; "along"; "take"; "takes"; "bring"; "brings" ]

/// The words in order, lower case.
let private inOrder (text: string) =
    text.ToLowerInvariant()
    |> String.map (fun letter -> if Char.IsLetterOrDigit letter then letter else ' ')
    |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> List.ofArray

/// Do the words tell them to wait: "the weaver waits here", "tell her to stay", "wait here, weaver", "we leave Tobin behind"?
/// Not "we wait for the weaver" or "the weaver will not stay". `isThem`: a word that means them; `reach`: how far on the
/// waiting may be.
let private tells (words: string list) (reach: int) (isThem: string -> bool) =
    let after count index = words |> List.skip (index + 1) |> List.truncate count
    let at test = words |> List.indexed |> List.filter (snd >> test) |> List.map fst

    let waitsAfter index =
        let next = after reach index

        match next |> List.tryFindIndex waits.Contains with
        | Some found -> next |> List.truncate found |> List.forall (fun word -> word <> "not" && word <> "t")
        | None -> false

    let isLeft index =
        let next = after 6 index

        next |> List.truncate 4 |> List.exists isThem && next |> List.exists places.Contains

    at isThem |> List.exists waitsAfter
    || at leaves.Contains |> List.exists isLeft
    || (words |> List.tryHead |> Option.exists waits.Contains && words |> List.exists isThem)

let private pronounsOf (person: Character) =
    match person.Pronouns with
    | Some Pronouns.She -> set [ "she"; "her" ]
    | Some Pronouns.He -> set [ "he"; "him" ]
    | _ -> Set.empty

/// Whom the player's words tell to wait here, and whom they fetch again, a companion too: one may part on this very page.
/// A word for them is the last of their name, or "she" when she is the only one here who may be meant.
let toldToWait (world: World) (input: string) : Event list =
    let words = inOrder input

    let here =
        [ for person in world.Characters.Values do
              if
                  person.Location = world.PartyLocation
                  && person.Life = Alive
                  && (person.Kind = NonPlayer || person.Joined.IsSome)
              then
                  person ]

    let nameOf (person: Character) = inOrder person.Name |> List.tryLast |> Option.defaultValue ""

    [ for person in here do
          let pronouns =
              if here |> List.exists (fun other -> other.Id <> person.Id && other.Pronouns = person.Pronouns) then
                  Set.empty
              else
                  pronounsOf person

          let isMeant word = word = nameOf person || pronouns.Contains word

          if tells words 3 ((=) (nameOf person)) || tells words 2 pronouns.Contains then
              if not (isWaiting world person) then
                  WaitSet(person.Id, Some person.Location)
          elif isWaiting world person && words |> List.exists isMeant && words |> List.exists comes.Contains then
              WaitSet(person.Id, None) ]
