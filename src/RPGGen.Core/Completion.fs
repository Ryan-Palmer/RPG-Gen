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

/// A line of nothing but acts that cannot be done, a boast or a wish about the sheet among them, ends no quest: "She must be level two by
/// now!" (#582). It stays open, with no question and no note, until the player does or says something about it. An answer in which somebody
/// also pays is left to the question, and so is a line that had anybody but the heroes act: only that part of it is refused.
let withoutDeed (world: World) (actions: PlannedAction list) (ops: Op list) : Op list =
    let isPay op =
        match op with
        | ChangeGold(_, gold) -> gold > 0
        | PayPromise _
        | KeepPromise _ -> true
        | _ -> false

    let isRefused (action: PlannedAction) = action.Kind.IsImpossible && List.contains action.Actor world.Party

    if not actions.IsEmpty && actions |> List.forall isRefused && not (ops |> List.exists isPay) then
        ops |> List.filter (completes >> Option.isNone)
    else
        ops

/// The completion turned into a progress note: the quest stays open.
let keepOpen (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> UpdateQuest(quest, outcome)
    | other -> other
