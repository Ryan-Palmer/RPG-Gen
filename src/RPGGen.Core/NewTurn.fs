/// Another turning point for an act that lost its own (#486, docs/design/clue-moves.md): whoever it needed is dead, and
/// without one the act cannot end.
module RPGGen.Core.NewTurn

/// The event that takes the place of the lost turning point of the act in play: a smaller one that waits, the last in the
/// plan's order. One whose lead the party has not earned goes first, since an opened turning point comes before the
/// act's other events (`StoryArc.turnInReach`), then one that has a place. None while the act has a turning point.
let after (world: World) : Event list =
    match world.Arc with
    | Some arc when arc.Closed.IsNone ->
        [ match StoryArc.current arc with
          | None -> ()
          | Some act ->
              let turns, smaller = StoryArc.beatsOf act.Number arc |> List.partition _.Turn

              let next =
                  smaller
                  |> List.filter StoryArc.waiting
                  |> List.sortBy (fun beat -> beat.Opened.IsNone, (StoryArc.placeNeed arc.Cast beat).IsSome)
                  |> List.tryLast

              match List.tryLast turns, next with
              | Some lost, Some next when turns |> List.forall _.Lost.IsSome ->
                  ArcEdited(MakeTurn next.Key, BeatLost lost.Key)
              | _ -> () ]
    | _ -> []
