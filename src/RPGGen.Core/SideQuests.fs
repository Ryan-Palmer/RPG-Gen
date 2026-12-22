namespace RPGGen.Core

/// The side-quest writer's drafts (#227, docs/design/story-arc.md §15): words by the model; code gives every key and
/// checks every link (SideQuests.ofHooks, SideQuests.ofQuest).
[<RequireQualifiedAccess>]
module SideDraft =
    type Hook =
        {
            Title: string
            /// What is asked, and when it is done.
            Goal: string
            /// The id of the party's place or of a person there (SideQuests.holders).
            Holder: string
        }

    type Hooks = { Hooks: Hook list }

    type Beat =
        {
            What: string
            Lead: string
            /// Cast names.
            Needs: string list
        }

    /// Field order is the reasoning order: what kind of job, who is in it, whom it matters to, then what happens.
    type Quest =
        {
            Shape: SideShape
            /// New people, places and things; the hook's holder is in the cast already.
            Cast: ArcDraft.Cast list
            /// A cast person's name.
            Who: string
            Loses: string
            Obstacle: Beat
            Setback: Beat
            Climax: Beat
            /// The cast name of someone or somewhere the party has met, or "nobody".
            HandIn: string
            Reward: Beat
        }

/// Side quests in motion (#227, docs/design/story-arc.md §15). Pure and with no dice: code decides what is on offer,
/// what is due, what is brought to the party and how a side quest ends; the model writes words and answers narrow
/// questions.
module SideQuests =
    /// Hooks one seeding may leave with the party's place, and with people there.
    let placeHooks = 2

    let personHooks = 1

    /// Hooks on offer in one page's note, so at most this many questions after it.
    let maxOffered = placeHooks + personHooks

    /// Pages on which the draft of a job taken is asked for; then it stays an ordinary quest.
    let draftTries = 3

    /// The last shapes the next side quest may not have.
    let shapesKept = 3

    /// Turn pages outside safe places with no progress after which the open beat comes to the party, and after which
    /// the party has left the side quest behind.
    let pushAfter = StoryArc.openWait

    let leftAfter = 12

    let private allShapes = [ Rescue; Hunt; Mystery; Heist; Defence; Escort; Feud; Race; Fetch ]

    // ---------- Reading ----------

    let hookKey (HookKey key) = key

    let private turnPage (page: Page) = page.Number > 0 && page.Round.IsNone

    /// The book still takes main and side turns: an act is in play and the book is not closing.
    let private inPlay (world: World) =
        world.Arc |> Option.exists (fun arc -> arc.Closed.IsNone && (StoryArc.current arc).IsSome)

    let private openSides (world: World) = world.Sides |> List.filter _.Ended.IsNone

    /// Someone who could offer a job here: a living non-player with the party, not hidden and not Hostile.
    let private canOffer (world: World) (id: CharacterId) =
        World.tryCharacter id world
        |> Option.exists (fun who ->
            who.Kind = NonPlayer
            && who.Life = Alive
            && who.Attitude <> Hostile
            && who.Location = world.PartyLocation
            && not (who.Tags.Contains "hidden"))

    /// Who and what can hold a hook where the party is: the place, and everyone who could offer a job.
    let holders (world: World) : EntityRef list =
        Location world.PartyLocation
        :: (World.present world |> List.map _.Id |> List.filter (canOffer world) |> List.map Character)

    /// The job taken last whose side quest is still to be drafted, after page `page` (§15.2). None once the draft has
    /// been asked for after `draftTries` pages, while a side quest is in play, or once its quest is over.
    let undrafted (world: World) (page: int) : Hook option =
        if not (inPlay world) || (World.sideRunning world).IsSome then
            None
        else
            world.Hooks
            |> List.tryFindBack (fun hook ->
                match hook.Taken with
                | Some(quest, taken) ->
                    page - taken < draftTries
                    && World.tryQuest quest world |> Option.exists (fun quest -> quest.Status = Active)
                    && not (world.Sides |> List.exists (fun side -> side.Hook = hook.Key))
                | None -> false)

    /// The hooks in the note of the next page (`world`: before it), and so the ones asked about after it: held by the
    /// party's place or someone with them. None while a side quest is in play or being drafted, in a fight, or when the
    /// book is closing.
    let offered (world: World) (page: int) : Hook list =
        if
            not (inPlay world)
            || world.Combat.IsSome
            || (World.sideRunning world).IsSome
            || (undrafted world (page - 1)).IsSome
        then
            []
        else
            world.Hooks
            |> List.filter (fun hook -> hook.Taken.IsNone && List.contains hook.Holder (holders world))
            |> List.truncate maxOffered

    /// Hooks are wanted here now (§15.1): the party stands in a safe place, no side quest is in play or being drafted,
    /// no open hook is on offer here, and none was written here in this act.
    let toSeed (world: World) (page: int) =
        let began = world.Arc |> Option.bind StoryArc.current |> Option.bind _.Began |> Option.defaultValue 0

        inPlay world
        && world.Combat.IsNone
        && StoryArc.isSafe world
        && (World.sideRunning world).IsNone
        && (undrafted world page).IsNone
        && (offered world (page + 1)).IsEmpty
        && not (world.Hooks |> List.exists (fun hook -> hook.Place = world.PartyLocation && hook.Seeded >= began))

    /// The shapes the next side quest may have: not those of the last `shapesKept`.
    let shapes (world: World) =
        let used = world.Sides |> List.rev |> List.truncate shapesKept |> List.map _.Shape
        allShapes |> List.filter (fun shape -> not (List.contains shape used))

    // ---------- Drafts ----------

    /// The hooks a seeding call wrote after page `page`, those code can use: a title and a line, a holder who can hold
    /// one, at most `placeHooks` for the place and `personHooks` for people. The rest are dropped.
    let ofHooks (world: World) (page: int) (draft: SideDraft.Hooks) : Hook list =
        let able = holders world

        let reference (entity: EntityRef) =
            match entity with
            | Character id -> Id.character id
            | Location id -> Id.location id
            | Item id -> Id.item id
            | Quest id -> Id.quest id

        let usable =
            draft.Hooks
            |> List.choose (fun hook ->
                let title, goal = Notebook.tidy hook.Title, Notebook.tidy hook.Goal

                able
                |> List.tryFind (fun entity -> reference entity = hook.Holder)
                |> Option.filter (fun _ -> Slug.ofName title <> "" && goal <> "")
                |> Option.map (fun holder -> title, goal, holder))
            |> List.distinctBy (fun (title, _, _) -> StoryArc.nameWords title)

        let ofPlace, ofPeople = usable |> List.partition (fun (_, _, holder) -> holder.IsLocation)

        List.truncate placeHooks ofPlace @ List.truncate personHooks ofPeople
        |> List.mapi (fun index (title, goal, holder) ->
            { Key = HookKey $"h{world.Hooks.Length + index + 1}"
              Title = title
              Goal = goal
              Holder = holder
              Place = world.PartyLocation
              Seeded = page
              Taken = None })

    /// The party took this job on `page` (§15.2): its quest is the one the page started, if it started exactly one,
    /// else one made from the hook. `world`: after the page.
    let take (world: World) (page: Page) (hook: Hook) : Event list =
        let started =
            page.Events
            |> List.choose (fun event ->
                match event with
                | QuestStarted quest -> Some quest.Id
                | _ -> None)

        match started with
        | [ quest ] -> [ HookTaken(hook.Key, quest, page.Number) ]
        | _ ->
            let id = QuestId(Slug.unique (World.idTaken world) (Slug.ofName hook.Title))

            [ QuestStarted
                  { Id = id
                    Title = hook.Title
                    Goal = hook.Goal
                    Notes = []
                    Status = Active }
              HookTaken(hook.Key, id, page.Number) ]

    let private holderEntry (world: World) (key: CastKey) (hook: Hook) (page: int) : CastEntry option =
        let entry kind name role =
            { Key = key
              Kind = kind
              Name = name
              Role = role
              Wants = None
              Bound = Some(hook.Holder, page)
              Safe = false
              MayJoin = false }

        match hook.Holder with
        | Character id ->
            World.tryCharacter id world
            |> Option.map (fun who -> entry CastPerson who.Name "who offered the job")
        | Location id ->
            World.tryLocation id world
            |> Option.map (fun place -> entry CastPlace place.Name "where the job was offered")
        | Item _
        | Quest _ -> None

    /// The side quest from its draft after page `page` (§15.3). Every problem is a line, for the retry. As in the arc's
    /// drafts, a needed name that is not in the cast is dropped, and so is a cast entry nothing uses.
    let ofQuest (world: World) (page: int) (hook: Hook) (draft: SideDraft.Quest) : Result<SideQuest, string list> =
        let key = $"s{world.Sides.Length + 1}"

        match hook.Taken, holderEntry world (CastKey $"{key}k1") hook page with
        | None, _ -> Error [ "nobody has taken this job" ]
        | _, None -> Error [ "whoever held this job is gone" ]
        | Some(quest, _), Some holder ->
            let added, castProblems = StoryArc.castOf $"{key}k" world page [ holder ] draft.Cast
            let cast = holder :: added

            let named (name: string) =
                StoryArc.keyOfName cast name
                |> Option.bind (fun key -> cast |> List.tryFind (fun entry -> entry.Key = key))

            let handIn, handInProblems =
                if StoryArc.sameName draft.HandIn StoryArc.nobody then
                    None, []
                else
                    match named draft.HandIn with
                    | Some entry when entry.Bound.IsSome && entry.Kind <> CastThing -> Some entry.Key, []
                    | _ -> None, [ $"the hand-in '{draft.HandIn}' is not a person or place the party has met" ]

            let who, whoProblems =
                match named draft.Who with
                | Some entry when entry.Kind = CastPerson -> entry.Key, []
                | _ -> holder.Key, [ $"'{draft.Who}', whom the job matters to, is not a person in the cast" ]

            let beats, beatProblems =
                [ SideObstacle, "the obstacle", draft.Obstacle
                  SideSetback, "the setback", draft.Setback
                  SideClimax, "the climax", draft.Climax
                  SideReward, "the reward", draft.Reward ]
                |> List.map (fun (part, what, beat) ->
                    let needs = beat.Needs |> List.choose (StoryArc.keyOfName cast)

                    { Part = part
                      What = Notebook.tidy beat.What
                      Lead = Notebook.tidy beat.Lead
                      // The reward waits for the hand-in, whatever the draft says.
                      Needs = List.distinct (needs @ (if part = SideReward then Option.toList handIn else []))
                      Pushed = None
                      Reached = None },
                    StoryArc.lineProblems what StoryArc.maxLine beat.What
                    @ StoryArc.beatLength what beat.What
                    @ StoryArc.lineProblems $"{what}'s lead" StoryArc.maxLine beat.Lead)
                |> List.unzip

            let used = holder.Key :: who :: (beats |> List.collect _.Needs) |> Set.ofList
            let kept = cast |> List.filter (fun entry -> used.Contains entry.Key)

            let shapeProblems =
                if List.contains draft.Shape (shapes world) then
                    []
                else
                    [ $"the last jobs were a {draft.Shape} too" ]

            let goneProblems =
                kept
                |> List.filter (StoryArc.gone world)
                |> List.map (fun entry -> $"{entry.Name} is dead or destroyed")

            match
                castProblems
                @ handInProblems
                @ whoProblems
                @ StoryArc.lineProblems "what they lose" StoryArc.maxLine draft.Loses
                @ List.concat beatProblems
                @ shapeProblems
                @ goneProblems
            with
            | [] ->
                Ok
                    { Key = SideKey key
                      Hook = hook.Key
                      Quest = quest
                      Shape = draft.Shape
                      Stakes =
                        { Who = who
                          Loses = Notebook.tidy draft.Loses }
                      HandIn = handIn
                      Cast = kept
                      Beats = beats
                      Drafted = page
                      Returning = None
                      Ended = None }
            | problems -> Error problems

    // ---------- In play ----------

    /// The one beat that can happen next: the first that has not; on the way back, the reward. None once it is over.
    let openBeat (side: SideQuest) : SideBeat option =
        if side.Ended.IsSome then
            None
        else
            side.Beats
            |> List.tryFind (fun beat -> beat.Reached.IsNone && (side.Returning.IsNone || beat.Part = SideReward))

    let private needed (side: SideQuest) (beat: SideBeat) =
        side.Cast |> List.filter (fun entry -> List.contains entry.Key beat.Needs)

    /// The side beat whose "next turn" line is due on the next page, at most one: a reward whose hand-in is with the
    /// party, else the open beat of the side quest in play, once it was brought to the party or everyone and everything
    /// it needs that is in the world is with them (as StoryArc.nextTurn).
    let nextTurn (world: World) : (SideQuest * SideBeat) option =
        let ready (side: SideQuest) =
            openBeat side
            |> Option.filter (fun beat ->
                beat.Pushed.IsSome
                || needed side beat |> List.forall (fun entry -> entry.Bound.IsNone || StoryArc.present world entry))
            |> Option.map (fun beat -> side, beat)

        if not (inPlay world) then
            None
        else
            let returning, running = openSides world |> List.partition _.Returning.IsSome
            returning @ running |> List.tryPick ready

    /// The cast the story may bring in now, offered by exact name: what the beat whose line is due needs, else the open
    /// beat of the side quest in play, and the world has not.
    let due (world: World) : CastEntry list =
        let running () =
            World.sideRunning world
            |> Option.filter (fun _ -> inPlay world)
            |> Option.bind (fun side -> openBeat side |> Option.map (fun beat -> side, beat))

        nextTurn world
        |> Option.orElseWith running
        |> Option.map (fun (side, beat) -> needed side beat |> List.filter _.Bound.IsNone)
        |> Option.defaultValue []

    /// The cast of every side quest not over that page `page`'s events bring in.
    let bind (world: World) (page: int) (events: Event list) : Event list =
        openSides world
        |> List.collect (fun side ->
            StoryArc.bindIn side.Cast (fun (key, entity) -> SideCastBound(side.Key, key, entity, page)) world events)

    /// Turn pages outside safe places since the side quest in play last moved: drafted, a beat happened, a cast entry
    /// bound. A beat brought to the party is not progress. 0 with none in play.
    let idle (pages: Page list) : int =
        let worlds = Pacing.worldsOf pages

        match worlds |> List.tryLast |> Option.bind World.sideRunning with
        | None -> 0
        | Some side ->
            let moved (page: Page) =
                Evolve.pageEvents page
                |> List.exists (fun event ->
                    match event with
                    | SideQuestDrafted drafted -> drafted.Key = side.Key
                    | SideBeatReached(key, _, _)
                    | SideCastBound(key, _, _, _) -> key = side.Key
                    | _ -> false)

            List.zip pages worlds
            |> List.rev
            |> List.takeWhile (fst >> moved >> not)
            |> List.filter (fun (page, world) -> turnPage page && not (StoryArc.isSafe world))
            |> List.length

    /// A side beat happened on `page` (§15.5): the climax settles the job, the reward ends it.
    let reached (side: SideQuest) (beat: SideBeat) (page: int) : Event list =
        SideBeatReached(side.Key, beat.Part, page)
        :: (match beat.Part with
            | SideObstacle
            | SideSetback -> []
            | SideClimax when side.HandIn.IsSome -> [ SideQuestReturning(side.Key, page) ]
            | SideClimax -> []
            | SideReward -> [ SideQuestEnded(side.Key, Rewarded, page) ])

    /// What code does about the side quests after the last of `pages`, a turn page or not (§15.5), once its binds and its
    /// reached beat are on it: a quest the page ended, a hand-in who is dead, an obstacle or setback whose guardian fell
    /// (it is behind the party: a fight's page is asked no beat question), then, after a turn page outside safe places,
    /// the open beat brought to the party or the side quest left behind. Never a beat brought whose cast is gone: only
    /// the Resolver knows whether a dead beast is the job done or a dead captive the job failed.
    let after (pages: Page list) : Event list =
        match List.tryLast pages with
        | None -> []
        | Some last ->
            let world = Evolve.ofPages pages

            let quests =
                last.Events
                |> List.choose (fun event ->
                    match event with
                    | QuestEnded(quest, status) -> Some(quest, status)
                    | _ -> None)
                |> Map.ofList

            let broken (side: SideQuest) =
                side.Cast |> List.exists (fun entry -> Some entry.Key = side.HandIn && StoryArc.gone world entry)

            let gone (side: SideQuest) (beat: SideBeat) = needed side beat |> List.exists (StoryArc.gone world)

            let closing =
                openSides world
                |> List.collect (fun side ->
                    match quests.TryFind side.Quest with
                    | _ when broken side -> [ SideQuestEnded(side.Key, Broken, last.Number) ]
                    // Done at the climax, as told or as the Resolver saw it: the reward still waits at the hand-in.
                    | Some(Completed _) when side.HandIn.IsSome && side.Returning.IsNone ->
                        [ SideQuestReturning(side.Key, last.Number) ]
                    | Some(Completed _) when side.Returning = Some last.Number -> []
                    | Some(Completed _)
                    | Some(Failed _) -> [ SideQuestEnded(side.Key, QuestOver, last.Number) ]
                    | Some Active
                    | None -> [])

            let closed = Evolve.fold world closing

            let passed =
                World.sideRunning closed
                |> Option.map (fun side ->
                    side.Beats
                    |> List.filter _.Reached.IsNone
                    |> List.takeWhile (fun beat -> not beat.Part.IsSideClimax && gone side beat)
                    |> List.map (fun beat -> SideBeatReached(side.Key, beat.Part, last.Number)))
                |> Option.defaultValue []

            let closing = closing @ passed
            let closed = Evolve.fold closed passed

            match World.sideRunning closed with
            | Some side when passed.IsEmpty && turnPage last && inPlay closed && not (StoryArc.isSafe closed) ->
                let waited = idle pages

                if waited >= leftAfter then
                    closing @ [ SideQuestEnded(side.Key, LeftBehind, last.Number) ]
                else
                    match openBeat side, nextTurn closed with
                    | Some beat, None when beat.Pushed.IsNone && waited >= pushAfter && not (gone side beat) ->
                        closing @ [ SideBeatPushed(side.Key, beat.Part, last.Number) ]
                    | _ -> closing
            | _ -> closing
