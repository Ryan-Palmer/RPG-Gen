/// Gold the heroes have just been given, taken from them again (#538, docs/design/one-sided-gold.md). The page tells once more how they get
/// their pay or their share, and the answer writes it with a minus. The sign is a slip and the words are right, so the payments are
/// dropped, not repaired.
module RPGGen.Core.TakenBack

open System.Text.RegularExpressions

/// How many pages back a gain may lie.
let private pagesBack = 3

/// What each person was given on each of the last pages, newest first. What they spent on the same page is not taken off: the
/// pay is told again as the sum that it was.
let recent (pages: Page list) : Map<CharacterId, int64> list =
    pages
    |> List.rev
    |> List.truncate pagesBack
    |> List.map (fun page ->
        Evolve.pageEvents page
        |> List.choose (function
            | GoldChanged(who, gold) when gold > 0 -> Some(who, int64 gold)
            | _ -> None)
        |> List.groupBy fst
        |> List.map (fun (who, moves) -> who, moves |> List.sumBy snd)
        |> Map.ofList)

/// Words with which the party itself parts with something it pays for or gives away. "Give us our pay" and "take our share"
/// are none.
let private partingWith (few: string) (more: string) =
    let coin =
        $"(?:coins?|gold|silver|money|pay|purses?|reward|wages?|shares?|toll|fee|fare|price|debt|bill{more})"

    let toUs = @"(?!(?:us|me)\b)"

    Regex(
        String.concat
            "|"
            [ $@"\b(?:give|hand|return|offer|slip|press|push|pass|drop|toss|throw|put|place|leave|lay|count)(?:s|es|ing)?\s+{toUs}{few}{coin}\b"
              // "Pay" as a verb: no "our pay", and no "pay us".
              $@"(?<!\b(?:our|my|your|his|her|their|the|agreed|of|for|some|any)\s)\bpay(?:s|ing)?\s+{toUs}(?!up\b|out\b)\w"
              @"\b(?:chip|club|pitch)(?:s|ing|ped|bed|ed)?\s+(?:in|together)\b"
              @"\bpool(?:s|ing)?\s+(?:our|their|the)\b"
              @"\b(?:buy(?:s|ing)?|bought|purchas\w+|rent(?:s|ing)?|hir(?:e|es|ing)|tip(?:s|ping)?|bet(?:s|ting)?|wager\w*|stak(?:e|es|ing)|donat\w+|refund\w*|order(?:s|ing)?|spend(?:s|ing)?|lend(?:s|ing)?|repay\w*|bribe\w*|invest\w*|settle(?:s)?\s+(?:up|the)|split(?:s|ting)?\s+the\s+(?:cost|price|bill)|keep\s+(?:your|the)\s+(?:coins?|gold|silver|money|pay|purse|reward))\b" ],
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private parting = partingWith @"(?:[\w'’-]+\s+){0,6}" "|half|all|everything|it|them"

/// The same on a page that pays them for a thing: "gives it to the reeve for the promised gold" parts with the thing, not the gold.
let private partingWithPay =
    partingWith @"(?:(?!(?:for|once|until|till|when|if|after|before|and|then|but)\b)[\w'’-]+\s+){0,6}" ""

/// The words that refuse the reward or pass it on, whole.
let private refusing =
    Regex(
        @"\b(?:refus\w+|declin\w+|treat(?:s|ing)?|instead|charity|wav(?:e|es|ing)\b.{0,40}\b(?:away|off|aside)|keep(?:s|ing)?\s+(?:it|that|this|them|his|her|their|your|the)\b|all\s+(?:to|in|into|on)|(?:poor|alms|offering)\s+box)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The op gives a member something other than treasure, so the coin that goes may be its price. Paid care is none: it holds
/// its own price (`Care.once`).
let private isBought (world: World) (op: Op) =
    let toMember target =
        Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

    match op with
    | CreateItem { Destination = Destination target
                   Category = category } -> category <> ItemCategory.Treasure && toMember target
    | TransferItem(item, Destination target) ->
        toMember target && world.Items.TryFind item |> Option.forall (fun item -> not item.Kind.IsTreasure)
    | _ -> false

let reason = "the heroes were given this just now, and nobody takes it back"

/// The heroes' payments of an answer that only take back what they were given on an earlier page, by position: two heroes or more each
/// pay just what each gained on one of the last pages (another small payment beside it stands), nobody gains anything, nothing
/// comes to them that this could buy, and the player's words part with nothing. One gold each is left alone: so much a drink or
/// a bridge costs.
let private ofEarlier (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let coin =
            accepted
            |> List.choose (function
                | index, ChangeGold(who, gold), _ -> Some(index, who, int64 gold)
                | _ -> None)

        let isHero who = List.contains who start.Party

        /// The payments of a hero that make up just this sum: all of them together, or one.
        let making who sum =
            let own = coin |> List.filter (fun (_, payer, _) -> payer = who)

            if (own |> List.sumBy (fun (_, _, gold) -> -gold)) = sum then
                Some own
            else
                own |> List.tryFind (fun (_, _, gold) -> -gold = sum) |> Option.map List.singleton

        /// What takes back the gains of that page, each hero's whole.
        let takes (page: Map<CharacterId, int64>) =
            let gains = page |> Map.toList |> List.filter (fst >> isHero)
            let found = gains |> List.choose (fun (who, sum) -> making who sum)

            if gains.Length >= 2 && found.Length = gains.Length && gains |> List.forall (fun (_, sum) -> sum > 1L) then
                Some(List.concat found)
            else
                None

        if
            coin |> List.forall (fun (_, who, gold) -> gold < 0L && isHero who)
            && not (accepted |> List.exists (fun (_, op, world) -> op.IsPayPromise || isBought world op))
            && not (parting.IsMatch denials.Said)
        then
            denials.Recent
            |> List.tryPick takes
            |> Option.defaultValue []
            |> List.map (fun (index, _, _) -> index)
        else
            []

/// The same on the page that pays them (#603): the reward of a quest or a promise, and each hero who has it charged the very sum. Not
/// where a share goes on to another hero or anybody else gains, where something is bought, nor where the words part with coin.
let private ofThisPage (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let isHero who = List.contains who start.Party

        /// The words, with no "silver" or "gold" that is only a thing's look: the "silver locket" that changes hands.
        let said =
            accepted
            |> List.choose (fun (_, op, world) ->
                match op with
                | TransferItem(id, _) -> world.Items.TryFind id |> Option.map _.Name
                | _ -> None)
            |> List.fold
                (fun (said: string) name ->
                    let thing = Regex.Escape(name.Substring(name.LastIndexOf ' ' + 1))
                    Regex.Replace(said, $@"\b(?:silver|gold)\s+(?={thing}\b)", "", RegexOptions.IgnoreCase))
                denials.Said

        /// Anything at all that comes to them may be what they have for the coin, a treasure too.
        let comes (world: World) op =
            match op with
            | CreateItem { Destination = Destination target }
            | TransferItem(_, Destination target) -> Denials.holderOf world Set.empty target |> Option.exists isHero
            | _ -> false

        let isReward = accepted |> List.exists (fun (_, op, _) -> op.IsPayPromise || op.IsCompleteQuest)

        let gains, charges =
            accepted
            |> List.choose (function
                | index, ChangeGold(who, gold), _ -> Some(index, who, int64 gold)
                | index, PayPromise(_, who, gold, _), _ when gold > 0 -> Some(index, who, int64 gold)
                | _ -> None)
            |> List.partition (fun (_, _, gold) -> gold > 0L)

        let byHero moves =
            moves
            |> List.groupBy (fun (_, who, _) -> who)
            |> List.map (fun (who, own) -> who, own |> List.sumBy (fun (_, _, gold) -> abs gold))
            |> Map.ofList

        if
            isReward
            && not charges.IsEmpty
            && byHero gains = byHero charges
            && gains |> List.forall (fun (_, who, _) -> isHero who)
            && not (accepted |> List.exists (fun (_, op, world) -> op.IsTendWound || comes world op))
            && not (partingWithPay.IsMatch said || refusing.IsMatch said)
        then
            charges |> List.map (fun (index, _, _) -> index)
        else
            []

/// The payments that only take back what the heroes were given, by position. `accepted`: as `Promises.duplicates` takes them.
let payments (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    ofEarlier denials accepted @ ofThisPage denials accepted
