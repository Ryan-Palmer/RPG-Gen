/// Small slips in the Resolver's answer that code mends before the rules judge it (the dress rehearsal of 31 December,
/// docs/design/rehearsal-small.md): an id where a name belongs, somebody new left in the place that the party goes out of,
/// and a new foe put somewhere else than the page has them (`facing`).
module RPGGen.Core.AnswerSlips

open System.Text.RegularExpressions

let private isId =
    Regex(@"^[a-z0-9']+([-_][a-z0-9']+)+$", RegexOptions.CultureInvariant ||| RegexOptions.Compiled)

/// "osgar-rope" -> "osgar rope", for the players read it. The id that code makes of it stays the same.
let words (name: string) = if isId.IsMatch(name.Trim()) then name.Trim().Replace('-', ' ').Replace('_', ' ') else name

/// What a living person has and nobody can hold.
let private ofBody =
    Regex(
        @"^(-s)?-(gasp|throat|voice|gaze|scream|laugh|laughter|smile|sigh|whisper|heartbeat)$",
        RegexOptions.CultureInvariant
    )

let private slug (name: string) =
    let slug = Slug.ofName name
    if slug.StartsWith "the-" then slug[4..] else slug

/// Is this name a part of one of these people: "The Frantic Man's Gasp"?
let private isPartOf (people: string list) (name: string) =
    let name = slug name

    people
    |> List.exists (fun person ->
        name.StartsWith(person, System.StringComparison.Ordinal) && ofBody.IsMatch(name[person.Length ..]))

/// The answer without the things that are none: somebody made with their own throat, themselves or another person among what they
/// carry, and a thing made of a living person's gasp. A name in words that only happens to be somebody's stays, unless a hero has it.
let private withoutNoThings (world: World) (ops: Op list) =
    let living =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Life <> Dead)
        |> Seq.map (_.Name >> slug)
        |> List.ofSeq

    let people =
        living
        @ (ops
           |> List.choose (function
               | CreateCharacter spec -> Some(slug spec.Name)
               | _ -> None))

    let ids = world.Characters.Keys |> Seq.map (Id.character >> slug) |> Set.ofSeq
    // A name of one word may be a bird's or a weapon's: Wren, Pike.
    let heroes = World.heroes world |> List.map (_.Name >> slug) |> List.filter _.Contains('-')

    let isNobodys (spec: NewCharacter) (carried: string) =
        let name = slug carried

        name = slug spec.Name
        || List.contains name heroes
        || (isId.IsMatch(carried.Trim()) && (ids.Contains name || List.contains name people))
        || isPartOf [ slug spec.Name ] carried

    let gone =
        ops
        |> List.choose (function
            | CreateItem spec when isPartOf people spec.Name -> Some(Slug.ofName spec.Name)
            | _ -> None)

    ops
    |> List.choose (function
        | CreateItem spec when isPartOf people spec.Name -> None
        | TransferItem(id, _) when List.contains (Id.item id) gone -> None
        | CreateCharacter spec when spec.Carrying |> List.exists (isNobodys spec) ->
            Some(
                CreateCharacter
                    { spec with
                        Carrying = spec.Carrying |> List.filter (isNobodys spec >> not) }
            )
        | op -> Some op)

/// The names that the answer gives new things, people and places, and what somebody is hurt by, with no id among them.
let private named (op: Op) =
    match op with
    | CreateItem spec -> CreateItem { spec with Name = words spec.Name }
    | CreateLocation spec -> CreateLocation { spec with Name = words spec.Name }
    | CreateCharacter spec ->
        CreateCharacter
            { spec with
                Name = words spec.Name
                Carrying = spec.Carrying |> List.map words }
    | Damage(who, reason, severity, damageType) -> Damage(who, words reason, severity, damageType)
    | Fall(who, feet, reason) -> Fall(who, feet, words reason)
    | _ -> op

