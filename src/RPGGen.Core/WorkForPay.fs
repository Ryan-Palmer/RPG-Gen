/// The player offers to do a job for a sum (#587): "they will see to the rats for five gold". The Resolver sometimes takes that sum
/// from the hero who offers.
module RPGGen.Core.WorkForPay

open System.Text.RegularExpressions

let private offers =
    Regex(
        @"\b(see to|clear|deal with|get rid|rid|guard|handle|take care of|kill|catch|hunt|chase|drive|look into|fix|mend|repair|fetch|find|deliver|escort|clean|do (it|the job|the work)|take (the|this|that) (job|work))\b[^.;!?]*\bfor (?<sum>[\w-]+(?: [\w-]+)?) (gold|silver|coppers?|coins?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that give coin: then the sum may be the hero's own to pay.
let private spends =
    Regex(
        @"\b(pay|pays|paying|gives?|hires?|buys?|spends?|bribes?|offers? (him|her|them|\w+) [\w-]+ (gold|silver|coins?)|(asks?|tells?|wants?) (?!for\b|to\b)\w+)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The answer without coin that goes from a hero to anybody, where the words offer the heroes' own work for it.
let unpaid (world: World) (input: string) (ops: Op list) : Op list =
    let inParty who = List.contains who world.Party

    let isCharged =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> inParty who && gold < 0
            | _ -> false)

    if isCharged && offers.IsMatch input && not (spends.IsMatch input) then
        ops
        |> List.filter (function
            | ChangeGold(who, gold) -> if inParty who then gold > 0 else gold < 0
            | _ -> true)
    else
        ops
