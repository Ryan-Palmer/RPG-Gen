/// Gold the heroes have just been given, taken from them again (#538, docs/design/one-sided-gold.md). The page tells once more how they get
/// their pay or their share, and the answer writes it with a minus. The sign is a slip and the words are right, so the payments are
/// dropped, not repaired.
module RPGGen.Core.TakenBack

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

/// A hero had the thing before the answer: that it is handed to one of them, or once more to the same one, is nothing that coin bought.
let private isOwn (start: World) (item: ItemId) =
    Denials.holderOf start Set.empty (Id.item item)
    |> Option.exists (fun who -> List.contains who start.Party)

/// The op gives a member something other than treasure, so the coin that goes may be its price. Paid care is none: it holds
/// its own price (`Care.once`).
let private isBought (start: World) (world: World) (op: Op) =
    let toMember target =
        Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

    match op with
    | CreateItem { Destination = Destination target
                   Category = category } -> category <> ItemCategory.Treasure && toMember target
    | TransferItem(item, Destination target) ->
        toMember target
        && not (isOwn start item)
        && world.Items.TryFind item |> Option.forall (fun item -> not item.Kind.IsTreasure)
    | _ -> false

let reason = "the heroes were given this just now, and nobody takes it back"

/// The heroes' payments of an answer that only take back what they were given on an earlier page, by position: two heroes or more (or one, who hands something over or had a promise's whole reward) each
/// pay just what each gained on one of the last pages (another small payment beside it stands), nobody gains anything, nothing
/// comes to them that this could buy. One gold each is left alone: so much a drink or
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

        /// Something goes to somebody else: what a hero was paid for before (#602).
        let handsOver =
            accepted
            |> List.exists (function
                | _, TransferItem(item, Destination target), world ->
                    let isHeld place = Denials.holderOf world Set.empty place |> Option.map isHero

                    isHeld (Id.item item) = Some true && isHeld target = Some false
                | _ -> false)

        /// One hero had the whole of a promise, and is charged just that (#586).
        let isReward gains =
            match gains with
            | [ _, sum ] ->
                start.Promises |> List.exists (fun promise -> not promise.Open && int64 promise.Amount = sum)
            | _ -> false

        /// What takes back the gains of that page, each hero's whole.
        let takes (page: Map<CharacterId, int64>) =
            let gains = page |> Map.toList |> List.filter (fst >> isHero)
            let found = gains |> List.choose (fun (who, sum) -> making who sum)

            if
                (gains.Length >= 2 || handsOver || isReward gains)
                && found.Length = gains.Length
                && gains |> List.forall (fun (_, sum) -> sum > 1L)
            then
                Some(List.concat found)
            else
                None

        if
            coin |> List.forall (fun (_, who, gold) -> gold < 0L && isHero who)
            && not (accepted |> List.exists (fun (_, op, world) -> op.IsPayPromise || isBought start world op))
        then
            denials.Recent
            |> List.tryPick takes
            |> Option.defaultValue []
            |> List.map (fun (index, _, _) -> index)
        else
            []

/// The same on the page that pays them (#603): the reward of a quest or a promise, and each hero who has it charged the very sum. Not
/// where a share goes on to another hero or anybody else gains, nor where something is bought.
let private ofThisPage (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let isHero who = List.contains who start.Party

        /// Anything at all that comes to them may be what they have for the coin, a treasure too.
        let comes (world: World) op =
            match op with
            | TransferItem(item, _) when isOwn start item -> false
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
        then
            charges |> List.map (fun (index, _, _) -> index)
        else
            []

/// The payments that the log alone would drop, by position: the player's words are then asked whether they part with gold.
/// `accepted`: as `Promises.duplicates` takes them.
let suspected (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    ofEarlier denials accepted @ ofThisPage denials accepted

/// NO in both orders: the words spend, refuse and give away nothing. Not sure means that the charges stand.
let isUnspent (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "NO" odds

/// The payments that only take back what the heroes were given.
let payments (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    if denials.Unspent then suspected denials accepted else []
