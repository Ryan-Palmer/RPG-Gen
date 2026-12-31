/// Other names for whom the model named as somebody or something of the tale already is (#582): the player is never stopped by
/// a name they did not choose. Only a name that they typed is refused, by the callers' rules.
module RPGGen.Core.NewNames

open System.Text.RegularExpressions

let private names = Tables.PeopleNames.families |> List.collect Tables.Rows.names |> List.toArray

/// The same whole name, a first name for two, or a place's name.
let private clashes (people: string list) (places: string list) (name: string) =
    people
    |> List.exists (fun other ->
        Slug.ofName other = Slug.ofName name || Slug.samePlace other name || Creation.isCalledAs name other)
    || places |> List.exists (Slug.samePlace name)

/// A first name of our tables that nobody and nowhere has. The same names give the same one.
let private fresh (people: string list) (places: string list) (old: string) =
    let start = int (Rng.hashText (String.concat "|" (old :: people @ places)) % uint64 names.Length)

    Seq.init names.Length (fun step -> names[(start + step) % names.Length])
    |> Seq.find (clashes people places >> not)

/// `old` as whole words, in the text as `renamed`.
let private inText (old: string) (renamed: string) (text: string) =
    if old = "" then
        text
    else
        Regex.Replace(
            text,
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape old}(?![\p{{L}}\p{{N}}])",
            (fun (_: Match) -> renamed)
        )

/// "Mira" of "Mira, the Bell-Warden".
let private firstWord (name: string) =
    let word = (name.Trim().Split ' ')[0]
    word.TrimEnd(',', '.', ';', ':')

/// First names that are words of other sentences too: these need a capital to be a name.
let private ordinary =
    set
        [ "will"
          "hope"
          "grace"
          "mark"
          "rose"
          "may"
          "art"
          "bill"
          "faith"
          "joy"
          "dawn"
          "ivy"
          "june"
          "april"
          "hunter"
          "ash"
          "olive"
          "ruby"
          "pearl"
          "miles"
          "summer"
          "autumn"
          "winter"
          "raven"
          "robin"
          "drake"
          "wren"
          "flint"
          "reed"
          "sage" ]

/// The first name alone, for the text as `renamed`: not where it is part of one of the `whole` names of others, and not where
/// "Will the party" is no Will.
let private firstInText (whole: string list) (old: string) (renamed: string) (text: string) =
    let others =
        whole
        |> List.filter (fun name -> firstWord name = old && name.Length > old.Length)
        |> List.map (fun name -> Regex.Escape(name.Substring old.Length))

    let words =
        if ordinary.Contains(old.ToLowerInvariant()) then
            [ @"\s+(?:the|a|an|they|you|we|he|she|it|any|some|this|that|there|be)\b" ]
        else
            []

    let after =
        match others @ words with
        | [] -> ""
        | found -> "(?!" + String.concat "|" found + ")"

    if old = "" then
        text
    else
        Regex.Replace(
            text,
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape old}(?![\p{{L}}\p{{N}}]){after}",
            (fun (_: Match) -> renamed)
        )

/// A name that no hero can have, whoever else is in the tale.
let private isUnusable (name: string) =
    Creation.isNoName name
    || List.contains (Slug.ofName name) [ ""; "here" ]
    || name.Trim().Length > Creation.maxName

/// The name to take in place of one that clashes: only the first is new where only the first is shared.
let private other (people: string list) (places: string list) (name: string) =
    let given = fresh people places name

    let isWhole =
        clashes [] places name
        || people |> List.exists (fun one -> Slug.ofName one = Slug.ofName name)
        || isUnusable name

    let kept = if isWhole then "" else name.Trim().Substring((firstWord name).Length)
    let whole = given + kept
    if whole.Length > Creation.maxName || clashes people places whole then given else whole

/// Whether the player typed what the two share. `typed`: their words in the talk.
let private isTyped (typed: string list) (name: string) =
    let written =
        typed
        |> List.collect (fun words ->
            Regex.Matches(words, @"[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*")
            |> Seq.map (fun found -> Regex.Replace(found.Value, @"['’]s$", ""))
            |> List.ofSeq)

    // "Jean-Luc" whole and in its parts; "will" is no Will, but "mira" is Mira.
    let said =
        written @ (written |> List.collect (fun word -> word.Split([| '\''; '’'; '-' |]) |> List.ofArray))
        |> List.filter (fun word ->
            word <> "" && not (ordinary.Contains(word.ToLowerInvariant()) && System.Char.IsLower word[0]))
        |> List.map Slug.ofName
        |> Set.ofList

    match Creation.firstName (firstWord name) with
    | Some first -> said.Contains first
    | None ->
        // "Mother Sabine" is typed by "Sabine", not by "a mother".
        StoryArc.nameWords name
        |> List.exists (fun word -> (Creation.firstName word).IsSome && said.Contains(Slug.ofName word))

