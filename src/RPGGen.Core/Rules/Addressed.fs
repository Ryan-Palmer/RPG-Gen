/// Whom the player's words are put to (#491, docs/design/wrong-answerer.md), read by code before the page, so that nobody
/// answers in place of the one who was asked. "The guard" is left to the model: he may be a captain whose record says
/// nothing of it.
module RPGGen.Core.Addressed

open System
open System.Text.RegularExpressions

/// Who may answer the player's words.
type Answerers =
    /// These and no others; empty: nobody.
    | Only of Character list
    /// The words are put to a hero by name, or to somebody who is not here; these may still be spoken to in the same breath.
    | Perhaps of Character list
    /// The words name nobody.
    | AnyoneHere

/// Whom one word of talk is put to.
type private Target =
    | Here of Character list
    | Hero
    /// Somebody the players know, who is elsewhere or cannot talk; "the first clerk" or a "him" that nobody here is.
    | NotHere
    | Unnamed

let private anyCase = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

/// A word of talk or dealing, and what follows it.
let private talk =
    Regex(
        @"\b(?:offers?|pays?|promises?|asks?|tells?|thanks?|greets?|begs?|warns?|questions?|reminds?|bribes?|threatens?|confronts?|challenges?"
        + @"|(?:speaks?|talks?|calls?(?: out)?|shouts?|yells?|says?|whispers?|mutters?|turns?|nods?|remarks?|explains?)\s+(?:to|with|at))\s+"
        + @"(?=(?<who>[^,.;:!?""“”\r\n]{0,60}))",
        anyCase
    )

/// Where the one spoken to ends and what is said to them, or of others, begins.
let private rest =
    Regex(
        @"(?:^|\s)(?:who|whom|whose|what|which|where|when|while|why|how|whether|if|that|to|for|about|of|not|with|in|on|at|from|under|is|as|we|he|she|they|so|once|after|before|until|because|behind|beside|near|by|out|never|and\s+(?:asks?|tells?|says?))\b.*$",
        anyCase
    )

/// Words before a word of talk that make it no act of this page: "where we can speak to", "threatens to tell".
let private onlySpokenOf =
    Regex(
        @"\b(?:to|not|never|can|could|will|would|shall|should|may|might|must|did|does|do|you|anyone|somebody|someone|he|she|they|['’]ll|['’]d)\s+$",
        anyCase
    )

let private asksTo = Regex(@"\basks?\s+to\s+$", anyCase)

/// After what is said (a quote is blanked out) the speaker comes: "'Where to?' asks Fenn."
let private afterSpeech = Regex(@"(?:[,?!]|\s\s)\s*$", RegexOptions.CultureInvariant)

/// "Corvus's clerk" is not Corvus.
let private owner = Regex(@"['’]s?\s+\w", anyCase)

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

/// Words that anybody may be: "the first person we meet" may be the one here.
let private anybody =
    set [ "person"; "one"; "face"; "soul"; "stranger"; "local"; "villager"; "time" ] + men + women

/// "The first clerk": somebody still to be met. "The next question" is nobody (#504).
let private stillToMeet = Regex(@"^the (?:first|next)\s", anyCase)

/// "Tells her to wait, then orders two ales": what comes after is another act.
let private anotherAct = Regex(@"\bthen\b", anyCase)

let private lastWord (who: string) = who.ToLowerInvariant().Split ' ' |> Array.last

/// Somebody still to be met ("the first clerk") whom no record here is like, or a "him" where all are women. "A guard" is
/// left to the model: so are "a question" and "a smile".
let private isNobodyOf (company: Character list) (who: string) =
    let last = lastWord who

    if men.Contains last && company |> List.forall (isOnly Pronouns.She women men) then
        true
    elif women.Contains last && company |> List.forall (isOnly Pronouns.He men women) then
        true
    else
        stillToMeet.IsMatch who
        && not (anybody.Contains last)
        && company
           |> List.forall (fun person ->
               not ((words $"{person.Name} {person.Concept} {person.Visual} {person.Description}").Contains last))

/// None when the word of talk is put to nobody: "asks what it costs", "turns to the next page".
let private target (world: World) (company: Character list) (input: string) (found: Match) =
    let who = rest.Replace(found.Groups["who"].Value, "").Trim()

    let party, others =
        world.Characters.Values
        |> Seq.toList
        |> List.partition (fun person -> List.contains person.Id world.Party)

    // Only a name, and as it is written: "the captain" here may be another than Captain Vane, who is elsewhere.
    let others =
        others
        |> List.filter (fun person ->
            Names.isNamedPerson person.Name
            && not (person.Tags.Contains "hidden")
            && PlayersView.named person.Name who)

    // "The man with the beard" need not be Old Man Harl.
    let here =
        named company who
        |> List.filter (fun person -> not ((men + women).Contains(lastWord who)) || PlayersView.named person.Name who)

    let heroes = named party who
    let before = input.Substring(0, found.Index)

    // "Warns Bram Hob has a knife": the first is the one spoken to, unless they are joined.
    let heroFirst =
        not (named party (who.Split ' ' |> Array.head)).IsEmpty
        && not (Regex.IsMatch(who, @"\s(?:and|or|&)\s", anyCase))

    let isNoPerson =
        stillToMeet.IsMatch who
        && here.IsEmpty
        && not (anybody.Contains(lastWord who) || PlayersView.isRole (lastWord who))

    if who = "" || isNoPerson then
        None
    elif owner.IsMatch who then
        Some Unnamed
    // "Asks to speak with the lad" asks for the lad, but "asks to speak with Corvus" is said to whoever is at the door.
    elif onlySpokenOf.IsMatch before && not (asksTo.IsMatch before && here.IsEmpty && others.IsEmpty) then
        Some Unnamed
    elif not here.IsEmpty && not heroFirst then
        Some(Here here)
    elif not heroes.IsEmpty then
        // "Old Tam tells Mira where he hid it": it is Old Tam who speaks.
        Some(if afterSpeech.IsMatch before || not (named company before).IsEmpty then Unnamed else Hero)
    elif not others.IsEmpty || isNobodyOf company who then
        Some NotHere
    else
        Some Unnamed

