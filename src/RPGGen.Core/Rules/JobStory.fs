/// What has happened since the party took a job (#334, docs/design/jobs-in-play.md section 4c), for the question of whether
/// it is done: the party's word is no proof.
module RPGGen.Core.JobStory

/// Besides the pages at the job's place, only the latest are told.
let private latest = 4

type Told =
    {
        Goal: string
        /// Facts and the pages' own accounts, oldest first.
        Happened: string list
        /// The next page begins at the job's place, so it shows what is done there. Anywhere else it may only be told.
        IsThere: bool
    }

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
            |> List.filter (fun (page, _) -> page.Number > taken)
            |> List.map (fun (page, (before, after)) -> page, World.isAtJob before hook || World.isAtJob after hook)

        let name = World.placeName world place.At

        let told =
            since
            |> List.indexed
            |> List.filter (fun (index, (_, isThere)) -> isThere || index >= since.Length - latest)
            |> List.map (fun (_, (page, isThere)) ->
                let where = if isThere then $"At {name}" else "Elsewhere"
                $"{where}: {page.Summary}")

        { Goal = hook.Goal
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
