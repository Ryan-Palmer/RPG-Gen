/// Who has gone (#384, #391, #410; docs/design/who-moved.md). The Resolver moves the party when nobody went, moves both
/// heroes when one went, and forgets the move when both did. So a closed question on the beat asks who has left the party's
/// place: everyone, one hero, or nobody. Code then keeps, makes or takes out the move. The party never splits: when one hero
/// has gone, the party stays and a line says where that hero is (`World.Apart`). A second question asks where they are, when
/// the answer's own move does not say it.
module RPGGen.Core.PartyMove

/// The answer words. No two in one question share a two-letter prefix (Llm.parseOdds counts a token of two letters or
/// more for every answer it starts).
let all = "ALL"

let nobody = "NOBODY"
/// In a party of three or more: more than one has gone, and not all.
let some = "SOME"
let somewhereNew = "NEW"
let private numbers = [ "ONE"; "TWO"; "THREE"; "FOUR"; "FIVE"; "SIX"; "SEVEN"; "EIGHT" ]

/// A place somebody may have got to.
type Place =
    /// Made by the answer and not entered.
    | Made of name: string
    | Known of LocationId

type Question =
    {
        Here: LocationId
        /// The members who can walk. The fallen are carried.
        Walking: (CharacterId * string) list
        /// Where the answer's own moves take the party.
        Moved: LocationId option
        /// Places to choose from, each with its answer word and name.
        Places: (string * Place * string) list
        /// The hero who was away already.
        Apart: Apart option
    }

    /// The heroes who may have gone alone, each with an answer word; nobody when only one can walk.
    member question.Heroes =
        match question.Walking with
        | []
        | [ _ ] -> []
        | walking -> List.zip (List.truncate walking.Length numbers) (List.truncate numbers.Length walking)

    member question.WhoWords =
        [ all
          yield! question.Heroes |> List.map fst
          if question.Heroes.Length > 2 then
              some
          nobody ]

    member question.WhereWords = (question.Places |> List.map (fun (word, _, _) -> word)) @ [ somewhereNew ]

/// A new place for NEW, from its own small call (Settle.newPlace). Code adds the connection and the entering.
type Sketch =
    { Name: string
      Description: string
      Visual: string
      WayThere: string
      WayBack: string }

let private isMemberMove (world: World) (op: Op) =
    match op with
    | MoveCharacter(who, _) ->
        // Not a companion's own move (#224): that one is theirs alone (Mechanics.shapeMoves).
        world.Characters.TryFind who
        |> Option.exists (fun character -> character.Kind <> NonPlayer && character.Joined.IsNone)
    | _ -> false

let private isMove (world: World) (op: Op) = op.IsMoveParty || isMemberMove world op

/// Where the answer's own moves leave the party, by the rules; None when it stays.
let private movedTo (world: World) (ops: Op list) =
    let shaped, _, _ = Mechanics.shapeMoves world ops

    let context: Decide.Context =
        { Rng = Rng.seeded 1UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let after, _, _ =
        Decide.applyOps
            context
            world
            (shaped |> List.filter (fun op -> op.IsCreateLocation || op.IsAddExit || op.IsMoveParty))

    Some after.PartyLocation |> Option.filter (fun place -> place <> world.PartyLocation)

/// Places with their answer words, as many as there are words.
let withWords (places: (Place * string) list) =
    let places = List.truncate numbers.Length places

    List.zip (List.truncate places.Length numbers) places
    |> List.map (fun (word, (place, name)) -> word, place, name)

/// None when nothing is asked: in a fight, or with nobody who can walk.
let question (world: World) (ops: Op list) =
    let here = world.PartyLocation

    let walking =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life = Alive)
        |> List.map (fun character -> character.Id, character.Name)

    if world.Combat.IsSome || walking.IsEmpty then
        None
    else
        // Only a place joined to here (or to nothing, which code joins to here) is offered: entering one joined elsewhere
        // could fail Decide's route check, and a code-made move must never cause a repair.
        let joinedHere (location: NewLocation) =
            match location.ConnectTo with
            | None -> true
            | Some(Place text) ->
                let text = text.Trim().ToLowerInvariant()
                text = "here" || text = Id.location here

        let made =
            ops
            |> List.choose (function
                | CreateLocation location when not location.PartyEntersNow && joinedHere location ->
                    Some(Made location.Name, location.Name)
                | _ -> None)

        let nextDoor =
            world.Locations.TryFind here
            |> Option.map _.Exits
            |> Option.defaultValue []
            |> List.filter (fun way -> not (way.Tags.Contains "hidden") && way.To <> here)
            |> List.map _.To

        let known =
            Option.toList (world.Apart |> Option.bind _.Place) @ nextDoor
            |> List.distinct
            |> List.choose (fun id ->
                world.Locations.TryFind id
                |> Option.filter (fun place -> not (made |> List.exists (fun (_, name) -> name = place.Name)))
                |> Option.map (fun place -> Known id, place.Name))

        Some
            { Here = here
              Walking = walking
              Moved = movedTo world ops
              Places = withWords (made @ known)
              Apart = world.Apart }

