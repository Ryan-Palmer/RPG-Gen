/// Events in the night and on waking (#338, docs/design/night-events.md). Written once for each act; ready when the party
/// has done what one waits for; told by a long rest, at most one, and never two rests running. The model writes the
/// words from closed lists; everything else is decided here. Pure.
module RPGGen.Core.Night

/// The arc writer's draft. After and Who are words from `afters` and `people`.
[<RequireQualifiedAccess>]
module NightDraft =
    type Kind =
        /// A visitor, or a companion who speaks.
        | Person
        | Dream
        | Sign

    type Night =
        { After: string
          Kind: Kind
          Who: string
          Moment: NightMoment
          What: string }

    type Nights = { Nights: Night list }

/// The most events in the night an act has.
let maxNights = 2

let private inParty (world: World) (entry: CastEntry) =
    match StoryArc.entityOf entry with
    | Some(Character id) -> List.contains id world.Party
    | _ -> false

/// The act in play of a story whose arc is still open.
let private current (world: World) : (Arc * Act) option =
    world.Arc
    |> Option.filter _.Closed.IsNone
    |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act))

/// The act in play, if its events in the night are still to be written.
let unwritten (world: World) : (Arc * Act) option =
    current world
    |> Option.filter (fun (_, act) -> act.Detailed && not (world.Nights.ContainsKey act.Number))

/// The cast this act's events may use: not what its turning point needs, which waits at its own place, not the dead, and nobody
/// who lives in another land than the act's (#365).
let private free (world: World) (arc: Arc) (act: Act) =
    let needed = StoryArc.turnOf act.Number arc |> Option.map _.Needs |> Option.defaultValue []

    let isElsewhere (entry: CastEntry) =
        match act.Land, StoryArc.entityOf entry |> Option.bind (World.whereIs world) with
        // A land whose file is gone was never made: the act is where they are (`NextLand.settled`).
        | Some land, Some place when
            not (inParty world entry) && world.Regions |> List.exists (fun region -> region.Name = land)
            ->
            World.regionOf place world |> Option.exists (fun region -> region.Name <> land)
        | _ -> false

    arc.Cast
    |> List.filter (fun entry ->
        not (List.contains entry.Key needed) && not (StoryArc.gone world entry) && not (isElsewhere entry))

/// The beats that still wait and need this one, or lead there by them.
let private waitingFor (arc: Arc) (entry: CastEntry) =
    arc.Beats
    |> List.filter (fun beat ->
        StoryArc.waiting beat && List.contains entry.Key (beat.Needs @ (beat.Routes |> List.choose _.Via)))

/// Who may come in the night: free, no enemy, and no stranger whom a waiting beat brings in by day: made at a camp, they
/// would stay there when the party goes. (Someone who is in the world goes home: `home`.)
let people (world: World) (arc: Arc) (act: Act) =
    free world arc act
    |> List.filter (fun entry ->
        let hostile =
            match StoryArc.entityOf entry with
            | Some(Character id) -> world.Characters.TryFind id |> Option.exists (fun one -> one.Attitude = Hostile)
            | _ -> false

        StoryArc.canAct entry.Kind && not hostile && (entry.Bound.IsSome || (waitingFor arc entry).IsEmpty))

/// The party has stood with this person on a page whose words name them, and not by a word that means another
/// (`PlayersView.opens`): "the Saltmarsh guild" is no meeting with the Saltmarsh Smugglers.
let private met (pages: Page list) (entry: CastEntry) =
    match StoryArc.entityOf entry with
    | Some(Character id) ->
        List.zip pages (Pacing.worldsOf pages)
        |> List.exists (fun (page, world) ->
            match world.Characters.TryFind id with
            | Some someone ->
                someone.Location = world.PartyLocation
                && not (someone.Tags.Contains "hidden")
                && PlayersView.opensPerson world someone page.Narration
            | None -> false)
    | _ -> false

let private been (pages: Page list) (entry: CastEntry) =
    match StoryArc.entityOf entry with
    | Some(Location place) -> (pages |> Seq.collect Evolve.pageEvents |> Evolve.visited).Contains place
    | _ -> false

let private holds (pages: Page list) (world: World) (arc: Arc) (after: NightAfter) =
    let entry key test = StoryArc.tryCast key arc |> Option.exists test

    match after with
    | Met key -> entry key (met pages)
    | Been key -> entry key (been pages)
    | Joined key -> entry key (inParty world)

