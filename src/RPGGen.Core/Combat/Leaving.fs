/// Who goes when a round's orders take the party out of a fight (#397, docs/design/disengage.md): the party never
/// splits, so one hero who stays keeps everyone in it.
module RPGGen.Core.Leaving

let private stayed = "so the party does not leave"

/// Why nobody left, as the page tells it: "Bram stays, so the party does not leave".
let private staying (world: World) (who: CharacterId list) =
    let names =
        who
        |> List.map (fun id ->
            world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id))

    let verb = if names.Length = 1 then "stays" else "stay"
    $"{Names.joinAnd names} {verb}, {stayed}"

/// Whether a refusal says that someone stayed.
let tellsWhoStayed (reason: string) = reason.EndsWith stayed

/// Whether an order uses the member's action, so that they cannot Disengage as well (#397). Words, a drunk potion, a
/// Bonus Action feature and an act the rules forbid leave the action free.
let takesAction (order: PlannedAction) =
    match order.Kind with
    | Flee _
    | NoRoll _
    | Impossible _ -> false
    | kind -> not (isBonusFeature kind)

/// Which of a member's orders is their act as the party leaves, the lowest first: an act comes before the leaving, and a
/// forbidden one is never played in its place.
let rank (order: PlannedAction) =
    if takesAction order then 0
    elif order.Kind.IsNoRoll then 1
    elif order.Kind.IsFlee then 2
    else 3

let private isOwnAct (action: PlannedAction) = not (action.Kind.IsFlee || isBonusFeature action.Kind)

let private flees (actions: PlannedAction list) id =
    actions |> List.exists (fun action -> action.Actor = id && action.Kind.IsFlee)

let private acts (actions: PlannedAction list) id =
    actions |> List.exists (fun action -> action.Actor = id && isOwnAct action)

/// The members whose action in `meant` is something else, with no order to run. One who only talks, or tries what the rules
/// forbid, does not keep the party here unasked.
let private others (meant: PlannedAction list) (members: CharacterId list) =
    members
    |> List.filter (fun id ->
        meant |> List.exists (fun action -> action.Actor = id && takesAction action) && not (flees meant id))

/// Whether these orders take the party out: they name an exit, or one runs and nobody else has an act. `meant`: the orders
/// the player asked for (`Mechanics.dropUnasked`), so that one of the model's own making keeps nobody. Not when a member
/// gives up the fight: nobody runs from a surrender.
let private goes (answer: Orders.RoundOrders) (members: CharacterId list) (meant: PlannedAction list) =
    not (List.exists _.Kind.IsYield meant)
    && (answer.Leave.IsSome || (List.exists _.Kind.IsFlee meant && (others meant members).IsEmpty))

/// The members to ask about, each "go or stay?", when the orders take the party out: one with an act of their own that
/// the player asked for, or one whom the words name and the orders forget. One who runs, or whom nobody names, is not
/// asked: they go.
let asked (world: World) (input: string) (members: CharacterId list) (answer: Orders.RoundOrders) =
    let given = answer.Orders |> List.collect Orders.toActions
    let meant = Mechanics.dropUnasked world input given

    if not (goes answer members meant) then
        []
    else
        members
        |> List.filter (fun id ->
            not (flees given id)
            && (acts meant id || (not (acts given id) && Mechanics.names world.Characters[id] input)))

/// The stored actions for the round: each order's (`Orders.toActions`), then, when the party leaves, a Flee for each of
/// `members` (those who can act) whose order was another act or who had none. `stay`: the members who stay behind
/// (`asked`, and the answer was not a clear "go"); then nobody leaves, and nor do they when the orders name no exit and one
/// runs while another acts. Whoever would run is turned down, with who stayed as the reason. The exit the orders name is
/// everyone's: the party leaves by one way.
let actions
    (world: World)
    (input: string)
    (members: CharacterId list)
    (stay: CharacterId list)
    (answer: Orders.RoundOrders)
    : PlannedAction list =
    let given = answer.Orders |> List.collect Orders.toActions
    let meant = Mechanics.dropUnasked world input given
    let leaves = goes answer members meant

    let held =
        if leaves then stay
        elif meant |> List.exists _.Kind.IsFlee then others meant members
        else []

    match held, answer.Leave with
    | [], Some _ when not leaves -> given
    | [], None -> given
    | [], Some exit ->
        let toward = Flee(Id.ofExit exit)

        (given
         |> List.map (fun action -> if action.Kind.IsFlee then { action with Kind = toward } else action))
        @ (members
           |> List.filter (flees given >> not)
           |> List.map (fun id ->
               { PlannedAction.Actor = id
                 Intent = "leaves with the party"
                 Kind = toward }))
    | first :: _, _ ->
        let why = staying world held

        let turnedDown =
            given
            |> List.map (fun action -> if action.Kind.IsFlee then { action with Kind = Impossible why } else action)
            |> List.distinct

        // With no order to run, or only one that the player never asked for, the reason goes beside the act of the first who
        // stays. One who has no act keeps on guard, so that the reason is not all they do.
        if
            Mechanics.dropUnasked world input turnedDown
            |> List.exists (fun action -> action.Kind = Impossible why)
        then
            turnedDown
        else
            let beside kind =
                { PlannedAction.Actor = first
                  Intent = "stays in the fight"
                  Kind = kind }

            turnedDown
            @ [ if not (acts given first) then
                    beside (Dodge "no order given")
                beside (Impossible why) ]
