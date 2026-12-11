/// Party movement as a focused question (#182, docs/design/party-move.md). On the Resolver main set `moved` was right
/// 61 of 72 times: 8 of the 11 misses were a lone MoveParty to where the party already stood (it can only name places
/// that exist, and Mechanics.shapeMoves drops it), 2 made the place without entering it. When an answer shows such a
/// move that does not land, a side question (Prompts.moveQuestion) asks where the party is at the end of the page:
/// STAY, a place the answer made (ONE, TWO, THREE), or NEW. Code then makes the move. Moves that land are the
/// Resolver's own and are never asked about.
module RPGGen.Core.PartyMove

/// The answer words. No two share a two-letter prefix (Llm.parseOdds counts a token of two letters or more for every
/// answer it starts).
let stay = "STAY"

let somewhereNew = "NEW"
let placeWords = [ "ONE"; "TWO"; "THREE" ]

/// What the question offers: the party's place, and the places the answer made and did not enter (each with its
/// answer word and name, at most three). With none, NEW is offered.
type Question =
    { Here: LocationId
      Created: (string * string) list }

    member question.Words =
        stay :: (if question.Created.IsEmpty then [ somewhereNew ] else question.Created |> List.map fst)

type Choice =
    | Stay
    | GoNew
    /// Enter the place the answer made with this name (its CreateLocation, the first with that name).
    | Enter of name: string

/// A new place for NEW, from its own small call (Pipeline.newPlace). Code adds the connection and the entering.
type Sketch =
    { Name: string
      Description: string
      Visual: string
      WayThere: string
      WayBack: string }

let private isMemberMove (world: World) (op: Op) =
    match op with
    | MoveCharacter(who, _) ->
        world.Characters.TryFind who |> Option.exists (fun character -> character.Kind <> NonPlayer)
    | _ -> false

/// None when nothing is asked: in a fight; when the answer already moves the party (after Mechanics.shapeMoves, a
/// MoveParty or an entering CreateLocation is left); or when it shows no move (no MoveParty that shapeMoves drops and
/// no CreateLocation that is not entered and is joined to here or to nothing).
let question (world: World) (ops: Op list) =
    let shaped, dropped = Mechanics.shapeMoves world ops

    let lands =
        shaped
        |> List.exists (function
            | MoveParty _ -> true
            | CreateLocation location -> location.PartyEntersNow
            | _ -> false)

    let droppedMove = dropped |> List.exists (fun drop -> drop.Op.IsMoveParty)

    // Only a place joined to here (or to nothing, which code joins to here) is offered: entering one joined elsewhere
    // could fail Decide's route check, and a code-made move must never cause a repair.
    let joinedHere (location: NewLocation) =
        match location.ConnectTo with
        | None -> true
        | Some(Place text) ->
            let text = text.Trim().ToLowerInvariant()
            text = "here" || text = Id.location world.PartyLocation

    let created =
        ops
        |> List.choose (function
            | CreateLocation location when not location.PartyEntersNow && joinedHere location -> Some location.Name
            | _ -> None)
        |> List.truncate placeWords.Length

    if world.Combat.IsSome || lands || (not droppedMove && created.IsEmpty) then
        None
    else
        Some
            { Here = world.PartyLocation
              Created = List.zip (List.truncate created.Length placeWords) created }

/// The least share of the offered words' mass the top answer needs in every order.
let threshold = 0.5

/// The choice from the odds in each option order: a word other than STAY that is the top answer in every order with
/// at least the threshold (normalised over the offered words, which must hold at least half the mass). Anything else,
/// missing odds included, is Stay: the answer goes on as it was.
let choose (question: Question) (odds: Map<string, float> option list) =
    let words = question.Words

    let top (found: Map<string, float>) =
        let get word = found.TryFind word |> Option.defaultValue 0.0
        let mass = words |> List.sumBy get

        if mass < 0.5 then
            None
        else
            let word = words |> List.maxBy get
            if get word / mass >= threshold then Some word else None

    let tops = odds |> List.map (Option.bind top)

    match tops with
    | Some word :: rest when word <> stay && rest |> List.forall ((=) (Some word)) ->
        if word = somewhereNew then
            GoNew
        else
            question.Created
            |> List.tryFind (fun (answer, _) -> answer = word)
            |> Option.map (snd >> Enter)
            |> Option.defaultValue Stay
    | _ -> Stay

/// The sketch as a CreateLocation that enters, joined to the party's place; None when Decide would refuse it (a
/// blank name or visual, or a name that gives no id), so a code-made place never causes a repair.
let newPlace (sketch: Sketch) =
    if sketch.Name.Trim() = "" || sketch.Visual.Trim() = "" || Slug.ofName sketch.Name = "" then
        None
    else
        Some(
            CreateLocation
                { Name = sketch.Name.Trim()
                  Description = sketch.Description
                  Visual = sketch.Visual
                  ConnectTo = Some(Place "here")
                  WayThere = sketch.WayThere
                  WayBack = sketch.WayBack
                  PartyEntersNow = true }
        )

/// The answer's ops with the move made: None when nothing changes (Stay, or a new place that cannot be made). The
/// answer's MoveParty and party members' MoveCharacter ops go (when the question was asked, every one of them was a
/// move to where the party stood, which shapeMoves drops anyway). Enter: that CreateLocation enters, joined to "here"
/// if it was joined to nothing. GoNew: the new place goes where the first MoveParty stood, so ops before it happen
/// where the party was and ops after it where it arrives (at the end if there was none).
let rewrite (world: World) (ops: Op list) (choice: Choice) (made: Op option) =
    let isMove (op: Op) = op.IsMoveParty || isMemberMove world op

    match choice, made with
    | Stay, _
    | GoNew, None -> None
    | Enter name, _ ->
        let entered =
            ops
            |> List.filter (isMove >> not)
            |> List.mapFold
                (fun pending op ->
                    match op with
                    | CreateLocation location when pending && location.Name = name && not location.PartyEntersNow ->
                        CreateLocation
                            { location with
                                PartyEntersNow = true
                                ConnectTo = location.ConnectTo |> Option.orElse (Some(Place "here")) },
                        false
                    | other -> other, pending)
                true

        match entered with
        | changed, false -> Some changed
        | _, true -> None
    | GoNew, Some place ->
        let anchor = ops |> List.tryFindIndex _.IsMoveParty

        let before, after =
            match anchor with
            | Some index -> List.splitAt index ops
            | None -> ops, []

        Some((before |> List.filter (isMove >> not)) @ [ place ] @ (after |> List.filter (isMove >> not)))
