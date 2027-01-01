/// Coin that is only spoken of (evening 8, docs/design/coin-said.md). Code tells it from the player's line and
/// the log alone; where it cannot, the answer stands.
module RPGGen.Core.CoinSaid

open System.Text.RegularExpressions

/// Why coin was left out, for the log.
let paidBefore = "the player's words only tell of this coin, which was paid before"

let notAgreed =
    "the price is named on this page for the first time, and the player has not agreed to it"

let notBack = "nobody takes back what they paid the party for a job"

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

/// The line parts with something in any way: by a payment, or by what hands, purses and tables do. "Our pay" is none.
let private parts =
    words
        @"\b(?:pays|paying|repa\w+|refund\w*|(?<!\b(?:the|our|my|your|his|her|their|its|this|that|of|for|good|fair|fine|honest|much|more|extra|full)\s)pay|buy\w*|bought|purchas\w*|hir(?:e|es|ing)|rent(?:s|ing)?|tip(?:s|ping)?|bet(?:s|ting)?|wager\w*|stakes?|donat\w*|spend\w*|settl\w*|owe[sd]?|owing|debts?|gives?|giving|(?<!\b(?:the|our|my|your|his|her|their|its|a|one|each|either|both|in|by|at)\s)hand(?:s|ing)?|return(?:s|ing)?|offer\w*|slip(?:s|ping)?|press(?:es|ing)?|push(?:es|ing)?|slid(?:e|es|ing)|toss\w*|flip\w*|throw\w*|drop(?:s|ping)?|leav(?:e|es|ing)|put(?:s|ting)?|lay(?:s|ing)?|set(?:s|ting)?|plac(?:e|es|ing)|pour(?:s|ing)?|empt(?:y|ies|ying)|stack\w*|pass(?:es|ing)?|tuck\w*|count(?:s|ing)?\s+(?:out|off|back|down|[\w ]{0,20}\b(?:into|onto))|roll(?:s|ing)?|nudg\w*|shov\w*|dump\w*|fish(?:es|ing)?|dig(?:s|ging)?|part(?:s|ing)?\s+with|let\s+\w+\s+(?:keep|have)|keeps?|back|here(?:['’]s|\s+is|\s+are|\s+you)|for\s+you(?!r)|yours|i['’]ll|we['’]ll|have\s+(?:a|an|some|this|these|it)|treat\w*|round|another|sells?|price|costs?|how\s+much)\b"

/// The page tells how coin is parted with.
let private partsCoin =
    words
        @"\b(?:pays|paying|repays|refunds?|buys|buying|purchases|tips|settles|(?:gives?|giving|hands?|handing|returns?|returning|offers?|offering|slips?|slipping|press(?:es|ing)?|push(?:es|ing)?|slid(?:e|es|ing)|toss(?:es|ing)?|drops?|dropping|leav(?:e|es|ing)|puts?|lays?|sets?|places?|counts?|counting|pours?|pass(?:es|ing)?)\s+(?:[\w'’-]+\s+){0,6}(?:coins?|gold|silver|money|pay|payment|purse|pouch|reward|sum))\b"

/// The whole sums of the jobs that this person paid on the last pages: what was promised, what the party got on that page, and, when one hero alone
/// gives it back (`losers`), what that hero got. A quest that ends may have been paid in plain coin, with nobody named: not where the log has it from
/// somebody else.
let private wholePays (world: World) (pages: Page list) (giver: CharacterId) (losers: CharacterId list) =
    pages
    |> List.skip (max 0 (pages.Length - 5))
    |> List.collect (fun page ->
        let events = Evolve.pageEvents page

        let promised =
            events
            |> List.choose (function
                | PromisePaid(id, gold) -> Some(id, gold)
                | PromiseKept id ->
                    world.Promises
                    |> List.tryFind (fun promise -> promise.Id = id)
                    |> Option.map (fun promise -> id, promise.Amount)
                | _ -> None)
            |> List.choose (fun (id, gold) ->
                world.Promises
                |> List.tryFind (fun promise -> promise.Id = id)
                |> Option.map (fun promise -> promise.From, gold))

        let coin =
            events
            |> List.choose (function
                | GoldChanged(who, gold) -> Some(who, gold)
                | _ -> None)

        let payers =
            (promised |> List.map fst)
            @ (coin |> List.filter (fun (who, gold) -> gold < 0 && not (inParty world who)) |> List.map fst)

        let isQuestEnd =
            events
            |> List.exists (function
                | QuestEnded(_, Completed _) -> true
                | _ -> false)

        let isTheirs =
            promised |> List.exists (fst >> (=) giver)
            || (isQuestEnd && (payers.IsEmpty || List.contains giver payers))

        let gains = coin |> List.filter (fun (who, gold) -> gold > 0 && inParty world who)

        if isTheirs then
            [ promised |> List.filter (fst >> (=) giver) |> List.sumBy snd
              gains |> List.sumBy snd
              match losers with
              | [ hero ] -> gains |> List.filter (fst >> (=) hero) |> List.sumBy snd
              | _ -> () ]
        else
            [])

/// A job was paid, and now its pay is only spoken of: the answer writes the whole sum back, the heroes less and the giver more. The answer
/// without that coin, and the coin. Only where neither the player's line nor the page (`told`) parts with anything, nothing is traded, and no
/// enemy is here, who may be bought off. `JobClosed` refuses the same of a job that hangs on a place, and has the page written again.
let writtenBack (world: World) (pages: Page list) (input: string) (told: string) (ops: Op list) : Op list * Op list =
    let coin, others = ops |> List.partition _.IsChangeGold

    let lost, got =
        coin
        |> List.choose (function
            | ChangeGold(who, gold) when gold <> 0 -> Some(who, gold)
            | _ -> None)
        |> List.partition (snd >> (>) 0)

    let isFor (op: Op) =
        Sales.exchanges op
        || op.IsPayPromise
        || op.IsKeepPromise
        || op.IsPromiseReward
        || op.IsTendWound
        || op.IsStartQuest

    match got with
    | [ giver, gold ] when
        not (inParty world giver)
        && lost |> List.forall (fst >> inParty world)
        && List.sumBy snd lost = -gold
        // A single gold piece may be a tip or a drink, whatever the pay was.
        && gold > 1
        && wholePays world pages giver (lost |> List.map fst |> List.distinct) |> List.contains gold
        && not (List.exists isFor others)
        && not (parts.IsMatch input || partsCoin.IsMatch told || CoinKept.isEnemyHere world)
        ->
        others, coin
    | _ -> ops, []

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
