/// What the party believes an act asks of them, which may be wrong (#337, docs/design/belief.md). Code rolls how good the
/// first belief is and turns it when an event has shown them better. The truth is always read from the act's turning point
/// as it stands, never stored, since the reviser may change it.
module RPGGen.Core.Beliefs

open System
open System.Text.RegularExpressions

/// The longest goal: one line of the journal.
let maxGoal = 120

// ---------- Reading ----------

/// What the party believes of the act in play.
let current (world: World) : Belief option =
    world.Arc
    |> Option.bind StoryArc.current
    |> Option.bind (fun act -> world.Beliefs |> List.tryFindBack (fun belief -> belief.Act = act.Number))

let private planOf (world: World) (act: int) = world.BeliefPlans |> List.tryFindBack (fun plan -> plan.Act = act)

/// The goal in code's own words: true whatever the turning point is.
let plainGoal = "find out what this is about"

/// What the party believes of the act in play, the latest first, then what they believed before.
let ofAct (world: World) : Belief list =
    match world.Arc |> Option.bind StoryArc.current with
    | Some act -> world.Beliefs |> List.filter (fun belief -> belief.Act = act.Number) |> List.rev
    | None -> []

let private nameOf (world: World) (key: CastKey) = world.Arc |> Option.bind (StoryArc.tryCast key) |> Option.map _.Name

/// A goal and a place as the journal says them.
let private sentence (world: World) (goal: string) (place: CastKey option) =
    let where =
        match place |> Option.bind (nameOf world) with
        | Some name -> $"at {name}"
        | None -> "somewhere we have not been"

    $"We think we must {goal}, {where}."

/// The belief as the journal says it, and who told them.
let words (world: World) (belief: Belief) : string * string =
    let told =
        match belief.From with
        | SaidBy key -> nameOf world key |> Option.map (fun name -> $"{name} told us.")
        | SeenAt key -> nameOf world key |> Option.map (fun name -> $"We saw it at {name}.")
        | OwnReckoning -> None

    sentence world belief.Goal belief.Place, told |> Option.defaultValue "We worked it out."

/// The words were written for this turning point, at this place.
let private holds (arc: Arc) (turn: Beat) (plan: BeliefPlan) =
    plan.Turn = turn.What && plan.Place = (StoryArc.placeOf arc turn |> Option.map _.Key)

/// The belief for a storyteller, who is not told whether it is right: what they must do and where, and who told them.
let forTelling (world: World) (belief: Belief) : string * string option =
    let where =
        match belief.Place |> Option.bind (nameOf world) with
        | Some name -> $"at {name}"
        | None -> "somewhere they have not been"

    let teller =
        match belief.From with
        | SaidBy key -> nameOf world key
        | SeenAt _
        | OwnReckoning -> None

    $"{belief.Goal}, {where}", teller

/// The belief that still stands: the act's turning point is not told, so the party goes by what they believe.
let standing (world: World) : Belief option =
    current world
    |> Option.filter (fun belief ->
        world.Arc
        |> Option.bind (StoryArc.turnOf belief.Act)
        |> Option.forall (fun turn -> turn.Opened.IsNone && turn.Reached.IsNone))

/// What the party would believe if they knew better: the goal and place of the act's turning point as it stands. None while
/// the act has none.
let private truth (world: World) (act: int) : (string * CastKey option) option =
    world.Arc
    |> Option.bind (fun arc ->
        StoryArc.turnOf act arc
        |> Option.map (fun turn ->
            let goal =
                planOf world act
                |> Option.filter (holds arc turn)
                |> Option.map _.Truth
                |> Option.defaultValue plainGoal

            goal, StoryArc.placeOf arc turn |> Option.map _.Key))

/// The truth of an act in the journal's words, for the DM only: what the party would believe if they knew better.
let truthWords (world: World) (act: int) : string option =
    truth world act |> Option.map (fun (goal, place) -> sentence world goal place)

/// Two places of the cast are one: the same entry, or two bound to one place of the world.
let private samePlace (world: World) (one: CastKey option) (other: CastKey option) =
    let entity key = world.Arc |> Option.bind (StoryArc.tryCast key) |> Option.bind StoryArc.entityOf

    one = other
    || match Option.bind entity one, Option.bind entity other with
       | Some one, Some other -> one = other
       | _ -> false