/// Who of `company`, the people here who can talk, may answer the player's words. `world`: as the players know it.
let answerers (world: World) (company: Character list) (input: string) =
    let told = Cues.outsideQuotes input
    let found = talk.Matches told |> Seq.toList
    let targets = found |> List.choose (target world company told)

    let here =
        targets
        |> List.collect (function
            | Here people -> people
            | _ -> [])

    if targets.IsEmpty || List.contains Unnamed targets then
        AnyoneHere
    elif not here.IsEmpty then
        Only(company |> List.filter (fun person -> List.contains person here))
    elif List.contains Hero targets then
        Perhaps company
    else
        // Put to somebody who is not here. Whoever is named apart from what is said to them may be spoken to as well (#504):
        // "I tell her not to worry, then order two ales from Hob".
        let apart =
            (told, found)
            ||> List.fold (fun left talk ->
                let said = anotherAct.Split(talk.Groups["who"].Value) |> Array.head

                left
                    .Remove(talk.Index, said.Length + talk.Length)
                    .Insert(talk.Index, String(' ', said.Length + talk.Length)))

        match named company $"{apart} {Cues.insideQuotes input}" with
        | [] -> Only []
        | others -> Perhaps others

/// "The innkeeper", "a net mender": one person, and the word before them.
let private oneOf =
    Regex(@"^(?:the|a|an|some|another|one)\s+(?:(?:nearest|first|next|closest)\s+)?", anyCase)

/// Trades end in these: "goods clerk" is a clerk.
let private trades = Tables.Trades.trades |> List.map (fun row -> lastWord row.Trade) |> Set.ofList

/// The one person, by a trade or a role, to whom the words are put and whom nobody here is on record as (#415): "the innkeeper",
/// as the player wrote it. They may be here under another word, or be somebody new.
let unrecorded (world: World) (input: string) =
    let isRecorded trade =
        world.Characters.Values
        |> Seq.exists (fun person ->
            person.Location = world.PartyLocation
            && (words $"{person.Name} {person.Concept} {person.Visual} {person.Description}").Contains trade)

    talk.Matches(Cues.outsideQuotes input)
    |> Seq.map (fun found -> rest.Replace(found.Groups["who"].Value, "").Trim())
    |> Seq.tryFind (fun who ->
        let trade = lastWord who

        oneOf.IsMatch who
        && not (trade.EndsWith 's' || trade.EndsWith "men")
        && (trades.Contains trade || PlayersView.isRole trade)
        && not (isRecorded trade))

/// Are the words put to this person by name, and the person named nowhere else? "Runs after Tobin and asks Tobin" is more than talk, and
/// "asks where Tobin went" is about him.
let isPutTo (person: Character) (input: string) =
    let told = Cues.outsideQuotes input

    talk.Matches told
    |> Seq.exists (fun found ->
        let who = found.Groups["who"]
        let asked = rest.Replace(who.Value, "")

        PlayersView.named person.Name asked
        && not (PlayersView.named person.Name (told.Remove(who.Index, asked.Length).Insert(who.Index, " "))))

/// Who may answer on this page. Somebody the page has asked something already is the only one: the person who said yes or
/// no (#263), or the one who refused to join the party (#224). One who joins is a member by then and has no line: only somebody
/// else spoken to by name on the same page may answer.
let onPage
    (world: World)
    (company: Character list)
    (asked: Asked.Answer option)
    (joining: Recruit.Answer option)
    (input: string)
    =
    let only who = Only(company |> List.filter (fun person -> person.Id = who))

    // An animal that was asked along answers nothing (#319): the words are read as any others.
    let joining = joining |> Option.filter (_.Animal >> not)

    match joining, asked with
    | Some { Reply = Recruit.Joins }, _ ->
        match answerers world company input with
        | Only named -> Only named
        | Perhaps _
        | AnyoneHere -> Only []
    | Some { Who = who; Reply = Recruit.Refuses }, _ -> only who
    | _, Some answer -> only answer.Ask.Person
    // They were spoken to, though not asked to join.
    | Some _, None -> Only company
    | None, None -> answerers world company input
