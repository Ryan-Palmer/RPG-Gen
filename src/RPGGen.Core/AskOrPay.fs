/// Asking is not buying, and a price is not a promise (#490, #287, docs/design/ask-or-pay.md): two closed questions on the
/// Resolver's answer, before the page is written. Any doubt leaves the answer as it is.
module RPGGen.Core.AskOrPay

/// Stricter than most: a purchase or a reward lost costs an honest player more than a miss.
let private threshold = 0.9

/// A member pays coin in this answer.
let pays (world: World) (ops: Op list) =
    ops |> List.exists (Op.payer >> Option.exists (fun who -> List.contains who world.Party))

/// Do the player's words part with coin, only ask, or neither?
let payWords = [ "PAY"; "NOT"; "OTHER" ]

let onlyAsks (odds: Map<string, float> option list) = Odds.allAtLeast threshold payWords "NOT" odds

/// The answer with no member paying, and with nothing handed over or made for the party beside a payment: what is given for
/// nothing stays only when nobody paid.
let unpaid (world: World) (ops: Op list) =
    let holder target = Denials.holderOf world Set.empty target
    let inParty who = List.contains who world.Party
    let toMember (Destination target) = holder target |> Option.exists inParty

    if pays world ops then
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

/// The one who "pays" is the one who does, gives or sells it.
let isTheirs (odds: Map<string, float> option list) = Odds.allAtLeast threshold whoWords "YES" odds
