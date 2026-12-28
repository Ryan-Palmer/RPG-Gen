/// The player's words name a place near by where the party is not, and a hero rolled on the page (#574,
/// docs/design/swallowed-walk.md). The roll then stands for the whole act, and the walk is lost: such lines move the party
/// far less often than those on which nobody rolls. A closed question says whether the words take the whole party there.
module RPGGen.Core.NamedWalk

let goes = "YES"
let stays = "NO"

/// The least share of YES in both orders. In doubt they stay.
let private threshold = 0.8

let private names (words: string) (place: Location) =
    let name = Slug.ofPlace place.Name
    name <> "" && $"-{words}-".Contains $"-{name}-"

/// The one place near by that the words name, of those the players know. None: no such place or more than one, nobody
/// rolled, or something stands against the going: a foe who can attack, a danger in play, or captors.
let toward (pages: Page list) (world: World) (seen: PlayersView.Seen) (input: string) (actions: PlannedAction list) =
    let words = Slug.ofPlace input

    let isRolled =
        actions
        |> List.exists (fun action ->
            List.contains action.Actor world.Party && (action.Kind.IsCheck || action.Kind.IsContest))

    if world.Combat.IsSome || not isRolled || PartyMove.isOpposed pages world then
        None
    else
        let named = seen.World.Locations.Values |> Seq.filter (names words) |> List.ofSeq

        // "Pine Woods Edge" holds the name of the Pine Woods too: the longer one is meant.
        let isPartOfAnother (place: Location) =
            named |> List.exists (fun other -> other.Id <> place.Id && names (Slug.ofPlace other.Name) place)

        match named |> List.filter (fun place -> not (isPartOfAnother place) && place.Id <> world.PartyLocation) with
        | [ place ] when Road.isNear pages world place.Id -> Some place.Id
        | _ -> None

/// Do the words surely take the whole party there?
let isSure (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ goes; stays ] goes odds
