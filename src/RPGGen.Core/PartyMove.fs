/// Party movement as focused questions (#182, docs/design/party-move.md). When an answer shows a move of the party that
/// does not land (a MoveParty to where it already stands, a place made and not entered), two yes/no questions ask whether
/// the whole party has left its place: is any member still there (QuestionPrompts.stillHereQuestion), and, when none is,
/// have they gone or only planned to (QuestionPrompts.goneQuestion; #188). Only when they have gone, and only when the
/// answer made places, another asks where it is now (QuestionPrompts.whereQuestion): one of those places (ONE, TWO, THREE)
/// or NEW. Code then makes the move. Moves that land are the Resolver's own and are never asked about.
module RPGGen.Core.PartyMove

/// The answer words. No two in one question share a two-letter prefix (Llm.parseOdds counts a token of two letters or
/// more for every answer it starts).
let yes = "YES"

let no = "NO"

/// The first question's words: is any member still at the party's place? NO (every member is away) is the move.
let stillWords = [ yes; no ]

let gone = "GONE"
let planned = "PLANNED"

/// The second question's words, asked when every member is away: have they gone, or only planned, arranged or tried?
let goneWords = [ gone; planned ]
let somewhereNew = "NEW"
let placeWords = [ "ONE"; "TWO"; "THREE" ]

/// What the questions offer: the party's place, and the places the answer made and did not enter (each with its
/// answer word and name, at most three).
type Question =
    { Here: LocationId
      Created: (string * string) list }

    /// The second question's words: the places made, then NEW. Asked only when there is a place made.
    member question.WhereWords = (question.Created |> List.map fst) @ [ somewhereNew ]

/// A new place for NEW, from its own small call (Settle.newPlace). Code adds the connection and the entering.
type Sketch =
    { Name: string
      Description: string
      Visual: string
      WayThere: string
      WayBack: string }

let private isMemberMove (world: World) (op: Op) =
    match op with
    | MoveCharacter(who, _) ->
        // Not a companion's own move (#224): that one is theirs alone (Mechanics.shapeMoves).
        world.Characters.TryFind who
        |> Option.exists (fun character -> character.Kind <> NonPlayer && character.Joined.IsNone)
    | _ -> false

/// None when nothing is asked: in a fight; when the answer already moves the party (after Mechanics.shapeMoves, a
/// MoveParty or an entering CreateLocation is left); or when it shows no move (no MoveParty that shapeMoves drops and
/// no CreateLocation that is not entered and is joined to here or to nothing).
let question (world: World) (ops: Op list) =
    let shaped, dropped, _ = Mechanics.shapeMoves world ops

    let lands =
        shaped
        |> List.exists (function
            | MoveParty _ -> true
            | CreateLocation location -> location.PartyEntersNow
            | _ -> false)

    let droppedMove = dropped |> List.exists (fun drop -> drop.Op.IsMoveParty)

    // Only a place joined to here (or to nothing, which code joins to here) is offered: entering one joined elsewhere
    // could fail Decide's route check, and a code-made move must never cause a repair.
    let joinedHere (location: NewLocation) =
        match location.ConnectTo with
        | None -> true
        | Some(Place text) ->
            let text = text.Trim().ToLowerInvariant()
            text = "here" || text = Id.location world.PartyLocation

    let created =
        ops
        |> List.choose (function
            | CreateLocation location when not location.PartyEntersNow && joinedHere location -> Some location.Name
            | _ -> None)
        |> List.truncate placeWords.Length

    if world.Combat.IsSome || lands || (not droppedMove && created.IsEmpty) then
        None
    else
        Some
            { Here = world.PartyLocation
              Created = List.zip (List.truncate created.Length placeWords) created }

type Choice =
    | Stay
    | GoNew
    /// Enter the place the answer made with this name (its CreateLocation, the first with that name).
    | Enter of name: string

/// The least share of YES the first question needs, as the mean over the option orders of YES's share of the two
/// words (0.7, as the slip and object checks). The mean, not every order: Gemma's order flips would turn into STAY.
let private threshold = 0.7

