/// The most a page may give the party (#271, #312, docs/design/exploit-hunter.md sections 39 and 40;
/// docs/design/quest-pay.md): one table by level.
/// The party may gain the page's limit in coin and treasure, and as much again as they pay and hand over; a gain over that is
/// refused, won roll or not. On a page that finishes quests, each quest's reward takes the place of the page's limit, and
/// nothing is refused: what comes in from outside is brought down until it fits, and the page tells what it came to.
/// Things are counted by who holds them before the answer and after it, so what changes hands twice, or inside a box,
/// needs no rule of its own.
module RPGGen.Core.PageLimit

/// The sums for a party's level, in gold.
type Limits =
    {
        /// The lowest level they hold from.
        From: int
        /// What any page may bring (Ryan's choice, 22 Dec, exploit-hunter.md section 39's Middle).
        Page: int
        /// What a finished quest may pay.
        Reward: int
    }

/// All the sizes, by the highest level in the party.
let table =
    let line from page reward =
        { From = from
          Page = page
          Reward = reward }

    [ line 1 200 500; line 5 1_000 2_500; line 11 10_000 25_000; line 17 40_000 100_000 ]

/// The table's line for a party whose highest level is `level`.
let atLevel (level: int) = table |> List.findBack (fun line -> line.From <= max 1 level)

