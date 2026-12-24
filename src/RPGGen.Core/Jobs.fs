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

/// What the player reads of a job, and what its place and people look like. It holds nothing of what is hidden.
type JobWords =
    { PlaceName: string
      PlaceLook: string
      AskerLook: string
      FirstLook: string
      SecondLook: string
      Why: string
      Goal: string
      Title: string }

/// Side jobs: a place where something is going on, and somebody in town who has a reason to care. Pure.
module Jobs =
    let private pick (rng: Rng) (rows: 'row list) = rows[rng.Next rows.Length - 1]

    let private shuffled (rng: Rng) (rows: 'row list) =
        rows |> List.map (fun row -> rng.Next 1_000_000, row) |> List.sortBy fst |> List.map snd

    /// The places of `rows` that suit a town's land, in the order that code tries them.
    let places (rng: Rng) (settings: Set<Rows.Setting>) (rows: Rows.Place list) =
        rows
        |> List.filter (fun place -> place.Needs.IsEmpty && Rows.suits place.Settings settings)
        |> shuffled rng

    /// Up to `count` jobs from the first of `places` that have a trouble. All the new people of one town have names of one sound, none of them
    /// in `taken`.
    let roll (rng: Rng) (troubles: Rows.Trouble list) (taken: string list) (count: int) (places: Rows.Place list) =
        let names =
            pick rng PeopleNames.families
            |> Rows.names
            |> List.filter (fun name -> not (taken |> List.exists (StoryArc.sameName name)))
            |> shuffled rng

        places
        |> List.choose (fun place ->
            troubles
            |> List.tryFind (fun trouble -> trouble.Place = place.Name)
            |> Option.map (fun trouble -> place, trouble))
        |> List.truncate count
        |> List.mapi (fun index (place, trouble) ->
            { Place = place
              Trouble = trouble
              Asker = names[3 * index]
              First = names[3 * index + 1]
              Second = names[3 * index + 2] })

    /// A row's text with the job's names in it.
    let filled (roll: JobRoll) (place: string) (text: string) =
        text
            .Replace("{asker}", roll.Asker)
            .Replace("{first}", roll.First)
            .Replace("{second}", roll.Second)
            .Replace("{place}", place)

    /// The row's own words for the job, with no model.
    let plain (roll: JobRoll) : JobWords =
        let name = "the " + roll.Place.Name
        let trouble = roll.Trouble

        { PlaceName = "The " + roll.Place.Name
          PlaceLook = roll.Place.See
          AskerLook = trouble.Asker.Look
          FirstLook = trouble.First.Who.Look
          SecondLook = trouble.Second.Who.Look
          Why = filled roll name trouble.Why
          Goal = filled roll name trouble.Goal
          Title = filled roll name trouble.Title }

    /// What the two people at the place want, and what both of them know. For the page's note, when they are there.
    let known (roll: JobRoll) (words: JobWords) =
        let text = filled roll words.PlaceName

        let hidden =
            $"What the party does not know yet: {text roll.Trouble.Really} What gives it away: {text roll.Trouble.Shown}"

        [ roll.First, $"{text roll.Trouble.First.Wants} {hidden}"
          roll.Second, $"{text roll.Trouble.Second.Wants} {hidden}" ]

    let private limit = 240

    /// What code finds wrong with the words for `roll`, a line each, for the one retry. `taken`: names already in the
    /// world.
    let problems (taken: string list) (words: JobWords) : string list =
        let line what text = StoryArc.lineProblems $"the {what}" limit text

        [ if taken |> List.exists (StoryArc.sameName words.PlaceName) then
              yield $"'{words.PlaceName}' is in the story already: write a new name"
          yield! line "place name" words.PlaceName
          yield! line "place look" words.PlaceLook
          yield! line "look of the one who asks" words.AskerLook
          yield! line "first person's look" words.FirstLook
          yield! line "second person's look" words.SecondLook
          yield! line "reason" words.Why
          yield! line "goal" words.Goal
          yield! line "title" words.Title
          if
              words.PlaceName.Trim() <> ""
              && not (words.Goal.Contains(words.PlaceName.Trim(), System.StringComparison.OrdinalIgnoreCase))
          then
              yield $"the goal does not name the place, '{words.PlaceName}'" ]

    /// The job's parts as ops, in order: the one who asks, here; the place, one way from here, and the two people there; and the
    /// thing it is about, if there is one.
    let parts (world: World) (roll: JobRoll) (words: JobWords) : Op list =
        let slug (name: string) = Slug.unique (World.idTaken world) (Slug.ofName name)
        let place = slug words.PlaceName

        let someone name look (who: Rows.Met) attitude where =
            CreateCharacter
                { Name = name
                  Pronouns = Some who.Pronouns
                  Concept = who.Look
                  Visual = look
                  Description = look
                  StatBlock = Some "commoner"
                  Attitude = attitude
                  Place = Place where
                  Carrying = [] }

        [ CreateLocation
              { Name = words.PlaceName
                Description = words.PlaceLook
                Visual = words.PlaceLook
                ConnectTo = Some(Place "here")
                WayThere = $"the way to {words.PlaceName}"
                WayBack = "the way back"
                PartyEntersNow = false }
          someone roll.Asker words.AskerLook roll.Trouble.Asker Friendly "here"
          someone roll.First words.FirstLook roll.Trouble.First.Who Indifferent place
          someone roll.Second words.SecondLook roll.Trouble.Second.Who Indifferent place
          match roll.Trouble.Thing with
          | None -> ()
          | Some(thing, at) ->
              let holder =
                  match at, world.Party with
                  | Rows.ThingAt.Party, first :: _ -> Id.character first
                  | Rows.ThingAt.First, _ -> slug roll.First
                  | _ -> place

              CreateItem
                  { Name = thing
                    Description = thing
                    Category = ItemCategory.Gear
                    SrdKey = None
                    ValueCp = None
                    Destination = Destination holder
                    Quantity = 1 } ]