/// Each word's mean share over the orders (`Odds.sharesInEveryOrder`); None when any order has no odds or too little
/// mass.
let private meanShares (words: string list) (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder words odds
    |> Option.map (fun orders ->
        words
        |> List.map (fun word -> word, orders |> List.averageBy (fun order -> order word))
        |> Map.ofList)

/// The first question: is every member away from the party's place? NO's mean share at least the threshold.
let allAway (odds: Map<string, float> option list) =
    meanShares stillWords odds |> Option.exists (fun mean -> mean[no] >= threshold)

/// The second question: have they gone (not only planned)? GONE's mean share at least the threshold.
let private hasGone (odds: Map<string, float> option list) =
    meanShares goneWords odds |> Option.exists (fun mean -> mean[gone] >= threshold)

/// Has the whole party left its place: every member away, and gone. `goneOdds` is empty when the second question was
/// not asked.
let left (stillOdds: Map<string, float> option list) (goneOdds: Map<string, float> option list) =
    allAway stillOdds && hasGone goneOdds

/// The second question's answer: the word with the highest mean share (None as above).
let where (question: Question) (odds: Map<string, float> option list) =
    meanShares question.WhereWords odds
    |> Option.map (fun mean ->
        let word = question.WhereWords |> List.maxBy (fun word -> mean[word])

        if word = somewhereNew then
            GoNew
        else
            question.Created
            |> List.tryFind (fun (answer, _) -> answer = word)
            |> Option.map (snd >> Enter)
            |> Option.defaultValue GoNew)

/// The choice: Stay unless the party has left; then NEW when the answer made no place, else the second answer (Stay
/// when it is unclear).
let choose (question: Question) (hasLeft: bool) (whereOdds: Map<string, float> option list) =
    if not hasLeft then Stay
    elif question.Created.IsEmpty then GoNew
    else where question whereOdds |> Option.defaultValue Stay

/// A check that getting somewhere asks for: to climb, to swim, to keep one's feet, to bear it, to find the way. One to look, to
/// know, to talk or to go unseen may be lost by somebody who gets there all the same.
let private isOnTheWay (check: CheckKind) =
    match check with
    | SkillCheck skill -> List.contains skill [ Athletics; Acrobatics; Survival ]
    | AbilityCheck ability
    | SavingThrow ability -> List.contains ability [ Strength; Dexterity; Constitution ]

/// What the map's button for a place near by comes to (#435).
type Press =
    /// They go: the Resolver is told so, and code makes the move if the answer does not.
    | Goes of toward: LocationId
    /// These members are down or held, and the others do not leave them: the Resolver is told so.
    | Kept of toward: LocationId * by: Character list

/// The plan of a press for a place near by: the heroes roll for nothing, since its words say nothing but the going, and nobody
/// rolls to walk a known way. Unless something stands against it: a foe here who can attack, a danger in play, or captors.
let withoutRolls (pages: Page list) (world: World) (toward: LocationId) (actions: PlannedAction list) =
    let isOpposed =
        not (Road.enemiesAt world world.PartyLocation).IsEmpty
        || not (Road.captors pages).IsEmpty
        || (Dangers.live pages world).IsSome

    if isOpposed || not (Road.isNear pages world toward) then
        actions
    else
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Check _
            | Contest _ ->
                { action with
                    Kind = NoRoll "on the way to a place near by" }
            | _ -> action)

