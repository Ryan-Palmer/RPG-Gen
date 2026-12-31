/// What code does when the act in play has lost its turning point: whoever it needed is dead, and without one the act cannot
/// end. A smaller event takes its place (#486, docs/design/clue-moves.md), or, when none can, the act ends (#564,
/// docs/design/act-lost.md).
module RPGGen.Core.NewTurn

/// The act in play when its turning point is lost, with the lost event and the act's others that can still happen.
/// None in a campaign file's story (#515): there the reviser gives the file's own event to somebody else, and is asked again
/// after each turn page until it has. Another turning point would make two of them, and an act ended here would lose it.
let private turnLost (world: World) : (Arc * Act * Beat * Beat list) option =
    match world.Arc with
    | Some arc when arc.Closed.IsNone && not (StoryArc.fromFile arc) ->
        StoryArc.current arc
        |> Option.bind (fun act ->
            let turns, smaller = StoryArc.beatsOf act.Number arc |> List.partition _.Turn

            turns
            |> List.tryLast
            |> Option.filter (fun _ -> turns |> List.forall _.Lost.IsSome)
            |> Option.map (fun lost -> arc, act, lost, smaller |> List.filter StoryArc.waiting))
    | _ -> None

/// The event that takes the place of the lost turning point of the act in play: a smaller one that waits, the last in the
/// plan's order. One whose lead the party has not earned goes first, since an opened turning point comes before the
/// act's other events (`StoryArc.turnInReach`), then one that has a place. None while the act has a turning point.
let after (world: World) : Event list =
    match turnLost world with
    | Some(arc, _, lost, waiting) ->
        waiting
        |> List.sortBy (fun beat -> beat.Opened.IsNone, (StoryArc.placeNeed arc.Cast beat).IsSome)
        |> List.tryLast
        |> Option.map (fun next -> ArcEdited(MakeTurn next.Key, BeatLost lost.Key))
        |> Option.toList
    | None -> []

/// The end of the act in play when none of its events can still happen (#564): after a turn page, and not while a side quest
/// is served, as with the act's own turning point. An act that is only a sketch gets its events first.
let ended (world: World) (page: int) : Event list =
    match turnLost world with
    | Some(arc, act, _, []) when act.Detailed && world.Serving.IsNone -> StoryArc.ended arc page act.Number
    | _ -> []

/// The turn pages the reviser has to give a campaign file's lost big event to somebody else, before code does it.
let patience = 3

/// Code's own way out of a campaign file's act whose big event has stayed lost through `patience` turn pages: the act could
/// not end otherwise. Whoever or whatever it needed and is gone gives way to the event's own place, so that it happens
/// there without them, in the file's words. `turnPages`: the numbers of the story's turn pages (a fight's rounds are not
/// among them: the reviser is not asked after those).
let takenOver (world: World) (turnPages: int list) : Event list =
    match world.Arc with
    | Some arc when arc.Closed.IsNone && StoryArc.fromFile arc ->
        StoryArc.current arc
        |> Option.bind (fun act ->
            let turns = StoryArc.beatsOf act.Number arc |> List.filter _.Turn

            turns
            |> List.tryLast
            |> Option.filter (fun beat ->
                turns |> List.forall _.Lost.IsSome
                && beat.Lost
                   |> Option.exists (fun lost ->
                       turnPages |> List.filter (fun page -> page > lost) |> List.length >= patience)))
        |> Option.map (fun beat ->
            let cause = BeatLost beat.Key

            match StoryArc.placeNeed arc.Cast beat with
            | Some place ->
                beat.Needs
                |> List.distinct
                |> List.filter (fun need -> StoryArc.tryCast need arc |> Option.exists (StoryArc.gone world))
                |> List.map (fun need -> RecastBeat(beat.Key, need, place.Key))
                // The reviser's own edits are held to the same check.
                |> List.filter (fun edit -> (StoryArc.refusal world cause edit).IsNone)
                |> List.map (fun edit -> ArcEdited(edit, cause))
            | None -> [])
        |> Option.defaultValue []
    | _ -> []
