/// Asking someone to join the party (#224, docs/design/companions.md section 11): how willing they are, read from the
/// odds of their own answer, and the roll code sets for it.
module RPGGen.Core.Recruit

type Tier =
    | Eager
    | Persuadable
    | Unwilling

/// The answers of the person asked, each in both orders: whether something holds them where they are, and whether
/// something draws them to go.
type Odds =
    { Held: Map<string, float> option list
      Drawn: Map<string, float> option list }

let words = [ "YES"; "NO" ]

/// An answer must hold this share in both orders.
let private threshold = 0.8

/// Held or drawn, not both. Both, neither, and any doubt or missing odds are the middle tier: doubt never brings anyone in
/// free, nor shuts them out.
let tier (odds: Odds) =
    let verdict = Odds.verdict threshold words

    match verdict odds.Held, verdict odds.Drawn with
    | Some "NO", Some "YES" -> Eager
    | Some "YES", Some "NO" -> Unwilling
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
