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
/// now!" (#582). It stays open, with no question and no note, until the player does or says something about it. Left to the question: a line
/// that had anybody but the heroes act, an answer in which coin or a thing changes hands or is promised, and a job, which has its own check.
let withoutDeed (world: World) (actions: PlannedAction list) (ops: Op list) : Op list =
    let isDeed op =
        match op with
        | ChangeGold _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TransferItem _
        | CreateItem _ -> true
        | _ -> false

    let isRefused (action: PlannedAction) = action.Kind.IsImpossible && List.contains action.Actor world.Party

    if not actions.IsEmpty && actions |> List.forall isRefused && not (ops |> List.exists isDeed) then
        ops |> List.filter (completes >> Option.forall (fun (quest, _) -> World.isJob world quest))
    else
        ops

/// The completion turned into a progress note: the quest stays open.
let keepOpen (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> UpdateQuest(quest, outcome)
    | other -> other
