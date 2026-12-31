namespace RPGGen.Core

/// Side jobs (#227, #334, docs/design/jobs-in-play.md). Pure and with no dice: code decides what is on offer, and the model
/// writes words and answers narrow questions.
module SideQuests =
    /// Hooks one seeding may leave in a hub, and so in one page's note.
    let maxOffered = 3

    /// Someone who could offer a job: a living non-player, not hidden and not Hostile.
    let private mayOffer (who: Character) =
        who.Kind = NonPlayer
        && who.Life = Alive
        && who.Attitude <> Hostile
        && not (who.Tags.Contains "hidden")

    /// Someone who could offer a job here.
    let private canOffer (world: World) (id: CharacterId) =
        World.tryCharacter id world
        |> Option.exists (fun who -> mayOffer who && who.Location = world.PartyLocation)

    /// Who and what can hold a hook where the party is: the place, and everyone who could offer a job.
    let holders (world: World) : Contact list =
        ContactPlace world.PartyLocation
        :: (World.present world |> List.map _.Id |> List.filter (canOffer world) |> List.map ContactPerson)

    /// Whole gold for each level of the party's highest member, for the whole party (Ryan, 22 Dec; to be tuned in play).
    let private goldPerLevel (pay: JobPay) =
        match pay with
        | Unpaid -> 0
        | Small -> 5
        | Fair -> 15
        | Rich -> 40

    /// What this party earns for a job, in whole gold.
    let gold (world: World) (pay: JobPay) =
        goldPerLevel pay
        * (world.Party |> List.map (fun id -> world.Characters[id].Level) |> List.fold max 1)

    /// What a job pays, in the words of its offer and of the journal.
    let payWords (world: World) (pay: JobPay) =
        match gold world pay with
        | 0 -> "There is no pay in it."
        | gold -> $"The pay is {gold} gold for the whole party, when it is done."

    /// The one who has this job travels with the party: they joined it before it said yes.
    let private isCompanions (world: World) (hook: Hook) =
        match hook.Holder with
        | ContactPerson who ->
            List.contains who world.Party
            && World.tryCharacter who world |> Option.exists (fun who -> who.Life = Alive)
        | ContactPlace _ -> false

    /// No job is offered or taken in a fight, or when the book is closing.
    let private isQuiet (world: World) = StoryArc.inPlay world && world.Combat.IsNone

    /// The hooks in the note of the next page, and so the ones asked about after it: held by the
    /// party's place, someone there or a companion.
    let offered (world: World) : Hook list =
        if not (isQuiet world) then
            []
        else
            world.Hooks
            |> List.filter (fun hook ->
                hook.Taken.IsNone && (List.contains hook.Holder (holders world) || isCompanions world hook))
            // A companion's goes everywhere, so it takes no place from one that is only here.
            |> List.sortBy (isCompanions world)
            |> List.truncate maxOffered

    /// Those of them that the party has been told of. A job with no place of its own has nobody to tell it for certain.
    let known (world: World) : Hook list = offered world |> List.filter (fun hook -> hook.Place |> Option.forall _.Told)

    /// Jobs that the party was told of by somebody who is not here now. Not one with a thing to carry: they cannot hand it over from there.
    let knownAway (world: World) : Hook list =
        if not (isQuiet world) then
            []
        else
            let here = holders world

            world.Hooks
            |> List.filter (fun hook ->
                hook.Taken.IsNone
                && hook.Place |> Option.exists (fun place -> place.Told && place.Carried.IsNone)
                && not (List.contains hook.Holder here || isCompanions world hook)
                && (match hook.Holder with
                    | ContactPerson who -> World.tryCharacter who world |> Option.exists mayOffer
                    | ContactPlace _ -> false))

    /// Hooks are wanted here now: the party stands in a hub,
    /// no open hook is on offer here, and none was asked for here in this act.
    let toSeed (world: World) =
        let began = world.Arc |> Option.bind StoryArc.current |> Option.bind _.Began |> Option.defaultValue 0

        StoryArc.inPlay world
        && world.Combat.IsNone
        && world.Hubs.TryFind world.PartyLocation = Some true
        // A companion's job comes along, and is not this place's own.
        && offered world |> List.forall (isCompanions world)
        && world.Seeded.TryFind world.PartyLocation |> Option.forall (fun seeded -> seeded < began)

    /// "Zelirel's" is "zelirel" (334-stories-first started a second quest for a job that it had just told).
    let private ownWords (text: string) =
        Pacing.words text
        |> Array.map (fun word -> System.Text.RegularExpressions.Regex.Replace(word, "['’]s$", ""))
        |> Array.filter (fun word -> word.Length > 3)
        |> Set.ofArray

    /// Whether the text tells this job's goal: it has at least 0.4 of the goal's own words.
    let tellsGoal (goal: string) (text: string) =
        let wanted = ownWords goal
        let there = Set.intersect wanted (ownWords text)
        float there.Count >= 0.4 * float wanted.Count

    /// Whether the text names what code dealt for this job: its place or its thing by the whole name, or, until
    /// the party takes it, its asker, who may have another matter for them later
    /// (334-stories-fifth called a job "The Green Dust Problem", with a third of its goal's words).
    let private namesJob (world: World) (hook: Hook) (text: string) =
        let ignoringCase = System.Text.RegularExpressions.RegexOptions.IgnoreCase

        let isWhole (name: string) =
            let bare = System.Text.RegularExpressions.Regex.Replace(name, @"^(?:the|an?)\s+", "", ignoringCase)

            bare <> ""
            && System.Text.RegularExpressions.Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" bare, ignoringCase)

        match hook.Place with
        | None -> false
        | Some place ->
            let isPlace = world.Locations.TryFind place.At |> Option.exists (_.Name >> isWhole)

            let isThing =
                Option.toList place.Thing @ Option.toList place.Carried
                |> List.choose world.Items.TryFind
                |> List.exists (_.Name >> isWhole)

            let isAsker =
                match hook.Holder with
                | ContactPerson who when hook.Taken.IsNone ->
                    World.tryCharacter who world
                    |> Option.exists (fun person -> Cues.namesSomeone person.Name (Id.character who) text)
                | _ -> false

            isPlace || isThing || isAsker

    /// An answer's ops without a StartQuest for a job of the list, and those dropped: only the taken question starts
    /// a job (`take`). The page's writer started one after "let us sleep on it" (272-agree, agree-17), and one with a
    /// title of its own on the page that told it (334-stories-smoke-2), so a place's job is known by its goal too, and by what
    /// code dealt for it.
    let dropStarts (world: World) (ops: Op list) : Op list * Op list =
        let ofJob title goal =
            world.Hooks
            |> List.exists (fun hook ->
                hook.Taken.IsNone && StoryArc.sameName title hook.Title
                || hook.Place.IsSome && tellsGoal hook.Goal goal
                || (hook.Taken.IsNone || World.isOpenJob world hook) && namesJob world hook $"{title} {goal}")

        ops
        |> List.partition (function
            | StartQuest(title, goal) -> not (ofJob title goal)
            | _ -> true)

    /// The party agreed to this job on `page` (the taken question said so): it becomes a quest. `world`: after the page.
    let take (world: World) (page: int) (hook: Hook) : Event list =
        let id = QuestId(Slug.unique (World.idTaken world) (Slug.ofName hook.Title))

        let asked =
            match hook.Holder with
            | ContactPerson who -> $"Asked by {world.Characters[who].Name}. "
            | ContactPlace _ -> ""

        [ QuestStarted
              { Id = id
                Title = hook.Title
                Goal = hook.Goal
                Notes =
                  hook.Place
                  |> Option.map (fun place -> $"{asked}{place.Why} {payWords world hook.Pay}")
                  |> Option.toList
                Status = Active }
          HookTaken(hook.Key, id, page)
          // What the party is to carry, if the page has not handed it over itself.
          match hook.Place |> Option.bind _.Carried |> Option.bind world.Items.TryFind, hook.Holder with
          | Some item, ContactPerson asker when item.Holder = HeldBy asker ->
              yield!
                  World.heroes world
                  |> List.filter (fun hero -> hero.Life <> Dead)
                  |> List.truncate 1
                  |> List.map (fun hero -> ItemTransferred(item.Id, HeldBy hero.Id))
          | _ -> () ]
