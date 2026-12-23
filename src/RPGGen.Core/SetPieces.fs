/// Set pieces (#254, docs/design/set-pieces.md): an obstacle whose conditions have parts, opened by teamwork and ingenuity.
/// The types, what counts as an attempt, and how the questions' odds are read. Only the eval uses them: no beat holds a
/// set piece, and the play code is on the branch claude/set-pieces-254-play (design section 9).
module RPGGen.Core.SetPieces

/// Given by code or the author ("lamp"), never by the model.
type PartKey = PartKey of string

type Meeting = { By: CharacterId; Page: int }

/// What a stuck party can find: the clues, and the lesson they add up to. Neither ever holds the solution.
type Hint = { Lesson: string; Clues: string list }

type Part =
    {
        Key: PartKey
        /// The state of the world that meets the part, never a method: "the left knight is not watching the door".
        Effect: string
        /// For the judge only: how the thing works and what it reacts to.
        Note: string
        /// The right answer, for a part met by giving one (a riddle, a password). The question cannot judge one, so play
        /// must refuse it (design section 11).
        Answer: string option
        Hint: Hint
        Met: Meeting option
    }

type Team =
    /// All met on one page, or none of them holds.
    | SamePage of parts: PartKey list
    /// No member meets two of them.
    | DifferentMembers of parts: PartKey list

type Way =
    /// Every part was met.
    | Solved
    /// No guard is left standing.
    | Forced

type SetPiece =
    {
        /// What the players can see.
        Situation: string
        Parts: Part list
        Teams: Team list
        /// What wrong tries bring on, one step a page; the last step is the guards waking.
        Alarm: string list
        /// Alarm steps so far.
        Raised: int
        /// Who fights once the alarm is full.
        Guards: CastKey list
        /// The page the way opened on, and how.
        Won: (int * Way) option
    }

/// Both questions' threshold: YES in every order by at least this (the notebook's).
let private threshold = 0.8

let yes (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// One member's action at the set piece, after the dice. `CameOff`: it can meet a part (no roll was needed, or a roll went
/// its way). One that did not can still be a wrong try.
type Attempt =
    { Action: PlannedAction; CameOff: bool }

/// The page's attempts (`Mechanics.Outcome.Played`): the party's actions, without the refused ones, the linked
/// steps that were not tried (#262) and the rests.
let attempts (party: CharacterId list) (played: (PlannedAction * RollResult list) list) : Attempt list =
    played
    |> List.filter (fun (action, rolls) ->
        List.contains action.Actor party
        && not action.Kind.IsTakeRest
        && not (rolls |> List.exists _.IsRefused)
        && (match rolls with
            | [ Chained _ ] -> false
            | _ -> true))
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
