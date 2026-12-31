/// Which coin on a page is a job's (#334, docs/design/jobs-in-play.md section 4u). An op and an event say who gains coin, never
/// from whom. So what else on the page may have brought it is named first (`Source`), and `ofJob` leaves each of those its
/// own. All that a job pays, may not pay yet or has paid already is read here and nowhere else. In doubt the coin is not the
/// job's: an honest gain refused costs more than a few gold too many.
module RPGGen.Core.JobCoin

open System.Text.RegularExpressions

/// One payment to a member that may be the asker's, at its place in the answer or among the page's events.
type Gain =
    { At: int
      Who: CharacterId
      Gold: int64 }

/// What else on a page may have brought the party coin.
type Source =
    /// Another quest ends.
    | Quest
    /// The player's words name somebody else who is here.
    | Named
    /// Won by a look or by hand.
    | Found
    /// The player's words look for coin, and no roll shows that any was found (#612).
    | Sought
    /// A thing handed over that is no job's, and its price where one is known.
    | Sold of price: int64 option
    /// Out of somebody else's purse, or a promise of theirs: this much.
    | Purse of gold: int64
    /// The party itself paid this much: passed on, or a stake that comes back.
    | Spent of gold: int64

type Moves =
    {
        Gains: Gain list
        Sources: Source list
        /// The members, for a sum may be given whole to each.
        Party: int
        /// Those of them whom a job can pay: neither the dead nor an animal. An answer gives to each of these, or to each member.
        Takers: int
    }

/// How many of the party a job can pay, without who asked for it and has joined them.
let takers (world: World) (askers: CharacterId list) =
    Harm.livingHeroes world
    |> List.filter (fun hero -> not (List.contains hero.Id askers))
    |> List.length

let total (gains: Gain list) = gains |> List.sumBy _.Gold

/// This coin is the pay of the job, whole or so near it that it is the whole: a sum shared out may be a coin or two short, and
/// may be given whole to each hero. More than that is no pay of this job. `before`: what was given of it.
let isWhole (party: int) (sum: int) (before: int) (gold: int64) =
    let sum = int64 sum
    let given = gold + int64 before

    gold > 0L && gold <= sum * int64 party && (given * 10L >= sum * 9L || given >= sum - int64 party)

/// How a payment comes to what the job still pays: to the coin, a little short of it, or the whole of it to every hero.
type private Fit =
    | Exact
    | Near
    | ToEach

let private fit (moves: Moves) (sum: int) (before: int) (chosen: Gain list) : Fit option =
    let left = int64 (sum - before)
    let gold = total chosen

    if gold = left then
        Some Exact
    // Shares rounded down lose less than a coin each.
    elif gold < left && left - gold < int64 chosen.Length then
        Some Near
    elif chosen.Length >= moves.Takers && chosen |> List.forall (fun gain -> gain.Gold = left) then
        Some ToEach
    else
        None

/// One payment gives a member one share at most.
let private payments (gains: Gain list) : Gain list list =
    ([ [] ], gains |> List.groupBy _.Who)
    ||> List.fold (fun payments (_, theirs) ->
        payments
        |> List.collect (fun payment -> payment :: (theirs |> List.map (fun gain -> payment @ [ gain ]))))
    |> List.filter (List.isEmpty >> not)

let private isLike (one: Gain) (other: Gain) = abs (one.Gold - other.Gold) <= 1L

/// Shares of one payment are alike, so what is left of a greater payment when some of its shares are taken shows it: a member
/// whose share is not among them has more like shares left than one whose share is. The first hero may have more than the others.
let private isTorn (chosen: Gain list) (rest: Gain list) =
    chosen
    |> List.exists (fun gain ->
        let like = rest |> List.filter (isLike gain) |> List.countBy _.Who
        let own = like |> List.tryFind (fst >> (=) gain.Who) |> Option.map snd |> Option.defaultValue 0

        like
        |> List.exists (fun (who, count) ->
            count > own
            && not (chosen |> List.exists (fun other -> other.Who = who && other.Gold >= gain.Gold - 1L))))

/// Shares as code divides a sum: a coin or two apart, no more than there are shares.
let private isEven (chosen: Gain list) =
    let shares = chosen |> List.map _.Gold
    List.max shares - List.min shares <= int64 shares.Length

