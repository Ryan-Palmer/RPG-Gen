/// Chapters (#39): where the story breaks into chapters and what each is called, decided by code from the page log
/// (no model call). The opening begins chapter I, named for the place the party starts. Once a chapter holds at
/// least `minPages` pages, a new one begins on a page that
///   1. brings the party to a place it has never stood in (named for that place), or
///   2. follows a page on which a fight ended ("After the Battle at …", "The Flight from …", "After the Fall at …"), or
///   3. follows a page on which a quest was completed ("After the …", the quest's title).
/// The first that holds, in that order, names the chapter. No chapter begins while a fight runs. Whether a page begins
/// a chapter depends only on the pages up to it, so tear-out and fork keep earlier chapters as they were. Titles use
/// only what the players see: the names of places the party stood in and the titles of their quests. A chapter's
/// page may carry a model-written title (#113, `Page.ChapterTitle`, set by ChapterTitles when the page is written),
/// which replaces the code-made one; the code-made one stays the fallback and decides where chapters begin.
/// In Core since #134: the encounter budget allows one over-budget foe a chapter (Encounter.allowanceUsed).
module RPGGen.Core.Chapters

type ChapterView =
    {
        Number: int
        Title: string
        /// The chapter's first and last page numbers.
        First: int
        Last: int
    }

/// A chapter holds at least this many pages before another may begin.
let minPages = 3

let private placeName (world: World) (id: LocationId) =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

/// "The Vanishing Catch" -> "the Vanishing Catch", to follow "After".
let private lowerArticle (title: string) = if title.StartsWith "The " then "the " + title.Substring 4 else title

/// The title of a chapter that begins on a page with `events`, given the world before it (`before`), the world after
/// it (`after`), the places visited before it, and the events of the page before it.
let private breakTitle
    (before: World)
    (after: World)
    (visited: Set<LocationId>)
    (previous: Event list)
    (events: Event list)
    =
    let newPlace =
        events
        |> List.choose (fun event ->
            match event with
            // A stop on the road is not a place to begin a chapter with (#348).
            | PartyMoved(toward, _) when
                not (visited.Contains toward)
                && not (after.Locations.TryFind toward |> Option.exists _.Tags.Contains("roadside"))
                ->
                Some toward
            | _ -> None)
        |> List.tryLast
        |> Option.map (placeName after)

    let afterFight =
        previous
        |> List.tryPick (fun event ->
            match event with
            | FightEnded ending -> Some ending
            | _ -> None)
        |> Option.map (fun ending ->
            let place = placeName before before.PartyLocation

            match ending with
            | FightEnd.Won
            | FightEnd.Surrendered
            // The foes left the field: the party holds it, though one still lives elsewhere.
            | FightEnd.Routed -> $"After the Battle at {place}"
            | FightEnd.Fled -> $"The Flight from {place}"
            | FightEnd.PartyFell -> $"After the Fall at {place}")

    let afterQuest =
        previous
        |> List.tryPick (fun event ->
            match event with
            | QuestEnded(quest, Completed _) -> before.Quests.TryFind quest
            | _ -> None)
        |> Option.map (fun quest -> $"After {lowerArticle quest.Title}")

    newPlace |> Option.orElse afterFight |> Option.orElse afterQuest

type private Walk =
    {
        World: World
        Visited: Set<LocationId>
        Previous: Event list
        /// The chapters begun so far, latest first: (first page, title).
        Begun: (int * string) list
    }

/// The title the book shows for the chapter that begins on `page`: its model-written one if it has one, else `codeTitle`.
let private written (page: Page) (codeTitle: string) =
    page.ChapterTitle
    |> Option.filter (fun title -> not (System.String.IsNullOrWhiteSpace title))
    |> Option.defaultValue codeTitle

let private step (walk: Walk) (page: Page) : Walk =
    let after = Evolve.fold walk.World (Evolve.pageEvents page)

    let begins =
        match walk.Begun with
        | [] -> Some(placeName after after.PartyLocation)
        | (first, _) :: _ when page.Number - first >= minPages && walk.World.Combat.IsNone ->
            breakTitle walk.World after walk.Visited walk.Previous page.Events
        | _ -> None

    { World = after
      Visited = Set.union walk.Visited (Evolve.visited page.Events)
      Previous = page.Events
      Begun =
        match begins with
        | Some title -> (page.Number, written page title) :: walk.Begun
        | None -> walk.Begun }

let private walk (pages: Page list) =
    pages
    |> List.fold
        step
        { World = Evolve.empty
          Visited = Set.empty
          Previous = []
          Begun = [] }

/// Whether the page after `pages` begins a chapter, as far as is known before it is written (#171).
[<RequireQualifiedAccess>]
type Next =
    /// It does: it is the opening, or it follows a page on which a fight ended or a quest was completed (rules 2, 3).
    | Begins
    /// Only if it brings the party to a place not in `visited` (rule 1).
    | OnNewPlace of visited: Set<LocationId>
    /// It does not: the chapter is too short, or a fight runs.
    | Continues

/// Whether the page after `pages` (the story so far) begins a chapter: the rules of `ofPages`, for a page not yet written.
let next (pages: Page list) : Next =
    let walked = walk pages

    match walked.Begun, List.tryLast pages with
    | [], _
    | _, None -> Next.Begins
    | (first, _) :: _, Some last when last.Number + 1 - first >= minPages && walked.World.Combat.IsNone ->
        match breakTitle walked.World walked.World walked.Visited walked.Previous [] with
        | Some _ -> Next.Begins
        | None -> Next.OnNewPlace walked.Visited
    | _ -> Next.Continues

/// The story's chapters, in order, from its pages (with their events: call before `StoryView.forPlayers`).
let ofPages (pages: Page list) : ChapterView list =
    match List.tryLast pages with
    | None -> []
    | Some last ->
        let begun = (walk pages).Begun |> List.rev

        let lasts = (begun |> List.tail |> List.map (fun (first, _) -> first - 1)) @ [ last.Number ]

        List.zip begun lasts
        |> List.mapi (fun index ((first, title), lastPage) ->
            { Number = index + 1
              Title = title
              First = first
              Last = lastPage })

/// The chapter that begins on page `number`, if one does.
let beginningOn (chapters: ChapterView list) (number: int) =
    chapters |> List.tryFind (fun chapter -> chapter.First = number)
