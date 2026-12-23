/// The most a page may give the party (#271, #312, #261, docs/design/exploit-hunter.md sections 39 and 40;
/// docs/design/quest-pay.md; docs/design/honest-gains.md): one table by level.
/// With nothing behind it a gain has a small limit, and after a won roll a larger one (a won roll is no licence for any
/// sum); over it, it is refused. A finished quest and a sale have a most of their own and are never refused: what is over
/// it is brought down to it, and the page tells that sum. The gain is the coin and treasure the whole party holds, so a
/// purchase, a share between members or a pick-up of what already lay at their feet from this page adds nothing. Nor does
/// treasure that was in the world before the page and that nobody living held: it is theirs to take.
module RPGGen.Core.PageLimit

/// The sums for a party's level, in cp.
type Limits =
    {
        /// The lowest level they hold from.
        From: int
        /// A gain with nothing behind it (#261), and what a sale may bring over the SRD price of the goods handed over.
        Bare: int
        /// A gain after a won party roll (Ryan's choice, 22 Dec, exploit-hunter.md section 39's Middle), and a new promise.
        Won: int
        /// What a finished quest may pay.
        Reward: int
    }

/// All the sizes, by the highest level in the party.
let table =
    let line from bare won reward =
        { From = from
          Bare = bare * 100
          Won = won * 100
          Reward = reward * 100 }

    [ line 1 50 200 500
      line 5 250 1_000 2_500
      line 11 2_500 10_000 25_000
      line 17 10_000 40_000 100_000 ]

/// The table's line for a party whose highest level is `level`.
let atLevel (level: int) = table |> List.findBack (fun line -> line.From <= max 1 level)

/// The table's line for this world's party.
let limits (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.map _.Level
    |> List.fold max 1
    |> atLevel

/// What a page may give with no payment, promise or quest behind it. Ryan may drop the smaller sum: then this function, the
/// table's `Bare` and every `won` in this file go, and `Won` stands alone.
let private loose (won: bool) (limits: Limits) = if won then limits.Won else limits.Bare

/// The coin and treasure the party holds, in cp. `start`: the world before the answer; treasure the answer made at the
/// party's feet is theirs too. As int64, so no sum in an answer is too large to count.
let private wealth (start: World) (world: World) =
    let theirs (item: Item) =
        match Denials.holderOf world Set.empty (Id.item item.Id) with
        | Some holder -> List.contains holder world.Party
        | None ->
            not (start.Items.ContainsKey item.Id)
            && Denials.restsAt world Set.empty (Id.item item.Id) = Some start.PartyLocation

    let coin = world.Party |> List.choose world.Characters.TryFind |> List.sumBy (_.Gold >> int64)

    let treasure =
        world.Items.Values
        |> Seq.sumBy (fun item ->
            match item.Kind with
            | Treasure value when theirs item -> int64 value * int64 (max 1 item.Quantity)
            | _ -> 0L)

    coin + treasure

/// The gear a member sells: the thing and what lies inside it. Treasure is left out: the party's wealth falls by its worth.
let private goods (world: World) (sold: ItemId) =
    world.Items.Values
    |> Seq.filter (fun item -> not item.Kind.IsTreasure && Denials.isIn world Set.empty sold item.Id)
    |> Seq.toList

/// The most an answer may bring the party when something stands behind its gains, in cp: a finished quest that was open
/// before it, or goods a member sells (their SRD price and a little over; when the SRD lists no price for one, code cannot tell a fair
/// price from a high one, so the little is what a won roll allows). None: nothing does. `won`: a party roll was won on the page.
let private backed (won: bool) (start: World) (accepted: (int * Op * World) list) =
    let finishes =
        accepted
        |> List.exists (fun (_, op, _) ->
            match op with
            | CompleteQuest(quest, _) -> start.Quests.ContainsKey quest
            | _ -> false)

    let sold =
        accepted
        |> List.choose (fun (_, op, world) ->
            match op with
            | TransferItem(item, _) when Promises.sells world [] op -> Some(goods world item)
            | _ -> None)

    let prices = sold |> List.concat |> List.map Promises.price

    let limits = limits start

    [ if finishes then
          int64 limits.Reward
      if not sold.IsEmpty then
          let over = if List.contains None prices then limits.Won else loose won limits

          int64 over + (prices |> List.sumBy (Option.defaultValue 0 >> int64)) ]
    |> List.sortDescending
    |> List.tryHead

/// Each accepted op with its position and what it changed of the party's wealth, in cp. Two change nothing here: a
/// `PayPromise` (its promise was held to the limit when it was made), and taking treasure that was there before the page
/// and that nobody living held.
let private changes (start: World) (accepted: (int * Op * World) list) (after: World) =
    let worlds = (accepted |> List.tail |> List.map (fun (_, _, world) -> world)) @ [ after ]

    let free (item: ItemId) =
        start.Items.ContainsKey item
        && Denials.holderOf start Set.empty (Id.item item)
           |> Option.bind start.Characters.TryFind
           |> Option.forall (fun holder -> holder.Life = Dead)

    List.zip accepted worlds
    |> List.map (fun ((index, op, before), next) ->
        let change = wealth start next - wealth start before

        index,
        op,
        match op with
        | PayPromise _ -> 0L
        | TransferItem(item, _) when free item -> min 0L change
        | _ -> change)

/// The accepted ops that take the page over the limit, by position, each with its reason: a promise above it, and each
/// gain that does not fit what is left of it, in answer order. `won`: a party roll was won on the page. `accepted`: as
/// `Promises.duplicates` takes them; `after`: the world after them all. Coin the members pay out in the answer makes
/// room for coin up.
let over (won: bool) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let promised = (limits start).Won

        let promises =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | PromiseReward(_, cp, item, _) ->
                    let worth = item |> Option.bind world.Items.TryFind |> Option.map Promises.worth

                    if cp + defaultArg worth 0 > promised then
                        Some(
                            index,
                            $"a promise to the party may be worth at most {Text.money promised} in coin and treasure; leave the PromiseReward out"
                        )
                    else
                        None
                | _ -> None)

        if (backed won start accepted).IsSome then
            promises
        else
            let limit = loose won (limits start)
            let changes = changes start accepted after

            let paidOut =
                changes
                |> List.sumBy (fun (_, op, change) -> if op.IsChangeGold && change < 0L then -change else 0L)

            /// The promise this gain looks like, to be written as one: a thing its promiser holds, or the very sum owed.
            let asPromise (op: Op) (change: int64) =
                Promises.opened start
                |> List.tryFind (fun promise ->
                    match op with
                    | TransferItem(item, _) when start.Items.ContainsKey item -> Promises.holds start promise.From item
                    | _ -> change = int64 promise.Cp)
                |> Option.map (fun promise ->
                    $" (if this is what {start.Characters[promise.From].Name} promised, write a KeepPromise instead)")
                |> Option.defaultValue ""

            let _, gains =
                changes
                |> List.fold
                    (fun (left, refused) (index, op, change) ->
                        if change <= 0L then
                            left, refused
                        elif change <= left then
                            left - change, refused
                        else
                            left,
                            refused
                            @ [ index,
                                $"with no payment, promise paid or quest completed behind it, the party gains at most {Text.money limit} in coin and treasure on one page, all members together{asPromise op change}; leave the {Denials.opName op} out" ])
                    (int64 limit + paidOut, [])

            promises @ gains