/// This source may be where the payment is from. On the page that ends the job (`isEnd`) code writes the pay itself, so a doubt
/// would pay it twice: there the very sum is the job's, unless a thing sold may cost it. (`leavesOthers` keeps what another purse gave.)
let private mayExplain (isEnd: bool) (gold: int64) (fit: Fit) (source: Source) =
    match source with
    | Sold price when fit.IsExact -> price |> Option.exists ((<=) gold)
    | Sold _ -> true
    | Purse _ -> false
    | Spent spent -> not isEnd && gold <= spent
    | Named -> not isEnd || fit.IsNear
    | Quest -> not isEnd || not fit.IsExact
    // What is found is any sum but the job's own.
    | Found -> fit.IsNear
    // Words alone do not make shares that come to the pay, but for a coin, a find.
    | Sought -> false

/// A gain is left for each source that may explain one of these payments; and where somebody else's purse gave the very sum of
/// a payment, that one is left.
let private leavesOthers (isEnd: bool) (moves: Moves) (chosen: (Fit * Gain list) list) =
    let rest = moves.Gains |> List.except (chosen |> List.collect snd)
    let has gold gains = payments gains |> List.exists (fun payment -> total payment = gold)

    chosen
    |> List.forall (fun (fit, payment) ->
        rest.Length >= (moves.Sources |> List.filter (mayExplain isEnd (total payment) fit) |> List.length))
    && moves.Sources
       |> List.forall (function
           | Purse gold -> chosen.IsEmpty || has gold rest || not (has gold moves.Gains)
           | _ -> true)

/// The payments that may be this job's, the likeliest first: each comes to what it still pays.
let private find (isEnd: bool) (sum: int) (before: int) (moves: Moves) : (Fit * Gain list) list =
    if sum <= before then
        []
    else
        payments moves.Gains
        |> List.choose (fun chosen -> fit moves sum before chosen |> Option.map (fun fit -> fit, chosen))
        |> List.filter (fun (fit, chosen) ->
            not (isTorn chosen (moves.Gains |> List.except chosen)) && leavesOthers isEnd moves [ fit, chosen ])
        // 15 to each of two is one pay given whole to both; beside another quest it may be one pay, and a reward shared.
        |> List.sortBy (fun (fit, chosen) ->
            (match fit with
             | Exact -> 1
             | ToEach -> if List.contains Quest moves.Sources then 3 else 0
             | Near -> 2),
            not (isEven chosen),
            -(total chosen))

/// The gains that are the pay of a job of this sum, of which `before` was given earlier: all, where nothing else may have
/// brought them, and else no sum that is only near it or oddly shared, nor one that may be another quest's reward shared.
let ofJob (sum: int) (before: int) (moves: Moves) : Gain list =
    if moves.Sources.IsEmpty then
        moves.Gains
    else
        find false sum before moves
        |> List.tryFind (fun (fit, chosen) ->
            fit.IsExact && isEven chosen || fit.IsToEach && not (List.contains Quest moves.Sources))
        |> Option.map snd
        |> Option.defaultValue []

/// The ways to find a payment for some of the jobs, of different gains: the greatest sum first, for a small one may look like
/// a share of it.
let private ways (jobs: (int * int) list) (moves: Moves) : (Fit * Gain list) list list =
    ([ [], moves.Gains ], jobs |> List.sortByDescending (fun (sum, before) -> sum - before))
    ||> List.fold (fun ways (sum, before) ->
        ways
        |> List.collect (fun (found, gains) ->
            [ yield!
                  [ for payment in find true sum before { moves with Gains = gains } ->
                        found @ [ payment ], gains |> List.except (snd payment) ]
              yield found, gains ]))
    |> List.map fst
    |> List.filter (leavesOthers true moves)

/// The payments that the answer wrote for the jobs that it ends, each with its sum and what was given before: each job's own,
/// else one for all of them, else those that can be told.
let atEnd (jobs: (int * int) list) (moves: Moves) : Gain list list =
    let ways = ways jobs moves

    let isSure (fit: Fit, _) = fit.IsExact || fit.IsToEach && not (List.contains Quest moves.Sources)

    let own = ways |> List.tryFind (fun way -> way.Length = jobs.Length && List.forall isSure way)

    let forAll =
        find true (jobs |> List.sumBy fst) (jobs |> List.sumBy snd) moves |> List.tryFind (fst >> _.IsExact)

    match own, forAll with
    | Some way, _ -> way
    | None, Some payment -> [ payment ]
    | None, None -> ([], ways) ||> List.fold (fun best way -> if way.Length > best.Length then way else best)
    |> List.map snd

