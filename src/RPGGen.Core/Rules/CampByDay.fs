/// Words that ask for the night while it is still day, and the morning's words about the night that is over (docs/design/camp-by-day.md).
module RPGGen.Core.CampByDay

open System.Text.RegularExpressions

let private pattern (text: string) = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The dark is waited for: "till it is dark, and then we sleep". Not "sleep until nightfall", which is a sleep by day.
let private waitsForDark =
    pattern (
        @"(?<!\b(?:sleep|sleeps|rest|rests|nap|naps|doze|dozes)\b[^.!?;,]{0,20})\b(?:until|till|til|wait for|waits for|once|when)\s+"
        + @"(?:it is |it's |it gets |it grows |it |the )?(?:dark|dusk|evening|night|nightfall|sunset|sundown|bedtime)\b"
    )

let private ofNight =
    pattern @"\b(?:night|tonight|overnight|camp|camps|dawn|sunrise|daybreak|morning)\b"

/// What the words do: no speech and no question.
let private told (input: string) =
    Regex.Split(Cues.outsideQuotes input, @"(?<=[.!?;])\s+")
    |> Array.filter (fun sentence -> not (sentence.TrimEnd().EndsWith '?'))
    |> String.concat " "

/// A long rest is refused because it is day, and the words mean the night: from noon on any word of it will do ("we make camp here"), and in the
/// morning only that they wait for the dark.
let waits (world: World) (input: string) : bool =
    let isPastNoon =
        match World.dayPart world.Clock with
        | DayPart.Midday
        | DayPart.Afternoon -> true
        | _ -> false

    let told = told input

    World.untilEvening world.Clock > 0
    && (Rest.restRefusal world LongRest).IsSome
    && (waitsForDark.IsMatch told || (isPastNoon && ofNight.IsMatch told))

/// The answers with that wish, for each long rest of the page.
let answers (world: World) (input: string) (actions: PlannedAction list) (answers: RulingAnswers) : RulingAnswers =
    if waits world input then
        actions
        |> List.filter (fun action -> action.Kind = TakeRest LongRest)
        |> List.fold (fun answers action -> answers.Add((action.Actor, action.Intent), NightAnswer)) answers
    else
        answers

/// What the page is told of a night that began by day. `before`: the world as they settle down; `after`: as the page ends, perhaps in the
/// middle of the night.
let sitsUp (before: World) (after: World) (played: PlannedAction list) : string option =
    if
        World.untilEvening before.Clock > 0
        && played |> List.exists (fun action -> action.Kind = TakeRest LongRest)
        && (Rest.restRefusal before LongRest).IsSome
    then
        let sleep = if World.nightLeft after > 0 then "" else ", the whole night"

        Some
            $"It is still day when they settle down: they sit and wait until night comes, and only then do they sleep{sleep}."
    else
        None

/// They woke at most two hours ago.
let private isJustUp (world: World) =
    world.LastLongRest
    |> Option.exists (fun rested ->
        let awake = World.minutes world.Clock - World.minutes (World.morningAfter rested)
        awake >= 0 && awake <= 120)

let private liesDown =
    pattern
        @"\b(?:sleep|sleeps|sleeping|rest|rests|resting|camp|camps|nap|naps|doze|dozes|lie|lies|lying|night|nights)\b|\b(?:to|into|in) bed\b"

/// The night that is over: "after a good night's sleep", "last night".
let private isOver =
    pattern @"\b(?:after|last|had|from)\b[^.!?;,]{0,20}\b(?:night|sleep|rest)\b(?:['’]s (?:sleep|rest))?"

/// A long rest read into the morning's words, just after a night: they pay for the beds and ask what woke them. Nobody lies down again, and
/// the page has no refusal to tell.
let onWaking (world: World) (input: string) (actions: PlannedAction list) : PlannedAction list =
    if
        isJustUp world
        && (Rest.restRefusal world LongRest).IsSome
        && not (liesDown.IsMatch(isOver.Replace(told input, " ")))
    then
        actions
        |> List.map (fun action ->
            if action.Kind = TakeRest LongRest then
                { action with
                    Kind = NoRoll "the night is over and they have slept: nobody lies down again" }
            else
                action)
    else
        actions
