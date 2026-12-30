/// The time that the player's own words give an act (#587): "we sleep for four hours", "we walk on through the night". The
/// Resolver writes a quarter of an hour, and a short rest is an hour whatever was said.
module RPGGen.Core.TimeTold

open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private sleeping =
    @"(?:sleeps?|rests?|naps?|dozes?|camps?|lies? down|kips?|shut (?:our|their) eyes)"

/// Hours of rest: "sleep for four hours", "four hours of sleep", "four hours' rest".
let private restHours =
    Regex(
        $@"\b{sleeping}\b[^.;,!?]{{0,30}}?\b(?<count>{Text.number}) hours\b|\b(?<count>{Text.number}) hours['’]?(?: of)? {sleeping}\b",
        options
    )

/// An act that lasts until the morning.
let private untilMorning =
    Regex(
        @"\b((all|right|straight) through the night|through the (whole )?night|all night( long)?|the whole night|(until|till) (the )?(dawn|morning|sunrise|daybreak|first light|sun ?(comes up|rises)))\b",
        options
    )

/// Words that put it off, ask or only wish: nothing lasts so long then.
let private notNow =
    Regex(
        @"\?|\b(if|when|whether|before|says?|tells?|asks?|(not|never|don['’]t|doesn['’]t|won['’]t|can['’]t) (want|wait|stay|sit|stand|walk|keep|go|ride|march))\b",
        options
    )

/// The hours of a short rest that the words name, more than the one it always has and less than a night's eight.
let restHoursIn (input: string) =
    let found = restHours.Match input

    if found.Success then
        Text.numberOf found.Groups["count"].Value |> Option.filter (fun hours -> hours > 1 && hours < 8)
    else
        None

/// Minutes until 06:00, from the afternoon or the night; 0 in the day, when the words are about another night.
let private untilDawn (world: World) =
    let dawn, afternoon, day = 6 * 60, 15 * 60, 24 * 60
    let now = World.minutes world.Clock % day

    if now < dawn then dawn - now
    elif now >= afternoon then day + dawn - now
    else 0

let private hurrying =
    Regex(
        @"\b(hurr(y|ies|ying)|rush(es|ing)?|run(s|ning)?|race[sd]?|sprints?|gallops?|haste|hasten\w*|as fast as|quick(ly)?|fast|at speed|double time|forced march)\b",
        options
    )

/// The march over the one measured way that the answer takes the party along, at the SRD's normal pace or, in a hurry, its
/// fast one. None for a way that nobody has measured, or a move there and back.
let marchOf (world: World) (input: string) (ops: Op list) =
    let moves =
        ops
        |> List.choose (function
            | MoveParty place -> Some place
            | _ -> None)

    match moves with
    | [ place ] ->
        let pace = if hurrying.IsMatch input then Pace.Fast else Pace.Normal

        world.Ways
        |> List.tryFind (fun way -> way.Joins world.PartyLocation place)
        |> Option.map (fun way -> way.Miles * Srd.minutesPerMile pace way.Terrain)
    | _ -> None

/// Words of more on the page than the walk.
let private andMore =
    Regex(
        @"\b(waits?|waiting|stays?|spends?|hours?|days?|until|till|night|evening|morning|noon|search\w*|looks? for|works?|on the way|stops?|stopping|then|camps?|rests?|hunts?|detour)\b",
        options
    )

/// The page's time with what the words say of it. `rested`: what the party took on the page. A longer short rest adds the
/// hours over its first; a walk over a measured way takes its march, or more where the words tell of more; an act until the morning takes at least that
/// long, with no foe in the way and no fight.
let pageTime
    (world: World)
    (input: string)
    (rested: RestKind option)
    (isStopped: bool)
    (ops: Op list)
    (time: TimePassed)
    =
    let atLeast minutes = if Clock.secondsOf time < minutes * 60 then Some(Clock.advanceTime world minutes) else None

    let untilThen =
        if isStopped || not (untilMorning.IsMatch input) || notNow.IsMatch input then 0 else untilDawn world

    match rested with
    | Some ShortRest -> restHoursIn input |> Option.map (fun hours -> Clock.advanceTime world ((hours - 1) * 60))
    | Some LongRest -> None
    | None when world.Combat.IsSome -> None
    | None ->
        match marchOf world input ops with
        | Some march when untilThen = 0 && not (andMore.IsMatch input) -> Some(Clock.advanceTime world march)
        | march -> march |> Option.defaultValue 0 |> max untilThen |> atLeast
    |> Option.defaultWith (fun () -> Clock.pageTime world rested.IsSome time)
