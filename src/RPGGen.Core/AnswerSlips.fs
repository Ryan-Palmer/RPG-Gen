/// Small slips in the Resolver's answer that code mends before the rules judge it (the dress rehearsal of 31 December,
/// docs/design/rehearsal-small.md): an id where a name belongs, somebody new left in the place that the party goes out of,
/// and a new foe put somewhere else than the page has them (`facing`).
module RPGGen.Core.AnswerSlips

open System.Text.RegularExpressions

let private isId =
    Regex(@"^[a-z0-9']+([-_][a-z0-9']+)+$", RegexOptions.CultureInvariant ||| RegexOptions.Compiled)

/// "osgar-rope" -> "osgar rope", for the players read it. The id that code makes of it stays the same.
let words (name: string) = if isId.IsMatch(name.Trim()) then name.Trim().Replace('-', ' ').Replace('_', ' ') else name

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

let private placeWords (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"\p{L}{4,}")
    |> Seq.map _.Value
    |> Seq.except [ "saint"; "from"; "with" ]
    |> Set.ofSeq

/// A new foe put at a known place elsewhere, whose name neither the player's words nor the beat (`told`) have any word of:
/// the page has them here (the evening of 31 December: cultists "surged into the room" and were made 45 minutes away). One
/// who waits in a yard or an alley has it named. Not in a fight, not on a page that moves the party, and not somebody
/// the story already knows by that name, whom the rules bring (#356).
let facing (world: World) (told: string) (ops: Op list) : Op list =
    let said = placeWords told

    let isKnown (spec: NewCharacter) =
        (Decide.castNamesake world spec).IsSome
        || world.Characters.Values |> Seq.exists (fun one -> Names.nameKey one.Name = Names.nameKey spec.Name)

    let isUnsaid (place: string) =
        LocationId place <> world.PartyLocation
        && world.Locations.TryFind(LocationId place)
           |> Option.exists (fun known -> Set.intersect said (placeWords known.Name) |> Set.isEmpty)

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
let mend (world: World) (ops: Op list) : Op list = ops |> List.map named |> withParty world