/// The gold of them that counts as given for the job before it is done: a part of any size, over what the other sources
/// bring. A thing may sell for twice what the books say.
let given (sum: int) (moves: Moves) : int =
    let known =
        moves.Sources
        |> List.map (function
            | Purse gold
            | Spent gold -> Some gold
            | Sold price -> price |> Option.map ((*) 2L)
            | Quest
            | Named
            | Found
            | Sought -> None)

    let gold =
        if List.forall Option.isSome known then
            total moves.Gains - List.sumBy Option.get known
        else
            total (ofJob sum 0 moves)

    int (max 0L gold)

// ---------- Who else ----------

/// Last words of a look that name no trade ("the only one who can help"), or that stand in any sentence ("the other hand").
let private nobody =
    set
        [ "one"
          "person"
          "man"
          "woman"
          "somebody"
          "someone"
          "figure"
          "hand"
          "head"
          "last"
          "luck"
          "eldest"
          "bun"
          "coffin"
          "brush"
          "wine" ]

/// "a weaver with red hands" is a weaver.
let private trades (person: Character) =
    [ person.Concept; person.Visual ]
    |> List.choose (fun look ->
        Regex.Split(look.ToLowerInvariant(), @"[,.;(]|\b(?:with|who|whose|in|of|from|at|and|on)\b")
        |> Array.head
        |> fun words -> Regex.Matches(words, "[a-z]+") |> Seq.tryLast |> Option.map _.Value)
    |> List.filter (fun word -> word.Length > 2 && not (Cues.describes word) && not (nobody.Contains word))

/// By name or by trade.
let isNamed (said: string) (person: Character) =
    Cues.namesSomeone person.Name (Id.character person.Id) said
    || trades person
       |> List.exists (fun trade ->
           Regex.IsMatch(said, $@"\b(?:the|this|that|our)\s+(?:\w+\s+)?{trade}\b", RegexOptions.IgnoreCase))

/// The player's words name somebody else who is here, by name or trade, and no asker: what comes may be theirs. `here`: the
/// people on the page.
let isWithOther (world: World) (here: Character list) (askers: CharacterId list) (said: string) =
    here
    |> List.exists (fun person -> not (List.contains person.Id (askers @ world.Party)) && isNamed said person)
    && not (askers |> List.choose (fun who -> World.tryCharacter who world) |> List.exists (isNamed said))

/// A member got something by a won look or by skill of hand or body, not by talk: what they gain may be found or taken.
let isWonByHand (party: CharacterId list) (rolls: RollResult list) =
    rolls
    |> List.exists (function
        | Checked(actor, SkillCheck skill, _, _, true) ->
            List.contains actor party
            && List.contains skill [ Perception; Investigation; SleightOfHand; Stealth; Athletics ]
        | Contested(actor, _, _, _, true) -> List.contains actor party
        | _ -> false)