/// In the world already, or brought into it by a beat of this act that still waits: the party can come upon it.
let private within (arc: Arc) (act: Act) (entry: CastEntry) =
    entry.Bound.IsSome || waitingFor arc entry |> List.exists (fun beat -> beat.Act = act.Number)

/// What an event of this act may wait for, each with its words: what the party has not done yet but can in this act, and
/// whoever has joined them already.
let afters (pages: Page list) (world: World) (arc: Arc) (act: Act) : (string * NightAfter) list =
    let undone = holds pages world arc >> not

    free world arc act
    |> List.filter (within arc act)
    |> List.collect (fun entry ->
        match entry.Kind with
        | _ when inParty world entry -> [ $"{entry.Name} is in the party", Joined entry.Key ]
        | CastPerson
        | CastCreature -> [ $"the party has met {entry.Name}", Met entry.Key ] |> List.filter (snd >> undone)
        | CastPlace -> [ $"the party has been to {entry.Name}", Been entry.Key ] |> List.filter (snd >> undone)
        | CastThing -> [])

/// The drafts code can use, with their keys, or why none can be. A dream comes in the night, whatever the draft says.
let ofDraft
    (world: World)
    (arc: Arc)
    (act: Act)
    (afters: (string * NightAfter) list)
    (drafts: NightDraft.Nights)
    : Result<NightEvent list, string list> =
    let kindOf (draft: NightDraft.Night) after =
        match draft.Kind with
        | NightDraft.Kind.Dream -> Ok Dream
        | NightDraft.Kind.Sign -> Ok Sign
        | NightDraft.Kind.Person ->
            match people world arc act |> List.tryFind (fun entry -> StoryArc.sameName entry.Name draft.Who) with
            | None -> Error $"\"{draft.Who}\" is nobody who can come"
            | Some entry when inParty world entry && after <> Joined entry.Key ->
                Error $"{entry.Name} is in the party, so what they say waits for that"
            | Some entry -> Ok(Comes entry.Key)

    let made (draft: NightDraft.Night) =
        match afters |> List.tryFind (fst >> (=) draft.After), Notebook.tidy draft.What with
        | None, _ -> Error $"\"{draft.After}\" is not on the list"
        | _, "" -> Error "an event has no words"
        | Some(_, after), what ->
            kindOf draft after
            |> Result.map (fun kind key ->
                { Key = key
                  Kind = kind
                  After = after
                  Moment = (if kind = Dream then InTheNight else draft.Moment)
                  What = what
                  Ready = None
                  Told = None })

    let results = drafts.Nights |> List.truncate maxNights |> List.map made
    let written = world.Nights.Values |> Seq.sumBy _.Length

    match results |> List.choose Result.toOption with
    | [] ->
        Error(
            results
            |> List.choose (function
                | Error problem -> Some problem
                | Ok _ -> None)
        )
    | kept -> Ok(kept |> List.mapi (fun index night -> night (NightKey $"n{written + index + 1}")))

/// The events of the act in play: an act that ends takes the untold ones with it.
let private inPlay (world: World) =
    current world
    |> Option.bind (fun (arc, act) -> world.Nights.TryFind act.Number |> Option.map (fun nights -> arc, act, nights))

/// The events the last of `pages` made ready.
let ready (pages: Page list) (world: World) : Event list =
    match inPlay world, List.tryLast pages with
    | Some(arc, _, nights), Some last ->
        nights
        |> List.filter (fun night -> night.Ready.IsNone && holds pages world arc night.After)
        |> List.map (fun night -> NightReady(night.Key, last.Number))
    | _ -> []

/// The minutes until something happens in the dark (20:00 to 05:00), about the middle of the sleep; None when the
/// party sleeps by day. A party that sits up first (`Rest.waitUp`) is not asleep before that.
let private untilDark (world: World) =
    [ 4; 3; 5; 2; 6; 1; 7 ]
    |> List.map (fun hours -> Rest.waitUp world + hours * 60)
    |> List.tryFind (fun slept ->
        let hour = (World.minutes world.Clock + slept) % 1440 / 60
        hour >= 20 || hour < 5)