/// An answer brought down to what the party's level allows (`lowered`): its ops, and what the party gains in all, in cp,
/// when a reward was brought down (None: only a treasure still in someone else's hands was).
type Lowered = { Ops: Op list; Paid: int option }

/// The members' own payments in the answer, by position: coin they give up that is no share of the gain. A share is a
/// member's coin passed on (one collects and gives the others their part): they gained at least that much, and it is what
/// one other member gains, or what all the others gain together.
let private payments (start: World) (accepted: (int * Op * World) list) =
    let coin =
        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | ChangeGold(who, cp) when List.contains who start.Party -> Some(index, who, int64 cp)
            | _ -> None)

    let ups = coin |> List.filter (fun (_, _, cp) -> cp > 0L)

    coin
    |> List.filter (fun (_, payer, cp) ->
        let own, others = ups |> List.partition (fun (_, who, _) -> who = payer)
        let total = List.sumBy (fun (_, _, up) -> up)

        let shared =
            total own >= -cp && (total others = -cp || others |> List.exists (fun (_, _, up) -> up = -cp))

        cp < 0L && not shared)
    |> List.map (fun (index, _, cp) -> index, -cp)
    |> Map.ofList

/// The answer with what stands behind its gains measured (`backed`), or None when they are within it. Over it, every gain
/// of coin and new treasure in the answer shrinks in proportion, and so does a member's share passed on, so a split stays a
/// split; what a member pays for something stays as written (`payments`), and so does an op the rules rejected. No single
/// treasure an answer makes is worth more than a quest's reward, whoever holds it, so one handed over on a later page is
/// bounded too: a thing that was there before the page is therefore handed over whole. `ops`: the whole answer; `accepted`
/// and `after`: as `over` takes them.
let lowered (won: bool) (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Lowered option =
    match accepted with
    | [] -> None
    | (_, _, start) :: _ ->
        let payments = payments start accepted
        let judged = accepted |> List.map (fun (index, _, _) -> index) |> Set.ofList

        // What is not bounded here: a promise's payment, and a thing that was there before the page.
        let changes =
            changes start accepted after
            |> List.filter (fun (index, _, _) -> not (payments.ContainsKey index))
            |> List.map (fun (_, op, change) ->
                match op with
                | TransferItem(item, _) when start.Items.ContainsKey item -> op, min 0L change
                | _ -> op, change)

        let gain = changes |> List.sumBy snd

        // Treasure handed over is given whole, so the coin for it makes up its worth first.
        let given = changes |> List.sumBy (fun (op, change) -> if op.IsTransferItem then max 0L -change else 0L)

        let most = backed won start accepted |> Option.filter (fun most -> gain > most)

        /// The sum's share of the most; never nothing.
        let share (cp: int) =
            match most with
            | None -> cp
            | Some most ->
                match int (int64 cp * (most + given) / (gain + given)) with
                | 0 -> sign cp
                | share -> share

        let fair =
            ops
            |> List.indexed
            |> List.map (fun (index, op) ->
                match op with
                | ChangeGold(who, cp) when judged.Contains index && not (payments.ContainsKey index) ->
                    ChangeGold(who, share cp)
                | CreateItem({ Category = ItemCategory.Treasure
                               ValueCp = Some value } as spec) when judged.Contains index ->
                    let each = (limits start).Reward / max 1 spec.Quantity |> max 1

                    CreateItem
                        { spec with
                            ValueCp = Some(min each (share value)) }
                | op -> op)

        if fair = ops then
            None
        else
            let paid = payments.Values |> Seq.sum

            Some
                { Ops = fair
                  Paid =
                    most |> Option.map (fun most -> int (most + wealth start after - wealth start start + paid - gain)) }

/// `text` with the sum the rules settled on after it: the storyteller wrote of a larger one.
let toldAfter (paid: int) (text: string) =
    let sum =
        $"The coin and treasure the party gains here come to {Text.money paid} in all, and no larger sum is paid."

    if text = "" then sum else $"{text} {sum}"