let private payWords =
    Regex(
        @"\b(?:pay|pays|paid|paying|payment|reward|wages?|fee|owes?|owed|(?<!\bas\s)promised|(?:an|in)\s+advance|up\s+front|upfront|(?:for\s+our|(?:hand|give)\s+us\s+(?:the|our|that))\s+(?:gold|coins?|money|share))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The party itself pays: "Mira pays the ferryman".
let private partyPays =
    Regex(
        @"\bpay(?:s|ing)?\s+(?:for|the|an?|him|her|them)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Somebody else pays: "the sexton pays Mira".
let private anotherPays =
    Regex(
        @"\b(?:the|an?)\s+(?:\w+\s+)?(?<who>\w+)\s+(?:pay|owe|reward)s?\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Coin that is found: "I hand Wend the torch and open the chest" gives nobody their thing back.
let private finding =
    Regex(
        @"\b(?:chests?|coffers?|strongbox|caskets?|hoard|loot\w*|search\w*|bod(?:y|ies)|gold|coins?|treasure)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Beside those: where the sum alone shows whose it is, any word of a find or an earning is a doubt.
let private gaining =
    Regex(
        @"\b(?:purses?|pouch(?:es)?|pockets?|corpses?|finds?|bounty|prize|wins?|winnings|sells?|sarcophag\w*|tombs?|graves?|crypts?|drawers?|crowd|sings?|plays?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The words look for coin, and do more than speak of it: "I search the body, and give Wend the stamp". Not the chest that a job is about ("I
/// put the coin chest down").
let isSearching (said: string) =
    Regex.IsMatch(
        said,
        // "The search is over", "we search for Wend", "I hand over the loot" find nothing.
        @"(?<!\b(?:the|our|your|his|her|their|this|a|of)\s)\b(?:search|loot|rifle|ransack|frisk|strip)(?:s|es|d|ed|ing)?\b(?!\s+(?:for\s+(?!(?:\w+\s+)?(?:gold|coins?|money|loot|valuables|treasure)\b)|is|was))"
        + @"|\b(?:go|goes|went|going|look(?:s|ed|ing)?|check(?:s|ed|ing)?)\s+(?:through|in|inside|into)?\s*(?:the|his|her|their|its)\b[^.?!]{0,30}\b(?:pockets?|purse|things|clothes)\b"
        // Not "break the arrow in his chest".
        + @"|\b(?:open|unlock|force|break|empt|look\s+in|look\s+inside)(?:s|y|ies|ied|ed|ing)?\s+(?:open\s+)?(?:(?!(?:in|on|of|from|out|with|and|at|to|by|for|near|under|beside)\b)[\w'’-]+\s+){1,4}(?:chest|coffer|strongbox|casket|lockbox|sarcophagus|coffin)\b"
        // Not "check the bodies for signs of life".
        + @"|\b(?:check|look|examine|go|turn)(?:s|es|ed|ing)?\s+(?:over\s+)?(?:the\s+)?[^.?!]{0,20}\b(?:bod(?:y|ies)|corpses?|dead)\b[^.?!]{0,10}\bfor\s+(?:\w+\s+)?(?:gold|coins?|money|loot|valuables|treasure)\b"
        + @"|\b(?:take|took|grab|pocket|collect|scoop|gather)(?:s|ed|bed|ing)?\b[^.?!]{0,40}\b(?:gold|coins?|money|silver|purse|treasure|valuables)\b[^.?!]{0,20}\b(?:from|off|out\s+of)\b[^.?!]{0,30}\b(?:bod(?:y|ies)|corpses?|dead|floor|ground|grave|tomb|nest|hoard|(?:chest|coffer|strongbox|casket)(?!\s+\w+\s+(?:holds?|held|gives?|gave|offers?|offered)\b))\b"
        + @"|\bpat(?:s|ted|ting)?\s+down\b|\blift(?:s|ed|ing)?\s+the\s+lid\b"
        + @"|\bpick(?:s|ed|ing)?\s+up\s+(?:the|all|every|some|their|his|her)\b[^.?!]{0,20}\b(?:gold|coins?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The player looks for coin on this page, so what is not a job's very sum is what they find, beside any treasure (#612).
let searched (said: string) (moves: Moves) =
    if isSearching said && not (List.contains Found moves.Sources) then
        { moves with
            Sources = Sought :: moves.Sources }
    else
        moves

let private handing =
    Regex(
        @"\b(?:(?:give|hand|bring|pass|present|deliver|return|show)s?|here(?:['’]s|\s+(?:is|are)))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// May coin on a page with these words of the player be the pay of `asker`'s job, before or after the page that ends it? One who has
/// joined the party is with it wherever it finds coin, so then something must show that it is theirs: the job's thing comes to them (`isShown`), the words speak of pay and of nobody else who pays, something is handed to them, or it is the very sum of the job (`left`: what it pays, or still pays) and nothing on the page explains it.
/// Coin out of their own purse is none of it: they have that much less, and the job still pays.
let mayBeOf (world: World) (asker: CharacterId) (isShown: bool) (left: int) (moves: Moves) (said: string) =
    let words = partyPays.Replace(said, " ")

    let isAnothers () =
        let trades = trades world.Characters[asker]

        anotherPays.Matches words
        |> Seq.exists (fun found -> not (List.contains (found.Groups["who"].Value.ToLowerInvariant()) trades))

    let speaksOfPay () = payWords.IsMatch words && not (isAnothers ())

    let isVerySum () =
        let gold = total moves.Gains

        left > 0
        && moves.Sources.IsEmpty
        && (gold = int64 left
            || moves.Gains.Length = moves.Party && moves.Gains |> List.forall (fun gain -> gain.Gold = int64 left))
        && not (finding.IsMatch said || gaining.IsMatch said)
        && not (isAnothers ())

    let isHanded () =
        Cues.namesSomeone world.Characters[asker].Name (Id.character asker) said
        && handing.IsMatch said
        && not (finding.IsMatch said)

    not (List.contains asker world.Party) || isShown || speaksOfPay () || isHanded () || isVerySum ()

/// The things of this person's own jobs.
let private thingsOf (world: World) (asker: CharacterId) =
    world.Hooks
    |> List.filter (fun hook -> hook.Holder = ContactPerson asker)
    |> List.choose (_.Place >> Option.bind _.Thing)

/// `isShown` of a page that is written, and of an answer.
let isShownBy (world: World) (asker: CharacterId) (events: Event list) =
    events
    |> List.exists (function
        | ItemTransferred(item, HeldBy who) -> who = asker && List.contains item (thingsOf world asker)
        | _ -> false)

let isShownIn (world: World) (asker: CharacterId) (ops: Op list) =
    ops
    |> List.exists (function
        | TransferItem(item, Destination target) ->
            target = Id.character asker && List.contains item (thingsOf world asker)
        | _ -> false)

/// The things that jobs are about: handing one over is no sale.
let ofJobs (world: World) = world.Hooks |> List.choose (_.Place >> Option.bind _.Thing)

/// What a thing that the party let go of may have brought: what it is worth as treasure, or its price.
let price (item: Item) : int64 option =
    match Worth.treasure item with
    | 0 -> Worth.toBuy item |> Option.map int64
    | worth -> Some(int64 worth)

let private coinWords =
    Regex(
        @"\b(?:gold|silver|coppers?|coins?|money|pennies|penny|purses?|pouch(?:es)?|pay|pays|paid|paying|payments?|pric(?:e|es|ed)|costs?|fees?|tolls?|fares?|tips?|alms|donat\w*|offerings?|bribes?|bets?|wagers?|stakes?|buy|buys|buying|bought|purchas\w*|sell|sells|sold|spend|spends|spent|hir(?:e|es|ed|ing)|rent(?:s|ed)?|lodgings?|inns?|taverns?|beds?|rewards?|wages?|earn\w*|shares?|treasure|loot\w*)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Do these words, the player's or the page's, speak of coin or of a payment at all? Coin that neither speaks of is nobody's to see.
let isTold (words: string) = coinWords.IsMatch words

/// The moves of a page that is written, as the job `quest` of `asker` sees them. `older`: the asker's debts from before the job.
let ofPage
    (quest: QuestId)
    (asker: CharacterId)
    (older: Set<PromiseId>)
    (page: Page)
    (before: World)
    (after: World)
    : Moves =
    let events = Evolve.pageEvents page
    let isMember who = List.contains who after.Party

    let isOthersPromise id =
        older.Contains id
        || after.Promises |> List.exists (fun promise -> promise.Id = id && promise.From <> asker)

    let gone isIt =
        events
        |> List.sumBy (function
            | GoldChanged(who, gold) when gold < 0 && isIt who -> -(int64 gold)
            | _ -> 0L)

    { Gains =
        events
        |> List.indexed
        |> List.choose (function
            | index, GoldChanged(who, gold) when gold > 0 && isMember who ->
                Some
                    { At = index
                      Who = who
                      Gold = int64 gold }
            | _ -> None)
      Sources =
        [ yield!
              events
              |> List.collect (function
                  | QuestEnded(ended, Completed _) when ended <> quest -> [ Quest ]
                  | PromisePaid(id, gold) when isOthersPromise id -> [ Purse(int64 gold) ]
                  | ItemTransferred(item, HeldBy taker) when
                      not (isMember taker) && not (List.contains item (ofJobs after))
                      ->
                      [ Sold(after.Items.TryFind item |> Option.bind price) ]
                  | _ -> [])
          if gone isMember > 0L then
              Spent(gone isMember)
          // A shopkeeper pays out of the till.
          let tills =
              after.Shops
              |> Map.toList
              |> List.sumBy (fun (who, shop) ->
                  match before.Shops.TryFind who with
                  | Some old when who <> asker -> max 0L (int64 old.Till - int64 shop.Till)
                  | _ -> 0L)

          let purses = gone (fun who -> who <> asker && not (isMember who)) + tills

          if purses > 0L then
              Purse purses

          if isWonByHand after.Party page.Rolls then
              Found

          if isWithOther after (World.present after) [ asker ] page.Input then
              Named ]
      Party = after.Party |> List.except [ asker ] |> List.length
      Takers = takers after [ asker ] }
