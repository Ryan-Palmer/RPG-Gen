/// Set pieces in play (#254, docs/design/set-pieces.md). Pure and with no dice: the dice are rolled before, the model only
/// answers whether an action meets one part and whether it was a try, and code marks parts, holds teams to their rules,
/// raises the alarm and opens the way.
module RPGGen.Core.SetPieces

open RPGGen.Core.Puzzle

/// The most parts a set piece may have (`best` looks at every way to share them out).
let maxParts = 5

/// The fewest and most alarm steps. Three: the first wrong try brings a hint, so a party that only guesses still has two
/// pages with a clue on offer before the guards wake (design section 5).
let minAlarm = 3

let maxAlarm = 6

/// Turn pages in a row at the set piece with no part met that call for a hint.
let hintAfter = 2

/// Both questions' threshold: YES in every order by at least this (the notebook's).
let threshold = 0.8

let yes (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

// ---------- Reading a set piece ----------

/// The parts not yet met.
let unmet (piece: SetPiece) = piece.Parts |> List.filter _.Met.IsNone

/// The guards are awake: the alarm is full.
let woken (piece: SetPiece) = piece.Raised >= piece.Alarm.Length

/// Actions are still judged: the way is shut and the guards have not woken.
let playable (piece: SetPiece) = piece.Won.IsNone && not (woken piece)

let private teamParts (team: Team) =
    match team with
    | SamePage parts
    | DifferentMembers parts -> parts

/// The parts met by giving an answer. The question cannot judge them (docs/design/set-pieces.md section 11), so a set
/// piece with one is refused by `problems` and never faced in play (`StoryArc.facing`).
let answerParts (piece: SetPiece) = piece.Parts |> List.filter _.Answer.IsSome

/// What is wrong with a set piece, for a party of this size, one line each.
let problems (partySize: int) (piece: SetPiece) : string list =
    let keys = piece.Parts |> List.map _.Key

    [ if keys.IsEmpty || keys.Length > maxParts then
          $"it has {keys.Length} parts; it needs 1 to {maxParts}"
      if (List.distinct keys).Length < keys.Length then
          "two parts have one key"
      if piece.Alarm.Length < minAlarm || piece.Alarm.Length > maxAlarm then
          $"its alarm has {piece.Alarm.Length} steps; it needs {minAlarm} to {maxAlarm}"
      if piece.Guards.IsEmpty then
          "nobody guards it, so a full alarm would lead nowhere"
      for team in piece.Teams do
          let parts = teamParts team

          if (List.distinct parts).Length < 2 then
              "a team has fewer than two parts"

          if parts |> List.exists (fun key -> not (List.contains key keys)) then
              "a team names a part it does not have"

          if team.IsDifferentMembers && parts.Length > partySize then
              $"a team needs {parts.Length} members, and the party has {partySize}"

      // Two such teams over one part can lock: who met one part may be the only member left for another.
      let apart = piece.Teams |> List.filter _.IsDifferentMembers |> List.collect (teamParts >> List.distinct)

      if (List.distinct apart).Length < apart.Length then
          "a part is in two teams of different members"

      for part in piece.Parts do
          let (PartKey key) = part.Key

          if part.Hint.Clues.Length < Notebook.cluesToEarn || part.Hint.Clues.Length > Notebook.maxClues then
              $"{key} has {part.Hint.Clues.Length} clues; it needs {Notebook.cluesToEarn} to {Notebook.maxClues}"

      for part in answerParts piece do
          let (PartKey key) = part.Key
          $"{key} is met by giving an answer, which the question cannot judge" ]

// ---------- Attempts ----------

/// One member's action at the set piece, after the dice. `CameOff`: it can meet a part (no roll was needed, or a roll went
/// its way). One that did not does nothing at all: it is no wrong try (#275).
type Attempt =
    { Action: PlannedAction; CameOff: bool }

/// The page's attempts (`Mechanics.Outcome.Played`): the party's actions, without the refused ones and the rests.
let attempts (party: CharacterId list) (played: (PlannedAction * RollResult list) list) : Attempt list =
    played
    |> List.filter (fun (action, rolls) ->
        List.contains action.Actor party
        && not action.Kind.IsTakeRest
        && not (rolls |> List.exists _.IsRefused))
    |> List.map (fun (action, rolls) ->
        // Someone else's check in the actor's action is a save against it.
        let results =
            rolls
            |> List.choose (fun roll ->
                match roll with
                | Checked(who, _, _, _, success) -> Some(success = (who = action.Actor))
                | Contested(_, _, _, _, wins) -> Some wins
                | Attacked(_, _, _, _, _, hit, _, _) -> Some hit
                | _ -> None)

        { Action = action
          CameOff = results.IsEmpty || List.contains true results })

/// What the questions answered about one attempt.
type Verdict =
    {
        By: CharacterId
        Meets: PartKey list
        /// It tried to beat the obstacle. Asked only when it met nothing.
        Tried: bool
    }

// ---------- Settling a page ----------

/// What a page did to a set piece.
type Settled =
    {
        Met: (PartKey * CharacterId) list
        /// Parts met for a moment that did not hold: the team was not complete, or the member had met another of its parts.
        Slipped: PartKey list
        /// The page had a wrong try: one alarm step.
        Raised: bool
        /// Every part is met: the way opens.
        Solved: bool
        /// The alarm is full: the guards wake.
        Woke: bool
    }

/// Whether these new marks break a team's rule. With fewer party members `living` than a `DifferentMembers` team has
/// parts, that rule lapses, so a death never makes a set piece unsolvable.
let private breaks (living: int) (piece: SetPiece) (marks: (PartKey * CharacterId) list) (team: Team) =
    let within = marks |> List.filter (fun (key, _) -> List.contains key (teamParts team))

    match team with
    | SamePage parts ->
        let waiting = unmet piece |> List.filter (fun part -> List.contains part.Key parts)
        not within.IsEmpty && within.Length < waiting.Length
    | DifferentMembers parts when parts.Length > living -> false
    | DifferentMembers parts ->
        let earlier =
            piece.Parts
            |> List.filter (fun part -> List.contains part.Key parts)
            |> List.choose (fun part -> part.Met |> Option.map _.By)

        let members = within |> List.map snd

        (List.distinct members).Length < members.Length
        || members |> List.exists (fun who -> List.contains who earlier)

/// The most marks the page's answers allow under the teams' rules: every way to give each open part to one of the members
/// who met it, or to nobody. The first of equals, so the page's earlier actions come first.
let private best (living: int) (piece: SetPiece) (verdicts: Verdict list) =
    unmet piece
    |> List.map (fun part ->
        let members =
            verdicts
            |> List.filter (fun verdict -> List.contains part.Key verdict.Meets)
            |> List.map _.By
            |> List.distinct

        (members |> List.map (fun who -> [ part.Key, who ])) @ [ [] ])
    |> List.fold (fun ways choices -> List.allPairs ways choices |> List.map (fun (way, choice) -> way @ choice)) [ [] ]
    |> List.filter (fun marks -> not (piece.Teams |> List.exists (breaks living piece marks)))
    |> List.maxBy List.length

/// The page's result. `living`: the party members alive. Nothing changes once the way is open or the guards are awake.
let settle (living: int) (piece: SetPiece) (verdicts: Verdict list) : Settled =
    if not (playable piece) then
        { Met = []
          Slipped = []
          Raised = false
          Solved = false
          Woke = false }
    else
        let met = best living piece verdicts
        let waiting = unmet piece |> List.map _.Key |> List.except (List.map fst met)
        let solved = waiting.IsEmpty

        // A page on which any act meets a part raises nothing, whether or not the part holds: what is beside it may be help.
        let raised = verdicts |> List.forall _.Meets.IsEmpty && verdicts |> List.exists _.Tried

        { Met = met
          Slipped =
            waiting
            |> List.filter (fun key -> verdicts |> List.exists (fun verdict -> List.contains key verdict.Meets))
          Raised = raised
          Solved = solved
          Woke = raised && piece.Raised + 1 >= piece.Alarm.Length }

// ---------- Hints ----------

let private hintSecrets (piece: SetPiece) (notebook: DmNotebook) =
    let lessons = piece.Parts |> List.map _.Hint.Lesson
    notebook.Secrets |> List.filter (fun secret -> List.contains secret.Truth lessons)

/// The notebook with the next hint in it, its clues at `place`: the first unmet part's whose hint was not given yet. One
/// open hint at a time. The notebook's own rules then offer, find, rest and tell it.
let withHint (place: LocationId) (piece: SetPiece) (notebook: DmNotebook) : DmNotebook =
    let given = hintSecrets piece notebook

    let next =
        if given |> List.exists (Notebook.earned >> not) then
            None
        else
            unmet piece
            |> List.map _.Hint
            |> List.tryFind (fun hint -> not (given |> List.exists (fun secret -> secret.Truth = hint.Lesson)))

    match next with
    | None -> notebook
    | Some hint ->
        { notebook with
            Secrets =
                notebook.Secrets
                @ [ { Truth = hint.Lesson
                      Clues =
                        hint.Clues
                        |> List.map (fun clue ->
                            { Text = clue
                              Site = AtPlace place
                              FoundOn = None })
                      EarnedOn = None } ] }

// ---------- In the story ----------

/// The set piece the party faces (`StoryArc.facing`).
let here = StoryArc.facing

let private living (world: World) =
    world.Party
    |> List.filter (fun id -> World.tryCharacter id world |> Option.exists (fun who -> who.Life <> Dead))
    |> List.length

/// The guards as they are in the world.
let private guardsOf (world: World) (piece: SetPiece) : Character list =
    piece.Guards
    |> List.choose (fun key ->
        world.Arc
        |> Option.bind (StoryArc.tryCast key)
        |> Option.bind StoryArc.entityOf
        |> Option.bind (fun entity ->
            match entity with
            | Character id -> World.tryCharacter id world
            | _ -> None))

/// The guards who can wake: alive, not down, and there.
let present (world: World) (piece: SetPiece) =
    guardsOf world piece
    |> List.filter (fun guard -> guard.Life = Alive && guard.Location = world.PartyLocation)

/// The set piece's guards who still stand in its way. Before they wake, any that is not dead or down (a calm one too);
/// after it, those alive, hostile and there.
let standing (world: World) (piece: SetPiece) : Character list =
    guardsOf world piece
    |> List.filter (fun guard ->
        guard.Life = Alive
        && (not (woken piece) || (guard.Attitude = Hostile && guard.Location = world.PartyLocation)))

/// The events of a settled page, and the fight the guards start when they wake (for `Combat.ambush`, which takes only
/// hostile foes).
let events (world: World) (page: int) (beat: Beat) (piece: SetPiece) (settled: Settled) : Event list * Op list =
    let guards = if settled.Woke then present world piece |> List.map _.Id else []

    [ for part, who in settled.Met do
          yield PartMet(beat.Key, part, who, page)
      if settled.Raised then
          yield AlarmRaised(beat.Key, page)
      if settled.Solved then
          yield SetPieceWon(beat.Key, Solved, page)
      for guard in guards do
          yield AttitudeChanged(guard, Hostile) ],
    (if guards.IsEmpty then [] else [ StartFight(guards, false, List.last piece.Alarm) ])

/// `settle` for the set piece the party faces. The last alarm step waits while no guard is there to wake: with nobody to
/// fight, a full alarm would leave the way shut for ever or open it for nothing.
let play (world: World) (page: int) (verdicts: Verdict list) : (Settled * Event list * Op list) option =
    here world
    |> Option.map (fun (beat, piece) ->
        let settled =
            match settle (living world) piece verdicts with
            | settled when settled.Woke && (present world piece).IsEmpty ->
                { settled with
                    Raised = false
                    Woke = false }
            | settled -> settled

        let events, fight = events world page beat piece settled
        settled, events, fight)

/// The way opened by force: the party stands at the set piece, no fight runs and no guard stands. Asked after every
/// page, a fight's last one too. A set piece whose guards are not in the world yet is not open.
let forced (world: World) (page: int) : Event list =
    match here world with
    | Some(beat, piece) when
        (standing world piece).IsEmpty
        && piece.Guards
           |> List.forall (fun key -> world.Arc |> Option.bind (StoryArc.tryCast key) |> Option.exists _.Bound.IsSome)
        ->
        [ SetPieceWon(beat.Key, Forced, page) ]
    | _ -> []

/// The party is stuck at the set piece after the last of `pages`: the page raised the alarm, or it and the turn pages
/// before it, `hintAfter` in a row, were played there with no part met.
let stuck (pages: Page list) : bool =
    let turns =
        List.zip pages (Pacing.worldsOf pages)
        |> List.pairwise
        |> List.map (fun ((_, before), (page, _)) -> page, here before |> Option.map (fun (beat, _) -> beat.Key))
        |> List.filter (fun (page, _) -> page.Round.IsNone)

    match List.tryLast turns with
    | Some(last, Some key) ->
        let idle (page: Page, at: BeatKey option) = at = Some key && not (page.Events |> List.exists _.IsPartMet)

        last.Events |> List.exists _.IsAlarmRaised
        || (turns |> List.rev |> List.takeWhile idle |> List.length) >= hintAfter
    | _ -> false

/// The notebook after the last of `pages`, with the next hint in it when the party is stuck at a set piece still in play.
let hinted (pages: Page list) (notebook: DmNotebook) : DmNotebook =
    let world = Evolve.ofPages pages

    match here world with
    | Some(_, piece) when playable piece && stuck pages -> withHint world.PartyLocation piece notebook
    | _ -> notebook

// ---------- The writer's draft (section 12) ----------

/// The parts a drafted set piece has.
let draftParts = 2

/// The longest situation or note a draft may have; its other lines are the notebook's (`Notebook.maxLine`).
let maxText = 400

/// The beats an obstacle may stand at: waiting node beats with exactly one place among their needs, one that is not in the
/// world yet, so that the party meets it as they arrive. Another beat may need the place too: it happens in front of the shut way.
let sites (cast: CastEntry list) (beats: Beat list) : Beat list =
    beats
    |> List.filter (fun beat ->
        not beat.Turn
        && StoryArc.waiting beat
        && beat.SetPiece.IsNone
        && (match cast |> List.filter (fun entry -> entry.Kind = CastPlace && List.contains entry.Key beat.Needs) with
            | [ place ] -> place.Bound.IsNone
            | _ -> false))

/// The stat blocks a guard may have: those whose XP fits a moderate fight for this party. The strongest first.
let guardBlocks (world: World) = Encounter.fitting (Encounter.budget Moderate world) |> List.map _.Key

let private squash (text: string) =
    System.String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], System.StringSplitOptions.RemoveEmptyEntries))