/// Whoever comes can, by the arc as it is now (`people`): alive, able, no enemy, and not in the party unless that is what
/// the event waited for. Someone not in the world yet can too.
let private canCome (world: World) (arc: Arc) (act: Act) (night: NightEvent) =
    match night.Kind with
    | Dream
    | Sign -> true
    | Comes key ->
        match people world arc act |> List.tryFind (fun entry -> entry.Key = key) with
        | None -> false
        | Some entry ->
            match StoryArc.entityOf entry |> Option.orElse (StoryArc.namesake world entry) with
            | Some(Character id) ->
                world.Characters.TryFind id
                |> Option.exists (fun someone ->
                    Sheet.canAct someone
                    && not (World.isBound world someone)
                    && someone.Attitude <> Hostile
                    // No more than anybody else do they pass a way that is shut (#567).
                    && (World.shutBetween world someone.Location world.PartyLocation).IsNone
                    && List.contains id world.Party = (night.After = Joined key)
                    && not (World.isAway world someone))
            | Some _ -> false
            | None -> true

/// Something else has the party's attention, so nothing comes in the night.
let private isBusy (world: World) =
    world.Combat.IsSome
    || World.isAbroad world
    || (World.servedSide world).IsSome
    || world.Party
       |> List.exists (fun id -> world.Characters.TryFind id |> Option.exists (fun hero -> hero.Life = Down))
    || world.Notebook.Danger |> Option.exists (_.Stage.IsOver >> not)
    || world.Notebook.Pending |> List.exists _.IsComplication
    || StoryArc.nextTurn world |> Option.exists _.Turn
    || world.Moment |> Option.exists (StoryArc.isAtMoment world)

/// The event a long rest that starts now tells, and the minutes until it when it comes in the night. None on most
/// nights: none is ready, the last rest told one, or something else has the party's attention (a fight, a danger on its
/// way, somebody dying, a job, an event about to be told or being told here), or the act is in another land than the party (#365).
let due (world: World) : (NightEvent * int option) option =
    match inPlay world with
    | Some(arc, act, nights) when not (isBusy world) && World.nightLeft world = 0 ->
        // Of any act: the last night's may have been the act before's.
        if
            world.Nights.Values
            |> Seq.collect id
            |> Seq.exists (fun night -> night.Told.IsSome && night.Told = world.LastLongRest)
        then
            None
        else
            nights
            |> List.filter (fun night -> night.Ready.IsSome && night.Told.IsNone && canCome world arc act night)
            |> List.sortBy _.Ready
            |> List.tryPick (fun night ->
                match night.Moment with
                | OnWaking -> Some(night, None)
                | InTheNight -> untilDark world |> Option.map (fun slept -> night, Some slept))
    | _ -> None

/// Whoever comes, brought to the party, or made there if no page has had them yet.
let private arrival (world: World) (night: NightEvent) : Event list =
    match world.Arc, night.Kind with
    | Some arc, Comes key ->
        match StoryArc.tryCast key arc with
        | None -> []
        | Some entry ->
            match StoryArc.entityOf entry |> Option.orElse (StoryArc.namesake world entry) with
            | Some(Character id) ->
                [ if world.Characters[id].Location <> world.PartyLocation then
                      CharacterMoved(id, world.PartyLocation)

                  if world.Characters[id].Tags.Contains "hidden" then
                      TagRemoved(Character id, "hidden") ]
            | Some _ -> []
            | None -> CastMade.made 17UL world [ entry ]
    | _ -> []

/// A rest, with the event it tells if one is due. The recovery is whole and comes first (`Rest.restFor`). Whoever the event
/// makes comes right after `NightTold` in the log: that marks them as the arc's (`PlayersView`).
let restRaided (raiders: Raid.Raiders) (rng: Rng) (world: World) (kind: RestKind) : Event list =
    match kind, due world with
    | LongRest, Some(night, slept) ->
        let sleep = slept |> Option.defaultValue (Rest.sleepOf world)
        let events = Rest.restFor sleep rng world LongRest

        events @ NightTold(night.Key, Rest.restedAt world) :: arrival (Evolve.fold world events) night
    | LongRest, None when not (isBusy world) && World.nightLeft world = 0 ->
        // Only a sleep in the dark is broken so, and never as they lie down.
        match untilDark world with
        | None -> Rest.rest rng world kind
        | Some slept ->
            match raiders rng world with
            | [] -> Rest.rest rng world kind
            | foes -> Raid.broken rng world slept foes
    | _ -> Rest.rest rng world kind

/// `restRaided` on a night when nobody comes upon the camp.
let rest (rng: Rng) (world: World) (kind: RestKind) = restRaided Raid.nobody rng world kind

/// The event told among these events, a page's own.
let told (world: World) (events: Event list) : NightEvent option =
    events
    |> List.tryPick (fun event ->
        match event with
        | NightTold(key, _) -> world.Nights.Values |> Seq.collect id |> Seq.tryFind (fun night -> night.Key = key)
        | _ -> None)

