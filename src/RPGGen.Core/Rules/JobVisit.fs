/// What code sees to at the place of an open job (#334, docs/design/jobs-in-play.md section 3a), read from the pages since the
/// party took it. Somebody there stands in the way of its goal: the first page that begins at the place is theirs to
/// answer, and so is the first after it on which the party wins a roll there or tries for the goal: a try with no roll won fails. A won
/// roll is never stopped (docs/design/won-told-lost.md). What gives the trouble away is told by code, and a failed look never hides it.
module RPGGen.Core.JobVisit

open System.Text.RegularExpressions

/// An open job whose goal cannot be met on the next page: `By` is against it.
type Held =
    { Job: HookKey
      Quest: QuestId
      Thing: Item option
      By: CharacterId }

/// An open job with a place, its quest, and each page since it was taken: whether the party was at the job when the page
/// began, and when it ended.
type private Visit =
    {
        Hook: Hook
        Place: JobPlace
        Quest: QuestId
        Pages: (Page * bool * bool) list
        /// A page before they took it began there: they may have met the goal then, before anybody stood in the way of a job.
        IsKnownBefore: bool
    }

let private visits (world: World) (pages: Page list) : Visit list =
    let jobs =
        world.Hooks
        |> List.choose (fun hook ->
            match hook.Place, hook.Taken with
            | Some place, Some(quest, taken) when World.isOpenJob world hook -> Some(hook, place, quest, taken)
            | _ -> None)

    if jobs.IsEmpty then
        []
    else
        let worlds =
            pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        let spans = List.zip pages (List.pairwise worlds)

        jobs
        |> List.map (fun (hook, place, quest, taken) ->
            { Hook = hook
              Place = place
              Quest = quest
              Pages =
                spans
                |> List.filter (fun (page, _) -> page.Number > taken)
                |> List.map (fun (page, (before, after)) -> page, World.isAtJob before hook, World.isAtJob after hook)
              IsKnownBefore =
                spans
                |> List.exists (fun (page, (before, _)) ->
                    page.Number > 0 && page.Number <= taken && World.isAtJob before hook) })

/// The party has walked in on a page after they took the job, so what is in view there has been told.
let private walkedIn (visit: Visit) = visit.Pages |> List.exists (fun (_, _, ended) -> ended)

/// Whoever is against the goal has had a page to speak on: the first after the party walked in.
let private spoke (visit: Visit) =
    let sinceWalkingIn = visit.Pages |> List.skipWhile (fun (_, _, ended) -> not ended)
    sinceWalkingIn.Length > 1

/// Can they stand in the way: able to act and held by nobody, not one of the party, not beaten by it, and at the place or
/// with the party? Whoever is up in arms again after a beating can.
let private canStand (world: World) (visit: Visit) =
    let isNear (person: Character) =
        person.Location = visit.Place.At
        || (World.isAtJob world visit.Hook && person.Location = world.PartyLocation)

    not visit.Place.Stood
    && not (List.contains visit.Place.Against world.Party)
    && World.tryCharacter visit.Place.Against world
       |> Option.exists (fun person ->
           isNear person
           && Sheet.canAct person
           && not (Sheet.held person)
           && (person.Attitude = Hostile || not (world.PaidFoes.Contains person.Id)))

/// The job's thing is with the party or with the asker: they may have fetched it before they took the job. Only where bringing it
/// is the whole job: papers still to sign or a chest for somebody else are not done by having them.
let private isFetched (world: World) (visit: Visit) =
    visit.Place.Fetch = Some JustBring
    && visit.Place.Thing
       |> Option.bind world.Items.TryFind
       |> Option.bind (World.keeperOf world)
       |> Option.exists (fun keeper -> List.contains keeper world.Party || visit.Hook.Holder = ContactPerson keeper)

