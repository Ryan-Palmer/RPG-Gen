/// Another turning point for an act that lost its own (#486, docs/design/clue-moves.md): whoever it needed is dead, and
/// without one the act cannot end.
module RPGGen.Core.NewTurn

/// The event that takes the place of the lost turning point of the act in play: a smaller one that waits, the last in the
/// plan's order that has a place, else the last. None while the act has a turning point, or with no such event.
let after (world: World) : Event list =
    match world.Arc with
    | Some arc when arc.Closed.IsNone ->
        [ match StoryArc.current arc with
          | None -> ()
          | Some act ->
              let turns, smaller = StoryArc.beatsOf act.Number arc |> List.partition _.Turn
              let waiting = smaller |> List.filter StoryArc.waiting

              let next =
                  waiting
                  |> List.tryFindBack (fun beat -> (StoryArc.placeNeed arc.Cast beat).IsSome)
                  |> Option.orElse (List.tryLast waiting)

              match List.tryLast turns, next with
              | Some lost, Some next when turns |> List.forall _.Lost.IsSome ->
                  ArcEdited(MakeTurn next.Key, BeatLost lost.Key)
              | _ -> () ]
    | _ -> []
