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
        + @"|donat\w*|tips?|tipped|afford\w*|wager\w*|bets?|spend\w*|spent|charg\w+|rewards?|ransom\w*|tribute|tithe\w*|settl\w*\s+(?:up|the|what|with)|bills?|crowns?|pieces?(?!\s+of)|cash|stakes?|ante|platinum|electrum|pp|alms|worth"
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

/// The words of the pile's name, one or more of them; empty for a name with none.
let private namesOf (pile: Item) =
    Cues.namingWords (Cues.ownName pile)
    |> List.map (fun word -> Regex.Escape(Regex.Replace(word, "s$", "")) + "s?")
    |> String.concat "|"

/// The words say so many of this pile: "3 bandages", "three of her iron spikes", or "three of them" once the pile was named. Not "the two guards
/// torches" nor "the two of us light torches": at most one describing word stands between.
let private counts (said: string) (pile: Item) (number: int) =
    let named = namesOf pile

    if named = "" then
        false
    else
        let after =
            Regex(
                $@"\G\s+(?:of\s+(?:his|her|their|my|our|the|these|those)\s+)?(?:(?!(?:for|with|by|at|on|in|to|and|or|of|men|women|people|children)\b)[\w'’-]*[^\Ws]\s+)?(?:{named})\b",
                RegexOptions.IgnoreCase
            )

        let ofThem = Regex(@"\G\s+of\s+(?:them|these|those)\b", RegexOptions.IgnoreCase)
        let pileNamed = wordOf named

        counted.Matches said
        |> Seq.exists (fun found ->
            let next = found.Index + found.Length

            valueOf found.Groups["count"].Value = Some number
            && (after.IsMatch(said, next) || (ofThem.IsMatch(said, next) && pileNamed.IsMatch said[.. found.Index])))

/// The answer without a hero's gold that is only the number of their things that the player's words give, and the ops left out: one for a pile
/// that an order of the same answer is about. The gold goes when the words, the page or the page before (`earlier`: its line, its beat and what was said aloud) speak of money, when the
/// answer has gold for anybody, moves the party (a fare) or has something that a hero could have for it, or when so much was promised.
/// `world`: before the answer's ops; `page`: all that the answer tells, the person's reply too. Not for a round page: its orders are the dice's.
let drop (world: World) (earlier: string) (input: string) (page: string) (ops: Op list) : Op list * Op list =
    let party who = List.contains who world.Party
    let isWith target = Denials.holderOf world Set.empty target |> Option.exists party

    let isDeal =
        ops
        |> List.exists (function
            | ChangeGold(_, gold) -> gold > 0
            | CreateItem { Destination = Destination target } -> isWith target
            | TransferItem(item, Destination target) -> isWith target && not (isWith (Id.item item))
            | MoveParty _
            | PayPromise _
            | CompleteQuest _
            | TendWound _ -> true
            | Heal(who, _, _) -> party who
            | CreateLocation place -> place.PartyEntersNow
            | _ -> false)

    let isAbout (pile: Item) op =
        match op with
        | TransferItem(id, _)
        | DestroyItem(id, _)
        | UpdateDescription(EntityRef.Item id, _) -> id = pile.Id
        // The part that is only made: "Offering Candle" of her candles.
        | CreateItem spec -> namesOf pile <> "" && (wordOf (namesOf pile)).IsMatch spec.Name
        | _ -> false

    let isOwed sum = world.Promises |> Seq.exists (fun promise -> promise.Open && promise.Amount = sum)

    /// The hero's pile that so much gold is the number of.
    let pileOf op =
        match op with
        | ChangeGold(who, gold) when gold < 0 && party who && not (isOwed -gold) ->
            world.Items.Values
            |> Seq.tryFind (fun item ->
                item.Quantity > 1
                && not (item.Tags.Contains "destroyed")
                && World.keeperOf world item = Some who
                && List.exists (isAbout item) ops
                && counts input item -gold)
        | _ -> None

    if
        isDeal
        || world.Ransom.IsSome
        || wanted.IsMatch input
        || [ input; page; earlier ] |> List.exists money.IsMatch
    then
        ops, []
    else
        let left =
            ops
            |> List.indexed
            |> List.choose (fun (index, op) -> pileOf op |> Option.map (fun pile -> pile.Id, index))
            |> List.distinctBy fst
            |> List.map snd
            |> Set.ofList

        let gone, kept = ops |> List.indexed |> List.partition (fst >> left.Contains)
        List.map snd kept, List.map snd gone
