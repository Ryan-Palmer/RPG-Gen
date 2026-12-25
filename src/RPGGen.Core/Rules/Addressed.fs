/// Whom the player's words are put to (#491, docs/design/wrong-answerer.md), read by code before the page, so that nobody
/// answers in place of the one who was asked. "The guard" is left to the model: he may be a captain whose record says
/// nothing of it.
module RPGGen.Core.Addressed

open System.Text.RegularExpressions

/// Who may answer the player's words.
type Answerers =
    /// These and no others; empty: nobody.
    | Only of Character list
    /// The words are put to a hero by name; somebody else may still be spoken to in the same breath.
    | PerhapsNobody
    /// The words name nobody.
    | AnyoneHere

/// Whom one word of talk is put to.
type private Target =
    | Here of Character list
    | Hero
    /// Somebody the players know, who is elsewhere or cannot talk; "a clerk" or a "him" that nobody here is.
    | NotHere
    | Unnamed

/// A word of talk or dealing, and what follows it.
let private talk =
    Regex(
        @"\b(?:(?<gives>offers?|pays?|promises?)|asks?|tells?|thanks?|greets?|begs?|warns?|questions?|reminds?|bribes?|threatens?|confronts?|challenges?"
        + @"|(?:speaks?|talks?|calls?(?: out)?|shouts?|yells?|says?|whispers?|mutters?|turns?|nods?|remarks?|explains?)\s+(?:to|with|at))\s+"
        + @"(?=(?<who>[^,.;:!?""“”]{0,60}))",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Where the one spoken to ends and what is said to them, or of others, begins.
let private rest =
    Regex(
        @"(?:^|\s)(?:who|whom|whose|what|which|where|when|while|why|how|whether|if|that|to|for|about|of|not|with|in|on|at|from|under|is|as|we|he|she|they|and\s+(?:asks?|tells?|says?))\b.*$",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private named (people: Character list) (text: string) =
    people |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) text)

let private words (text: string) = Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map _.Value |> Set.ofSeq

let private men = set [ "he"; "him"; "his"; "man"; "lad"; "boy"; "gentleman" ]
let private women = set [ "she"; "her"; "hers"; "woman"; "lass"; "girl"; "lady" ]

/// Is this person known to be the other: by their pronouns, or by a look that has the one kind of word only?
let private isOnly (pronouns: Pronouns) (ones: Set<string>) (others: Set<string>) (person: Character) =
    match person.Pronouns with
    | Some known -> known = pronouns
    | None ->
        let look = words $"{person.Name} {person.Visual}"
        not (Set.intersect look ones).IsEmpty && (Set.intersect look others).IsEmpty

/// Somebody still to be met ("the first clerk", "a guard") whom no record here is like, or a "him" where all are women.
/// After "offers", "a few coins" is a thing (`givesThings`).
let private isNobodyOf (company: Character list) (givesThings: bool) (who: string) =
    let last = who.ToLowerInvariant().Split ' ' |> Array.last

    if men.Contains last && company |> List.forall (isOnly Pronouns.She women men) then
        true
    elif women.Contains last && company |> List.forall (isOnly Pronouns.He men women) then
        true
    else
        not givesThings
        && Regex.IsMatch(who, @"^(?:an?|any|some|the (?:first|next))\s", RegexOptions.IgnoreCase)
        && company
           |> List.forall (fun person ->
               not ((words $"{person.Name} {person.Concept} {person.Visual} {person.Description}").Contains last))

/// None when the word of talk is put to nobody: "asks what it costs".
let private target (world: World) (company: Character list) (input: string) (found: Match) =
    let who = rest.Replace(found.Groups["who"].Value, "").Trim()

    let party, others =
        world.Characters.Values
        |> Seq.toList
        |> List.partition (fun person -> List.contains person.Id world.Party)

    // "The Shadowy Figure" who is elsewhere is no name: the figure here may be another.
    let others = others |> List.filter (_.Name >> Names.isNamedPerson)

    if who = "" then
        None
    else
        match named company who, named party who, named others who with
        | (_ :: _ as here), _, _ -> Some(Here here)
        // "Old Tam tells Mira where he hid it": it is Old Tam who speaks.
        | [], _ :: _, _ when not (named company (input.Substring(0, found.Index))).IsEmpty -> Some Unnamed
        | [], _ :: _, _ -> Some Hero
        | [], [], _ :: _ -> Some NotHere
        | [], [], [] when isNobodyOf company found.Groups["gives"].Success who -> Some NotHere
        | [], [], [] -> Some Unnamed

/// Who of `company`, the people here who can talk, may answer the player's words. `world`: as the players know it.
let answerers (world: World) (company: Character list) (input: string) =
    let targets = talk.Matches input |> Seq.choose (target world company input) |> Seq.toList

    let here =
        targets
        |> List.collect (function
            | Here people -> people
            | _ -> [])

    if targets.IsEmpty || List.contains Unnamed targets then AnyoneHere
    elif not here.IsEmpty then Only(company |> List.filter (fun person -> List.contains person here))
    elif List.contains Hero targets then PerhapsNobody
    else Only []

/// Who may answer on this page. Somebody the page has asked something already is the only one: the person who said yes or
/// no (#263), or the one asked to join the party (#224), who is a member once they agree and has no line then.
let onPage
    (world: World)
    (company: Character list)
    (asked: Asked.Answer option)
    (joining: Recruit.Answer option)
    (input: string)
    =
    let only who = Only(company |> List.filter (fun person -> person.Id = who))

    match joining, asked with
    | Some { Who = who
             Reply = Recruit.Joins | Recruit.Refuses },
      _ -> only who
    | _, Some answer -> only answer.Ask.Person
    // They were spoken to, though not asked to join.
    | Some _, None -> Only company
    | None, None -> answerers world company input
