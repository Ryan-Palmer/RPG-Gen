/// Who speaks each quoted line of a page (#46, docs/design/npc-voices.md): plain rules on the text, so the voice can
/// give a person outside the party their own voice. The narrator reads everything else, and every line the rules are
/// not sure of: a line in the narrator's voice is only plain, a line in another person's voice is wrong.
module RPGGen.Core.Speakers

open System
open System.Text.RegularExpressions

/// A quoted line of the narration: where it is (its quotation marks included), and who speaks it. None: the narrator
/// reads it (a party member, a voice nobody named, words that are no speech, or a speaker the rules are not sure of).
type Quote =
    { Start: int
      Length: int
      Speaker: CharacterId option }

let private quotation = Regex("[\"“][^\"“”]+[\"”]", RegexOptions.Compiled)
let private quoteMark = Regex("[\"“”]", RegexOptions.Compiled)

/// Speech ends in a stop, a comma, a dash or a trailing-off; a word quoted for its own sake does not.
let private endsAsSpeech = Regex("[.,!?…—–-][\"”]$", RegexOptions.Compiled)

let private speechVerb =
    Regex(
        @"\b(?:said|asked|replied|answered|whispered|muttered|murmured|mumbled|hissed|rasped|grunted|growled|grumbled"
        + @"|snapped|snarled|barked|called|cried|shouted|yelled|bellowed|roared|commanded|demanded|ordered|warned"
        + @"|cautioned|sighed|croaked|admitted|confessed|remarked|added|continued|breathed|declared|insisted|spat"
        + @"|sneered|scoffed|chuckled|stammered|stuttered|pleaded|begged|urged|gasped|wheezed|rumbled|explained"
        + @"|offered|agreed|spoke|intoned|drawled|groaned|wailed|screamed|sobbed|huffed|repeated|announced|observed"
        + @"|noted|promised|exclaimed|conceded|countered|squawked|shrieked|bleated|cackled|crowed|mused|retorted|voice)\b",
        RegexOptions.Compiled ||| RegexOptions.IgnoreCase
    )

/// Words of a name or a look that point at nobody in particular.
let private vague =
    set
        [ "the"
          "a"
          "an"
          "of"
          "in"
          "on"
          "with"
          "and"
          "his"
          "her"
          "their"
          "at"
          "to"
          "from"
          "who"
          "old"
          "young"
          "tall"
          "small"
          "large"
          "pale"
          "dark"
          "grey"
          "gray"
          "black"
          "white"
          "weary"
          "man"
          "woman"
          "person"
          "people"
          "stranger"
          "figure"
          "voice"
          "one"
          "other"
          "he"
          "she"
          "they"
          "it" ]

let private wordsOf (text: string) =
    Text.words text
    |> Array.map (fun word -> if word.EndsWith "'s" then word[.. word.Length - 3] else word.Trim '\'')
    |> Array.filter (fun word -> word <> "" && not (vague.Contains word))
    |> Set.ofArray

/// Whom a phrase points at.
type private Pointing =
    | At of Character
    /// Someone the page does not name, or more than one person: never a voice.
    | Unsure
    /// A pronoun, "the man", or no person at all: the words before may say who.
    | Nobody

/// The one person whose words (of a name, or of a look) `phrase` uses most; people of one name (two "Gondolier"s)
/// count as one.
let private pointed (wordsOfPerson: Character -> Set<string>) (people: Character list) (phrase: Set<string>) =
    let scored =
        people
        |> List.map (fun person -> person, (Set.intersect phrase (wordsOfPerson person)).Count)
        |> List.filter (fun (_, score) -> score > 0)

    match scored with
    | [] -> Nobody
    | _ ->
        let best = scored |> List.map snd |> List.max

        match
            scored
            |> List.filter (fun (_, score) -> score = best)
            |> List.distinctBy (fun (person, _) -> Names.nameKey person.Name)
        with
        | [ person, _ ] -> At person
        | _ -> Unsure

let private indefinite =
    Regex(@"^\W*(?:an?|another|someone|somebody|one of)\b", RegexOptions.Compiled ||| RegexOptions.IgnoreCase)

/// "the weathered fisherman": the words after "the" may be from someone's look.
let private epithet =
    Regex(@"\bthe\s((?:[\w-]+\s*){1,3})", RegexOptions.Compiled ||| RegexOptions.IgnoreCase)

let private ownerless =
    Regex(@"^\W*the\s(?:[\w-]+,?\s)*voice\b", RegexOptions.Compiled ||| RegexOptions.IgnoreCase)

/// The person a text names.
let private named (people: Character list) (text: string) = pointed (_.Name >> wordsOf) people (wordsOf text)

/// Whom the subject of a clause points at: a name first, then a word of someone's look or concept ("the fisherman").
let private subject (people: Character list) (phrase: string) =
    match named people phrase with
    | Nobody when indefinite.IsMatch phrase || ownerless.IsMatch phrase -> Unsure
    | Nobody ->
        epithet.Matches phrase
        |> Seq.map _.Groups[1].Value
        |> String.concat " "
        |> wordsOf
        |> pointed (fun person -> wordsOf $"{person.Concept} {person.Visual}") people
    | found -> found

let private clauseEnd = Regex(@"[.!?;:,—–]+", RegexOptions.Compiled)

