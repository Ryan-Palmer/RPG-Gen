/// A thing that somebody hands the party and the answer never makes (#474, docs/design/never-made-gift.md): asked for bread
/// the story does not hold, the Resolver moves a hero's sword instead, for a move needs a thing that exists. Code drops that
/// move (`LetGo`, `BetweenHeroes`), and here says when the drop is a sign that something new was meant.
module RPGGen.Core.NeverMade

let private asNew =
    "if instead somebody hands over a thing that is not in the state yet, it is new: make it with CreateItem, in the hands of the one who gets it; if nobody does, leave this op out"

/// Does the op put a thing in a member's hands or pack?
let private toMember (world: World) =
    function
    | TransferItem(_, Destination target) ->
        Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)
    | _ -> false

/// Does the answer make a thing, or give a member one that exists?
let gives (world: World) (ops: Op list) = ops |> List.exists (fun op -> op.IsCreateItem || toMember world op)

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
