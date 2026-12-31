/// Small slips in the Resolver's answer that code mends before the rules judge it (the dress rehearsal of 31 December,
/// docs/design/rehearsal-small.md): an id where a name belongs, somebody new left in the place that the party goes out of, and a
/// spell written into a hero's look.
module RPGGen.Core.AnswerSlips

open System.Text.RegularExpressions

let private isId =
    Regex(@"^[a-z0-9']+([-_][a-z0-9']+)+$", RegexOptions.CultureInvariant ||| RegexOptions.Compiled)

/// "barnaby-rope" -> "barnaby rope", for the players read it. The id that code makes of it stays the same.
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
/// finds there in the place it comes from, whether it writes them before or after the way in, and the things too. They are made
/// where the party then stands. A thing written before the way in stays: as often as not it was left there. So does whoever and
/// whatever is there already, for the rules know them by their name and place; and nothing is moved when the party goes on or back.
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

        let liesThere (name: string) =
            world.Items.Values
            |> Seq.exists (fun one ->
                match one.Holder with
                | InLocation place -> isPassed place && Names.isSameThing one.Name name
                | _ -> false)

        let brought index op =
            match op with
            | CreateCharacter({ Place = Place place } as spec) when
                (List.contains place passed || (index < entering && place = "here")) && not (isThere spec.Name)
                ->
                Some(CreateCharacter { spec with Place = Place "here" })
            | CreateItem({ Destination = Destination place } as spec) when
                index > entering && List.contains place passed && not (liesThere spec.Name)
                ->
                Some(
                    CreateItem
                        { spec with
                            Destination = Destination "here" }
                )
            | _ -> None

        let indexed = ops |> List.indexed
        let late = indexed |> List.choose (fun (index, op) -> brought index op)

        indexed
        |> List.filter (fun (index, op) -> (brought index op).IsNone)
        |> List.collect (fun (index, op) -> if index = entering then op :: late else [ op ])
    | _ -> ops

/// The answer as the rules judge it.
let mend (world: World) (ops: Op list) : Op list = ops |> List.map named |> withParty world

/// Without the look of a hero on whom a spell has just begun: it tells of the spell, whose end would leave it there. The sheet shows
/// the spell for as long as it lasts. `events`: what the page's acts did.
let dropSpellLooks (world: World) (events: Event list) (ops: Op list) : Op list * Rejection list =
    let spelled =
        events
        |> List.choose (function
            | FeatureStarted(who, { Feature = Spelled _ }) when List.contains who world.Party -> Some who
            | _ -> None)

    let dropped, kept =
        ops
        |> List.partition (function
            | UpdateDescription(Character who, _) -> List.contains who spelled
            | _ -> false)

    kept,
    dropped
    |> List.map (fun op ->
        { Op = op
          Errors = [ "a spell that has begun on them is on their sheet as long as it lasts; it is no lasting look" ] })