/// The believed place, not in the world yet: it is made or picked as the turning point's is (StoryArc.unsited).
let unsited (world: World) : CastEntry list =
    match current world, world.Arc with
    | Some belief, Some arc ->
        belief.Place
        |> Option.bind (fun key -> StoryArc.tryCast key arc)
        |> Option.filter _.Bound.IsNone
        |> Option.toList
    | _ -> []

// ---------- The roll ----------

/// How good the party's first belief of an act is. `before`: the act before's. Act 1 is never mistaken, nor two acts
/// running, nor an act whose turning point has no place of its own.
let roll (seed: uint64) (act: int) (before: Soundness option) (placed: bool) : Soundness =
    match (Rng.forKey seed act "belief").Next 100 with
    | face when face <= 50 -> Sound
    | face when face <= 85 -> HalfRight
    | _ when act = 1 || before = Some Mistaken || not placed -> Sound
    | _ -> Mistaken

/// The roll for act `number` of this story, its dice from the words the book opens with: they never change.
let rollFor (world: World) (number: int) : Soundness =
    let seed = world.Arc |> Option.map (_.Opening.Situation >> Rng.hashText) |> Option.defaultValue 0UL

    let placed =
        world.Arc
        |> Option.bind (fun arc -> StoryArc.turnOf number arc |> Option.bind (StoryArc.placeOf arc))
        |> Option.isSome

    roll seed number (planOf world (number - 1) |> Option.map _.Soundness) placed

// ---------- The draft ----------

/// Who can have told the party something: the people of the cast they have been with, or who are there as the book opens.
let tellers (world: World) (pages: Page list) (arc: Arc) : CastEntry list =
    let met = StoryArc.met pages |> List.map fst |> Set.ofList

    arc.Cast
    |> List.filter (fun entry ->
        StoryArc.canAct entry.Kind
        && (List.contains entry.Key arc.Opening.Present
            || StoryArc.present world entry
            || StoryArc.entityOf entry |> Option.exists met.Contains))

/// The cast whose names the party does not know: not in the world yet, or the arc's own and named on no page.
let strangers (world: World) (pages: Page list) (arc: Arc) (cast: CastEntry list) =
    let unrevealed = PlayersView.unrevealed pages "" world

    cast
    |> List.filter (fun entry ->
        not (List.contains entry.Key arc.Opening.Present)
        && not (StoryArc.askedFor world entry)
        && StoryArc.entityOf entry |> Option.forall unrevealed.Contains)

/// Whether `text` names the entry in full, but for a "The" before it.
let private fullyNames (entry: CastEntry) (text: string) =
    let bare = Regex.Replace(entry.Name, @"^the\s+", "", RegexOptions.IgnoreCase)
    Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" bare, RegexOptions.IgnoreCase)

/// A goal as it is kept: it follows "We think we must".
let private goalOf (text: string) =
    Regex
        .Replace(
            Notebook.tidy text,
            @"^(we (think|believe) )?(we |they |the party )?(must |to )",
            "",
            RegexOptions.IgnoreCase
        )
        .TrimEnd('.')

