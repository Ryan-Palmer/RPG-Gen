/// The people of the character library whose home a known land is (#640, docs/design/character-library.md section 8): who
/// fits, by code alone, and what a story is given of them.
module RPGGen.Core.Locals

open System
open RPGGen.Core.CharacterLibrary

/// Place names of one word that any land's text may use for something else.
let private generic =
    set
        [ "catacombs"
          "chasm"
          "citadel"
          "city"
          "harbor"
          "harbour"
          "inn"
          "labyrinth"
          "market"
          "obelisk"
          "road"
          "sewers"
          "tower"
          "town"
          "underside"
          "village" ]

/// The most of a concept that stands for a trade.
let private tradeLength = 90

/// The words that a home must have, in a row, to name this place; none for a name too plain to tell.
let private placeWords (name: string) =
    match Text.plainWords name |> List.ofArray with
    | "the" :: rest
    | rest ->
        match rest with
        | [ one ] when one.Length < 4 || generic.Contains one -> []
        | words -> words

/// Where in this land somebody of this home is found: a safe place of it, or None inside for the land at large. None
/// outside: they are not of it, or their home names only places that are not safe, where a name could give the story away.
let private whereabouts (land: Setup.KnownLand) (home: string) : string option option =
    let parts =
        home.Split([| ','; ';'; '/' |]) |> Array.map (Text.plainWords >> List.ofArray) |> List.ofArray

    let isNamed (name: string) =
        match placeWords name with
        | [] -> false
        | words -> parts |> List.exists (List.windowed words.Length >> List.contains words)

    let places = land.Places |> List.filter (_.Name >> isNamed)

    // A land of two names is named by either: "Town and the Moor".
    let isLand = land.Name :: List.ofArray (land.Name.Split " and ") |> List.exists isNamed

    match
        places
        |> List.filter _.Safe
        |> List.sortByDescending (_.Name >> placeWords >> String.concat " " >> String.length)
    with
    | exact :: _ -> Some(Some exact.Name)
    | [] when places.IsEmpty && isLand -> Some None
    | [] -> None

/// Those to meet whose home is in this land and whose file is sound, each with where they are found. Only the known dead are
/// left out. One entry for one person: the first of them.
let fitting (land: Setup.KnownLand) (year: int option) (library: LibraryCharacter list) =
    let isDead (origin: Origin) = Option.map2 (fun died now -> died < now) origin.Died year |> Option.defaultValue false

    library
    |> List.fold
        (fun (found: (LibraryCharacter * string option) list) character ->
            match character.From with
            | Some origin when isToMeet character && not (isDead origin) ->
                match whereabouts land origin.Home with
                | Some at when
                    (problems character).IsEmpty
                    && not (
                        found |> List.exists (fun (other, _) -> Residents.isSame other.Hero.Name character.Hero.Name)
                    )
                    ->
                    (character, at) :: found
                | _ -> found
            | _ -> found)
        []
    |> List.rev

/// The library without whoever a region file lists at a place that is not safe: mostly foes, whose names could give a story
/// away.
let without (foes: string list) (library: LibraryCharacter list) =
    library
    |> List.filter (fun character -> not (foes |> List.exists (Residents.isSame character.Hero.Name)))

let private trade (character: LibraryCharacter) =
    match character.From |> Option.bind _.Work |> Option.map Text.oneLine with
    | Some work when work <> "" -> work
    | _ ->
        let concept = (Text.oneLine character.Hero.Concept).TrimEnd '.'

        if concept.Length <= tradeLength then
            concept
        else
            let cut = concept.Substring(0, tradeLength + 1)

            match cut.LastIndexOf ' ' with
            | -1 -> concept.Substring(0, tradeLength)
            | space -> cut.Substring(0, space).TrimEnd([| ','; ';'; ':'; ' ' |])

let private resident (land: Setup.KnownLand) (character: LibraryCharacter, at: string option) : Resident =
    { Name = Text.oneLine character.Hero.Name
      People = None
      Pronouns = character.Hero.Pronouns
      Trade = trade character
      At = at
      Land = land.Name }

/// The land's own people (`rows`, from its file) and the library's, one entry for one person, and the library's cards. The
/// file's row says where they are and what they do, and the card who they are. Nobody of the library has a name of one in
/// `taken`.
let join
    (land: Setup.KnownLand)
    (year: int option)
    (taken: string list)
    (rows: Resident list)
    (library: LibraryCharacter list)
    : Resident list * GivenPerson list =
    let found =
        fitting land year library
        |> List.filter (fun (character, _) -> not (taken |> List.exists (Residents.isSame character.Hero.Name)))

    let theirs = found |> List.map (resident land)

    let joined, added =
        theirs
        |> List.fold
            (fun (rows: Resident list, added) one ->
                match rows |> List.tryFindIndex (fun row -> Residents.isSame row.Name one.Name) with
                | Some index ->
                    let row = rows[index]

                    let both =
                        { row with
                            Name = one.Name
                            Pronouns = one.Pronouns |> Option.orElse row.Pronouns }

                    let others =
                        rows
                        |> List.indexed
                        |> List.choose (fun (other, entry) ->
                            if other = index then Some both
                            elif Residents.isSame entry.Name one.Name then None
                            else Some entry)

                    others, added
                | None -> rows, one :: added)
            (rows, [])

    joined @ List.rev added, found |> List.map (fst >> asGiven)

/// Two at most for the plan of a story (more pushed its places out, #327), by the story's own seed, those at the start
/// place first. `others` and `taken` as `CharacterLibrary.people` has them: a clash leaves that one out.
let choose
    (seed: uint64)
    (startPlace: string)
    (others: string list)
    (taken: string list)
    (found: (LibraryCharacter * string option) list)
    : GivenPerson list =
    let rng = Rng.seeded seed

    found
    |> List.map (fun (character, at) ->
        (not (at |> Option.exists (Slug.samePlace startPlace)), rng.Next 1_000_000), character)
    |> List.sortBy fst
    |> List.fold
        (fun (chosen: LibraryCharacter list) (_, character) ->
            if chosen.Length < 2 && (people others taken (chosen @ [ character ])).IsOk then
                chosen @ [ character ]
            else
                chosen)
        []
    |> List.map asGiven

/// A new story's opening with the people of its land: two of the library's for the plan, and the others to be met. One of no
/// known land, and one that nobody fits, as it is.
let settle (seed: uint64) (year: int option) (library: LibraryCharacter list) (spec: Setup.OpeningSpec) =
    match spec.Land with
    | None -> spec
    | Some land ->
        let heroes = spec.Party |> List.map _.Name

        let asked = spec.Brief |> Option.map _.People |> Option.defaultValue [] |> List.map _.Name

        let others = heroes @ asked
        let residents, cards = join land year others land.Residents library

        if cards.IsEmpty then
            spec
        else
            let places = spec.Bible.Title :: spec.StartName :: (spec.Nearby |> List.map _.Name)
            let planned = choose seed spec.StartName others places (fitting land year library)

            { spec with
                Given = spec.Given @ planned
                Land =
                    Some
                        { land with
                            Residents = residents
                            Cards =
                                cards
                                |> List.filter (fun card -> planned |> List.forall (fun one -> one.Name <> card.Name)) } }
