/// Who of a known world the party may meet on the next page (#516, docs/design/lore-in-play.md).
module RPGGen.Core.Residents

/// The most that one request is given.
let private most = 6

/// Two names of one person: the same words, or one has all the names of the other ("Rowan" is Rowan Pell).
let isSame (one: string) (other: string) =
    let ones, others = PlayersView.ownNames one, PlayersView.ownNames other

    Names.nameKey one = Names.nameKey other
    || not ones.IsEmpty && not others.IsEmpty && (Set.isSubset ones others || Set.isSubset others ones)

/// Those who are not in the story yet, dead or alive. The story's own people win.
let unmet (world: World) : Resident list =
    let names = world.Characters.Values |> Seq.map _.Name |> Seq.toList

    world.Residents |> List.filter (fun resident -> not (names |> List.exists (isSame resident.Name)))

/// Words of a trade or a line that tell nothing of the work.
let private silent =
    set
        [ "a"
          "an"
          "and"
          "at"
          "about"
          "for"
          "former"
          "from"
          "her"
          "his"
          "in"
          "man"
          "master"
          "of"
          "into"
          "old"
          "on"
          "some"
          "that"
          "the"
          "their"
          "them"
          "they"
          "this"
          "to"
          "who"
          "with"
          "woman" ]

/// A shop and whoever keeps it: the first word stands for all of them.
let private alike =
    [ [ "smith"; "blacksmith"; "smithy"; "forge" ]
      [ "baker"; "bakery" ]
      [ "innkeeper"; "inn"; "tavern"; "tavernkeeper" ]
      [ "priest"; "priestess"; "temple"; "shrine" ] ]

let private singular (word: string) =
    if word.Length > 4 && word.EndsWith "ies" then
        word.Substring(0, word.Length - 3) + "y"
    elif word.EndsWith "sses" then
        word.Substring(0, word.Length - 2)
    elif word.Length > 3 && word.EndsWith "s" && not (word.EndsWith "ss") then
        word.Substring(0, word.Length - 1)
    else
        word

/// The words of a text that may name a kind of work or somebody.
let private told (text: string) =
    Text.plainWords text
    |> Seq.filter (silent.Contains >> not)
    |> Seq.map (fun word ->
        let one = singular word

        alike |> List.tryFind (List.contains one) |> Option.map List.head |> Option.defaultValue one)
    |> Set.ofSeq

/// The words that may be a kind of work: a shorter one than this says too little.
let private work (text: string) = told text |> Set.filter (fun word -> word.Length >= 4)

let private isAt (world: World) (resident: Resident) =
    match resident.At, World.tryLocation world.PartyLocation world with
    | Some place, Some here -> Slug.samePlace place here.Name
    | _ -> false

/// The unmet of the land where the party is, while it is somewhere safe, six at most: whoever `said` names, then those of
/// the work it asks for here, those here, those of that work elsewhere, and the rest. Where a group is too long for the room,
/// each `page` takes the next of it, so that the same few do not stand there for ever. A place not judged yet is safe if
/// somebody of the region file is found there, for only its safe places give people.
let near (page: int) (said: string) (world: World) : Resident list =
    let isHere = isAt world

    let isSafe =
        world.Judged.TryFind world.PartyLocation
        |> Option.defaultWith (fun () -> world.Residents |> List.exists isHere)

    if not isSafe then
        []
    else
        let land = World.regionOf world.PartyLocation world |> Option.map _.Name
        let words = told said

        let rank (resident: Resident) =
            let isNamed =
                not (Set.intersect words (told (String.concat " " (PlayersView.ownNames resident.Name)))).IsEmpty

            let isAsked = not (Set.intersect words (work resident.Trade)).IsEmpty

            match isNamed, isAsked, isHere resident with
            | true, _, _ -> 0
            | _, true, true -> 1
            | _, false, true -> 2
            | _, true, false -> 3
            | _ -> 4

        unmet world
        |> List.filter (fun resident -> land.IsNone || land = Some resident.Land)
        |> List.groupBy rank
        |> List.sortBy fst
        |> List.fold
            (fun (shown: Resident list) (_, group) ->
                let room = most - shown.Length

                if group.Length <= room then
                    shown @ group
                elif room <= 0 then
                    shown
                else
                    let before, after = List.splitAt (int (int64 page * int64 room % int64 group.Length)) group
                    shown @ List.truncate room (after @ before))
            []

/// The first of those `shown` whose work the player's words ask for, and who is no further off than this land at large. Nobody
/// while somebody here does that work: then the words mean them.
let asked (said: string) (world: World) (shown: Resident list) : Resident option =
    let taken =
        world.Characters.Values
        |> Seq.filter (fun character -> character.Location = world.PartyLocation)
        |> Seq.map (_.Concept >> work)
        |> Set.unionMany

    let words = told said - taken

    shown
    |> List.tryFind (fun resident ->
        (resident.At.IsNone || isAt world resident)
        && not (Set.intersect words (work resident.Trade)).IsEmpty)