/// The open jobs whose goal the next page cannot meet: they have not stopped the party yet, and it is either in front of
/// them, or has never been there and has not got the thing. Once it has been there and left, before it took the job or since, the goal
/// can be met without them. `world`: after the last of `pages`.
let held (world: World) (pages: Page list) : Held list =
    visits world pages
    |> List.filter (fun visit ->
        canStand world visit
        && (World.isAtJob world visit.Hook || not (spoke visit || visit.IsKnownBefore || isFetched world visit)))
    |> List.map (fun visit ->
        { Job = visit.Hook.Key
          Quest = visit.Quest
          Thing = visit.Place.Thing |> Option.bind world.Items.TryFind
          By = visit.Place.Against })

/// The held jobs whose people are in front of the party, so that trying for the goal now makes them stand in the way.
let inFront (world: World) (held: Held list) =
    held
    |> List.filter (fun held ->
        world.Hooks |> List.exists (fun hook -> hook.Key = held.Job && World.isAtJob world hook))

let private isLook =
    function
    | SkillCheck(Perception | Investigation) -> true
    | _ -> false

/// Did a member of the party win a roll that was no look? It may bring the goal about, and only the page's prose would
/// say so.
let private hasWon (world: World) (rolls: RollResult list) =
    rolls
    |> List.exists (function
        | Checked(who, check, _, _, true) -> not (isLook check) && List.contains who world.Party
        | _ -> false)

/// The tries that the party won on a page, looks apart: who, and by which check. None when one of theirs was lost beside them: then no
/// roll speaks for the page as a whole.
let wonTries (world: World) (rolls: RollResult list) : (CharacterId * CheckKind) list =
    let isLost =
        rolls
        |> List.exists (function
            | Checked(who, check, _, _, false) -> not (isLook check) && List.contains who world.Party
            | Contested(who, _, _, _, false) -> List.contains who world.Party
            | _ -> false)

    if isLost then
        []
    else
        // A won contest brings nobody forward (`hasWon`).
        rolls
        |> List.choose (function
            | Checked(who, check, _, _, true) when not (isLook check) && List.contains who world.Party ->
                Some(who, check)
            | _ -> None)

/// The held jobs that can still stop the party once the page's dice have fallen: nobody in front of it stops a try that it won.
/// A job whose place it has never seen stays held.
let heldAfter (world: World) (rolls: RollResult list) (held: Held list) : Held list =
    if (wonTries world rolls).IsEmpty then
        held
    else
        let front = inFront world held
        held |> List.filter (fun job -> not (List.contains job front))

/// Whoever is against a job's goal and has the page. `IsLast`: they were heard before, and after this page the party does
/// as it likes. `GivesWay`: the party won its try on this page, so they speak and stop nothing.
type Speaker =
    { Job: HookKey
      Person: CharacterId
      IsLast: bool
      GivesWay: bool }

/// Do they stop the party on this page, so that it goes nowhere?
let stopsParty (speaker: Speaker) = speaker.IsLast && not speaker.GivesWay

/// Who answers the party on the next page, whoever they speak to: it is the first to begin at a job's place, or the party
/// has won a roll there since. Nobody in a fight. `rolls`: the page's.
let speaker (world: World) (pages: Page list) (rolls: RollResult list) : Speaker option =
    if world.Combat.IsSome then
        None
    else
        visits world pages
        |> List.tryFind (fun visit ->
            World.isAtJob world visit.Hook
            && canStand world visit
            && walkedIn visit
            && (not (spoke visit) || hasWon world rolls))
        |> Option.map (fun visit ->
            { Job = visit.Hook.Key
              Person = visit.Place.Against
              IsLast = spoke visit
              GivesWay = not (wonTries world rolls).IsEmpty })

/// A yes that would meet a held goal, from the one who is against it or about the job's thing: it has to wait.
let isHeldYes (held: Held list) (answer: Asked.Answer) =
    answer.Yes
    && held
       |> List.exists (fun held ->
           held.By = answer.Ask.Person
           || match answer.Ask.Favour, held.Thing with
              | Asked.Favour.Thing asked, Some thing -> asked = thing.Id
              | _ -> false)

