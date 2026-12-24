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

let private isOwnAct (action: PlannedAction) = not (action.Kind.IsFlee || isBonusFeature action.Kind)

let private flees (actions: PlannedAction list) id =
    actions |> List.exists (fun action -> action.Actor = id && action.Kind.IsFlee)

/// Whether these orders take the party out: they name an exit, or the only acts in them are to run. Not when a member
/// gives up the fight: nobody runs from a surrender.
let private goes (answer: Orders.RoundOrders) (actions: PlannedAction list) =
    not (List.exists _.Kind.IsYield actions)
    && (answer.Leave.IsSome || (List.exists _.Kind.IsFlee actions && not (List.exists isOwnAct actions)))

/// The members to ask about, each "go or stay?", when the orders take the party out: one with an act of their own that
/// the player asked for, or one whom the words name and the orders forget. One who runs, or whom nobody names, is not
/// asked: they go.
let asked (world: World) (input: string) (members: CharacterId list) (answer: Orders.RoundOrders) =
    let actions = answer.Orders |> List.collect Orders.toActions

    if not (goes answer actions) then
        []
    else
        let meant = Mechanics.dropUnasked world input actions

        members
        |> List.filter (fun id ->
            let own (given: PlannedAction list) =
                given |> List.exists (fun action -> action.Actor = id && isOwnAct action)

            not (flees actions id)
            && (own meant || (not (own actions) && Mechanics.names world.Characters[id] input)))

/// The stored actions for the round: each order's (`Orders.toActions`), then, when the party leaves, a Flee for each of
/// `members` (those who can act) whose order was another act or who had none. `stay`: the members who stay behind
/// (`asked`, and the answer was not a clear "go"); then nobody leaves, and nor do they when the orders name no exit and one
/// runs while another acts. Whoever would run is turned down, with who stayed as the reason.
let actions
    (world: World)
    (members: CharacterId list)
    (stay: CharacterId list)
    (answer: Orders.RoundOrders)
    : PlannedAction list =
    let given = answer.Orders |> List.collect Orders.toActions
    let leaves = goes answer given

    let held =
        if leaves then
            stay
        elif given |> List.exists _.Kind.IsFlee then
            members
            |> List.filter (fun id -> given |> List.exists (fun action -> action.Actor = id && isOwnAct action))
        else
            []

    match held, answer.Leave with
    | [], Some _ when not leaves -> given
    | [], None -> given
    | [], Some exit ->
        given
        @ (members
           |> List.filter (flees given >> not)
           |> List.map (fun id ->
               { PlannedAction.Actor = id
                 Intent = "leaves with the party"
                 Kind = Flee(Id.ofExit exit) }))
    | _ ->
        let reason = Impossible(staying world held)

        if given |> List.exists _.Kind.IsFlee then
            given
            |> List.map (fun action -> if action.Kind.IsFlee then { action with Kind = reason } else action)
            |> List.distinct
        else
            // Nobody has an order to run, so the reason goes beside someone's own act: it must cost nobody a turn.
            let acting =
                members
                |> List.filter (fun id -> given |> List.exists (fun action -> action.Actor = id && isOwnAct action))

            let teller =
                acting
                |> List.tryFind (fun id -> not (List.contains id held))
                |> Option.orElse (List.tryHead acting)

            given
            @ (teller
               |> Option.map (fun id ->
                   { PlannedAction.Actor = id
                     Intent = "leaves with the party"
                     Kind = reason })
               |> Option.toList)
