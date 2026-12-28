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