/// The held jobs whose goal `op` would meet. `takerOf`: whose hands or pack a target is.
let stopping (takerOf: string -> CharacterId option) (world: World) (held: Held list) (op: Op) : Held list =
    let toParty (Destination target) = takerOf target |> Option.exists (fun who -> List.contains who world.Party)

    held
    |> List.filter (fun held ->
        match op, held.Thing with
        | CompleteQuest(quest, _), _ -> quest = held.Quest
        | TransferItem(item, target), Some thing -> item = thing.Id && toParty target
        // A second one made, under a shorter name.
        | CreateItem made, Some thing ->
            let words = Objects.words made.Name

            not words.IsEmpty && Set.isSubset words (Objects.words thing.Name) && toParty made.Destination
        | _ -> false)

/// Why the rules refuse `op` while a goal is held.
let refused (takerOf: string -> CharacterId option) (world: World) (held: Held list) (op: Op) : string option =
    stopping takerOf world held op
    |> List.tryHead
    |> Option.map (fun held ->
        let name =
            World.tryCharacter held.By world |> Option.map _.Name |> Option.defaultValue (Id.character held.By)

        // The players may not know of them yet, and nobody steps in from afar.
        if (inFront world [ held ]).IsEmpty then
            "the party has not been where this job is, so it is not done, and what it is about is not here: leave this and its pay out, and write the Beat, the Reply and the Summary anew, so that nobody takes the job for done or hands over what it is about"
        else
            $"{name} stands in the way: the goal is not met on this page, and nobody hands over or finds what it is about; leave this out, and write the Beat, the Reply and the Summary anew, so that {name} stops them before it is done")

/// The ops without the party's pay: nobody pays for a goal that somebody stopped.
let withoutPay (world: World) (ops: Op list) =
    ops
    |> List.filter (function
        | ChangeGold(who, gold) -> gold <= 0 || not (List.contains who world.Party)
        | AwardXp _ -> false
        | _ -> true)

/// Did a member of the party look, on a page with these rolls, and was it a success?
let private looks (world: World) (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Checked(who, check, _, _, success) when isLook check && List.contains who world.Party -> Some success
        | _ -> None)

/// Have the players been told of what gives the trouble away?
let private isKnown (world: World) (visit: Visit) =
    if visit.Place.InView then
        walkedIn visit
    else
        visit.Pages
        |> List.exists (fun (page, began, _) -> began && looks world page.Rolls |> List.contains true)

/// What is plain to see on the next page, since the players have been told of it: no failed look hides it.
let inSight (world: World) (pages: Page list) : string list =
    visits world pages
    |> List.filter (fun visit -> World.isAtJob world visit.Hook && isKnown world visit)
    |> List.map _.Place.Shown

/// What code tells on a page of what gives a trouble away. `IsNew`: the players hear of it for the first time.
type Told =
    { Shown: string
      Says: string
      IsNew: bool }

/// What code tells on a page: when the party walks in, or finds it by a good look, or looks again and rolls badly.
/// `before`: the world after the last of `pages`; `after`: at the end of the page.
let told (before: World) (pages: Page list) (after: World) (rolls: RollResult list) : Told list =
    if before.Combat.IsSome || after.Combat.IsSome then
        []
    else
        let looks = looks before rolls

        visits before pages
        |> List.choose (fun visit ->
            let shown = visit.Place.Shown
            let isKnown = isKnown before visit
            let began = World.isAtJob before visit.Hook

            let telling says isNew =
                Some
                    { Shown = shown
                      Says = $"{says}: {shown}"
                      IsNew = isNew }

            if visit.Place.InView && not isKnown && World.isAtJob after visit.Hook then
                telling "In plain view there" true
            elif not visit.Place.InView && not isKnown && began && List.contains true looks then
                telling "The look finds this" true
            elif isKnown && began && List.contains false looks && not (List.contains true looks) then
                telling "Still in plain view" false
            else
                None)

/// The share of the sight's words that must be on the page: the storyteller tells it in their own.
let private enough = 0.5

/// A new sight that the storyteller left out, as code adds it to the page.
let leftOut (narration: string) (told: Told list) : string list =
    let onPage = Objects.words narration

    told
    |> List.filter (fun told ->
        let words = Objects.words told.Shown
        told.IsNew && float (Set.intersect words onPage).Count < enough * float words.Count)
    |> List.map _.Shown