/// Where a press for a place near by leaves them. None: as any words would, when foes hold them prisoner, a danger strikes on
/// this page, or a hero lost a roll of the body, which the way asked for (`isOnTheWay`). `now`: after the dice.
let press (pages: Page list) (now: World) (rolls: RollResult list) (toward: LocationId) =
    let isStuck (member': Character) = member'.Life <> Dead && (not (Sheet.canAct member') || Sheet.held member')

    let isLost =
        function
        | Checked(who, check, _, _, isWon) -> not isWon && isOnTheWay check && List.contains who now.Party
        | Contested(who, _, _, _, isWon) -> not isWon && List.contains who now.Party
        | _ -> false

    let stuck = now.Party |> List.choose now.Characters.TryFind |> List.filter isStuck

    if
        not (Road.isNear pages now toward)
        || not (Road.captors pages).IsEmpty
        || Dangers.strikes pages now rolls
    then
        None
    elif not stuck.IsEmpty then
        Some(Kept(toward, stuck))
    elif List.exists isLost rolls then
        None
    else
        Some(Goes toward)

/// What keeps the party, in words.
let why (stuck: Character list) =
    stuck
    |> List.map (fun member' ->
        if Sheet.canAct member' then $"{member'.Name} is held fast" else $"{member'.Name} cannot walk")
    |> String.concat " and "

let private enters (op: Op) =
    match op with
    | CreateLocation place -> place.PartyEntersNow
    | _ -> false

/// The answer's ops with no move of the party: a place that they entered is only made.
let stay (world: World) (ops: Op list) =
    ops
    |> List.choose (function
        | CreateLocation place -> Some(CreateLocation { place with PartyEntersNow = false })
        | op when op.IsMoveParty || isMemberMove world op -> None
        | op -> Some op)

/// The answer's ops with that move made; None when they end there already, or a fight begins. The answer's other moves go,
/// so that the way there is the one that leads from here and the rules never refuse it.
let goTo (world: World) (toward: LocationId) (ops: Op list) =
    let isMove (op: Op) = op.IsMoveParty || isMemberMove world op || enters op
    let shaped, _, _ = Mechanics.shapeMoves world ops
    let last = shaped |> List.tryFindBack (fun (op: Op) -> op.IsMoveParty || enters op)

    if last = Some(MoveParty toward) || ops |> List.exists _.IsStartFight then
        None
    else
        let first = ops |> List.tryFindIndex isMove |> Option.defaultValue ops.Length

        let here, there = List.splitAt first ops
        Some(here @ [ MoveParty toward ] @ stay world there)

// ---------- Where the page ends (#552, docs/design/walk-stays.md) ----------

/// The two answers of `EndsAt` that are no place: still going (or not all of them there), and a place that is not offered.
let onTheWay = "on-the-way"

let elsewhere = "elsewhere"

/// The places near by where this page may end, as the players know them. None, and then it is not asked: in a fight, with
/// captors, or when a danger strikes on this page. `now`: after the dice.
let endings (pages: Page list) (now: World) (rolls: RollResult list) : LocationId list =
    if now.Combat.IsSome || not (Road.captors pages).IsEmpty || Dangers.strikes pages now rolls then
        []
    else
        (PlayersView.world pages now).Locations.Keys
        |> Seq.filter (fun place -> place <> now.PartyLocation && Road.isNear pages now place)
        |> List.ofSeq

/// The words that `EndsAt` chooses from: where they stand first, as the safe one. None when nowhere is near.
let endWords (world: World) (ends: LocationId list) =
    if ends.IsEmpty then
        []
    else
        (world.PartyLocation :: ends |> List.map Id.location) @ [ onTheWay; elsewhere ]

/// Where the answer's ops take the party, if they do: the last move that lands, or a new place (None inside).
let private landing (world: World) (ops: Op list) =
    let shaped, _, _ = Mechanics.shapeMoves world ops

    shaped
    |> List.tryFindBack (fun op -> op.IsMoveParty || enters op)
    |> Option.map (function
        | MoveParty toward -> Some toward
        | _ -> None)

/// What the answer says of where the page ends, beside what its ops do.
type Ended =
    /// Its ops say the same, or nothing that code can act on.
    | AsWritten
    /// The party is told into this place, and no op takes it there.
    | Reached of LocationId
    /// An op takes the party to another place than the answer says. The op stands.
    | Apart

/// Do these words name the place: by its whole name in any case, or by one of its own words as the name writes it? Not by who
/// stands there: the answer took a gang that the state has at the market for the party being there.
let private isNamedIn (words: string) (name: string) =
    let whole = name.ToLowerInvariant()
    let bare = if whole.StartsWith "the " then whole.Substring 4 else whole
    Cues.hasWord bare (words.ToLowerInvariant()) || PlayersView.named name words

/// `ends`: what was offered; `input`: the player's words. The ops go first: only a missing move is made. Not when a fight begins, nor when a living hero
/// has no act on the page, since then one goes alone; and only to a place that the words or the beat name.
let ended (world: World) (ends: LocationId list) (actions: PlannedAction list) (input: string) (answer: Resolution) =
    let isIdle (hero: Character) =
        hero.Life <> Dead && not (actions |> List.exists (fun action -> action.Actor = hero.Id))

    match answer.EndsAt, landing world answer.Ops with
    | Some(EndPlace said), landing when List.contains said (endWords world ends) ->
        let place = ends |> List.tryFind (fun place -> Id.location place = said)

        match landing with
        | Some toward when said <> elsewhere && toward <> place -> Apart
        | Some _ -> AsWritten
        | None when answer.Ops |> List.exists _.IsStartFight || World.heroes world |> List.exists isIdle -> AsWritten
        | None ->
            place
            |> Option.filter (fun place -> World.placeName world place |> isNamedIn $"{input}\n{answer.Beat}")
            |> Option.map Reached
            |> Option.defaultValue AsWritten
    | _ -> AsWritten

/// The answer's ops with the party there from the start: what the page tells, it tells of that place. After an op that needs
/// somebody who stands here, which the rules would refuse from there.
let reach (world: World) (toward: LocationId) (ops: Op list) =
    let isHere (who: CharacterId) =
        world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)

    let needsHere =
        function
        | PromiseReward(who, _, _, _)
        | JoinParty(who, _) -> isHere who
        | PayPromise(id, _, _, _) ->
            world.Promises |> List.exists (fun promise -> promise.Id = id && isHere promise.From)
        | _ -> false

    let first = ops |> List.tryFindIndexBack needsHere |> Option.map ((+) 1) |> Option.defaultValue 0
    let here, there = List.splitAt first ops
    here @ MoveParty toward :: there

/// The answer of a page on which `who` stops the party (#334): nobody goes anywhere, and when the answer took them to a known
/// place, the page is told that they do not get there.
let stoppedBy (who: string) (world: World) (answer: Resolution) : Resolution =
    let kept =
        landing world answer.Ops
        |> Option.flatten
        |> Option.map (fun toward -> $" They do not get to {World.placeName world toward}: {who} stops them.")
        |> Option.defaultValue ""

    { answer with
        Ops = JobVisit.stopped world answer.Ops
        Beat = answer.Beat + kept
        Summary = answer.Summary + kept }

/// The sketch as a CreateLocation that enters, joined to the party's place; None when Decide would refuse it (a
/// blank name or visual, or a name that gives no id), so a code-made place never causes a repair.
let newPlace (sketch: Sketch) =
    if sketch.Name.Trim() = "" || sketch.Visual.Trim() = "" || Slug.ofName sketch.Name = "" then
        None
    else
        Some(
            CreateLocation
                { Name = sketch.Name.Trim()
                  Description = sketch.Description
                  Visual = sketch.Visual
                  ConnectTo = Some(Place "here")
                  WayThere = sketch.WayThere
                  WayBack = sketch.WayBack
                  PartyEntersNow = true }
        )

/// The answer's ops with the move made: None when nothing changes (Stay, or a new place that cannot be made). The
/// answer's MoveParty and party members' MoveCharacter ops go (when the question was asked, every one of them was a
/// move to where the party stood, which shapeMoves drops anyway). Enter: that CreateLocation enters, joined to "here"
/// if it was joined to nothing. GoNew: the new place goes where the first MoveParty stood, so ops before it happen
/// where the party was and ops after it where it arrives (at the end if there was none).
let rewrite (world: World) (ops: Op list) (choice: Choice) (made: Op option) =
    let isMove (op: Op) = op.IsMoveParty || isMemberMove world op

    match choice, made with
    | Stay, _
    | GoNew, None -> None
    | Enter name, _ ->
        let entered =
            ops
            |> List.filter (isMove >> not)
            |> List.mapFold
                (fun pending op ->
                    match op with
                    | CreateLocation location when pending && location.Name = name && not location.PartyEntersNow ->
                        CreateLocation
                            { location with
                                PartyEntersNow = true
                                ConnectTo = location.ConnectTo |> Option.orElse (Some(Place "here")) },
                        false
                    | other -> other, pending)
                true

        match entered with
        | changed, false -> Some changed
        | _, true -> None
    | GoNew, Some place ->
        let anchor = ops |> List.tryFindIndex _.IsMoveParty

        let before, after =
            match anchor with
            | Some index -> List.splitAt index ops
            | None -> ops, []

        Some((before |> List.filter (isMove >> not)) @ [ place ] @ (after |> List.filter (isMove >> not)))