/// The party goes into a place that this answer makes, which has no id yet that the answer could use: so it puts the people it
/// finds there in the place it comes from, whether it writes them before or after the way in. They are made where the party then
/// stands. Not somebody who is in that old place already, for the rules know them by name and place; and nobody is moved when
/// the party goes on or back. Things found there are the rules' (`Decide.foundHere`, #519).
let private withParty (world: World) (ops: Op list) =
    let isNew (spec: NewLocation) =
        spec.PartyEntersNow
        && not (world.Locations.Values |> Seq.exists (fun place -> Slug.samePlace place.Name spec.Name))

    let isEntry =
        function
        | CreateLocation spec -> isNew spec
        | _ -> false

    match List.tryFindIndex isEntry ops with
    | Some entering when not (ops |> List.skip (entering + 1) |> List.exists _.IsMoveParty) ->
        let passed =
            Id.location world.PartyLocation
            :: (ops
                |> List.take entering
                |> List.choose (function
                    | MoveParty(LocationId toward) -> Some toward
                    | _ -> None))

        let isPassed (LocationId id) = List.contains id passed

        let isThere (name: string) =
            world.Characters.Values
            |> Seq.exists (fun one ->
                one.Life <> Dead && isPassed one.Location && Names.nameKey one.Name = Names.nameKey name)

        let brought index op =
            match op with
            | CreateCharacter({ Place = Place place } as spec) when
                (List.contains place passed || (index < entering && place = "here")) && not (isThere spec.Name)
                ->
                Some(CreateCharacter { spec with Place = Place "here" })
            | _ -> None

        let indexed = ops |> List.indexed
        let late = indexed |> List.choose (fun (index, op) -> brought index op)

        indexed
        |> List.filter (fun (index, op) -> (brought index op).IsNone)
        |> List.collect (fun (index, op) -> if index = entering then op :: late else [ op ])
    | _ -> ops

/// The words of four letters or more, without a plural's "s".
let private placeWords (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"\p{L}{4,}")
    |> Seq.map (_.Value >> fun word -> word.TrimEnd 's')
    |> Seq.except [ "saint"; "from"; "with" ]
    |> Set.ofSeq

/// Does `told` have a word of the place's name? A name of short words only ("The Red Fox") must be there whole.
let private isSaid (told: string) (place: string) =
    let own = placeWords place

    if own.IsEmpty then
        told.Contains(StoryArc.bareName place, System.StringComparison.OrdinalIgnoreCase)
    else
        not (Set.intersect own (placeWords told)).IsEmpty

/// A new foe put at a known place elsewhere, of whose name the player's words, the beat and the reply (`told`) have no
/// word: the page has them here (the evening of 31 December: cultists "surged into the room" and were made 45 minutes
/// away). One who waits in a yard or an alley has it named. Not in a fight, not on a page with a move to a known place, not
/// one of the plan's cast, who may be at their lair, and not a named person whom the story knows.
let facing (world: World) (told: string) (ops: Op list) : Op list =
    let cast =
        (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

    let isKnown (spec: NewCharacter) =
        let key = Names.nameKey spec.Name

        (Decide.castNamesake world spec).IsSome
        || cast |> List.exists (fun entry -> Names.nameKey entry.Name = key)
        || (Names.isNamedPerson spec.Name
            && world.Characters.Values |> Seq.exists (fun one -> Names.nameKey one.Name = key))

    let isUnsaid (place: string) =
        LocationId place <> world.PartyLocation
        && world.Locations.TryFind(LocationId place)
           |> Option.exists (fun known -> not (isSaid told known.Name))

    if world.Combat.IsSome || ops |> List.exists _.IsMoveParty then
        ops
    else
        ops
        |> List.map (function
            | CreateCharacter({ Attitude = Hostile
                                Place = Place place } as spec) when isUnsaid place && not (isKnown spec) ->
                CreateCharacter { spec with Place = Place "here" }
            | op -> op)

/// The answer as the rules judge it.
let mend (world: World) (ops: Op list) : Op list = ops |> withoutNoThings world |> List.map named |> withParty world
