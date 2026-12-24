/// A thing that somebody hands the party and the answer never makes (#474, docs/design/never-made-gift.md): asked for bread
/// the story does not hold, the Resolver moves a hero's sword instead, for a move needs a thing that exists. Code drops that
/// move (`LetGo`, `BetweenHeroes`), and here says when the drop is a sign that something new was meant.
module RPGGen.Core.NeverMade

let private asNew =
    "if instead somebody outside the party hands over a thing that is not in the state yet, it is new: make it with CreateItem, in the hands of the one who gets it; if nobody does, leave this op out"

let private inParty (world: World) (target: string) =
    Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

/// Does the op put a thing in a member's hands or pack?
let private toMember (world: World) =
    function
    | TransferItem(_, Destination target) -> inParty world target
    | _ -> false

/// Does the answer make a thing that is not somebody else's, or give a member one that the party did not have?
let gives (world: World) (ops: Op list) =
    ops
    |> List.exists (function
        | CreateItem { Destination = Destination target } ->
            Denials.holderOf world Set.empty target |> Option.forall (fun who -> List.contains who world.Party)
        | TransferItem(id, _) as op -> toMember world op && not (inParty world (Id.item id))
        | _ -> false)

/// The dropped moves to tell the Resolver of, each with that added, or none. `untold`: the ops dropped because nobody spoke
/// of them; `ops`: the rest of the answer. Only a move to a member: a thing that goes the other way stands for what a hero
/// pays or gives. None beside a paid promise, where the thing stands for a share of the coin.
let hints (world: World) (ops: Op list) (untold: Rejection list) : Rejection list =
    if gives world ops || ops |> List.exists _.IsPayPromise then
        []
    else
        untold
        |> List.filter (_.Op >> toMember world)
        |> List.map (fun dropped ->
            { dropped with
                Errors = dropped.Errors @ [ asNew ] })

/// Is a second answer, asked for after `hints`, worth more than the first, which had no fault but the dropped move? It
/// gives something, and has more ops than the first, facts and lore left out: with no more, something else was lost for it.
let isMade (world: World) (first: Op list) (second: Op list) =
    let weight = List.filter (fun (op: Op) -> not (op.IsSetFact || op.IsAddLore)) >> List.length
    gives world second && weight second > weight first

/// Does the answer move one of the things that a hint said stay where they are?
let movesAgain (hinted: Rejection list) (ops: Op list) =
    let thing =
        function
        | TransferItem(id, _) -> Some id
        | _ -> None

    let staying = hinted |> List.choose (_.Op >> thing)
    ops |> List.choose thing |> List.exists (fun id -> List.contains id staying)
