/// The number of things written as gold (#611, docs/design/one-of-many.md): no op that moves a thing has a number, so "give the tinker 3
/// bandages" came with 3 gold from Hilde. Read from the words and the log alone. A real payment held back is the worse fault, so any sign
/// of one lets the gold go.
module RPGGen.Core.CountAsGold

open System.Text.RegularExpressions

/// Why the gold is left out, in the page's log.
let reason = "this is the number of things that go, not a payment; no gold moves"

let private wordOf pattern = Regex($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Money, a price or a deal is spoken of.
let private money =
    wordOf (
        @"gold|gp|sp|cp|silvers?|coppers?|coins?|coinage|money|purses?|pric\w+|pay\w*|paid|costs?|fees?|fares?|tolls?|tax\w*|fines|fined|buy\w*|bought|purchas\w*|sell\w*|sold"
        + @"|trad(?:e|es|ed|ing)|deals?|bargain\w*|haggl\w*|barter\w*|in exchange|swap\w*|brib\w*|wages?|debts?|ow(?:e|es|ed|ing)|rent\w*|hir(?:e|es|ed|ing)"
        + @"|donat\w*|tips?|tipped|afford\w*|wager\w*|bets?|spend\w*|spent|charg\w+|rewards?|ransom\w*|tribute|tithe\w*"
    )

/// Somebody asks for the things, so they may have a price: "asks Rosa for two candles".
let private wanted =
    wordOf "ask\w*|order\w*|request\w*|beg|begs|begging|wants?|needs?|have|get|gets|another|more"

let private counted =
    Regex($@"\b(?<count>{Text.number}|both|a couple|a dozen)\b", RegexOptions.IgnoreCase)

let private valueOf (count: string) =
    match count.ToLowerInvariant() with
    | "both"
    | "a couple" -> Some 2
    | "a dozen" -> Some 12
    | count -> Text.numberOf count

/// The words say so many of this pile: "3 bandages", "three of her iron spikes", or "three of them" once the pile was named.
let private counts (said: string) (pile: Item) (number: int) =
    let named =
        Cues.namingWords (Cues.ownName pile)
        |> List.map (fun word -> Regex.Escape(Regex.Replace(word, "s$", "")) + "s?")
        |> String.concat "|"

    if named = "" then
        false
    else
        let after =
            Regex(
                $@"\G\s+(?:(?!(?:for|with|by|at|on|in|to|and|or)\b)[\w'’-]+\s+){{0,3}}?(?:{named})\b",
                RegexOptions.IgnoreCase
            )

        let ofThem = Regex(@"\G\s+of\s+(?:them|these|those)\b", RegexOptions.IgnoreCase)
        let pileNamed = wordOf named

        counted.Matches said
        |> Seq.exists (fun found ->
            let next = found.Index + found.Length

            valueOf found.Groups["count"].Value = Some number
            && (after.IsMatch(said, next) || (ofThem.IsMatch(said, next) && pileNamed.IsMatch said[.. found.Index])))

/// The answer without a hero's gold that is only the number of their things that the player's words give, and the ops left out. The gold goes
/// when the words, the page or the page before (`earlier`) speak of money, when the answer has gold for anybody, or has something that a hero could
/// have for it, or when so much was promised. `world`: before the answer's ops. Not for a round page: its orders are the dice's.
let drop (world: World) (earlier: string) (input: string) (beat: string) (ops: Op list) : Op list * Op list =
    let party who = List.contains who world.Party

    let isDeal =
        ops
        |> List.exists (function
            | ChangeGold(_, gold) -> gold > 0
            | CreateItem { Destination = Destination target } ->
                Denials.holderOf world Set.empty target |> Option.exists party
            | TransferItem(item, Destination target) ->
                Denials.holderOf world Set.empty target |> Option.exists party
                && not (Denials.holderOf world Set.empty (Id.item item) |> Option.exists party)
            | PayPromise _
            | CompleteQuest _
            | TendWound _ -> true
            | _ -> false)

    let isOwed sum =
        (Text.sums earlier).Contains sum
        || world.Promises |> Seq.exists (fun promise -> promise.Open && promise.Amount = sum)

    let isCount op =
        match op with
        | ChangeGold(who, gold) when gold < 0 && party who ->
            not (isOwed -gold)
            && world.Items.Values
               |> Seq.exists (fun item ->
                   item.Quantity > 1
                   && not (item.Tags.Contains "destroyed")
                   && World.keeperOf world item = Some who
                   && counts input item -gold)
        | _ -> false

    if isDeal || world.Ransom.IsSome || money.IsMatch input || money.IsMatch beat || wanted.IsMatch input then
        ops, []
    else
        ops |> List.filter (isCount >> not), ops |> List.filter isCount
