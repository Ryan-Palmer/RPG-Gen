/// The quests that an answer ends.
module RPGGen.Core.Completion

/// The quest an op completes, with the Resolver's outcome.
let completes (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> Some(quest, outcome)
    | _ -> None
