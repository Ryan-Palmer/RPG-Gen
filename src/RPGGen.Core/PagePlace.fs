/// Where the written page leaves the party (docs/design/page-place-2.md). Asked after the page, only when the player's words went to a
/// place and the log stayed. The words and the page must agree: a sure answer moves the log only to that very place.
module RPGGen.Core.PagePlace

open System
open System.Text.RegularExpressions

/// Where the page leaves them.
type Where =
    | At of LocationId
    /// On the way, or somewhere that the list does not have.
    | Elsewhere
    | NotTogether

/// The most places put to the model beside the log's own.
let private mostPlaces = 4

let private namesPlace (world: World) (text: string) (place: LocationId) =
    let name = StoryArc.bareName (World.placeName world place)

    Regex.IsMatch(
        text,
        $@"\b{Regex.Escape name}(?:['’]s)?\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Where the player's words of the last page go, as code reads them (`PartyMove.goalOf`), when the log stayed where it was. None: they
/// go nowhere, the log moved, they are there, or a fight is on.
let goal (pages: Page list) : LocationId option =
    match List.rev pages with
    | last :: earlier when last.Number > 0 && last.Round.IsNone ->
        let earlierPages = List.rev earlier
        let before = Evolve.ofPages earlierPages
        let after = Evolve.fold before (Evolve.pageEvents last)

        if before.Combat.IsSome || after.Combat.IsSome || before.PartyLocation <> after.PartyLocation then
            None
        else
            PartyMove.goalOf earlierPages before last.Input
            |> Option.filter (fun place -> place <> after.PartyLocation)
    | _ -> None

/// The choices after the last of `pages`, the log's own place first. Listed are the places that the
/// players know, and those that this page made, when the player's words go there, or they or the page name it, but for what is said aloud;
/// and where the words of the page before went, as long as the log has not moved since. Not in a fight, and not after a page that code
/// tells of a road.
let choices (pages: Page list) : Where list =
    match List.rev pages with
    | last :: earlier when last.Number > 0 && last.Round.IsNone && not (last.Events |> List.exists _.IsRoadStopped) ->
        let earlierPages = List.rev earlier
        let before = Evolve.ofPages earlierPages
        let after = Evolve.fold before (Evolve.pageEvents last)

        if before.Combat.IsSome || after.Combat.IsSome then
            []
        else
            let unknown = (Road.known pages after).Unknown

            let made =
                last.Events
                |> List.choose (function
                    | LocationCreated place -> Some place.Id
                    | _ -> None)

            // A stop on a long road is no place of its own.
            let isKnown place =
                (List.contains place made || not (unknown.Contains place)) && not (World.isRoadside after place)

            let places =
                after.Locations.Values
                |> Seq.map _.Id
                |> Seq.filter isKnown
                // "The Old Mill" before "the Mill".
                |> Seq.sortByDescending (fun place -> (World.placeName after place).Length)
                |> List.ofSeq

            let namedIn (text: string) =
                let told = Cues.outsideQuotes text
                places |> List.filter (namesPlace after told)

            let wentBefore =
                match earlier with
                | previous :: rest when previous.Number > 0 && before.PartyLocation = after.PartyLocation ->
                    let pagesThen = List.rev rest
                    let worldThen = Evolve.ofPages pagesThen

                    if worldThen.PartyLocation = before.PartyLocation then
                        Option.toList (PartyMove.goalOf pagesThen worldThen previous.Input) @ namedIn previous.Input
                    else
                        []
                | _ -> []

            let others =
                Option.toList (PartyMove.goalOf earlierPages before last.Input)
                @ namedIn last.Input
                @ namedIn last.Narration
                @ wentBefore
                |> List.distinct
                |> List.filter (fun place -> place <> after.PartyLocation && isKnown place)
                |> List.truncate mostPlaces

            if others.IsEmpty then
                []
            else
                (after.PartyLocation :: others |> List.map At) @ [ Elsewhere; NotTogether ]
    | _ -> []

let letters (count: int) = [ "A"; "B"; "C"; "D"; "E"; "F"; "G" ] |> List.truncate count

/// The two orders in which the choices are put.
let orders (listed: Where list) = [ listed; List.rev listed ]

/// The least share that a sure answer has in every order.
let private sure = 0.9

/// The choice that every order is sure of. `answers`: each order asked, with the odds of its letters.
let answered (answers: (Where list * Map<string, float> option) list) : Where option =
    match answers with
    | [] -> None
    | (first, _) :: _ ->
        first
        |> List.tryFind (fun choice ->
            answers
            |> List.forall (fun (order, odds) ->
                let letters = letters order.Length
                Odds.allAtLeast sure letters letters[List.findIndex ((=) choice) order] [ odds ]))

/// The log's move to where the page has them, with what is left of the time of the way. Code's own bars stay: a fight, whoever holds them,
/// a danger to answer, a shut way and a road of days. A lost roll does not count: the page has them there.
let moves (pages: Page list) (place: LocationId) : Event list =
    let world = Evolve.ofPages pages

    if
        world.Combat.IsSome
        || place = world.PartyLocation
        || World.partyDead world
        || StoryArc.closed world
        || (Road.barred false pages world).IsSome
    then
        []
    else
        match Road.walkTo pages world place with
        | None -> []
        | Some path ->
            // The page may have told of some of the way, and passed its time.
            let passed =
                World.minutes world.Clock
                - World.minutes (Evolve.ofPages (List.truncate (pages.Length - 1) pages)).Clock

            let walk = Road.walking world path - passed

            (if walk > 0 then Clock.advanceTime world walk else []) @ Escorted.moves [] world place

/// Where the question may move the log to after the last of `pages`, if it is to be asked: where the words went, unless code itself
/// bars the move.
let asked (pages: Page list) : LocationId option =
    goal pages
    |> Option.filter (fun place -> List.contains (At place) (choices pages) && not (moves pages place).IsEmpty)
