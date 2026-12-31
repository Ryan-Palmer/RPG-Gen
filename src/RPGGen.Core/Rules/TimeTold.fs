/// The time of a walk over a way that code has measured (#587): the Resolver writes a quarter of an hour for six miles.
module RPGGen.Core.TimeTold

open System.Text.RegularExpressions

/// Going back: a going verb with "back", or "back to" a place. Not "looks back", "the back door", "her back to the wall" or "walks back a
/// step".
let private goingBack =
    Regex(
        @"\b(go(es|ing)?|went|head\w*|walk\w*|turn\w*|travel\w*|march\w*|hik\w*|trek\w*|trudg\w*|hurr\w*|run\w*|ran|ride|rides|riding|rode|com(e|es|ing)|came|start\w*|sets?|climb\w*|sneak\w*|make|makes)\s+((\w+ly|straight|right|off|out|home|all the way|(my|our|his|her|their) way)\s+)?back\b(?!\s+(a|one|two|three|some)\b)"
        + @"|(?<!\b(the|my|our|his|her|their|its|step\w*|look\w*|glanc\w*|star\w*|call\w*|shout\w*)\s)\bback\s+(to|towards?)\b(?!\s+back\b)"
        + @"|(?<!\b(look\w*|glanc\w*|star\w*|peer\w*|gaz\w*)\s)\bback\s+the\s+way\b"
        + @"|(?<!\bno\s)\b(road|way|path|trail|track|route|stairs?)\s+(\w+\s+)?back\b"
        + @"|\b(retrac\w*|backtrack\w*|doubl(e|es|ing)\s+back)\b"
        + @"|\breturn\w*\b(?!\s+(the|an?|his|her|their|my|our|its?|them)\b)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The line sets out for that place: it names it, or goes back. "Pip advances into the darkness" is a few steps, whatever place
/// the answer takes for what lies ahead.
let private isMeant (world: World) (input: string) (place: LocationId) =
    goingBack.IsMatch input
    || world.Locations.TryFind place
       |> Option.exists (fun goal ->
           // "Marta's" is short for Marta's Mill.
           Cues.namesSomeone (Text.straighten(goal.Name).Replace("'s", "")) (Id.location place) input)

/// The measured ways that the answer takes the party along: the one that joins the two places, else those of the shortest walk
/// to a place that the player means.
/// None for ways that nobody has measured, a move there and back, or a new way that the answer itself makes between the two.
let private waysOf (world: World) (input: string) (ops: Op list) =
    let moves = ops |> List.choose (Decide.goesTo world)

    let isNew place =
        ops
        |> List.exists (function
            | AddExit(from, toward, _) -> Set.ofList [ from; toward ] = Set.ofList [ world.PartyLocation; place ]
            | _ -> false)

    match moves with
    | [ place ] ->
        match world.Ways |> List.tryFind (fun way -> way.Joins world.PartyLocation place) with
        | Some way -> [ way ]
        | None when isNew place || not (isMeant world input place) -> []
        | None -> Road.measuredWays world place
    | _ -> []

/// Something may carry them: then the time stands as it is written.
let private carried =
    Regex(
        @"\b(horse\w*|pon(y|ies)|mules?|mounts?|mounted|rid(e|es|ing)|rode|gallop\w*|carts?|wagons?|coach\w*|carriages?|sleds?|boats?|ferr(y|ies)|barges?|ships?|sail\w*|row(s|ing)?|fl(y|ies|ying)|teleport\w*|portals?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The line without the places it goes to or comes from by name: nobody is carried by "the Ferry House". A name of one word stays, for "the
/// Ferry" may be the boat.
let private withoutPlaces (world: World) (input: string) =
    world.Locations.Values
    |> Seq.map _.Name
    |> Seq.filter (fun name -> Regex.IsMatch(Regex.Replace(name, @"^the\s+", "", RegexOptions.IgnoreCase), @"\S\s+\S"))
    |> Seq.fold
        (fun (line: string) name ->
            let bare = Regex.Replace(name, @"^the\s+", "", RegexOptions.IgnoreCase)

            Regex.Replace(
                line,
                $@"\b(to|towards?|from|at|reach|leave|visit|enter)\s+(the\s+)?{Regex.Escape bare}\b",
                "$1 there",
                RegexOptions.IgnoreCase
            ))
        input

/// The march to a place, over ways that code has measured; [] when it has measured none.
let marchTo (world: World) (input: string) (place: LocationId) : Event list =
    if carried.IsMatch(withoutPlaces world input) then
        []
    else
        match
            waysOf world input [ MoveParty place ]
            |> List.sumBy (fun way -> way.Miles * Srd.minutesPerMile Pace.Normal way.Terrain)
        with
        | 0 -> []
        | minutes -> Clock.advanceTime world minutes

/// The walk over this path from here, which passes other places: every way counts, a short walk for one that nobody has measured.
let marchOver (world: World) (input: string) (path: LocationId list) : Event list =
    if carried.IsMatch(withoutPlaces world input) then
        []
    else
        Clock.advanceTime world (Road.walking world path)

/// The page's time. `rested`: the party rested on the page. A walk over a measured way takes its march: a time shorter than the
/// SRD's fast pace is brought up to the normal one. A longer time stands: more may happen on the way.
let pageTime (world: World) (input: string) (rested: bool) (ops: Op list) (time: TimePassed) =
    let march =
        if rested || world.Combat.IsSome || carried.IsMatch(withoutPlaces world input) then
            None
        else
            let march pace =
                waysOf world input ops |> List.sumBy (fun way -> way.Miles * Srd.minutesPerMile pace way.Terrain)

            Some march
            |> Option.filter (fun at -> Clock.secondsOf time < at Pace.Fast * 60)
            |> Option.map (fun at -> at Pace.Normal)

    match march with
    | Some minutes -> Clock.advanceTime world minutes
    | None -> Clock.pageTime world rested time