/// Whoever an event of these brought goes with the party, when the answer then takes the party to another place on the same
/// page: "we go back to the inn and sleep". The dice come first, so they were brought to where the party stood. `before`: the
/// world after the dice; `after`: the one after the answer.
let follow (before: World) (events: Event list) (after: World) : Event list =
    if after.PartyLocation = before.PartyLocation then
        []
    else
        events
        |> List.skipWhile (_.IsNightTold >> not)
        |> List.choose (function
            | CharacterMoved(id, _) -> Some id
            | CharacterCreated someone -> Some someone.Id
            | _ -> None)
        |> List.filter (fun id ->
            let someone = after.Characters[id]

            someone.Location = before.PartyLocation
            && Sheet.canAct someone
            && not (List.contains id after.Party))
        |> List.map (fun id -> CharacterMoved(id, after.PartyLocation))

/// The first five letters of each word of four or more that is not a stop word: "scraping" and "scrape" are one.
let private stems (text: string) =
    Pacing.words text
    |> Seq.filter (fun word -> word.Length >= 4 && not (Pacing.stopWords.Contains word))
    |> Seq.map (fun word -> word[..4])
    |> Set.ofSeq

/// How much of the event's own words the page's first paragraph has (0 to 1), where the party still makes camp and falls
/// asleep, and how much the rest of the page has (#437, spikes/night-437/count.fsx). A page of one paragraph is all rest.
let shares (night: NightEvent) (narration: string) =
    let words = stems night.What

    let share text = if words.IsEmpty then 1.0 else float (Set.intersect words (stems text)).Count / float words.Count

    match narration.Split("\n\n", 2) with
    | [| camp; rest |] when rest.Trim() <> "" -> share camp, share rest
    | _ -> 0.0, share narration

/// The page left the event out: hardly a word of it after the camp, and not told at once either. Of 43 pages that told
/// theirs the lowest has 0.28 after the camp; the one that did not has 0.07. No camp has more than 0.36.
let leftOut (night: NightEvent) (narration: string) =
    let camp, rest = shares night narration
    rest < 0.2 && camp < 0.5

/// The event that the last of `pages` should have told and left out is ready again, for a later rest. Once: an event is
/// tried twice at most. Not a visitor: they stand at the camp whatever the page said, so the next page may play them, and
/// they would come a second time. A companion who speaks is no visitor.
let missed (pages: Page list) (world: World) : Event list =
    let tries (night: NightEvent) =
        pages
        |> List.filter (fun page -> told world page.Events |> Option.exists (fun one -> one.Key = night.Key))
        |> List.length

    let visits (night: NightEvent) =
        match night.Kind, night.After with
        | Comes who, Joined companion -> who <> companion
        | Comes _, _ -> true
        | _ -> false

    match List.tryLast pages with
    | None -> []
    | Some last ->
        told world last.Events
        |> Option.filter (fun night -> leftOut night last.Narration && tries night = 1 && not (visits night))
        |> Option.map (fun night -> NightReady(night.Key, last.Number))
        |> Option.toList

/// Whoever an earlier night brought from elsewhere and left where the party slept goes home once the party has gone on, so
/// that a visit never moves what the story keeps with them. Not one who joined, or whom the story has moved since.
let home (pages: Page list) (world: World) : Event list =
    let afters = Pacing.worldsOf pages
    let befores = Evolve.empty :: afters |> List.truncate pages.Length

    let movesLater (number: int) (id: CharacterId) =
        pages
        |> List.filter (fun page -> page.Number > number)
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | CharacterMoved(moved, _) -> moved = id
            | _ -> false)

    List.zip3 pages befores afters
    |> List.choose (fun (page, before, after) ->
        let asleep = Evolve.fold before (page.Events |> List.takeWhile (_.IsNightTold >> not))

        // Whom the event itself brought: somebody else may walk away on the same page.
        match told asleep page.Events |> Option.map (arrival asleep) with
        | Some(CharacterMoved(id, camp) :: _) ->
            let someone = world.Characters[id]

            // Where the party went to bed on that page, if they came there with it (`follow`).
            let camp = if after.Characters[id].Location = after.PartyLocation then after.PartyLocation else camp

            if
                world.PartyLocation <> camp
                && someone.Location = camp
                && Sheet.canAct someone
                && not (List.contains id world.Party)
                && not (movesLater page.Number id)
            then
                Some(CharacterMoved(id, asleep.Characters[id].Location))
            else
                None
        | _ -> None)