type Who =
    | Everyone
    | Alone of CharacterId
    | Nobody
    /// Some of a party of three or more, or no clear answer: nothing changes.
    | Unclear

/// The least share an answer needs to change anything: the mean over the option orders of its share of the offered words. The
/// mean, not every order: a both-orders rule turned Gemma's order flips into STAY (12 Dec, docs/design/party-move.md
/// section 7).
let threshold = 0.7

/// Nobody has gone, so plainly that the other order is not asked (only where nothing in the answer moved).
let quiet = 0.95

/// Each word's mean share over the orders (`Odds.sharesInEveryOrder`); None when any order has no odds or too little
/// mass.
let meanShares (words: string list) (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder words odds
    |> Option.map (fun orders ->
        words
        |> List.map (fun word -> word, orders |> List.averageBy (fun order -> order word))
        |> Map.ofList)

/// Whether one order settles it: the state has the party where it was and together, and nobody has gone.
let settles (question: Question) (odds: Map<string, float> option) =
    question.Moved.IsNone
    && question.Apart.IsNone
    && meanShares question.WhoWords [ odds ] |> Option.exists (fun shares -> shares[nobody] >= quiet)

let who (question: Question) (odds: Map<string, float> option list) =
    meanShares question.WhoWords odds
    |> Option.bind (fun mean -> question.WhoWords |> List.tryFind (fun word -> mean[word] >= threshold))
    |> Option.map (fun word ->
        if word = all then
            Everyone
        elif word = nobody then
            Nobody
        else
            question.Heroes
            |> List.tryFind (fun (answer, _) -> answer = word)
            |> Option.map (snd >> fst >> Alone)
            |> Option.defaultValue Unclear)
    |> Option.defaultValue Unclear

/// Whether to ask where they are: somebody went, the answer's own moves do not say where, and there is a place to choose.
let asksWhere (question: Question) (who: Who) =
    question.Moved.IsNone && not question.Places.IsEmpty && (who.IsEveryone || who.IsAlone)

/// The second question's answer: the place with the highest mean share, Some None for NEW; None when there are no odds.
let where (question: Question) (odds: Map<string, float> option list) =
    meanShares question.WhereWords odds
    |> Option.map (fun mean ->
        let word = question.WhereWords |> List.maxBy (fun word -> mean[word])

        question.Places
        |> List.tryFind (fun (answer, _, _) -> answer = word)
        |> Option.map (fun (_, place, _) -> place))

/// What code does with the answer.
type Choice =
    | Leave
    /// The party goes where the story says: a place, or a new one to be sketched.
    | Go of Place option
    /// Nobody has gone: any move is taken out, and a hero who was away is back.
    | Stay
    /// One hero has gone: the party stays.
    | Ahead of CharacterId * Place option

/// `whereOdds`: empty when the second question was not asked.
let choose (question: Question) (who: Who) (whereOdds: Map<string, float> option list) =
    let place = where question whereOdds

    let choice =
        match who with
        | Unclear -> Leave
        | Nobody -> if question.Moved.IsSome || question.Apart.IsSome then Stay else Leave
        | Alone hero ->
            let known =
                question.Apart
                |> Option.filter (fun apart -> apart.Who = hero)
                |> Option.bind _.Place
                |> Option.map Known

            // The answer's own move, else the second question's, else where they were already.
            match question.Moved, place with
            | Some moved, _ -> Ahead(hero, Some(Known moved))
            | None, Some chosen -> Ahead(hero, chosen)
            | None, None -> Ahead(hero, known)
        | Everyone when question.Moved.IsSome -> Leave
        | Everyone when question.Places.IsEmpty -> Go None
        // Asked and not answered: no move is made on a guess.
        | Everyone -> place |> Option.map Go |> Option.defaultValue Leave

    match choice, question.Apart with
    // Nothing clear: the hero is still away, and this page counts (so the Resolver is not asked again and again).
    | Leave, Some apart when question.Moved.IsNone -> Ahead(apart.Who, apart.Place |> Option.map Known)
    | choice, _ -> choice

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

/// The answer without its party moves: a new place it entered stays made, joined to here if it was joined to nothing.
let private unmoved (world: World) (ops: Op list) =
    ops
    |> List.filter (isMove world >> not)
    |> List.map (function
        | CreateLocation location when location.PartyEntersNow ->
            CreateLocation
                { location with
                    PartyEntersNow = false
                    ConnectTo = location.ConnectTo |> Option.orElse (Some(Place "here")) }
        | other -> other)

/// People and things the answer makes "here" after its move are where the hero went, not where the party stays.
let private madeThere (world: World) (place: LocationId) (ops: Op list) =
    let isHere (text: string) = text.Trim().ToLowerInvariant() = "here"
    let there = Id.location place

    ops
    |> List.mapFold
        (fun gone op ->
            let moves =
                match op with
                | CreateLocation location -> location.PartyEntersNow
                | op -> isMove world op

            let op' =
                match op with
                | CreateCharacter person when gone && person.Place |> (fun (Place text) -> isHere text) ->
                    CreateCharacter { person with Place = Place there }
                | CreateItem item when gone && item.Destination |> (fun (Destination text) -> isHere text) ->
                    CreateItem
                        { item with
                            Destination = Destination there }
                | other -> other

            op', gone || moves)
        false
    |> fst

/// Enter the first place the answer made with this name, joined to "here" if it was joined to nothing.
let private entering (name: string) (ops: Op list) =
    ops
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
    |> fst

/// The id a place the answer made will have.
let private idOf (world: World) (ops: Op list) (place: Place) =
    match place with
    | Known id -> Some id
    | Made name -> movedTo world (entering name (ops |> List.filter (isMove world >> not)))

/// The answer's ops with the choice made: None when nothing changes. The answer's MoveParty and party members'
/// MoveCharacter ops go. A move goes where the first MoveParty stood, so ops before it happen where the party was and
/// ops after it where it arrives (at the end if there was none). `sketched`: the new place for `Go None`.
let rewrite (world: World) (ops: Op list) (choice: Choice) (sketched: Op option) =
    match choice with
    | Leave -> None
    | Go(Some(Made name)) -> Some(entering name (ops |> List.filter (isMove world >> not)))
    | Go place ->
        place
        |> Option.bind (function
            | Known id -> Some(MoveParty id)
            | Made _ -> None)
        |> Option.orElse sketched
        |> Option.map (fun move ->
            let before, after =
                match ops |> List.tryFindIndex _.IsMoveParty with
                | Some index -> List.splitAt index ops
                | None -> ops, []

            (before |> List.filter (isMove world >> not))
            @ [ move ]
            @ (after |> List.filter (isMove world >> not)))
    | Stay ->
        Some(
            unmoved world ops
            @ [ if world.Apart.IsSome then
                    Reunite ]
        )
    | Ahead(hero, place) ->
        let there = place |> Option.bind (idOf world ops)

        let kept =
            match there with
            | Some id -> madeThere world id ops
            | None -> ops

        Some(unmoved world kept @ [ GoAhead(hero, there) ])