/// The table's line for this world's party.
let limits (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.map _.Level
    |> List.fold max 1
    |> atLevel

/// Every thing that was not destroyed.
let private things (world: World) =
    world.Items.Values |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed")) |> Seq.toList

/// The party member who holds this thing, in their pack or in a box they hold.
let private keeper (world: World) (item: ItemId) =
    Denials.holderOf world Set.empty (Id.item item)
    |> Option.filter (fun holder -> List.contains holder world.Party)

/// Whether the thing is the party's in `world`: a member holds it, or the answer made it at `place`, where the page leaves
/// them.
let private theirs (start: World) (place: LocationId) (world: World) (item: ItemId) =
    (keeper world item).IsSome
    || not (start.Items.ContainsKey item) && Denials.restsAt world Set.empty (Id.item item) = Some place

/// Whether the thing was there before the answer and nobody living outside the party held it: it is theirs already, or
/// theirs to take (#261).
let private free (start: World) (item: ItemId) =
    start.Items.ContainsKey item
    && Denials.holderOf start Set.empty (Id.item item)
       |> Option.forall (fun holder ->
           List.contains holder start.Party
           || start.Characters.TryFind holder |> Option.forall (fun holder -> holder.Life = Dead))

/// What a thing is worth as treasure, with what lies inside it, in gold.
let private worthWithin (world: World) (item: ItemId) =
    things world
    |> List.filter (fun held -> Denials.isIn world Set.empty item held.Id)
    |> List.sumBy (Promises.worth >> int64)

/// How much richer in coin and treasure the answer leaves the party, in gold.
let gain (start: World) (after: World) =
    let wealth (world: World) =
        let coin = world.Party |> List.choose world.Characters.TryFind |> List.sumBy (_.Purse >> int64)

        let treasure =
            things world
            |> List.filter (fun item -> theirs start after.PartyLocation world item.Id)
            |> List.sumBy (Promises.worth >> int64)

        coin + treasure

    wealth after - wealth start

/// What the answer hands from a member to somebody outside the party: the member who had it last, and its worth in gold (gear
/// at its SRD price; nothing when the SRD lists none). Not what an outsider only lent, nor what the answer made.
let private handedOver (start: World) (accepted: (int * Op * World) list) (after: World) =
    things after
    |> List.filter (fun item -> free start item.Id)
    |> List.choose (fun item ->
        match Denials.holderOf after Set.empty (Id.item item.Id) with
        | Some holder when not (List.contains holder after.Party) ->
            accepted
            |> List.rev
            |> List.tryPick (fun (_, _, world) -> keeper world item.Id)
            |> Option.map (fun seller ->
                let worth =
                    if item.Kind.IsTreasure then Promises.worth item else Promises.price item |> Option.defaultValue 0

                seller, int64 worth)
        | _ -> None)

/// What the members pay in coin in the answer, in gold. A `PayPromise` is no payment of theirs.
let private paid (start: World) (accepted: (int * Op * World) list) =
    accepted
    |> List.sumBy (fun (_, op, _) ->
        match op with
        | ChangeGold(who, gold) when gold < 0 && List.contains who start.Party -> -(int64 gold)
        | _ -> 0L)

/// What the answer uses up of the party's own treasure, or of what was theirs to take, in gold: a purse opened and its coins counted.
let private usedUp (start: World) (after: World) =
    things start
    |> List.filter (fun item ->
        free start item.Id && after.Items.TryFind item.Id |> Option.exists _.Tags.Contains("destroyed"))
    |> List.sumBy (Promises.worth >> int64)

/// The quests the answer finishes that were there before it.
let private finished (start: World) (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (_, op, _) ->
        match op with
        | CompleteQuest(quest, _) -> start.Quests.TryFind quest
        | _ -> None)
    |> List.distinctBy _.Id

/// The finished quests' rewards, or the page's limit when none is, in gold.
let private own (start: World) (accepted: (int * Op * World) list) =
    let limits = limits start

    match finished start accepted with
    | [] -> int64 limits.Page
    | quests -> int64 quests.Length * int64 limits.Reward

/// A sum in words.
let private money (gold: int64) = Gold.words (int (min gold (int64 System.Int32.MaxValue)))

/// What the party may gain, in gold: `own`, and what they pay, hand over and use up.
let private room (start: World) (accepted: (int * Op * World) list) (after: World) =
    own start accepted
    + paid start accepted
    + (handedOver start accepted after |> List.sumBy snd)
    + usedUp start after

/// Each accepted op with the world it left.
let private steps (accepted: (int * Op * World) list) (after: World) =
    List.zip accepted ((accepted |> List.map (fun (_, _, world) -> world) |> List.skip 1) @ [ after ])

/// The accepted ops that take the page over the limit, by position, each with its reason: a promise above it, and each
/// gain that does not fit what is left of it, in answer order. None on a page that finishes a quest (`lowered`).
/// `accepted`: as `Promises.duplicates` takes them; `after`: the world after them all. A treasure is gained by the last op
/// that made it theirs. One that lay about before the page, held by nobody living, is theirs to take (#261), so what was
/// laid at their feet on an earlier page is not counted twice; nor is what a `PayPromise` brings, but for what the answer itself put in the box.
let over (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | (_, _, start) :: _ when (finished start accepted).IsEmpty ->
        let limit = (limits start).Page

        let promises =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | PromiseReward(_, gold, item, _) ->
                    let worth = item |> Option.map (worthWithin world) |> Option.defaultValue 0L

                    if int64 gold + worth > int64 limit then
                        Some(
                            index,
                            $"a promise to the party may be worth no more than they may gain in coin and treasure on one page, at most {Gold.words limit}; leave the PromiseReward out"
                        )
                    else
                        None
                | _ -> None)

        // Each treasure they gain, with the position of the op that brought it.
        let treasures =
            let theirs = theirs start after.PartyLocation

            things after
            |> List.filter (fun item -> item.Kind.IsTreasure && theirs after item.Id && not (free start item.Id))
            |> List.choose (fun item ->
                steps accepted after
                |> List.tryFindBack (fun ((_, _, before), next) -> theirs next item.Id && not (theirs before item.Id))
                |> Option.map (fun ((index, op, _), _) ->
                    // What was promised was judged when it was; what the answer put in the box was not.
                    let owed = op.IsPayPromise && start.Items.ContainsKey item.Id
                    index, (if owed then 0L else int64 (Promises.worth item))))

        let gains =
            accepted
            |> List.map (fun (index, op, _) ->
                let made = treasures |> List.filter (fun (by, _) -> by = index) |> List.sumBy snd

                match op with
                | ChangeGold(who, gold) when gold > 0 && List.contains who start.Party -> index, op, int64 gold
                | _ -> index, op, made)

        let most = room start accepted after

        /// The promise this gain looks like, to be written as one: a thing its promiser holds, or the very sum owed.
        let asPromise (op: Op) (gain: int64) =
            Promises.opened start
            |> List.tryFind (fun promise ->
                match op with
                | TransferItem(item, _) when start.Items.ContainsKey item -> Promises.holds start promise.From item
                | _ -> gain = int64 promise.Amount)
            |> Option.map (fun promise ->
                $" (if this is what {start.Characters[promise.From].Name} promised, write a KeepPromise instead)")
            |> Option.defaultValue ""

        let _, refused =
            gains
            |> List.fold
                (fun (left, refused) (index, op, gain) ->
                    if gain <= left then
                        left - gain, refused
                    else
                        left,
                        refused
                        @ [ index,
                            $"with no payment, promise paid or quest completed behind it, the party gains at most {money most} in coin and treasure on one page, all members together, won roll or not{asPromise op gain}; leave the {Denials.opName op} out" ])
                (most, [])

        promises @ refused
    | _ -> []

/// The answer of a page that finishes a quest, brought down until what comes to the party fits `room`, or None when it
/// already does. The coin and the new treasure from outside shrink in proportion, but a member's gains up to the worth of what
/// they hand over are their sale, and stay whole. A payment is never touched, nor is anybody else's coin, a promise's payment or a
/// treasure that was there before the page. A promise above the page's limit gets what the gains leave of the room: coin
/// is brought down to it, and a treasure must fit it. None in the list: the op at that position goes, for nothing is left of
/// it. Applying the smaller answer may refuse a payment the member no longer has the coin for, so the caller applies it and
/// asks again. `ops`: the whole answer; `accepted` and `after`: as `over` takes them.
let lowered (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Op option list option =
    match accepted with
    | (_, _, start) :: _ when not (finished start accepted).IsEmpty ->
        /// What comes in from outside, by position: whose it is, and its sum in gold.
        let incoming =
            steps accepted after
            |> List.choose (fun ((index, op, before), next) ->
                match op with
                | ChangeGold(who, gold) when gold > 0 && List.contains who start.Party ->
                    Some(index, Some who, int64 gold)
                | CreateItem { Category = ItemCategory.Treasure } ->
                    things after
                    |> List.tryFind (fun item ->
                        next.Items.ContainsKey item.Id
                        && not (before.Items.ContainsKey item.Id)
                        && theirs start after.PartyLocation after item.Id)
                    |> Option.map (fun item -> index, keeper after item.Id, int64 (Promises.worth item))
                | _ -> None)

        // The part of each sum that is the price of what the member handed over.
        let sales, _ =
            incoming
            |> List.mapFold
                (fun (worth: Map<CharacterId, int64>) (index, who, sum) ->
                    let left = who |> Option.bind worth.TryFind |> Option.defaultValue 0L
                    let price = min sum left

                    let worth =
                        who |> Option.map (fun who -> worth.Add(who, left - price)) |> Option.defaultValue worth

                    (index, (price, sum - price)), worth)
                (handedOver start accepted after
                 |> List.groupBy fst
                 |> List.map (fun (who, things) -> who, things |> List.sumBy snd)
                 |> Map.ofList)

        let room = room start accepted after
        let total = incoming |> List.sumBy (fun (_, _, sum) -> sum)
        let priced = sales |> List.sumBy (fun (_, (price, _)) -> price)
        let rewards = total - priced

        /// What is left of a sum: its price, and its share of the room the prices leave.
        let share (price: int64, reward: int64) =
            price + int64 (bigint reward * bigint (room - priced) / bigint rewards)

        let sales = Map.ofList sales
        let limit = (limits start).Page
        let standing = accepted |> List.map (fun (index, _, world) -> index, world) |> Map.ofList

        let fair, _ =
            ops
            |> List.indexed
            |> List.mapFold
                (fun left (index, op) ->
                    match op, sales.TryFind index, standing.TryFind index with
                    | ChangeGold(who, _), Some sum, _ when total > room ->
                        let gold = int (share sum)
                        (if gold > 0 then Some(ChangeGold(who, gold)) else None), left
                    | CreateItem spec, Some sum, _ when total > room ->
                        Some(
                            CreateItem
                                { spec with
                                    Worth = Some(int (share sum)) }
                        ),
                        left
                    | PromiseReward(who, gold, item, why), _, Some world ->
                        let sum = int64 gold + (item |> Option.map (worthWithin world) |> Option.defaultValue 0L)

                        if sum <= int64 limit || sum <= left then Some op, max 0L (left - sum)
                        elif item.IsNone && left > 0L then Some(PromiseReward(who, int left, None, why)), 0L
                        else None, left
                    | _ -> Some op, left)
                (max 0L (room - max total (room - own start accepted)))

        // The outcome is kept with the quest, and was written of the larger sum too.
        if fair = List.map Some ops then
            None
        else
            fair
            |> List.map (function
                | Some(CompleteQuest(quest, _)) -> Some(CompleteQuest(quest, "the reward is settled"))
                | op -> op)
            |> Some
    | _ -> None

/// What the page tells when an answer was brought down (`lowered`): the ops as they were applied, and the storyteller's beat
/// and summary put right, for both were written of a larger sum.
type Lowered =
    {
        Ops: Op list
        /// The sums as the rules settled them, for the beat.
        Told: string
        /// The page's summary, in place of the storyteller's: every later page reads it.
        Summary: string
    }

/// The `Lowered` of an answer once it is settled: its sums are read off the world after it.
let told (start: World) (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Lowered =
    let gain = gain start after

    let promised =
        after.Promises
        |> List.filter (fun promise -> promise.Open && start.Promises |> List.forall (fun old -> old.Id <> promise.Id))
        |> List.sumBy (_.Amount >> int64)

    let sums =
        [ if gain > 0L && room start accepted after = own start accepted then
              // The Narrator repeats this one (8 of 10 pages, against 1 of 13 with the other; docs/design/quest-pay.md).
              $"The coin and treasure the party gains here come to {money gain} in all, and no larger sum is paid."
          elif gain > 0L then
              $"In all this leaves the party {money gain} richer in coin and treasure, and no more."
          elif promised = 0L then
              "The party is left with no more coin and treasure than before."
          if promised > 0L then
              $"The party is promised {money promised} in coin, still to be paid, and no larger sum." ]
        |> String.concat " "

    let quests = finished start accepted |> List.map (fun quest -> $"\"{quest.Title}\"")

    { Ops = ops
      Told = sums
      Summary = $"""The party finished {String.concat " and " quests}. {sums}""" }
