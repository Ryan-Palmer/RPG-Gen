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

/// What is wrong with a set piece, for a party of this size, one line each.
let problems (partySize: int) (piece: SetPiece) : string list =
    let keys = piece.Parts |> List.map _.Key

    let holds (answer: string) (text: string) =
        let words = StoryArc.nameWords answer
        List.windowed (max 1 words.Length) (StoryArc.nameWords text) |> List.contains words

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
      for part in piece.Parts do
          let (PartKey key) = part.Key

          if part.Hint.Clues.Length < Notebook.cluesToEarn || part.Hint.Clues.Length > Notebook.maxClues then
              $"{key} has {part.Hint.Clues.Length} clues; it needs {Notebook.cluesToEarn} to {Notebook.maxClues}"

          match part.Answer with
          | Some answer when part.Hint.Lesson :: part.Hint.Clues |> List.exists (holds answer) ->
              $"{key}'s hint gives its answer away"
          | _ -> () ]

// ---------- Attempts ----------

/// One member's action at the set piece, after the dice. `CameOff`: it can meet a part (no roll was needed, or a roll went
/// its way). One that did not can still be a wrong try.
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

        // A page that opens the way raises nothing: the wrong try beside it no longer matters.
        let raised =
            not solved && verdicts |> List.exists (fun verdict -> verdict.Tried && verdict.Meets.IsEmpty)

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
