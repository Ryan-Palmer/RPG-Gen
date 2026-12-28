/// Is a new place really a part of the place where the party is, or a thing or a person (#560, docs/design/place-in-place.md)? Asked only of
/// a place that the page makes and the party does not go into: it would get a button on the map, and the party would go into
/// a ledger. When it is no place of its own the order is dropped, and what waits here goes on waiting here.
module RPGGen.Core.PartOf

open System.Text.RegularExpressions

let same = "SAME"
let thing = "THING"
let other = "OTHER"
let answers = [ same; thing; other ]
let orders = [ answers; List.rev answers ]

let private words (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z']{3,}")
    |> Seq.map _.Value
    |> Seq.except [ "the"; "and"; "old"; "saint" ]
    |> Set.ofSeq

/// The place's text has every word of the new name: it was told of before, so it is a place of its own.
let private isToldOf (at: Location) (spec: NewLocation) =
    let name = words spec.Name
    not name.IsEmpty && Set.isSubset name (words at.Description)

/// The new place asked about, with the place where the party is. None in a fight, on a page that moves the party, and for a
/// place joined to somewhere else.
let asked (world: World) (ops: Op list) (op: Op) =
    let moves =
        ops
        |> List.exists (function
            | MoveParty _ -> true
            | CreateLocation spec -> spec.PartyEntersNow
            | _ -> false)

    match op with
    | CreateLocation spec when world.Combat.IsNone && not moves ->
        Decide.newPlaceAt world spec
        |> Option.filter (fun at -> at.Id = world.PartyLocation && not (isToldOf at spec))
        |> Option.map (fun at -> at, spec)
    | _ -> None

/// A part of the place and a thing together, at 0.9 in every order: either way it is no place of its own.
let isNoPlace (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder answers odds
    |> Option.exists (List.forall (fun share -> share same + share thing >= 0.9))
