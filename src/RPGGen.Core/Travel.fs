/// May the party set out for a place? The one rule for the map's button (#340); what happens on the road belongs here too.
module RPGGen.Core.Travel

open RPGGen.Core.PlayersView

/// Why the party cannot set out for a place now.
type Bar =
    | AlreadyThere
    | InAFight
    /// Never visited, and no way there leaves from where the party is.
    | NotNextToHere
    /// Visited once, but the ways the party knows do not lead back.
    | NoWayBack

/// Whether the ways the party knows lead from the `frontier` to a place: only a place it has been to shows its ways on.
[<TailCall>]
let rec private leads (seen: Seen) (visited: Set<LocationId>) (toward: LocationId) (past: Set<LocationId>) frontier =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next =
            waysFrom seen visited here |> List.map _.To |> List.distinct |> List.filter (past.Contains >> not)

        leads seen visited toward (Set.union past (Set.ofList next)) (rest @ next)

/// The party may go back to any place it has been to, however far, and to a new place only when a way there leaves from
/// where it is.
let maySetOut (seen: Seen) (visited: Set<LocationId>) (toward: LocationId) : Result<unit, Bar> =
    let here = seen.World.PartyLocation

    if toward = here then
        Error AlreadyThere
    elif seen.World.Combat.IsSome then
        Error InAFight
    elif visited.Contains toward then
        if leads seen visited toward (Set.singleton here) [ here ] then Ok() else Error NoWayBack
    elif waysFrom seen visited here |> List.exists (fun way -> way.To = toward) then
        Ok()
    else
        Error NotNextToHere
