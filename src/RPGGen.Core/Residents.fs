/// Who of a known world the party may meet on the next page (#516, docs/design/lore-in-play.md).
module RPGGen.Core.Residents

/// The most that one request is given.
let private most = 6

/// Two names of one person: the same words, or one has all the names of the other ("Rowan" is Rowan Pell).
let private isSame (one: string) (other: string) =
    let ones, others = PlayersView.ownNames one, PlayersView.ownNames other

    Names.nameKey one = Names.nameKey other
    || not ones.IsEmpty && not others.IsEmpty && (Set.isSubset ones others || Set.isSubset others ones)

/// Those who are not in the story yet, dead or alive. The story's own people win.
let unmet (world: World) : Resident list =
    let names = world.Characters.Values |> Seq.map _.Name |> Seq.toList

    world.Residents |> List.filter (fun resident -> not (names |> List.exists (isSame resident.Name)))

/// The unmet of the land where the party is, while it is somewhere safe: first those of this very place. A place not judged
/// yet is safe if somebody of the region file is found there, for only its safe places give people.
let near (world: World) : Resident list =
    let isHere (resident: Resident) =
        match resident.At, World.tryLocation world.PartyLocation world with
        | Some place, Some here -> Slug.samePlace place here.Name
        | _ -> false

    let isSafe =
        world.Judged.TryFind world.PartyLocation
        |> Option.defaultWith (fun () -> world.Residents |> List.exists isHere)

    if not isSafe then
        []
    else
        let land = World.regionOf world.PartyLocation world |> Option.map _.Name

        unmet world
        |> List.filter (fun resident -> land.IsNone || land = Some resident.Land)
        |> List.sortByDescending isHere
        |> List.truncate most
