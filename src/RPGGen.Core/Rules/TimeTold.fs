/// The time that a page takes beside the answer's own (#587): a walk over a way that code has measured takes its march, for the Resolver writes
/// a quarter of an hour for six miles, and an act lasts until the hour that the player's words say (docs/design/said-hours.md).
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

/// The hours of the day that words name, with the parts of the day in which it is that time already.
let private hoursOfDay =
    [ "dawn|daybreak|day|sunrise|sun-?up|first light|morning|light", 6, [ DayPart.EarlyMorning; DayPart.Morning ]
      "noon|midday", 12, [ DayPart.Midday ]
      "afternoon", 14, [ DayPart.Afternoon ]
      "evening", 17, [ DayPart.Evening ]
      "dusk|sunset|sundown|nightfall|night|dark", 20, [ DayPart.Night; DayPart.DeepNight ]
      "midnight", 24, [ DayPart.DeepNight ] ]

/// "until dark", "till it gets light", "until the sun is up", "until night falls", "wait for the evening". Not "until tomorrow evening" or "until the
/// night watchman comes".
let private untilHour =
    let hours = hoursOfDay |> List.map (fun (words, _, _) -> words) |> String.concat "|"

    Regex(
        $@"(\b(until|till?)|\bwait(s|ing)?\s+for)\s+((it\s+is|it['’]?s|it\s+gets|it\s+grows|the|well|just|after|past|full|fully|properly|nearly)\s+)*((?<hour>{hours})|sun\s+(?<up>is\s+up|comes\s+up|rises)|sun\s+(?<down>is\s+down|goes\s+down|sets))"
        + @"(?=\s*($|[^\w\s])|\s+(and|then|or|to|in|at|on|by|with|for|so|before|falls?|comes?|breaks?|under|behind|from|inside)\b)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private allNight =
    Regex(
        @"\b(all\s+night|all\s+through\s+the\s+night|through\s+the\s+(whole\s+)?night|the\s+(whole|entire)\s+night|the\s+night\s+through)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// "for four hours", "five hours of sleep". Not "in four hours".
let private someHours =
    Regex(
        $@"(?<!\b(in|within|after|every)\s+)\b(?<count>{Text.number})\s+(\w+\s+)?hours\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The minutes from now to the hour of the day until which the player's words say something lasts; None too when it is that time already.
let untilSaid (world: World) (input: string) : int option =
    let told = Cues.outsideQuotes input
    let part = World.dayPart world.Clock

    let until hour = (hour * 60 - World.minutes world.Clock % 1440 + 1440) % 1440

    let isNight = List.contains part [ DayPart.Evening; DayPart.Night; DayPart.DeepNight ]

    match untilHour.Match told with
    | found when found.Success ->
        let word =
            if found.Groups["up"].Success then "sunrise"
            elif found.Groups["down"].Success then "sunset"
            else found.Groups["hour"].Value

        hoursOfDay
        |> List.tryFind (fun (words, _, _) -> Regex.IsMatch(word, $"^({words})$", RegexOptions.IgnoreCase))
        |> Option.filter (fun (_, _, already) -> not (List.contains part already))
        |> Option.map (fun (_, hour, _) -> until hour)
    | _ when isNight && allNight.IsMatch told -> Some(until 6)
    | _ -> None

/// The hours of a rest that the player's words count, more than the one it has by itself and less than a night's eight.
let restHours (input: string) : int option =
    match someHours.Matches(Cues.outsideQuotes input) |> List.ofSeq with
    | [ found ] -> Text.numberOf found.Groups["count"].Value |> Option.filter (fun hours -> hours > 1 && hours < 8)
    | _ -> None

/// How long the page lasts at the least by the player's words; None on a page whose own answer does not say that the act is long: then the
/// words are a plan, a threat or something told. A journey is long by itself, so it proves nothing. `rest`: the rest that the page's acts ask for;
/// a night has its own time.
let private saidTime
    (world: World)
    (input: string)
    (rested: bool)
    (rest: RestKind option)
    (ops: Op list)
    (time: TimePassed)
    =
    let isLong =
        Clock.secondsOf time >= 60 * 60
        && not time.IsTravel
        && not (ops |> List.exists (Decide.goesTo world >> _.IsSome))

    match rest with
    | Some LongRest -> None
    | _ when world.Combat.IsSome -> None
    | _ when rested -> restHours input |> Option.map (fun hours -> (hours - 1) * 60)
    | _ -> untilSaid world input |> Option.filter (fun _ -> isLong)

/// The page's time. `rested`: the party rested on the page, `rest`: the rest that its acts ask for. A walk over a measured way takes its march:
/// a time shorter than the SRD's fast pace is brought up to the normal one. An act that lasts takes until the hour that the words say. A longer
/// time stands: more may happen on the way.
let pageTime (world: World) (input: string) (rested: bool) (rest: RestKind option) (ops: Op list) (time: TimePassed) =
    let march =
        if rested || world.Combat.IsSome || carried.IsMatch(withoutPlaces world input) then
            None
        else
            let march pace =
                waysOf world input ops |> List.sumBy (fun way -> way.Miles * Srd.minutesPerMile pace way.Terrain)

            Some march
            |> Option.filter (fun at -> Clock.secondsOf time < at Pace.Fast * 60)
            |> Option.map (fun at -> at Pace.Normal)

    let said =
        saidTime world input rested rest ops time
        |> Option.filter (fun minutes -> rested || Clock.secondsOf time < minutes * 60)

    match max march said with
    | Some minutes -> Clock.advanceTime world minutes
    | None -> Clock.pageTime world rested time
