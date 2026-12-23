namespace RPGGen.Core

/// The side-quest writer's drafts (#227, docs/design/side-quests-in-play.md): words by the model; code gives every key and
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
            Pay: JobPay
        }

    type Hooks = { Hooks: Hook list }

    type Beat =
        {
            What: string
            Lead: string
            /// Cast names.
            Needs: string list
            /// Three ways into it, each a clue at a cast name or anywhere, as for the arc's beats.
            Routes: ArcDraft.Route list
        }

    /// It needs no clues: the party knows whom to return to, or stands where the job was settled.
    type Reward = { What: string; Needs: string list }

    /// Field order is the reasoning order: what kind of job, who is in it, whom it matters to, then what happens.
    type Quest =
        {
            Shape: SideShape
            /// New people, creatures, places and things; the hook's holder is in the cast already.
            Cast: ArcDraft.Cast list
            /// The name of a cast person or creature.
            Who: string
            Loses: string
            Obstacle: Beat
            Setback: Beat
            Climax: Beat
            /// The cast name of someone or somewhere the party has seen, or "nobody".
            HandIn: string
            Reward: Reward
        }

/// Side quests in motion (#227, #272, docs/design/side-quests-in-play.md). Pure and with no dice: code decides what is on offer,
/// what is due and how a side quest ends; the model writes words and answers narrow questions.
module SideQuests =
    /// Hooks one seeding may leave in a hub, and so in one page's note.
    let maxOffered = 3

    /// Pages on which the draft of a job taken is asked for; then it stays an ordinary quest.
    let draftTries = 3

    /// The newest pages the taken question may be asked about: this one, and those just before it whose step was lost.
    let askedBack = 3

    /// The last shapes the next side quest may not have.
    let shapesKept = 3

    let private allShapes = [ Rescue; Hunt; Mystery; Heist; Defence; Escort; Feud; Race; Fetch ]

    // ---------- Reading ----------

    let private openSides (world: World) = world.Sides |> List.filter (fun side -> not side.Stage.IsSideEnded)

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
    let holders (world: World) : Contact list =
        ContactPlace world.PartyLocation
        :: (World.present world |> List.map _.Id |> List.filter (canOffer world) |> List.map ContactPerson)

    /// The job taken last whose side quest is still to be drafted, after page `page`. None once the draft has
    /// been asked for after `draftTries` pages, or once its quest is over.
    let undrafted (world: World) (page: int) : Hook option =
        if not (StoryArc.inPlay world) then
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

    /// The quest with a job's title, whatever made it: a job's own once taken, or one a page started.
    let private questOf (world: World) (hook: Hook) : Quest option =
        world.Quests.Values |> Seq.tryFind (fun quest -> StoryArc.sameName quest.Title hook.Title)

    /// The hooks in the note of page `page` (`world`: before it), and so the ones asked about after it: held by the
    /// party's place or someone with them, and not done already under the same name. None while a job is open or being
    /// drafted (slice 5 of #272 lifts this), in a fight, or when the book is closing.
    let offered (world: World) (page: int) : Hook list =
        if
            not (StoryArc.inPlay world)
            || world.Combat.IsSome
            || not (openSides world).IsEmpty
            || (undrafted world (page - 1)).IsSome
        then
            []
        else
            world.Hooks
            |> List.filter (fun hook ->
                hook.Taken.IsNone
                && List.contains hook.Holder (holders world)
                && questOf world hook |> Option.forall (fun quest -> quest.Status = Active))
            |> List.truncate maxOffered

    /// Hooks are wanted here now: the party stands in a hub, no job is open or being drafted,
    /// no open hook is on offer here, and none was asked for here in this act. A call that got no answer is made once more,
    /// when the party comes back.
    let toSeed (world: World) (page: int) =
        let began = world.Arc |> Option.bind StoryArc.current |> Option.bind _.Began |> Option.defaultValue 0

        StoryArc.inPlay world
        && world.Combat.IsNone
        && world.Hubs.TryFind world.PartyLocation = Some true
        && (openSides world).IsEmpty
        && (undrafted world page).IsNone
        && (offered world (page + 1)).IsEmpty
        && world.Seeded.TryFind world.PartyLocation |> Option.forall (fun seeded -> seeded < began)
        && world.Unanswered.TryFind world.PartyLocation |> Option.defaultValue true

    /// The shapes the next side quest may have: not those of the last `shapesKept`.
    let shapes (world: World) =
        let used = world.Sides |> List.rev |> List.truncate shapesKept |> List.map _.Shape
        allShapes |> List.filter (fun shape -> not (List.contains shape used))

    // ---------- Drafts ----------

    /// The hooks a seeding call wrote, those code can use: a title and a line, a holder who can hold
    /// one, at most `maxOffered`, and one a person; and no job the story has had, as a job or as a quest, over or not. The
    /// rest are dropped.
    let ofHooks (world: World) (draft: SideDraft.Hooks) : Hook list =
        let able = holders world

        let reference (contact: Contact) =
            match contact with
            | ContactPerson id -> Id.character id
            | ContactPlace id -> Id.location id

        let had = (world.Hooks |> List.map _.Title) @ (world.Quests.Values |> Seq.map _.Title |> Seq.toList)

        let usable =
            draft.Hooks
            |> List.choose (fun hook ->
                let title, goal = Notebook.tidy hook.Title, Notebook.tidy hook.Goal

                able
                |> List.tryFind (fun entity -> reference entity = hook.Holder)
                |> Option.filter (fun _ ->
                    Slug.ofName title <> "" && goal <> "" && not (had |> List.exists (StoryArc.sameName title)))
                |> Option.map (fun holder ->
                    { Key = HookKey ""
                      Title = title
                      Goal = goal
                      Holder = holder
                      Pay = hook.Pay
                      Taken = None }))
            |> List.distinctBy (_.Title >> StoryArc.nameWords)

        let ofPlace, ofPeople = usable |> List.partition _.Holder.IsContactPlace

        ofPlace @ List.distinctBy _.Holder ofPeople
        |> List.truncate maxOffered
        |> List.mapi (fun index hook ->
            { hook with
                Key = HookKey $"h{world.Hooks.Length + index + 1}" })

    /// An answer's ops, and those dropped: a StartQuest for a job that was in the page's note (`jobs`: `offered`), as only the taken
    /// question starts one (`take`). The page's writer started one after "let us sleep on it" (272-agree, agree-17). Away
    /// from the job it is an ordinary quest: no question is asked there, and the party must not agree and get nothing.
    let dropStarts (jobs: Hook list) (ops: Op list) : Op list * Op list =
        ops
        |> List.partition (function
            | StartQuest(title, _) -> not (jobs |> List.exists (fun hook -> StoryArc.sameName title hook.Title))
            | _ -> true)

    /// The name of whoever or whatever has the job. `world`: any that holds them.
    let holderName (world: World) (hook: Hook) =
        match hook.Holder with
        | ContactPerson id -> world.Characters[id].Name
        | ContactPlace id -> world.Locations[id].Name

    /// Whoever or whatever has the job can still give it: not dead and not Hostile. They need not be with the party, who
    /// may have set off on the page they agreed.
    let stands (world: World) (hook: Hook) =
        match hook.Holder with
        | ContactPerson id ->
            World.tryCharacter id world
            |> Option.exists (fun who -> who.Life = Alive && who.Attitude <> Hostile)
        | ContactPlace id -> world.Locations.ContainsKey id

    /// The party agreed to this job (the taken question said so), as recorded after page `page`: it is the running quest of
    /// the same name when a page started one, else a new one. `world`: after the page.
    let take (world: World) (page: int) (hook: Hook) : Event list =
        match questOf world hook with
        | Some quest when quest.Status = Active -> [ HookTaken(hook.Key, quest.Id, page) ]
        | _ ->
            let id = QuestId(Slug.unique (World.idTaken world) (Slug.ofName hook.Title))

            [ QuestStarted
                  { Id = id
                    Title = hook.Title
                    Goal = hook.Goal
                    Notes = []
                    Status = Active }
              HookTaken(hook.Key, id, page) ]

    let private holderEntry (world: World) (key: CastKey) (hook: Hook) (page: int) : CastEntry option =
        let entry kind name role entity =
            { Key = key
              Kind = kind
              Name = name
              Role = role
              Wants = None
              Bound = Some(entity, page)
              Safe = false
              Hub = None
              Pronouns = World.pronounsOf world entity }

        match hook.Holder with
        | ContactPerson id ->
            World.tryCharacter id world
            |> Option.map (fun who -> entry CastPerson who.Name "who offered the job" (Character id))
        | ContactPlace id ->
            World.tryLocation id world
            |> Option.map (fun place -> entry CastPlace place.Name "where the job was offered" (Location id))

    /// The people and places of the story that a draft names but does not list in its cast, as cast drafts: the writer reads
    /// them under HERE, and half of its first drafts were refused for a clue at the party's own place (#272, D2).
    let private alreadyHere (world: World) (draft: SideDraft.Quest) : ArcDraft.Cast list =
        let parts = [ draft.Obstacle; draft.Setback; draft.Climax ]

        let named =
            [ yield draft.Who
              yield draft.HandIn
              yield! draft.Reward.Needs
              for part in parts do
                  yield! part.Needs
                  yield! part.Routes |> List.map _.Via ]

        let entry name kind role safety pronouns : ArcDraft.Cast =
            { Name = name
              Kind = kind
              Role = role
              Wants = ""
              Safety = safety
              Hub = ArcDraft.NotHub
              Pronouns = pronouns }

        let wanted (name: string) =
            named |> List.exists (StoryArc.sameName name)
            && not (draft.Cast |> List.exists (fun cast -> StoryArc.sameName cast.Name name))

        [ for person in world.Characters.Values do
              if person.Kind = NonPlayer && wanted person.Name then
                  entry person.Name ArcDraft.Person "someone already in the story" ArcDraft.Dangerous person.Pronouns
          for place in world.Locations.Values do
              if wanted place.Name then
                  let safety = if world.Judged.TryFind place.Id = Some true then ArcDraft.Safe else ArcDraft.Dangerous

                  entry place.Name ArcDraft.Place "a place already in the story" safety None ]

    /// The person or place a cast entry stands for, if the party has seen them: together on some page, and not a
    /// lurker they never noticed. Bound is not enough: a name can be in the world before any page brings it.
    let private seen (world: World) (met: Set<EntityRef>) (entry: CastEntry) : Contact option =
        match StoryArc.entityOf entry with
        | Some(Character id) when met.Contains(Character id) ->
            World.tryCharacter id world
            |> Option.filter (fun who -> not (who.Tags.Contains "hidden"))
            |> Option.map (fun _ -> ContactPerson id)
        | Some(Location id) when met.Contains(Location id) -> Some(ContactPlace id)
        | _ -> None

    /// The main cast that waiting beats of unended acts need.
    let private mainNeeds (world: World) : CastEntry list =
        match world.Arc with
        | None -> []
        | Some arc ->
            arc.Beats
            |> List.filter (fun beat ->
                StoryArc.waiting beat && StoryArc.tryAct beat.Act arc |> Option.exists _.Ended.IsNone)
            |> List.collect _.Needs
            |> List.distinct
            |> List.choose (fun key -> StoryArc.tryCast key arc)

    /// The side quest from its draft after the last of `pages`. Every problem is a line, for the retry. As in the
    /// arc's drafts, a needed name that is not in the cast is dropped, and so is a cast entry nothing uses.
    let ofQuest (pages: Page list) (hook: Hook) (draft: SideDraft.Quest) : Result<SideQuest, string list> =
        let world = Evolve.ofPages pages
        let page = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0
        let key = $"s{world.Sides.Length + 1}"

        match hook.Taken, holderEntry world (CastKey $"{key}k1") hook page with
        | None, _ -> Error [ "nobody has taken this job" ]
        | _, None -> Error [ "whoever held this job is gone" ]
        | Some(quest, _), Some holder ->
            let added, castProblems =
                StoryArc.castOf $"{key}k" world page [ holder ] (draft.Cast @ alreadyHere world draft)

            let cast = holder :: added

            let named (name: string) = cast |> List.tryFind (fun entry -> StoryArc.sameName entry.Name name)

            let handIn, handInProblems =
                if StoryArc.sameName draft.HandIn StoryArc.nobody then
                    None, []
                else
                    let met = StoryArc.met pages |> List.map fst |> Set.ofList

                    match
                        named draft.HandIn
                        |> Option.bind (fun entry -> seen world met entry |> Option.map (fun who -> entry.Key, who))
                    with
                    | Some found -> Some found, []
                    | None -> None, [ $"the hand-in '{draft.HandIn}' is not a person or place the party has seen" ]

            let who, whoProblems =
                match named draft.Who with
                | Some entry when StoryArc.canAct entry.Kind -> entry.Key, []
                | _ ->
                    holder.Key, [ $"'{draft.Who}', whom the job matters to, is not a person or a creature in the cast" ]

            let line (what: string) (text: string) = StoryArc.lineProblems what StoryArc.maxLine text

            let beatOf (number: int) (what: string) (lead: string) (needs: string list) : Beat =
                { Key = BeatKey $"{key}b{number}"
                  Act = 0
                  What = Notebook.tidy what
                  Lead = Notebook.tidy lead
                  Turn = false
                  Needs = needs |> List.choose (StoryArc.keyOfName cast) |> List.distinct
                  Routes = []
                  Opened = None
                  Pushed = None
                  Reached = None
                  Lost = None }

            let parts = [ "the obstacle", draft.Obstacle; "the setback", draft.Setback; "the climax", draft.Climax ]

            let beatProblems =
                parts
                |> List.collect (fun (name, beat) ->
                    line name beat.What @ StoryArc.beatLength name beat.What @ line $"{name}'s lead" beat.Lead)

            let unrouted =
                parts
                |> List.mapi (fun index (_, beat) ->
                    { beatOf (index + 1) beat.What beat.Lead beat.Needs with
                        Turn = index = parts.Length - 1 })

            let routes: ArcDraft.Routes =
                { Beats =
                    List.zip unrouted parts
                    |> List.map (fun (beat, (_, drafted)) ->
                        { Beat = StoryArc.beatKey beat.Key
                          Routes = drafted.Routes }) }

            let found, routeProblems =
                match StoryArc.withRoutes cast unrouted routes with
                | Ok beats -> beats, []
                | Error problems -> unrouted, problems

            let climax = List.last found
            let handInKey = handIn |> Option.map fst |> Option.toList

            // The reward waits for the hand-in, whatever the draft says, so at no other place; with none, it is where the
            // climax was.
            let reward =
                let drafted = beatOf (parts.Length + 1) draft.Reward.What "" draft.Reward.Needs

                let there =
                    if handInKey.IsEmpty then
                        cast
                        |> List.filter (fun entry -> entry.Kind = CastPlace && List.contains entry.Key climax.Needs)
                        |> List.map _.Key
                    else
                        handInKey

                { drafted with
                    Needs =
                        drafted.Needs
                        |> List.filter (fun key ->
                            cast |> List.exists (fun entry -> entry.Key = key && entry.Kind <> CastPlace))
                        |> fun needs -> List.distinct (needs @ there) }

            let rewardProblems =
                line "the reward" draft.Reward.What @ StoryArc.beatLength "the reward" draft.Reward.What

            let beats = found @ [ reward ]

            let used =
                beats
                |> List.collect (fun beat -> beat.Needs @ List.choose _.Via beat.Routes)
                |> List.append [ holder.Key; who ]
                |> Set.ofList

            let kept = cast |> List.filter (fun entry -> used.Contains entry.Key)

            let goneProblems =
                kept
                |> List.filter (StoryArc.gone world)
                |> List.map (fun entry -> $"{entry.Name} is dead or destroyed")

            // A hunt ends with its quarry dead: never someone the main story still needs. The quarry is whoever the
            // climax needs, but not who asked for it or who pays.
            let huntProblems =
                if draft.Shape = Hunt then
                    let needs = mainNeeds world

                    let same (entry: CastEntry) (other: CastEntry) =
                        StoryArc.sameName entry.Name other.Name
                        || (entry.Bound.IsSome && StoryArc.entityOf entry = StoryArc.entityOf other)

                    kept
                    |> List.filter (fun entry ->
                        StoryArc.canAct entry.Kind
                        && List.contains entry.Key climax.Needs
                        && not (List.contains entry.Key (holder.Key :: handInKey))
                        && needs |> List.exists (same entry))
                    |> List.map (fun entry -> $"the main story needs {entry.Name}: hunt someone or something else")
                else
                    []

            match
                castProblems
                @ handInProblems
                @ whoProblems
                @ StoryArc.lineProblems "what they lose" StoryArc.maxLine draft.Loses
                @ beatProblems
                @ routeProblems
                @ rewardProblems
                @ goneProblems
                @ huntProblems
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
                      HandIn = handIn |> Option.map snd
                      Cast = kept
                      Beats = beats
                      Drafted = page
                      Stage = SideRunning }
            | problems -> Error problems

    /// The parts whose clues mostly lead past them, a line each: as many as open the part sit with someone or something only
    /// a later part needs (the one who offered the job aside), so it could open with nothing pointing at it. A reason to
    /// write the draft again, not to refuse it: a single such clue is often a good one.
    let strayed (side: SideQuest) : string list =
        let parts = side.Beats |> List.filter (fun beat -> not beat.Routes.IsEmpty)
        let holder = side.Cast |> List.tryHead |> Option.map _.Key

        parts
        |> List.mapi (fun index part ->
            let later = parts |> List.skip (index + 1) |> List.collect _.Needs

            let past =
                part.Routes
                |> List.choose _.Via
                |> List.filter (fun via ->
                    Some via <> holder && not (List.contains via part.Needs) && List.contains via later)

            if past.Length >= Notebook.cluesToEarn then
                [ $"most clues to \"{part.What}\" are where a later part happens: put them where they point to this part" ]
            else
                [])
        |> List.concat

    // ---------- In play ----------

    /// A new side quest, which the story serves from this page on.
    let drafted (side: SideQuest) (page: int) : Event list = [ SideQuestDrafted side; QuestServed(Some side.Key, page) ]

    /// The job is done: only the reward is left, and it needs no clue.
    let private settled (side: SideQuest) (page: int) : Event list =
        [ BeatOpened((List.last side.Beats).Key, page); SideQuestReturning(side.Key, page) ]

    /// A side quest's beat happened on `page`: the climax settles the job, the reward ends it.
    let reached (side: SideQuest) (page: int) (beat: Beat) : Event list =
        BeatReached(beat.Key, page)
        :: (if beat.Turn then settled side page
            elif beat.Key = (List.last side.Beats).Key then [ SideQuestEnded(side.Key, Rewarded, page) ]
            else [])

    let private needsOf (side: SideQuest) (part: Beat) =
        side.Cast |> List.filter (fun entry -> List.contains entry.Key part.Needs)

    let private atPlace (world: World) (side: SideQuest) (part: Beat) =
        needsOf side part
        |> List.exists (fun entry -> entry.Kind = CastPlace && StoryArc.present world entry)

    /// The party is where this part waits (#334, §4b): at a place it needs; if it needs none, with whom or what it needs
    /// besides the one who offered the job.
    let private waitsHere (world: World) (side: SideQuest) (part: Beat) =
        let giver = side.Cast |> List.tryHead |> Option.map _.Key
        let needed = needsOf side part

        if needed |> List.exists _.Kind.IsCastPlace then
            atPlace world side part
        else
            match needed |> List.filter (fun entry -> Some entry.Key <> giver) with
            | [] -> needed |> List.exists (StoryArc.present world)
            | others -> others |> List.exists (StoryArc.present world)

    /// Where someone or something of a job is before the party meets them: at the place of the first part left that needs
    /// them, or at a place of its clues when that part needs none. None: no such place, or no part needs them.
    let homeOf (side: SideQuest) (entry: CastEntry) : CastEntry option =
        let giver = side.Cast |> List.tryHead |> Option.map _.Key

        side.Beats
        |> List.tryFind (fun part -> part.Reached.IsNone && List.contains entry.Key part.Needs)
        |> Option.bind (fun part ->
            part.Needs @ (part.Routes |> List.choose _.Via |> List.filter (fun via -> Some via <> giver))
            |> List.tryPick (fun key ->
                side.Cast |> List.tryFind (fun place -> place.Key = key && place.Kind = CastPlace)))

    /// The rest of an open part's people and things, brought to where the party has come upon it: its next turn needs all
    /// of them, and nothing else would bring them together (#334). The reward's: to whom or where the party returns.
    /// `world`: after the page and this step's events so far.
    let gathered (world: World) : Event list =
        let met (side: SideQuest) (part: Beat) =
            match side.Stage, side.HandIn with
            | SideReturning _, Some(ContactPerson who) ->
                World.present world |> List.exists (fun person -> person.Id = who)
            | _ -> waitsHere world side part

        if world.Combat.IsSome then
            []
        else
            openSides world
            |> List.collect (fun side ->
                match World.sideAim side with
                | Some part when part.Opened.IsSome && met side part ->
                    needsOf side part
                    |> List.filter (fun entry ->
                        not (
                            StoryArc.present world entry || StoryArc.gone world entry || StoryArc.travels world entry
                        ))
                    |> List.choose (fun entry ->
                        match StoryArc.entityOf entry with
                        | Some(Character id) -> Some(CharacterMoved(id, world.PartyLocation))
                        | Some(Item id) -> Some(ItemTransferred(id, InLocation world.PartyLocation))
                        | _ -> None)
                | _ -> [])

    /// The parts that open after the last of `pages`, a turn page, because the party came to where they wait (#334, §4b):
    /// nothing else brings a job on when its clues are missed. The job's next part opens whenever the party is there. If
    /// it waits with somebody and at no place, the party must come upon them, or travel with them: whoever stood by when the
    /// job was taken is no arrival. A later part opens only in a place the party has never been, and the parts before it
    /// are then behind them. `world`: after the page and this step's events so far.
    let arrived (pages: Page list) (world: World) : Event list =
        let page = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0

        // Up to the newest page whose step ran, so what the party found on a fight's page or a lost step's is still new.
        let known =
            pages
            |> List.truncate (pages.Length - 1)
            |> List.rev
            |> List.skipWhile (fun page -> page.Round.IsSome || page.Arced.IsNone)
            |> List.rev

        let before = Evolve.ofPages known

        let newPlace = not ((Evolve.visited (known |> List.collect _.Events)).Contains world.PartyLocation)

        let cameUpon (side: SideQuest) (part: Beat) =
            waitsHere world side part
            && (atPlace world side part
                || needsOf side part
                   |> List.exists (fun entry ->
                       StoryArc.present world entry
                       && (StoryArc.travels world entry || not (StoryArc.present before entry))))

        openSides world
        |> List.filter _.Stage.IsSideRunning
        |> List.collect (fun side ->
            // The reward, the last beat, opens when the job is settled.
            let left = side.Beats |> List.truncate (side.Beats.Length - 1) |> List.filter _.Reached.IsNone

            let found = if newPlace then left |> List.tryFind (atPlace world side) else None

            let next = found |> Option.orElse (left |> List.tryHead |> Option.filter (cameUpon side))

            match next with
            | Some part when part.Opened.IsNone ->
                (left
                 |> List.takeWhile (fun earlier -> earlier.Key <> part.Key)
                 |> List.map (fun earlier -> BeatReached(earlier.Key, page)))
                @ [ BeatOpened(part.Key, page) ]
            | _ -> [])

    /// What code does about the side quests after page `page`, a turn page or not. `world`: after it, with its binds and
    /// its reached beat. A reward that can no longer happen; a quest that is over (read from the world, so a step that
    /// was lost is made up on the next page); an obstacle or setback whose guardian fell (it is behind the party: a
    /// fight's page is asked no beat question). A climax whose cast is gone waits: only the Resolver knows whether a dead
    /// beast is the job done or a dead captive the job failed.
    let after (world: World) (page: int) : Event list =
        let gone (side: SideQuest) (beat: Beat) = needsOf side beat |> List.exists (StoryArc.gone world)

        let unpayable (side: SideQuest) =
            let handInDead =
                match side.HandIn with
                | Some(ContactPerson id) -> World.tryCharacter id world |> Option.exists (fun who -> who.Life = Dead)
                | Some(ContactPlace _)
                | None -> false

            handInDead || (side.Stage.IsSideReturning && gone side (List.last side.Beats))

        let passed (side: SideQuest) =
            side.Beats
            |> List.filter _.Reached.IsNone
            |> List.takeWhile (fun beat -> not beat.Turn && gone side beat)
            |> List.map (fun beat -> BeatReached(beat.Key, page))

        openSides world
        |> List.collect (fun side ->
            match side.Stage, World.tryQuest side.Quest world |> Option.map _.Status with
            | _ when unpayable side -> [ SideQuestEnded(side.Key, Broken, page) ]
            | _, Some(Failed _) -> [ SideQuestEnded(side.Key, QuestOver, page) ]
            | _, Some(Completed _) when side.HandIn.IsNone -> [ SideQuestEnded(side.Key, QuestOver, page) ]
            // Done, as told or as the Resolver saw it: the reward still waits at the hand-in.
            | SideRunning, Some(Completed _) -> settled side page
            | SideRunning, _ -> passed side
            | _ -> [])
