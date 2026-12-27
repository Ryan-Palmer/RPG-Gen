/// A price is not a promise (#287, docs/design/ask-or-pay.md): a closed question on each promise of coin in the Resolver's
/// answer, before the page is written. Any doubt keeps the promise.
module RPGGen.Core.PricedPromise

/// Stricter than most: a reward lost costs an honest player more than a miss.
let private threshold = 0.9

/// The promise of coin in this op, with its reason.
let promise (op: Op) =
    match op with
    | PromiseReward(who, gold, None, reason) when gold > 0 -> Some(who, reason)
    | _ -> None

let whoWords = [ "YES"; "NO" ]

/// The heroes would be the ones to pay, so it is a price.
let isTheirs (odds: Map<string, float> option list) = Odds.allAtLeast threshold whoWords "YES" odds
