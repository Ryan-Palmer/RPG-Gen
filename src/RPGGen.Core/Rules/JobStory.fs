/// What has happened since the party took a job (#334, docs/design/jobs-in-play.md section 4c), for the question of whether
/// it is done: the party's word is no proof.
module RPGGen.Core.JobStory

/// Besides the pages at the job's place, only the latest are told.
let private latest = 4

type Told =
    {
        Job: HookKey
        /// The party's own part, done, as what comes after "that".
        Goal: string
        /// The one who asked, by name.
        Asker: string
        /// The party has been at the job's place, also before it took the job.
        HasBeen: bool
        /// The same, since they took it.
        HasGone: bool
        /// The one who asked is in front of them when the page begins.
        IsAskerHere: bool
        /// Their report has been doubted once since then.
        IsDoubted: bool
        /// Facts and the pages' own accounts, oldest first.
        Happened: string list
        /// The next page begins at the job's place, so it shows what is done there. Anywhere else it may only be told.
        IsThere: bool
    }

    /// They report to the one who asked, after they went to the place and came away. The first such report may be doubted.
    member told.IsReport = told.HasBeen && not told.IsThere && told.IsAskerHere

    /// The next is accepted, true or not, so that nobody is stuck.
    member told.IsTrusted = told.IsReport && told.IsDoubted

/// Where a job's thing is, for the reader of the question.
let private whereabouts (world: World) (item: Item) =
    let isInParty who = List.contains who world.Party

    match World.keeperOf world item with
    | Some who when isInParty who -> "the party has it"
    | Some who -> $"{world.Characters[who].Name} has it, not the party"
    | None -> "the party does not have it"

/// The story of the open job that `quest` is, before the next page. None for any other quest.
let since (world: World) (pages: Page list) (quest: QuestId) : Told option =
    world.Hooks
    |> List.tryPick (fun hook ->
        match hook.Place, hook.Taken with
        | Some place, Some(taken, page) when taken = quest && World.isOpenJob world hook -> Some(hook, place, page)
        | _ -> None)
    |> Option.map (fun (hook, place, taken) ->
        let worlds =
            pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        let since =
            List.zip pages (List.pairwise worlds)
            |> List.map (fun (page, (before, after)) -> page, World.isAtJob before hook || World.isAtJob after hook)
            // What they saw to at the place before anybody asked them is done too.
            |> List.filter (fun (page, isThere) -> page.Number > taken || isThere && page.Number > 0)

        let name = World.placeName world place.At

        let told =
            since
            |> List.indexed
            |> List.filter (fun (index, (_, isThere)) -> isThere || index >= since.Length - latest)
            |> List.map (fun (_, (page, isThere)) ->
                let where = if isThere then $"At {name}" else "Elsewhere"
                $"{where}: {page.Summary}")

        { Job = hook.Key
          Goal = place.Done
          Asker =
            match hook.Holder with
            | ContactPerson who -> world.Characters[who].Name
            | ContactPlace _ -> "The one who asked"
          HasBeen = since |> List.exists snd
          HasGone = since |> List.exists (fun (page, isThere) -> isThere && page.Number > taken)
          IsAskerHere =
            World.present world
            |> List.exists (fun person -> hook.Holder = ContactPerson person.Id && person.Life <> Dead)
          IsDoubted = place.Doubted
          IsThere = World.isAtJob world hook
          Happened =
            [ if since |> List.exists snd then
                  yield! told
              else
                  yield! told
                  yield $"The party has never been to {name}."
              match place.Thing |> Option.bind world.Items.TryFind with
              | Some thing -> yield $"{thing.Name}: {whereabouts world thing}."
              | None -> () ] })

/// What the page says when the job is not taken for done: what is missing. `isHere`: the one who asked is on the page.
let missing (isHere: bool) (told: Told) =
    if isHere then
        $"{told.Asker} does not take the job for done yet. It is not plain that {told.Goal}."
    else
        $"The job is not done yet. It is not plain that {told.Goal}."
