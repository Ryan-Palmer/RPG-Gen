/// The side jobs of a town (#334, docs/design/jobs-in-play.md section 4g): two rows that suit its land, made at once, so that
/// each waits at its place whether the party takes it or not. Pure: the dice come from the story itself.
module RPGGen.Core.JobDeal

open RPGGen.Core.Tables

/// Jobs that a town has, in one act.
let count = 2

/// The party stands in a town that wants jobs after page `page`: no place of it, an inn or a yard, was dealt any in this act,
/// it is not itself a job's place, nor a short walk from one that a town was dealt in this act (334-stories-trial: docks on
/// the way out of a job's place, seven miles from their town, were taken for another).
let isWanted (world: World) (page: int) =
    SideQuests.toSeed world page
    && (let began = world.Arc |> Option.bind StoryArc.current |> Option.bind _.Began |> Option.defaultValue 0
        let town = Road.townOf world world.PartyLocation

        let isDealt place = world.Seeded.TryFind place |> Option.exists (fun seeded -> seeded >= began)

        let jobPlaces = world.Hooks |> List.choose _.Place |> List.map _.At

        /// A job's place is joined to the town that it was dealt to.
        let isDealtNow place =
            world.Locations.TryFind place
            |> Option.exists (fun place -> place.Exits |> List.exists (_.To >> isDealt))

        not (Set.exists isDealt town)
        && not (List.contains world.PartyLocation jobPlaces)
        && jobPlaces |> List.forall (fun place -> not (town.Contains place && isDealtNow place)))

/// The same story deals the same jobs again; another story, or another town of it, deals others.
let private rng (world: World) (page: int) =
    let story =
        [ yield! world.Party |> List.map Id.character
          yield Id.location world.PartyLocation
          yield! world.Arc |> Option.map _.Ending |> Option.toList ]

    Rng.forKey 334UL page (String.concat "|" story)

/// One job's parts and its hook in the world. None if the rules refuse a part.
let private made (rng: Rng) (world: World, events: Event list, hooks: Hook list) (roll: JobRoll) =
    let context: Decide.Context =
        { Rng = rng
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    match Decide.applyOps context world (Jobs.parts world roll) with
    | after, parts, [] ->
        let key = HookKey $"h{world.Hooks.Length + hooks.Length + 1}"
        after, events @ parts, hooks @ [ Jobs.hook after key roll ]
    | _ -> world, events, hooks

/// The jobs of the town where the party is, after page `page`: their people, places and things, and the hooks. `lands`: what the
/// land question found there.
let dealt (world: World) (page: int) (lands: Set<Rows.Setting>) : Event list =
    let rng = rng world page

    let rolls =
        Places.places |> Jobs.places rng lands Troubles.troubles |> Jobs.roll rng (Jobs.taken world) count

    let _, events, hooks = rolls |> List.fold (made rng) (world, [], [])
    events @ [ HooksSeeded(world.PartyLocation, page, hooks) ]