/// The people of an open job's place who are there with the party, and whom no page has named to the players: until then
/// nobody of them can answer (334-stories-fourth searched a place for 13 pages with both of them there). `after`: at the
/// end of the page; `writing`: its words so far.
let unmet (pages: Page list) (after: World) (writing: string) : Character list =
    if after.Combat.IsSome then
        []
    else
        let players = PlayersView.worldWith pages [] writing after

        let isUnmet (person: Character) =
            person.Location = after.PartyLocation
            && person.Life <> Dead
            && not (List.contains person.Id after.Party)
            && not (person.Tags.Contains "hidden")
            && players.Characters[person.Id].Tags.Contains "hidden"

        after.Hooks
        |> List.filter (World.isOpenJob after)
        |> List.choose _.Place
        |> List.filter (fun place -> place.At = after.PartyLocation)
        |> List.collect _.Wants
        |> List.choose (fun (who, _) -> World.tryCharacter who after)
        |> List.filter isUnmet
        |> List.distinctBy _.Id

/// How code brings somebody forward.
let meets (person: Character) = $"{person.Name} is there, {person.Concept.TrimEnd '.'}."

/// The ops of a page on which somebody stops the party: the party stays where they were stopped, or the record has them
/// with the one who asked while the page has them on the way (334-stories-fifth).
let stopped (world: World) (ops: Op list) : Op list =
    ops
    |> List.choose (function
        | MoveParty _ -> None
        | MoveCharacter(who, _) when List.contains who world.Party -> None
        | CreateLocation made -> Some(CreateLocation { made with PartyEntersNow = false })
        | op -> Some op)

let private leaving =
    Regex(
        @"\b(?:leav(?:e|es|ing)|turn(?:s|ing)?\s+(?:back|around)|go(?:es|ing)?\s+(?:back|past)|away\s+from|instead)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// What somebody is, without the rest of their concept: "a cockle picker with a bundle of sticks".
let private trade (person: Character) = Regex.Split(person.Concept, @",|\bwith\b|\bwho\b")[0]

/// The first page that begins at an open job's place, with the player's words still on the way to it or to its people: the
/// answer may make a new place beside it, but does not take the party in, or the people stay behind (334-stories-smoke-3).
/// Words that name the new place, or leave, go where they say; a word for the old place or its people does not name the new
/// one ("find the pickers", The Picker's Patch). The ops, and how many places the party stays out of.
let stay (world: World) (pages: Page list) (input: string) (ops: Op list) : Op list * int =
    let isFirst (visit: Visit) =
        visit.Place.At = world.PartyLocation && visit.Pages |> List.forall (fun (_, began, _) -> not began)

    let isSaid word = Cues.namesSomeone word word input

    /// The words for the place, and for its people who are there.
    let wordsFor (here: Location) (visit: Visit) =
        let people =
            visit.Place.Wants
            |> List.choose (fun (who, _) -> World.tryCharacter who world)
            |> List.filter (fun person -> person.Location = here.Id)

        here.Name :: (people |> List.collect (fun person -> [ person.Name; trade person ]))
        |> List.collect (fun name -> Cues.namingWords (name.ToLowerInvariant()))

    match world.Locations.TryFind world.PartyLocation with
    | Some here when world.Combat.IsNone && ops |> List.exists _.IsCreateLocation && not (leaving.IsMatch input) ->
        let known = visits world pages |> List.filter isFirst |> List.collect (wordsFor here)

        let namesNew (made: NewLocation) =
            Cues.namingWords (made.Name.ToLowerInvariant()) |> List.except known |> List.exists isSaid

        let isHeld =
            function
            | CreateLocation made ->
                made.PartyEntersNow
                && List.exists isSaid known
                && not (Slug.samePlace made.Name here.Name)
                && not (namesNew made)
            | _ -> false

        ops
        |> List.map (fun op ->
            match op with
            | CreateLocation made when isHeld op -> CreateLocation { made with PartyEntersNow = false }
            | _ -> op),
        ops |> List.filter isHeld |> List.length
    | _ -> ops, 0
