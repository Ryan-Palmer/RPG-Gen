/// Set pieces in play (#254, docs/design/set-pieces.md). Pure and with no dice: the dice are rolled before, the model only
/// answers whether an action meets one part and whether it was a try, and code marks parts, holds teams to their rules,
/// raises the alarm and opens the way.
module RPGGen.Core.SetPieces

open FsToolkit.ErrorHandling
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

/// The threshold of the question whether a shape suits a place, tuned on its own set (section 13).
let fitThreshold = 0.8

let fits (odds: Map<string, float> option list) = Odds.allAtLeast fitThreshold [ "YES"; "NO" ] "YES" odds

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
/// its way). One that did not does nothing by itself: it is no wrong try, though another act may carry it (`carriable`).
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

/// The open parts a failed act may be carried in: the ones left of a `SamePage` team of which the page's good acts met
/// `met`.
let carriable (piece: SetPiece) (met: PartKey list) : PartKey list =
    let teams =
        piece.Teams
        |> List.filter _.IsSamePage
        |> List.map teamParts
        |> List.filter (List.exists (fun key -> List.contains key met))

    unmet piece
    |> List.map _.Key
    |> List.except met
    |> List.filter (fun key -> teams |> List.exists (List.contains key))

/// What the questions answered about one attempt.
type Verdict =
    {
        By: CharacterId
        /// The parts its act met. [] for an act whose roll failed.
        Meets: PartKey list
        /// The parts a failed act would have met had it come off: another member may carry it (the group check, section 13).
        Aims: PartKey list
        /// It tried to beat the obstacle. Asked only when it met nothing.
        Tried: bool
    }

/// The verdicts of a page's acts, in the page's order. `aimed`: the parts each act meets, or would have met had it come off;
/// `tried`: whether it was a try. A member's last act aimed at a part decides it: who climbs to the bell and then misses it
/// has not rung it.
let verdicts (asked: (Attempt * PartKey list * bool) list) : Verdict list =
    asked
    |> List.indexed
    |> List.map (fun (index, (attempt, aimed, tried)) ->
        let later =
            asked
            |> List.skip (index + 1)
            |> List.filter (fun (other, _, _) -> other.Action.Actor = attempt.Action.Actor)
            |> List.collect (fun (_, parts, _) -> parts)

        let parts = aimed |> List.except later

        { By = attempt.Action.Actor
          Meets = if attempt.CameOff then parts else []
          Aims = if attempt.CameOff then [] else parts
          Tried = tried })

// ---------- Settling a page ----------

/// What a page did to a set piece.
type Settled =
    {
        Met: (PartKey * CharacterId) list
        /// Those of `Met` whose own roll failed: the group check carried them.
        Carried: PartKey list
        /// Parts met for a moment that did not hold: the team was not complete, or the member had met another of its parts.
        Slipped: PartKey list
        /// The page had a wrong try: one alarm step.
        Raised: bool
        /// Every part is met: the way opens.
        Solved: bool
        /// The alarm is full: the guards wake.
        Woke: bool
    }

/// A part given to a member.
type private Mark =
    {
        Part: PartKey
        By: CharacterId
        /// The member's own act came off.
        CameOff: bool
    }

/// Whether these new marks break a team's rule. With fewer party members `living` than a `DifferentMembers` team has
/// parts, that rule lapses, so a death never makes a set piece unsolvable. `SamePage` is a group check (SRD): at least
/// half of its acts must have come off, and those carry the others.
let private breaks (living: int) (piece: SetPiece) (marks: Mark list) (team: Team) =
    let within = marks |> List.filter (fun mark -> List.contains mark.Part (teamParts team))

    match team with
    | SamePage parts ->
        let waiting = unmet piece |> List.filter (fun part -> List.contains part.Key parts)

        not within.IsEmpty
        && (within.Length < waiting.Length
            || 2 * (within |> List.filter _.CameOff |> List.length) < within.Length)
    | DifferentMembers parts when parts.Length > living -> false
    | DifferentMembers parts ->
        let earlier =
            piece.Parts
            |> List.filter (fun part -> List.contains part.Key parts)
            |> List.choose (fun part -> part.Met |> Option.map _.By)

        let members = within |> List.map _.By

        (List.distinct members).Length < members.Length
        || members |> List.exists (fun who -> List.contains who earlier)

/// The most marks the page's answers allow under the teams' rules: every way to give each open part to one of the members
/// who met it, to one whose failed act aimed at it (a part of a `SamePage` team only), or to nobody. The first of equals, so
/// an act that came off comes before a failed one, and the page's earlier actions come first.
let private best (living: int) (piece: SetPiece) (verdicts: Verdict list) =
    let together = piece.Teams |> List.filter _.IsSamePage |> List.collect teamParts

    unmet piece
    |> List.map (fun part ->
        let by cameOff (parts: Verdict -> PartKey list) =
            verdicts
            |> List.filter (fun verdict -> List.contains part.Key (parts verdict))
            |> List.map (fun verdict ->
                { Part = part.Key
                  By = verdict.By
                  CameOff = cameOff })
            |> List.distinct

        let carried = if List.contains part.Key together then by false _.Aims else []

        ((by true _.Meets @ carried) |> List.map List.singleton) @ [ [] ])
    |> List.fold (fun ways choices -> List.allPairs ways choices |> List.map (fun (way, choice) -> way @ choice)) [ [] ]
    |> List.filter (fun marks -> not (piece.Teams |> List.exists (breaks living piece marks)))
    |> List.maxBy List.length

