/// The time of a walk over a way that code has measured (#587): the Resolver writes a quarter of an hour for six miles, or four
/// hours.
module RPGGen.Core.TimeTold

open System.Text.RegularExpressions

/// The one measured way that the answer takes the party along. None for a way that nobody has measured, or a move there and back.
let private wayOf (world: World) (ops: Op list) =
    let moves =
        ops
        |> List.choose (function
            | MoveParty place -> Some place
            | _ -> None)

    match moves with
    | [ place ] -> world.Ways |> List.tryFind (fun way -> way.Joins world.PartyLocation place)
    | _ -> None

/// Words of more on the page than the walk: then a longer time stands as it is written.
let private andMore =
    Regex(
        @"\b(waits?|waiting|stays?|spends?|hours?|days?|until|till|night|evening|morning|noon|search\w*|looks? for|works?|on the way|stops?|stopping|then|camps?|rests?|hunts?|detour)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The page's time. `rested`: the party rested on the page. A walk over a measured way takes its march: the written time stands from
/// the SRD's fast pace up to its normal one, a shorter one is brought up to the normal pace, and a longer one down to it when
/// the words tell of nothing but the walk.
let pageTime (world: World) (input: string) (rested: bool) (ops: Op list) (time: TimePassed) =
    let written = Clock.secondsOf time

    let march =
        if rested || world.Combat.IsSome then
            None
        else
            wayOf world ops
            |> Option.bind (fun way ->
                let at pace = way.Miles * Srd.minutesPerMile pace way.Terrain
                let normal = at Pace.Normal

                if written < at Pace.Fast * 60 || (written > normal * 60 && not (andMore.IsMatch input)) then
                    Some normal
                else
                    None)

    match march with
    | Some minutes -> Clock.advanceTime world minutes
    | None -> Clock.pageTime world rested time
