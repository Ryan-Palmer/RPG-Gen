/// Coin that is only spoken of (evening 8, docs/design/coin-said.md). Code tells it from the player's line and
/// the log alone; where it cannot, the answer stands.
module RPGGen.Core.CoinSaid

open System.Text.RegularExpressions

/// Why coin was left out, for the log.
let paidBefore = "the player's words only tell of this coin, which was paid before"

let notAgreed =
    "the price is named on this page for the first time, and the player has not agreed to it"

let private words pattern = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The line's sentences that name a sum of money, each with its sums.
let private priced (input: string) =
    Regex.Split(input, @"(?<=[.!?;])[""”’']*\s+")
    |> Array.toList
    |> List.map (fun sentence -> sentence, Text.sumsInOrder sentence)
    |> List.filter (snd >> List.isEmpty >> not)

/// A cost that is behind them: "five gold it cost us".
let private costUs =
    words @"\b(?:it|that|this|they|which)(?:\s+has|\s+have|['’]s)?(?:\s+already)?\s+cost\s+(?:us|me)\b"

/// A payment that is behind them, or is made just now: only the log can tell. "You have my ten gold", "we paid four of our own".
let private paidUp =
    words
        @"\byou(?:\s+already)?(?:['’]ve|\s+have|\s+had|\s+got|\s+took)(?:\s+already)?(?:\s+(?:had|got|taken))?\s+(?:my|our)\b|\b(?:I|we)(?:['’]ve|\s+have)?(?:\s+already)?\s+(?:paid|gave|given)\b"

let private inParty (world: World) who = List.contains who world.Party

/// The line pays or buys as well, or tells of a second payment.
let private paysNow =
    words
        @"\b(?:pays?|buys?|purchas\w*|hires?|orders?|offers?|another|again|more|here(?:['’]s|\s+is|\s+are)|as well|too)\b"

/// What the heroes paid on the last pages, not where that page's coin went to other people than `takers` alone.
let private paidLately (world: World) (pages: Page list) (takers: CharacterId list) =
    pages
    |> List.skip (max 0 (pages.Length - 5))
    |> List.collect (fun page ->
        let coin =
            Evolve.pageEvents page
            |> List.choose (function
                | GoldChanged(who, gold) -> Some(who, gold)
                | _ -> None)

        let got = coin |> List.filter (fun (who, gold) -> gold > 0 && not (inParty world who)) |> List.map fst

        let isTheirs = got.IsEmpty || takers.IsEmpty || got |> List.exists (fun who -> List.contains who takers)

        [ for who, gold in coin do
              if isTheirs && gold < 0 && inParty world who then
                  -gold ])

/// Every sum of the line is one that the heroes have paid before: they are not charged for it again. An answer charges it whole, or what is left in
/// the purse. The answer without those charges and what somebody gets for them, and that coin.
let alreadyPaid (world: World) (pages: Page list) (input: string) (ops: Op list) : Op list * Op list =
    let priced = priced input

    let takers =
        (ops
         |> List.choose (function
             | ChangeGold(who, gold) when gold > 0 && not (inParty world who) -> Some who
             | _ -> None))
        @ (Asked.company world
           |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) input)
           |> List.map _.Id)

    let paid = paidLately world pages takers

    let isBehind (sentence: string, sums: int list) =
        costUs.IsMatch sentence
        || (paidUp.IsMatch sentence && sums |> List.forall (fun sum -> List.contains sum paid))

    let sums = priced |> List.collect snd

    let isAgain =
        function
        | ChangeGold(who, gold) when gold < 0 && inParty world who ->
            List.contains -gold sums
            || (world.Characters.TryFind who |> Option.exists (fun payer -> payer.Purse = -gold)
                && sums |> List.exists (fun sum -> sum > -gold))
        | _ -> false

    let again = ops |> List.filter isAgain

    if again.IsEmpty || paysNow.IsMatch input || not (List.forall isBehind priced) then
        ops, []
    else
        let charged =
            again
            |> List.choose (function
                | ChangeGold(_, gold) -> Some -gold
                | _ -> None)

        ops
        |> List.partition (fun op ->
            match op with
            | ChangeGold(who, gold) when gold > 0 && not (inParty world who) -> not (List.contains gold charged)
            | _ -> not (List.contains op again))

/// The line agrees to something, or orders it: its price may follow.
let private agrees =
    words
        @"\b(?:yes|aye|yeah|agree\w*|accepts?|deal|done|very well|fine|all right|alright|okay|ok|gladly|whatever|orders?|ordering|takes?|taking|trade\w*|bargain\w*|haggl\w*|board|passage|rooms?|meals?|suppers?|stews?|ales?|drinks?|wine)\b"

/// Somebody names a price in their reply, for the first time, and the answer has a hero pay it at once, for nothing that comes: the player has not
/// said yes. Not before an enemy, who may be bought off. The answer without that coin, and the coin.
let unasked (world: World) (pages: Page list) (input: string) (reply: Reply option) (ops: Op list) : Op list * Op list =
    let told =
        pages
        |> List.skip (max 0 (pages.Length - 2))
        |> List.map (fun page -> $"{page.Input} {page.Beat} {page.Narration}")
        |> String.concat " "
        |> Text.sums

    let isFor (op: Op) =
        not op.IsChangeGold
        && (Sales.exchanges op
            || op.IsPayPromise
            || op.IsKeepPromise
            || op.IsPromiseReward
            || op.IsTendWound
            || op.IsCompleteQuest
            || op.IsStartQuest)

    match reply with
    | Some { Who = ReplierId seller; Says = says } when
        not (inParty world (CharacterId seller))
        && (Text.sums input).IsEmpty
        && not (JobCoin.isTold input || agrees.IsMatch input)
        && not (List.exists isFor ops)
        && not (CoinKept.isEnemyHere world)
        ->
        let named = Text.sums says - told

        let charged =
            ops
            |> List.choose (function
                | ChangeGold(who, gold) when gold < 0 && inParty world who -> Some -gold
                | _ -> None)

        if not charged.IsEmpty && named.Contains(List.sum charged) then
            ops |> List.partition (_.IsChangeGold >> not)
        else
            ops, []
    | _ -> ops, []
