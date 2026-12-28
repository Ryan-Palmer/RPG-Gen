/// A creature of the plan is real from the page that finds a sign of it (#383, docs/design/hung-threats.md). Until now it
/// was only a name until the Resolver happened to make it: the pages told its tracks and its sounds, and nobody was there
/// to be met. Code makes it at the place of its event, once a clue to that event is found or the event is told. It stays
/// there: no clock, and it never follows the party. The model only says what it is by its name and role: a hum or a tide
/// is nobody. Pure: the plot step asks and records.
module RPGGen.Core.Signs

/// The most creatures asked about after one page.
let private mostAsked = 2

/// The places where the party has slept: no creature is put where they rest.
let private sleptAt (pages: Page list) : Set<LocationId> =
    pages
    |> List.indexed
    |> List.filter (fun (_, page) -> page.Events |> List.exists _.IsLongRestEnded)
    |> List.map (fun (index, _) -> (Evolve.ofPages (List.truncate (index + 1) pages)).PartyLocation)
    |> Set.ofList

/// Whether the party has found a sign of this event, or a page has told it.
let private isShown (world: World) (beat: Beat) =
    beat.Lost.IsNone
    && (beat.Reached.IsSome
        || StoryArc.secretOf world.Notebook beat
           |> Option.exists (fun secret -> secret.EarnedOn.IsSome || secret.Clues |> List.exists _.FoundOn.IsSome))

/// The plan's creatures to make after the last of `pages`, each with its place: a sign found, not in the world yet, and
/// the place judged not safe, with no open job and never slept in. None while a fight is on or the book is closing. An event may name a
/// person who is not there ("a payment to the silversmith"), so creatures only.
let toMake (pages: Page list) : (CastEntry * LocationId) list =
    let world = Evolve.ofPages pages

    match world.Arc with
    | Some arc when arc.Closed.IsNone && world.Combat.IsNone && not (StoryArc.closing world) ->
        let found =
            arc.Cast
            |> List.filter (fun entry -> entry.Kind.IsCastCreature && entry.Bound.IsNone)
            |> List.choose (fun entry ->
                arc.Beats
                |> List.filter (fun beat -> List.contains entry.Key beat.Needs && isShown world beat)
                |> List.tryPick (StoryArc.placeOf arc)
                |> Option.filter (fun place ->
                    world.Judged.TryFind place = Some false
                    && not (place = world.PartyLocation && StoryArc.isSafe world))
                |> Option.map (fun place -> entry, place))

        if found.IsEmpty then
            []
        else
            let slept = sleptAt pages
            found |> List.filter (snd >> slept.Contains >> not) |> List.truncate mostAsked
    | _ -> []

/// The blocks for a creature that is none of those the question knows, by its kind.
let private usual (kind: Creatures.Kind) =
    match kind with
    | Creatures.Kind.Animal
    | Creatures.Kind.Monster -> [ "giant-rat" ]
    | Creatures.Kind.Dead -> [ "zombie"; "skeleton" ]
    | Creatures.Kind.Made -> [ "animated-armor"; "skeleton" ]
    | Creatures.Kind.Person
    | Creatures.Kind.Unknown -> []

/// Its stat block: the first of its creature's, then of its kind's, that the party could face (the Low budget).
let blockFor (world: World) (kind: Creatures.Kind) (creature: Creatures.Creature option) : string option =
    (creature |> Option.map _.Blocks |> Option.defaultValue []) @ usual kind
    |> List.tryFind (fun key ->
        Srd.tryStatBlock key |> Option.exists (fun block -> block.Xp <= Encounter.budget Low world))

/// The creature made at its place with this block, and bound to the plan. Somebody of its name who is in the world already is
/// taken instead. `page`: the page just written.
let made (world: World) (page: int) (entry: CastEntry) (place: LocationId) (block: string) : Event list =
    match StoryArc.namesake world entry with
    | Some entity -> [ CastBound(entry.Key, entity, page) ]
    | None ->
        let op =
            match CastMade.creation entry with
            | CreateCharacter spec ->
                CreateCharacter
                    { spec with
                        Place = Place(Id.location place)
                        StatBlock = Some block }
            | other -> other

        let _, events, _ = Decide.applyOps (Decide.unchecked (Rng.seeded (uint64 (29 + page)))) world [ op ]

        events @ StoryArc.bind (Evolve.fold world events) page events
