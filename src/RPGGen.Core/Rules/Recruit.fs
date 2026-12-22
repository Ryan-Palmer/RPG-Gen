/// Asking someone to join the party (#224, docs/design/companions.md section 11): how willing they are, read from the
/// odds of their own answer, and the roll code sets for it.
module RPGGen.Core.Recruit

type Tier =
    | Eager
    | Persuadable
    | Unwilling

/// The answer words, each one token to Gemma (Llm.parseOdds), in the order the question offers them first.
let words = [ "READY"; "OPEN"; "BOUND" ]

let orders = [ words; List.rev words ]

/// A tier must hold this share in both orders.
let private threshold = 0.8

/// Unclear or missing odds are the middle tier: doubt never brings anyone in free, nor shuts them out.
let tier (odds: Map<string, float> option list) =
    match Odds.verdict threshold words odds with
    | Some "READY" -> Eager
    | Some "BOUND" -> Unwilling
    | _ -> Persuadable

/// The check that wins them; None when they come without one. Someone hostile is never better than unwilling.
let roll (attitude: Attitude) (tier: Tier) : (Difficulty * Advantage) option =
    match attitude, tier with
    | Hostile, _
    | _, Unwilling -> Some(Hard, Disadvantage)
    | Friendly, Eager -> None
    | Indifferent, Eager -> Some(Easy, Normal)
    | Friendly, Persuadable -> Some(Medium, Advantage)
    | Indifferent, Persuadable -> Some(Medium, Normal)
