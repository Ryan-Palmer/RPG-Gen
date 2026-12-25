namespace RPGGen.Core

open RPGGen.Core.Tables

/// A side job that code rolled (#272, docs/design/jobs-place.md): a place with a trouble, and names for its people.
type JobRoll =
    {
        Place: Rows.Place
        Trouble: Rows.Trouble
        /// Somebody in the town, made with the job.
        Asker: string
        First: string
        Second: string
    }

/// Side jobs: a place where something is going on, and somebody in town who has a reason to care. Pure.
module Jobs =
    let private pick (rng: Rng) (rows: 'row list) = rows[rng.Next rows.Length - 1]

    let private shuffled (rng: Rng) (rows: 'row list) =
        rows |> List.map (fun row -> rng.Next 1_000_000, row) |> List.sortBy fst |> List.map snd

    /// The places of `rows` that suit a town's land, each with its trouble if that suits it too, in the order that code
    /// tries them.
    let places (rng: Rng) (settings: Set<Rows.Setting>) (troubles: Rows.Trouble list) (rows: Rows.Place list) =
        rows
        |> List.choose (fun place ->
            troubles
            |> List.tryFind (fun trouble -> trouble.Place = place.Name)
            |> Option.filter (fun trouble ->
                place.Needs.IsEmpty && Rows.suits place.Settings settings && Rows.suits trouble.Settings settings)
            |> Option.map (fun trouble -> place, trouble))
        |> shuffled rng

    /// The names in the world that a new person or place may not have.
    let taken (world: World) =
        [ yield! world.Characters.Values |> Seq.map _.Name
          yield! world.Locations.Values |> Seq.map _.Name
          yield! world.Items.Values |> Seq.map _.Name
          yield! world.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.map _.Name ]

    let private placeNamed (name: string) = "The " + name

    /// The places whose trouble is nearly that of `name`.
    let private near (name: string) =
        Troubles.near
        |> List.collect (fun (one, other) ->
            if one = name then [ other ]
            elif other = name then [ one ]
            else [])

    /// Up to `count` jobs from the first of `places`. All the new people of one town have names of one sound, and the
    /// three of one job have different first letters. No person and no place has a name in `taken`, and no job is nearly
    /// the same as one here or one whose place is in `taken`: a job's place stays in its story.
    let roll (rng: Rng) (taken: string list) (count: int) (places: (Rows.Place * Rows.Trouble) list) =
        let isFree name = not (taken |> List.exists (StoryArc.sameName name))

        // Dealt letter by letter, round after round: a reader mixes up a Tharahan and a Tharennow.
        let names =
            pick rng PeopleNames.families
            |> Rows.names
            |> List.filter isFree
            |> shuffled rng
            |> List.groupBy Seq.head
            |> List.collect (snd >> List.indexed)
            |> List.sortBy fst
            |> List.map snd

        ([], places)
        ||> List.fold (fun dealt (place: Rows.Place, trouble) ->
            let isNew name = isFree (placeNamed name)
            let isDealt name = dealt |> List.exists (fun (other: Rows.Place, _) -> other.Name = name)

            if
                isNew place.Name && near place.Name |> List.forall (fun other -> isNew other && not (isDealt other))
            then
                dealt @ [ place, trouble ]
            else
                dealt)
        |> List.truncate count
        |> List.mapi (fun index (place, trouble) ->
            { Place = place
              Trouble = trouble
              Asker = names[3 * index]
              First = names[3 * index + 1]
              Second = names[3 * index + 2] })

    let placeName (roll: JobRoll) = placeNamed roll.Place.Name

    /// A row's text with the job's names in it.
    let filled (roll: JobRoll) (text: string) =
        text
            .Replace("{asker}", roll.Asker)
            .Replace("{first}", roll.First)
            .Replace("{second}", roll.Second)
            .Replace("{place}", "the " + roll.Place.Name)

    /// The job as the story keeps it. `world`: with its `parts` made.
    let hook (world: World) (key: HookKey) (roll: JobRoll) : Hook =
        let text = filled roll

        // No two people of a job, and nobody in its story, share a name (`roll`).
        let person name = world.Characters.Values |> Seq.find (fun person -> person.Name = name) |> _.Id

        let place = world.Locations.Values |> Seq.find (fun place -> place.Name = placeName roll)

        let thing isAt =
            roll.Trouble.Thing
            |> Option.filter (snd >> isAt)
            |> Option.bind (fun (name, _) -> world.Items.Values |> Seq.tryFind (fun item -> item.Name = name))
            |> Option.map _.Id

        { Key = key
          Title = text roll.Trouble.Title
          Goal = text roll.Trouble.Goal
          Holder = ContactPerson(person roll.Asker)
          Pay = roll.Trouble.Pay
          Taken = None
          Place =
            Some
                { At = place.Id
                  Why = text roll.Trouble.Why
                  Done = text roll.Trouble.Done
                  Wants =
                    [ person roll.First, text roll.Trouble.First.Wants
                      person roll.Second, text roll.Trouble.Second.Wants ]
                  Really = text roll.Trouble.Really
                  Against =
                    match roll.Trouble.Against with
                    | Rows.Against.First -> person roll.First
                    | Rows.Against.Second -> person roll.Second
                  Stood = false
                  Doubted = false
                  Told = false
                  // What the party carries in is no goal to stand in the way of.
                  Thing = thing (_.IsParty >> not)
                  Carried = thing _.IsParty
                  Fetch =
                    match roll.Trouble.End with
                    | Rows.TroubleEnd.Brought -> Some JustBring
                    | Rows.TroubleEnd.BroughtSo -> Some BringMore
                    | _ -> None
                  Shown = text roll.Trouble.Shown
                  InView = roll.Trouble.InView } }

    /// The job's parts as ops, in order: the one who asks, here; the place, one way from here, and the two people there; and the
    /// thing it is about, if there is one.
    let parts (world: World) (roll: JobRoll) : Op list =
        let slug (name: string) = Slug.unique (World.idTaken world) (Slug.ofName name)
        let placeName = placeName roll
        let place = slug placeName

        let someone name (who: Rows.Met) attitude where =
            CreateCharacter
                { Name = name
                  Pronouns = Some who.Pronouns
                  Concept = who.Look
                  Visual = who.Look
                  Description = who.Look
                  StatBlock = Some "commoner"
                  Attitude = attitude
                  Place = Place where
                  Carrying = [] }

        [ CreateLocation
              { Name = placeName
                Description = roll.Place.See
                Visual = roll.Place.See
                ConnectTo = Some(Place "here")
                WayThere = $"the way to {placeName}"
                WayBack = "the way back"
                PartyEntersNow = false }
          someone roll.Asker roll.Trouble.Asker Friendly "here"
          someone roll.First roll.Trouble.First.Who Indifferent place
          someone roll.Second roll.Trouble.Second.Who Indifferent place
          match roll.Trouble.Thing with
          | None -> ()
          | Some(thing, at) ->
              let holder =
                  match at with
                  // Theirs until the party takes the job.
                  | Rows.ThingAt.Party -> slug roll.Asker
                  | Rows.ThingAt.First -> slug roll.First
                  | Rows.ThingAt.Place -> place

              CreateItem
                  { Name = thing
                    Description = thing
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination holder
                    Quantity = 1 } ]