/// The first belief of act `number` from the model's draft, for what code rolled. Each problem is a line, for the retry.
let ofDraft
    (world: World)
    (pages: Page list)
    (page: int)
    (number: int)
    (arc: Arc)
    (soundness: Soundness)
    (draft: ArcDraft.Belief)
    : Result<BeliefPlan * Belief * CastEntry list, string list> =
    match StoryArc.turnOf number arc with
    | None -> Error [ $"act {number} has no turning point" ]
    | Some turn ->
        let turnPlace = StoryArc.placeOf arc turn

        let added, castProblems =
            if soundness = Mistaken then
                StoryArc.castOf "k" world page arc.Cast (draft.Cast |> List.filter _.Kind.IsPlace |> List.truncate 1)
            else
                [], []

        let cast = arc.Cast @ added

        let entryOf (name: string) =
            StoryArc.keyOfName cast (Notebook.tidy name)
            |> Option.bind (fun key -> cast |> List.tryFind (fun entry -> entry.Key = key))

        let truth = goalOf draft.Truth
        let goal = if soundness = Sound then truth else goalOf draft.Goal
        let believed = if soundness = Mistaken then entryOf draft.Place else turnPlace
        let lead = Notebook.tidy draft.Lead

        let from =
            entryOf draft.ToldBy
            |> Option.filter (fun entry -> tellers world pages arc |> List.contains entry)
            |> Option.map (_.Key >> SaidBy)
            |> Option.defaultValue OwnReckoning

        let secret =
            strangers world pages arc cast
            |> List.filter (fun entry -> Some entry.Key <> (believed |> Option.map _.Key))

        let visited = pages |> Seq.collect _.Events |> Evolve.visited

        let waitsAt (entry: CastEntry) =
            world.Happenings
            |> List.exists (fun happening ->
                happening.Told.IsNone
                && (let (OnArrival place) = happening.When
                    place = entry.Key))

        let placeProblems =
            match believed with
            | _ when soundness <> Mistaken -> []
            | None -> [ $"the mistaken place '{draft.Place}' is not in the cast" ]
            | Some entry when not entry.Kind.IsCastPlace -> [ $"{entry.Name} is not a place" ]
            | Some entry when samePlace world (Some entry.Key) (turnPlace |> Option.map _.Key) ->
                [ $"{entry.Name} is the true place; the mistaken one is another" ]
            | Some entry when
                StoryArc.entityOf entry
                |> Option.exists (fun entity ->
                    entity = Location world.PartyLocation
                    || visited |> Set.exists (fun place -> entity = Location place))
                ->
                [ $"the party has been to {entry.Name}; use a place they have not" ]
            | Some entry when waitsAt entry -> [ $"something else waits at {entry.Name}; use another place" ]
            | Some _ -> []

        let leadProblems =
            match soundness, turnPlace with
            | Mistaken, Some place ->
                [ yield! StoryArc.lineProblems "the lead" StoryArc.maxWhat draft.Lead
                  if not (fullyNames place lead) then
                      yield $"the lead does not name {place.Name}, so nobody learns of it"
                  for entry in cast do
                      if StoryArc.canAct entry.Kind && PlayersView.named entry.Name lead then
                          yield $"the lead needs {entry.Name}; write it with nobody of the cast" ]
            | Mistaken, None -> [ "the turning point has no place of its own" ]
            | _ -> []

        // Once a lead is told, the journal gives the true goal before the turning point is met.
        let secrets =
            match soundness with
            | HalfRight -> [ "the goal", goal ]
            | Sound
            | Mistaken -> [ "the goal", goal; "the true goal", truth ]

        let problems =
            castProblems
            @ StoryArc.lineProblems "the true goal" maxGoal truth
            @ StoryArc.lineProblems "the goal" maxGoal goal
            @ (if soundness <> Sound && StoryArc.sameName goal truth then
                   [ "the goal as the party understands it is the true goal; it must differ" ]
               else
                   [])
            @ placeProblems
            @ leadProblems
            @ [ for what, text in secrets do
                    for entry in secret do
                        // The lead has told them of the true place.
                        let told = what = "the true goal" && Some entry.Key = (turnPlace |> Option.map _.Key)

                        if not told && PlayersView.named entry.Name text then
                            $"{what} names {entry.Name}, whom the party does not know" ]

        match problems with
        | [] ->
            Ok(
                { Act = number
                  Soundness = soundness
                  Turn = turn.What
                  Place = turnPlace |> Option.map _.Key
                  Truth = truth
                  Lead = if soundness = Mistaken then Some lead else None },
                { Act = number
                  Goal = goal
                  Place = believed |> Option.map _.Key
                  From = from
                  Since = page },
                added
            )
        | _ -> Error(List.distinct problems)

/// The first belief when no draft could be used: true, and in code's own words.
let plain (page: int) (number: int) (arc: Arc) : (BeliefPlan * Belief) option =
    StoryArc.turnOf number arc
    |> Option.map (fun turn ->
        let place = StoryArc.placeOf arc turn |> Option.map _.Key

        { Act = number
          Soundness = Sound
          Turn = turn.What
          Place = place
          Truth = plainGoal
          Lead = None },
        { Act = number
          Goal = plainGoal
          Place = place
          From = OwnReckoning
          Since = page })

// ---------- After a page: the lead, and the belief turned ----------

/// The turning point has been told, or the story told it by itself.
let private met (turn: Beat) = turn.Opened.IsSome || turn.Reached.IsSome

