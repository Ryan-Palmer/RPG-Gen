/// The quest check (9 Dec): the Resolver sometimes completes a quest on a clue, a growl or a promise (the smoke story:
/// "find out what has been stealing Old Tam's fish" completed with the thief never seen). Before a CompleteQuest is
/// applied, a side question (Prompts.questQuestion: YES or NO, from the goal, the player's words and the beat, two
/// option orders) asks whether the goal is met; a confident NO keeps the quest open, with the Resolver's outcome
/// kept as a progress note. Spike: spikes/phase1/quest_odds.fsx (blind cases: premature 17/18 kept open, real 0/18).
module RPGGen.Core.Completion

open FsToolkit.ErrorHandling

/// The quest an op completes, with the Resolver's outcome.
let completes (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> Some(quest, outcome)
    | _ -> None

let threshold = 0.8

/// NO in every order, by at least the threshold (normalised over YES and NO, which must hold at least half the
/// mass). Any missing odds let the completion stand.
let notMet (odds: Map<string, float> option list) =
    let noShare (answers: Map<string, float>) =
        let get answer = answers.TryFind answer |> Option.defaultValue 0.0
        let mass = get "YES" + get "NO"
        if mass < 0.5 then None else Some(get "NO" / mass)

    match odds |> List.map (Option.bind noShare) |> List.sequenceOptionM with
    | Some(_ :: _ as shares) -> shares |> List.forall (fun share -> share >= threshold)
    | _ -> false

/// The completion turned into a progress note: the quest stays open.
let keepOpen (op: Op) =
    match op with
    | CompleteQuest(quest, outcome) -> UpdateQuest(quest, outcome)
    | other -> other
