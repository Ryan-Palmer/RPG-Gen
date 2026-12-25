/// Asking is not buying, and a price is not a promise (#490, #287, docs/design/ask-or-pay.md): two closed questions on the
/// Resolver's answer, before the page is written. Any doubt leaves the answer as it is.
module RPGGen.Core.AskOrPay

/// Stricter than most: a purchase or a reward lost costs an honest player more than a miss.
let private threshold = 0.9

/// Coin moves in this answer, whoever has it: a sale is sometimes written as the seller's gain alone.
let movesCoin (ops: Op list) =
    ops
    |> List.exists (function
        | ChangeGold _
        | TendWound _ -> true
        | _ -> false)

/// A member pays, or somebody outside the party gains coin: a sale is sometimes written as the seller's
/// gain alone. The party's own gain is no sale: it may be a reward collected.
let sells (world: World) (ops: Op list) =
    let inParty who = List.contains who world.Party

    ops
    |> List.exists (fun op ->
        match op with
        | ChangeGold(who, gold) when gold > 0 -> not (inParty who)
        | _ -> Op.payer op |> Option.exists inParty)

/// Do the player's words part with coin, only ask, or neither?
let payWords = [ "PAY"; "NOT"; "OTHER" ]

let onlyAsks (odds: Map<string, float> option list) = Odds.allAtLeast threshold payWords "NOT" odds

/// The answer with no sale: no coin moves, and nothing is handed over or made for the party beside it. An answer without one
/// (`sells`) stays as it is, gifts and rewards too.
let unpaid (world: World) (ops: Op list) =
    let holder target = Denials.holderOf world Set.empty target
    let inParty who = List.contains who world.Party
    let toMember (Destination target) = holder target |> Option.exists inParty

    if sells world ops then
        ops
        |> List.filter (function
            | CreateItem item -> not (toMember item.Destination)
            | TransferItem(item, toward) ->
                not (toMember toward && holder (Id.item item) |> Option.exists (inParty >> not))
            | ChangeGold _
            | TendWound _ -> false
            | _ -> true)
    else
        ops

/// The promise of coin in this op, with its reason.
let promise (op: Op) =
    match op with
    | PromiseReward(who, gold, None, reason) when gold > 0 -> Some(who, reason)
    | _ -> None

let whoWords = [ "YES"; "NO" ]

/// The heroes would be the ones to pay, so it is a price.
let isTheirs (odds: Map<string, float> option list) = Odds.allAtLeast threshold whoWords "YES" odds