/// The brief of a talk with nobody and nowhere in it called as one of the `heroes`, as one of the `others` (from the library) or as
/// one of the `places` is; or the names that the player must change, for they typed both.
let brief
    (typed: string list)
    (heroes: string list)
    (others: string list)
    (places: string list)
    (brief: QuestBrief)
    : Result<QuestBrief, string list> =
    let heroCalledAs (name: string) = heroes |> List.tryFind (fun hero -> clashes [ hero ] [] name)

    /// Another name everywhere the brief tells of it. `first`: the first name alone means them too.
    let renamed (old: string) (name: string) (first: (string * string) option) (brief: QuestBrief) =
        let everybody = brief.People |> List.map _.Name |> List.except [ old ]

        let told text =
            let text = inText old name text

            first
            |> Option.map (fun (old, name) -> firstInText everybody old name text)
            |> Option.defaultValue text

        { brief with
            Premise = told brief.Premise
            MainQuest = told brief.MainQuest
            People =
                brief.People
                |> List.map (fun person ->
                    { person with
                        Name = if person.Name = old then name else person.Name
                        Nature = told person.Nature })
            Places =
                brief.Places
                |> List.map (fun place ->
                    { place with
                        // "Oriel's Rest" goes with its Oriel, unless the player called it so.
                        Name =
                            if place.Name = old then name
                            elif isTyped typed place.Name then place.Name
                            else told place.Name
                        About = told place.About }) }

    let withPeople, personReasons =
        ((brief, []), brief.People |> List.map _.Name)
        ||> List.fold (fun (brief, reasons) name ->
            let theirs = brief.Places |> List.map _.Name

            match heroCalledAs name with
            | Some hero when isTyped typed name ->
                brief,
                reasons
                @ [ $"another name for your hero {hero.Trim()}: you told the storyteller of {name}, and the tale could mean either" ]
            | None when isTyped typed name || not (clashes others places name) -> brief, reasons
            | _ ->
                let known = heroes @ others @ (brief.People |> List.map _.Name |> List.except [ name ])
                let given = other known (places @ theirs) name

                let first = Creation.firstName name |> Option.map (fun _ -> firstWord name, firstWord given)

                renamed name given first brief, reasons)

    let withPlaces, placeReasons =
        ((withPeople, []), withPeople.Places |> List.map _.Name)
        ||> List.fold (fun (brief, reasons) name ->
            match heroes |> List.tryFind (Slug.samePlace name) with
            | None when isTyped typed name || not (others |> List.exists (Slug.samePlace name)) -> brief, reasons
            | Some hero when isTyped typed name ->
                brief,
                reasons
                @ [ $"another name for your hero {hero.Trim()}: you told the storyteller of a place called {name}" ]
            | _ ->
                let known = heroes @ others @ (brief.People |> List.map _.Name)
                let given = fresh known (places @ (brief.Places |> List.map _.Name)) name
                renamed name given None brief, reasons)

    match personReasons @ placeReasons with
    | [] -> Ok withPlaces
    | reasons -> Error reasons

/// A rolled world whose heroes each have a name of their own: not another hero's, the start place's, one of the `taken` (the
/// people and places of the talk, and who was picked from the library), nor one that no hero can have.
let world (taken: string list) (world: Creation.WorldChoice) : Creation.WorldChoice =
    let party =
        ([], world.Party)
        ||> List.fold (fun made hero ->
            let people = taken @ (made |> List.map (fun (one: Creation.PcChoice) -> one.Name))
            let places = world.Place :: taken

            if isUnusable hero.Name || clashes people places hero.Name then
                let later = world.Party |> List.map _.Name |> List.except [ hero.Name ]
                let name = other (people @ later) places hero.Name

                let told text =
                    let text = inText hero.Name name text

                    if (Creation.firstName hero.Name).IsSome then
                        firstInText people (firstWord hero.Name) (firstWord name) text
                    else
                        text

                made
                @ [ { hero with
                        Name = name
                        Concept = told hero.Concept
                        Looks = told hero.Looks } ]
            else
                made @ [ hero ])

    { world with Party = party }
