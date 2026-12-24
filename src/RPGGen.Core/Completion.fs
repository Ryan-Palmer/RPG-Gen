/// The quest check: the Resolver sometimes completes a quest on a clue, a growl or a promise. Before a CompleteQuest is
/// applied, a side question (QuestionPrompts.questQuestion: YES or NO, from the goal, the player's words and the beat, two
/// option orders) asks whether the goal is met; a confident NO keeps the quest open, with the Resolver's outcome kept as a
/// progress note.
module RPGGen.Core.Completion

/// The quest an op completes, with the Resolver's outcome.
let completes (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> Some(quest, outcome)
    | _ -> None

let private threshold = 0.8

/// NO in every order, by at least the threshold (normalised over YES and NO, which must hold at least half the
/// mass). Any missing odds let the completion stand.
let notMet (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

/// The completion turned into a progress note: the quest stays open.
let keepOpen (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> UpdateQuest(quest, outcome)
    | other -> other
