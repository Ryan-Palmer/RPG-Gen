/// The slip check (9 Dec, issue #4): the rules give no damage for a slip, stumble, bump or scrape, nor for a drop
/// under 10 feet (SRD Falling), but when the beat says the slipper is hurt the Resolver still asks a bludgeoning
/// Damage (3 of 24 slips in the blind falls set, `20261209-133427-falls-blind-dedupe`), whatever its prompt says (a
/// prompt line naming slips in the Damage rule did not help: DECISIONS, 9 Dec). A side question
/// (Prompts.slipQuestion: SLIP, STRUCK or FALL, from the player's words and the beat, two option orders) asks how the
/// character was hurt, and a confident SLIP drops the Damage. Spike: spikes/phase1/slip_odds.fsx.
module RPGGen.Core.Slips

open FsToolkit.ErrorHandling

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

/// Chosen on the dev cases before the blind set ran (spikes/phase1/slip_odds_dev.txt): 0.5-0.7 flat, 0.8 loses slips.
let threshold = 0.7

/// SLIP in every order, by at least the threshold (normalised over the three answers, which must hold at least half
/// the mass). Any missing odds keep the Damage.
let onlySlipped (odds: Map<string, float> option list) =
    let slipShare (found: Map<string, float>) =
        let get answer = found.TryFind answer |> Option.defaultValue 0.0
        let mass = answers |> List.sumBy get
        if mass < 0.5 then None else Some(get "SLIP" / mass)

    match odds |> List.map (Option.bind slipShare) |> List.sequenceOptionM with
    | Some(_ :: _ as shares) -> shares |> List.forall (fun share -> share >= threshold)
    | _ -> false