/// The page's result. `living`: the party members alive. Nothing changes once the way is open or the guards are awake.
let settle (living: int) (piece: SetPiece) (verdicts: Verdict list) : Settled =
    if not (playable piece) then
        { Met = []
          Carried = []
          Slipped = []
          Raised = false
          Solved = false
          Woke = false }
    else
        let marks = best living piece verdicts
        let waiting = unmet piece |> List.map _.Key |> List.except (marks |> List.map _.Part)
        let solved = waiting.IsEmpty

        // A page on which any act meets a part raises nothing, whether or not the part holds: what is beside it may be help.
        let raised = verdicts |> List.forall _.Meets.IsEmpty && verdicts |> List.exists _.Tried

        { Met = marks |> List.map (fun mark -> mark.Part, mark.By)
          Carried = marks |> List.filter (_.CameOff >> not) |> List.map _.Part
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

// ---------- The story's set piece, from a hand-made shape (section 13) ----------

/// The shapes the model may choose from: those this party can solve and no earlier set piece of the story, or of the books
/// before it, used. When every one is used, the one used longest ago.
let shapesFor (world: World) : Shapes.Shape list =
    let here =
        world.Arc
        |> Option.map (_.Beats >> List.choose (_.SetPiece >> Option.bind _.Shape))
        |> Option.defaultValue []

    let used = world.Shapes @ here

    let able =
        Shapes.all
        |> List.filter (fun shape ->
            (problems (living world) (Shapes.dress shape shape.Usual (CastKey "guard") "guard")).IsEmpty)

    match able |> List.filter (fun shape -> not (List.contains shape.Key used)) with
    | [] -> able |> List.sortBy (fun shape -> used |> List.findIndexBack ((=) shape.Key)) |> List.truncate 1
    | fresh -> fresh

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

/// A guard's stat block: the strongest of its kind whose XP fits a moderate fight for this party.
let blockFor (world: World) (kind: Shapes.GuardKind) : string option =
    let blocks =
        match kind with
        | Shapes.GuardKind.Living -> [ "scout"; "guard" ]
        | Shapes.GuardKind.Dead -> [ "skeleton" ]
        | Shapes.GuardKind.Beast -> [ "brown-bear"; "wolf"; "giant-rat" ]

    let fitting = Encounter.fitting (Encounter.budget Moderate world) |> List.map _.Key
    blocks |> List.tryFind (fun block -> List.contains block fitting)

/// A shape that suits the place of a beat (`SetPiecePrompts.fitQuestion`).
type Fit = { Beat: Beat; Shape: Shapes.Shape }

let choiceKey (fit: Fit) = $"{StoryArc.beatKey fit.Beat.Key} {fit.Shape.Key}"

/// The most words, and the most letters in all, a gap's noun may have.
let maxNoun = 3

let maxNounLength = 30

/// A noun for a gap: small letters, no article. None when it is not one.
let private noun (text: string) =
    let words =
        text.ToLowerInvariant().Split([| ' '; '\t'; '\r'; '\n' |], System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.toList

    let bare =
        match words with
        | ("a" | "an" | "the") :: rest -> rest
        | words -> words

    let letters =
        bare
        |> List.forall (Seq.forall (fun letter -> System.Char.IsLetter letter || letter = '-' || letter = '\''))

    let joined = String.concat " " bare

    if bare.IsEmpty || bare.Length > maxNoun || joined.Length > maxNounLength || not letters then
        None
    else
        Some joined

/// The writer's choice among `fits` as its beat's set piece, with the guard it adds to the cast. Every problem is a line, for the retry.
let ofDraft
    (world: World)
    (page: int)
    (cast: CastEntry list)
    (beats: Beat list)
    (fits: Fit list)
    (draft: ArcDraft.Obstacle)
    : Result<Beat list * CastEntry list, string list> =
    let named gap text =
        noun text
        |> Result.requireSome
            $"{gap} '{text}' is not a plain noun of one to {maxNoun} words and at most {maxNounLength} letters, with letters only"

    validation {
        let! fit =
            fits
            |> List.tryFind (fun fit -> choiceKey fit = draft.Choice)
            |> Result.requireSome $"there is no choice '{draft.Choice}'"

        and! setting = named "Setting" draft.Setting
        and! feature = named "Feature" draft.Feature

        let shape = fit.Shape
        let nouns = shape.Guards |> List.map _.Noun |> String.concat ", "

        let! guard =
            shape.Guards
            |> List.tryFind (fun guard -> guard.Noun = draft.Guard)
            |> Result.requireSome $"the Guard of {shape.Key} is one of: {nouns}"

        let! block = blockFor world guard.Kind |> Result.requireSome $"no {guard.Noun} fits this party"

        let nouns: Shapes.Nouns =
            { Setting = setting
              Feature = feature
              Guard = guard.Noun }

        do!
            (List.distinct [ setting; feature; guard.Noun ]).Length = 3
            |> Result.requireTrue "Setting, Feature and Guard are three different nouns"

        let name, look = Shapes.guardOf shape nouns

        let entries, problems =
            StoryArc.castOf
                "k"
                world
                page
                cast
                [ { Name = name
                    Kind = ArcDraft.Person
                    Pronouns = Some guard.Pronouns
                    Role = look
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub } ]

        do! problems |> Result.requireEmpty (String.concat "; " problems)

        let! entry =
            entries
            |> List.tryFind (fun entry -> entry.Bound.IsNone)
            |> Result.requireSome $"'{name}' is already in the story: this guard is somebody new"

        let piece = Shapes.dress shape nouns entry.Key block

        return
            beats
            |> List.map (fun beat -> if beat.Key = fit.Beat.Key then { beat with SetPiece = Some piece } else beat),
            [ entry ]
    }
