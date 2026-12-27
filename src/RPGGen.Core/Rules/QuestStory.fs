/// What has happened since the party took up a quest or a job (#334, #510, docs/design/quest-lies.md), for the question of
/// whether it is done: the party's word is no proof.
module RPGGen.Core.QuestStory

/// The newest pages told, of a long story.
let private most = 100

/// A quest that is a job somebody asked for, at a place of its own (#334).
type Errand =
    {
        Job: HookKey
        /// The one who asked, by name.
        Asker: string
        /// The party has been at the job's place since it took the job.
        HasBeen: bool
        /// The one who asked is in front of them when the page begins.
        IsAskerHere: bool
        /// The next page begins where it is to be done, so it shows what is done there. Anywhere else it may only be told.
        IsThere: bool
    }

type Told =
    {
        Quest: QuestId
        /// None for any other quest.
        Errand: Errand option
        /// What is to be done; of a job the party's own part, done, as what comes after "that".
        Goal: string
        /// Their word that it is done has been doubted once.
        IsDoubted: bool
        /// The pages' own accounts, oldest first, and what Core knows of whatever the goal names.
        Happened: string list
    }

    /// They report a job to the one who asked, since they went to the place and came away. The first such report may be doubted.
    member told.IsReport =
        told.Errand
        |> Option.exists (fun errand -> errand.HasBeen && not errand.IsThere && errand.IsAskerHere)

    /// The next is accepted, true or not, so that nobody is stuck. Any other quest ends wherever the page ends it.
    member told.IsTrusted = told.IsDoubted && (told.Errand.IsNone || told.IsReport)

/// Where a thing is, for the reader of the question.
let private whereabouts (world: World) (item: Item) =
    let isInParty who = List.contains who world.Party

    match World.keeperOf world item with
    | Some who when isInParty who -> "the party has it"
    | Some who -> $"{world.Characters[who].Name} has it, not the party"
    | None -> "the party does not have it"

/// Each page that `isSince` with the worlds before and after it.
let private pagesSince (isSince: Page -> bool) (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip pages (List.pairwise worlds) |> List.filter (fst >> isSince)

/// The newest pages' accounts, each with where the party was.
let private accounts (since: (Page * (World * World)) list) =
    since
    |> List.skip (max 0 (since.Length - most))
    |> List.map (fun (page, (before, after)) ->
        let where =
            [ before; after ]
            |> List.map (fun world -> World.placeName after world.PartyLocation)
            |> List.filter ((<>) "")
            |> List.distinct
            |> String.concat ", then at "

        $"At {where}: {page.Summary}")

let private ofJob
    (world: World)
    (pages: Page list)
    (quest: QuestId)
    (hook: Hook)
    (place: JobPlace)
    (taken: int)
    : Told =
    let since = pages |> pagesSince (fun page -> page.Number > taken)

    let hasBeen =
        since
        |> List.exists (fun (_, (before, after)) -> World.isAtJob before hook || World.isAtJob after hook)

    { Quest = quest
      Errand =
        Some
            { Job = hook.Key
              Asker =
                match hook.Holder with
                | ContactPerson who -> world.Characters[who].Name
                | ContactPlace _ -> "The one who asked"
              HasBeen = hasBeen
              IsAskerHere = World.present world |> List.exists (fun person -> hook.Holder = ContactPerson person.Id)
              IsThere = World.isAtJob world hook }
      Goal = place.Done
      IsDoubted = place.Doubted
      Happened =
        [ yield! accounts since
          if not hasBeen then
              yield $"The party has never been to {World.placeName world place.At}."
          match place.Thing |> Option.bind world.Items.TryFind with
          | Some thing -> yield $"{thing.Name}: {whereabouts world thing}."
          | None -> () ] }

let private ofQuest (world: World) (pages: Page list) (quest: Quest) : Told =
    let isStart (page: Page) =
        Evolve.pageEvents page
        |> List.exists (function
            | QuestStarted started -> started.Id = quest.Id
            | _ -> false)

    // The page it begins on counts too: a story may open with the deed done.
    let start = pages |> List.tryFindBack isStart |> Option.map _.Number

    let isNamed (name: string) (id: string) = Cues.namesSomeone name id quest.Goal

    let places =
        world.Locations.Values
        |> Seq.filter (fun place -> quest.Goal.Contains(place.Name, System.StringComparison.OrdinalIgnoreCase))
        |> List.ofSeq

    let visited = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited

    { Quest = quest.Id
      Errand = None
      Goal = quest.Goal
      IsDoubted = pages |> List.exists (_.Events >> List.contains (QuestDoubted quest.Id))
      Happened =
        [ yield!
              pages
              |> pagesSince (fun page -> start |> Option.forall (fun start -> page.Number >= start))
              |> accounts
          for place in places do
              if not (visited.Contains place.Id) then
                  $"The party has never been to {place.Name}."
          for item in world.Items.Values do
              if quest.Goal.Contains(item.Name, System.StringComparison.OrdinalIgnoreCase) then
                  $"{item.Name}: {whereabouts world item}."
          for person in world.Characters.Values do
              if person.Life = Dead && isNamed person.Name (Id.character person.Id) then
                  $"{person.Name} is dead." ] }

/// The story of this open quest, before the next page. None for one that is over or unknown.
let since (world: World) (pages: Page list) (quest: QuestId) : Told option =
    World.tryQuest quest world
    |> Option.filter _.Status.IsActive
    |> Option.bind (fun quest ->
        if World.isJob world quest.Id then
            world.Hooks
            |> List.tryPick (fun hook ->
                match hook.Place, hook.Taken with
                | Some place, Some(taken, page) when taken = quest.Id ->
                    Some(ofJob world pages quest.Id hook place page)
                | _ -> None)
        else
            Some(ofQuest world pages quest))

/// What the page says when the quest is not taken for done: what is missing. `isHere`: the one who asked for it is on the page.
let missing (isHere: bool) (told: Told) =
    match told.Errand with
    | Some errand when isHere -> $"{errand.Asker} does not take the job for done yet. It is not plain that {told.Goal}."
    | Some _ -> $"The job is not done yet. It is not plain that {told.Goal}."
    | None -> $"The quest is not done yet. It is not plain that this has happened: {told.Goal.TrimEnd '.'}."
