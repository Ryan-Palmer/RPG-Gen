/// May the party set out for a place? The one rule for the map's button (#340); what happens on the road belongs here too.
module RPGGen.Core.Travel

open RPGGen.Core.PlayersView

/// Why the party cannot set out for a place now.
type Bar =
    | AlreadyThere
    | InAFight
    /// The party is dead or the book has closed.
    | TaleOver
    /// Every living hero is down.
    | NobodyStands
    /// Never visited, and no way there leaves from where the party is.
    | NotNextToHere
    /// The way there leaves from here, and it is shut (#567).
    | Shut of ShutWay
    /// Visited once, but the ways the party knows do not lead back.
    | NoWayBack

/// The party may go back to any place it has been to, however far, and to a new place only when a way there leaves from
/// where it is, or a way that is not the road itself from a roadside it can go back to: the map does not show that one, so
/// nobody could go there first (#479).
let maySetOut (seen: Seen) (visited: Set<LocationId>) (toward: LocationId) : Result<unit, Bar> =
    let here = seen.World.PartyLocation
    let ways = waysFrom seen visited >> List.filter (fun way -> not (way.Tags.Contains "locked"))
    let isNext place = ways place |> List.exists (fun way -> way.To = toward)
    let mayGoBack place = leads ways place (Set.singleton here) [ here ]

    if toward = here then
        Error AlreadyThere
    elif World.partyDead seen.World || StoryArc.closed seen.World then
        Error TaleOver
    elif seen.World.Combat.IsSome then
        Error InAFight
    elif World.allDown seen.World then
        Error NobodyStands
    elif visited.Contains toward then
        if mayGoBack toward then Ok() else Error NoWayBack
    elif
        isNext here
        // Stopped by the road on the way there (#365), though another place lies between.
        || (World.isRoadside seen.World here && seen.World.Going = Some toward)
        || visited
           |> Set.exists (fun place ->
               World.isRoadside seen.World place
               && not (World.isCutRoad seen.World (place, toward))
               && isNext place
               && mayGoBack place)
    then
        Ok()
    else
        match seen.World.Shut |> List.tryFind (fun way -> way.Has here && way.Has toward) with
        | Some way -> Error(Shut way)
        | None -> Error NotNextToHere
