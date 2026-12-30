/// The time of a walk over a way that code has measured (#587): the Resolver writes a quarter of an hour for six miles.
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

/// Something may carry them: then the time stands as it is written.
let private carried =
    Regex(
        @"\b(horse\w*|pon(y|ies)|mules?|mounts?|mounted|rid(e|es|ing)|rode|gallop\w*|carts?|wagons?|coach\w*|carriages?|sleds?|boats?|ferr(y|ies)|barges?|ships?|sail\w*|row(s|ing)?|fl(y|ies|ying)|teleport\w*|portals?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The page's time. `rested`: the party rested on the page. A walk over a measured way takes its march: a time shorter than the
/// SRD's fast pace is brought up to the normal one. A longer time stands: more may happen on the way.
let pageTime (world: World) (input: string) (rested: bool) (ops: Op list) (time: TimePassed) =
    let march =
        if rested || world.Combat.IsSome || carried.IsMatch input then
            None
        else
            wayOf world ops
            |> Option.map (fun way pace -> way.Miles * Srd.minutesPerMile pace way.Terrain)
            |> Option.filter (fun at -> Clock.secondsOf time < at Pace.Fast * 60)
            |> Option.map (fun at -> at Pace.Normal)

    match march with
    | Some minutes -> Clock.advanceTime world minutes
    | None -> Clock.pageTime world rested time
