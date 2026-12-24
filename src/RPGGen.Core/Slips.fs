/// The slip check (#4): the rules give no damage for a slip, stumble, bump or scrape, nor for a drop under 10 feet (SRD
/// Falling), but when the beat says the slipper is hurt the Resolver still asks a bludgeoning Damage. A side question
/// (QuestionPrompts.slipQuestion: SLIP, STRUCK or FALL, from the player's words and the beat, two option orders) asks how
/// the character was hurt, and a confident SLIP drops the Damage.
module RPGGen.Core.Slips

/// For each op, the character the check asks about: bludgeoning Damage on someone no damaging Fall covers on the
/// page (those are dropped by Mechanics.fallDamage anyway). Fire, cold, poison and the rest are never asked about.
let askedAbout (ops: Op list) =
    let covered =
        ops
        |> List.choose (function
            | Fall(who, feet, _) when (Srd.fallDamage feet).IsSome -> Some who
            | _ -> None)
        |> Set.ofList

    fun (op: Op) ->
        match op with
        | Damage(who, _, _, Bludgeoning) when not (covered.Contains who) -> Some who
        | _ -> None

let answers = [ "SLIP"; "STRUCK"; "FALL" ]

let private threshold = 0.7

/// SLIP in every order, by at least the threshold (normalised over the three answers, which must hold at least half
/// the mass). Any missing odds keep the Damage.
let onlySlipped (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "SLIP" odds