/// The drafted obstacle as its beat's set piece, with the guards it adds to the cast. Every problem is a line, for the
/// retry.
let ofDraft
    (world: World)
    (page: int)
    (cast: CastEntry list)
    (beats: Beat list)
    (draft: ArcDraft.Obstacle)
    : Result<Beat list * CastEntry list, string list> =
    let words text = StoryArc.unkey world cast (squash text)
    let plain (text: string) = (words text).TrimEnd('.')

    let same (one: string) (other: string) =
        System.String.Equals(plain one, plain other, System.StringComparison.OrdinalIgnoreCase)

    let guards, castProblems =
        StoryArc.castOf
            "k"
            world
            page
            cast
            (draft.Guards
             |> List.map (fun guard ->
                 { Name = guard.Name
                   Kind = ArcDraft.Person
                   Role = guard.Who
                   Wants = ""
                   Safety = ArcDraft.Dangerous }))

    let parts =
        draft.Parts
        |> List.truncate draftParts
        |> List.mapi (fun index part ->
            { Key = PartKey $"p{index + 1}"
              // Read inside the question ("is this true: ...?").
              Effect = plain part.Open
              Note = words part.Note
              Answer = None
              Hint =
                { Lesson = words part.Lesson
                  Clues = part.Clues |> List.map words |> List.filter ((<>) "") |> List.truncate Notebook.maxClues }
              Met = None })

    let keys = parts |> List.map _.Key
    let members = living world

    let piece =
        { Situation = words draft.Situation
          Parts = parts
          Teams =
            [ if draft.Teamwork.IsAtOnce && keys.Length > 1 then
                  SamePage keys

                  if members >= keys.Length then
                      DifferentMembers keys ]
          Alarm = draft.Alarm |> List.map words |> List.filter ((<>) "") |> List.truncate maxAlarm
          Raised = 0
          Guards = guards |> List.map _.Key
          GuardBlock = draft.GuardBlock
          Won = None }

    let line what limit (text: string) =
        [ if text = "" then
              $"{what} is empty"
          if text.Length > limit then
              $"{what} is longer than {limit} characters" ]

    let strength =
        Srd.tryStatBlock draft.GuardBlock |> Option.map (fun block -> block.Xp * draft.Guards.Length)

    let found =
        [ yield! castProblems
          if not (sites cast beats |> List.exists (fun beat -> StoryArc.beatKey beat.Key = draft.Beat)) then
              $"no obstacle can stand at {draft.Beat}"
          if parts.Length < draftParts then
              $"it has {parts.Length} parts; it needs {draftParts}"
          for guard in draft.Guards do
              if
                  not (
                      guards |> List.exists (fun entry -> entry.Bound.IsNone && StoryArc.sameName entry.Name guard.Name)
                  )
              then
                  $"'{guard.Name}' is already in the story: this guard is somebody new, with another name"
          for index, part in List.indexed draft.Parts do
              if same part.Now part.Open then
                  $"p{index + 1} is the same while the way is shut and once it is open"
          if (parts |> List.distinctBy _.Effect.ToLowerInvariant()).Length < parts.Length then
              "both parts say the same thing: they need two different things"
          match strength with
          | None -> $"there is no stat block {draft.GuardBlock}"
          | Some xp when xp > Encounter.budget Moderate world ->
              $"{draft.Guards.Length} guards made as {draft.GuardBlock} are too strong for this party: use one, or a weaker stat block"
          | Some _ -> ()
          yield! line "the situation" maxText piece.Situation
          for step in piece.Alarm do
              yield! line "an alarm step" Notebook.maxLine step
          for part in parts do
              let (PartKey key) = part.Key
              yield! line $"{key}'s effect" Notebook.maxLine part.Effect
              yield! line $"{key}'s note" maxText part.Note
              yield! line $"{key}'s lesson" Notebook.maxLine part.Hint.Lesson

              for clue in part.Hint.Clues do
                  yield! line $"{key}'s clue" Notebook.maxLine clue
          yield! problems members piece ]

    match found with
    | [] ->
        Ok(
            beats
            |> List.map (fun beat ->
                if StoryArc.beatKey beat.Key = draft.Beat then { beat with SetPiece = Some piece } else beat),
            guards
        )
    | _ -> Error found