let private linking =
    Regex(
        @"^\W*(?:(?:as|while|when|then|and|but|before|after|instead|finally|nearby)\b\W*)+",
        RegexOptions.Compiled ||| RegexOptions.IgnoreCase
    )

/// The first `count` words of a clause, its linking words left out.
let private opening (count: int) (clause: string) =
    linking.Replace(clause, "").Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.truncate count
    |> String.concat " "

/// Someone the page brings in without a name ("a man", "a hooded figure").
let private newcomer =
    Regex(
        @"^\W*(?:an?|another)\s(?:[\w-]+\s)*(?:man|woman|voice|figure|stranger|boy|girl|guard|officer|sailor|merchant)\b",
        RegexOptions.Compiled ||| RegexOptions.IgnoreCase
    )

/// Whom "he" or "the man" stands for: the person who opens the nearest clause before. Unsure when that clause is about
/// a newcomer, or when someone else outside the party is named after it ("the old woman" may be either).
let private lastSubject (party: CharacterId list) (people: Character list) (before: string) =
    let clauses = clauseEnd.Split before |> Array.rev |> List.ofArray

    let about (clause: string) =
        let words = opening 3 clause

        if newcomer.IsMatch words then Unsure
        elif indefinite.IsMatch words then Nobody
        else subject people words

    match clauses |> List.tryFindIndex (fun clause -> not (about clause).IsNobody) with
    | None -> Nobody
    | Some index ->
        let namedSince (person: Character) =
            clauses
            |> List.take index
            |> List.exists (fun clause ->
                match named people clause with
                | At other -> other.Id <> person.Id && not (List.contains other.Id party)
                | _ -> false)

        match about clauses[index] with
        | At person when namedSince person -> Unsure
        | found -> found

/// The words that say who speaks a quote, if any: after it, up to the end of the sentence (`he hissed`,
/// `Bram's voice cracked`, `said the Warden`), or before it, when they lead into it (`Tam muttered, "..."`).
let private tag (before: string) (after: string) =
    let speaking (text: string) =
        let verb = speechVerb.Match text

        if not verb.Success then
            None
        elif verb.Value.ToLowerInvariant() = "voice" then
            Some(text.Substring(0, verb.Index + verb.Length))
        elif String.IsNullOrWhiteSpace(text.Substring(0, verb.Index)) then
            Some(opening 4 (text.Substring(verb.Index + verb.Length)))
        else
            Some(text.Substring(0, verb.Index))

    let following = Regex.Match(after, @"^[^.!?;""“”]*").Value

    match speaking following with
    | Some found -> Some found
    | None when Regex.IsMatch(before, @"[,:]\s*$") ->
        Regex.Split(before.TrimEnd().TrimEnd(',', ':'), @"[.!?;]\s") |> Array.last |> speaking
    | None -> None

/// Creatures of the SRD that cannot speak (#253).
let private speechless = set [ "wolf"; "brown-bear"; "giant-rat"; "zombie"; "skeleton" ]

let private canSpeak (person: Character) = person.StatBlock |> Option.forall (speechless.Contains >> not)

/// Who may be named on a page: everyone the players could see before it or after it (a person can come or go on the
/// page itself).
let people (before: World) (after: World) =
    PlayersView.present after @ PlayersView.present before |> List.distinctBy _.Id

/// The page's quoted lines and who speaks each. `people`: who may be named (`people`); `party`: whose lines the
/// narrator reads (PCs have no voice of their own).
let quotes (party: CharacterId list) (people: Character list) (narration: string) : Quote list =
    let paragraphs = Regex.Matches(narration, @"[^\n]+") |> List.ofSeq
    let blank (text: string) = quotation.Replace(text, fun found -> ". " + String(' ', max 0 (found.Length - 2)))

    paragraphs
    |> List.mapi (fun index paragraph ->
        // A mark without its pair: which words are quoted is a guess, so the narrator reads the paragraph.
        if quoteMark.Count paragraph.Value % 2 = 1 then
            []
        else
            let earlier = if index = 0 then "" else blank paragraphs[index - 1].Value + "\n"
            let found = quotation.Matches paragraph.Value |> List.ofSeq

            let speaker (previous: Pointing) (quote: Match) =
                if not (endsAsSpeech.IsMatch quote.Value) then
                    Nobody
                else
                    let before = paragraph.Value.Substring(0, quote.Index)
                    let after = paragraph.Value.Substring(quote.Index + quote.Length)

                    match tag (quoteMark.Split before |> Array.last) after with
                    | None -> previous
                    | Some words ->
                        match subject people words with
                        | Nobody -> lastSubject party people (earlier + blank before)
                        | certain -> certain

            // A quote with no words of its own to say who speaks goes on with the speaker before it in the paragraph.
            found
            |> List.scan (fun (_, previous) quote -> Some quote, speaker previous quote) (None, Nobody)
            |> List.choose (fun (quote, pointing) ->
                quote
                |> Option.map (fun quote ->
                    { Start = paragraph.Index + quote.Index
                      Length = quote.Length
                      Speaker =
                        match pointing with
                        | At person when not (List.contains person.Id party) && canSpeak person -> Some person.Id
                        | _ -> None })))
    |> List.concat
