/// The cause check (22 Dec, #281, docs/design/no-cause-conditions.md section 6): after a failed check the Resolver
/// often makes someone Poisoned or Frightened with nothing in its beat to cause it. A side question
/// (QuestionPrompts.causeQuestion, two option orders) asks what is the matter with them, and a confident answer other
/// than poison, or fear, drops the condition.
module RPGGen.Core.Causes

/// Who and which condition the check asks about.
let askedAbout (op: Op) =
    match op with
    | AddCondition(who, (Poisoned | Frightened as condition), _) -> Some(who, condition)
    | _ -> None

/// The answers for a condition, the real cause first. Each is one token for Gemma in lower case, as the question
/// writes them; the odds are read without case.
let answers (condition: Condition) =
    if condition = Poisoned then [ "POISON"; "COLD"; "HURT" ] else [ "FEAR"; "ALARM"; "ANGER" ]

/// As the other side questions; set before any run.
let threshold = 0.7

/// The answers other than the real cause hold at least the threshold together, in every order. Any missing odds, or too
/// little mass, keep the condition.
let noCause (condition: Condition) (odds: Map<string, float> option list) =
    let words = answers condition

    Odds.sharesInEveryOrder words odds
    |> Option.exists (List.forall (fun share -> words.Tail |> List.sumBy share >= threshold))