let private leadsOf (world: World) (act: int) =
    world.Happenings |> List.filter (fun happening -> happening.Of = LeadOf act)

/// The lead told since the party came to believe what they do now: it is told once, and the page after it turns the belief.
let private toldLead (world: World) (belief: Belief) =
    leadsOf world belief.Act
    |> List.tryFind (fun lead -> lead.Told |> Option.exists (fun page -> page >= belief.Since))

/// The rule that leaves no belief a dead end: when the party comes where they think they must go and the act's turning point
/// is not there, something there shows them where it is. In the plan's words while they hold, else in code's.
let leadDue (pages: Page list) (world: World) : Happening option =
    match world.Arc, current world with
    | Some arc, Some belief when arc.Closed.IsNone && world.Serving.IsNone && (toldLead world belief).IsNone ->
        match StoryArc.turnOf belief.Act arc with
        | Some turn when not (met turn) && (StoryArc.arrival pages world).IsNone ->
            let place = StoryArc.placeOf arc turn
            let believed = belief.Place |> Option.bind (fun key -> StoryArc.tryCast key arc)

            if
                samePlace world belief.Place (place |> Option.map _.Key)
                || not (StoryArc.cameTo pages world belief.Since believed)
            then
                None
            else
                let toward =
                    place
                    |> Option.map (fun place -> $"at {place.Name}")
                    |> Option.defaultValue "somewhere they have not been"

                let drafted = planOf world belief.Act |> Option.filter (holds arc turn) |> Option.bind _.Lead

                // The drafted words are of the place in the first belief.
                let first = world.Beliefs |> List.find (fun held -> held.Act = belief.Act)

                let what =
                    match drafted with
                    | Some words when first.Place = belief.Place -> words
                    | _ -> $"Something here shows plainly that what the party seeks is not here, but {toward}."

                let place =
                    believed
                    |> Option.map _.Key
                    |> Option.orElseWith (fun () ->
                        // They believed in no place, and came to a new one: the lead is told where they are.
                        arc.Cast
                        |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(Location world.PartyLocation))
                        |> Option.map _.Key)
                    |> Option.defaultValue arc.Opening.Place

                Some
                    { Key = HappeningKey $"h{belief.Act}-lead{1 + (leadsOf world belief.Act).Length}"
                      Of = LeadOf belief.Act
                      When = OnArrival place
                      What = what
                      Needs = []
                      Told = None }
        | _ -> None
    | _ -> None

/// The events of a lead told after page `page`: the next page shows it.
let tell (page: int) (lead: Happening) : Event list = [ HappeningsDrafted([ lead ], []); HappeningTold(lead.Key, page) ]

/// The cast a first belief stands on: kept, though no beat uses it.
let castOf (event: Event) : CastKey list =
    match event with
    | BeliefFormed(_, first, _) ->
        [ yield! Option.toList first.Place
          match first.From with
          | SaidBy key
          | SeenAt key -> key
          | OwnReckoning -> () ]
    | _ -> []

/// The belief turned to the truth, once turn page `page` has told the lead or the turning point. The page comes first and
/// the journal follows. `world`: with the page's own beat reached, before the act ends.
let turned (world: World) (page: int) : Event list =
    match world.Arc, current world with
    | Some arc, Some belief ->
        match StoryArc.turnOf belief.Act arc, truth world belief.Act with
        | Some turn, Some(goal, place) ->
            let shown = turn.Reached.IsSome || turn.Opened |> Option.exists (fun opened -> opened < page)
            let lead = toldLead world belief |> Option.filter (_.Told >> Option.exists (fun told -> told < page))

            let seenAt =
                match lead with
                | _ when shown -> place
                | Some lead ->
                    let (OnArrival there) = lead.When
                    Some there
                | None -> None

            // A lead turns it even to what they believed already (the reviser put the turning point back): each lead is good for
            // one turn, so the next change needs a new one.
            if lead.IsSome || shown && (belief.Goal, belief.Place) <> (goal, place) then
                [ BeliefTurned
                      { Act = belief.Act
                        Goal = goal
                        Place = place
                        From = seenAt |> Option.map SeenAt |> Option.defaultValue OwnReckoning
                        Since = page } ]
            else
                []
        | _ -> []
    | _ -> []
