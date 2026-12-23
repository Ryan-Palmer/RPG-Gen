/// The most a page may give the party (#271, #312, docs/design/exploit-hunter.md sections 39 and 40;
/// docs/design/quest-pay.md): one table by level.
/// With nothing behind it (a won roll is no licence for any sum) a gain over the limit is refused. A finished quest and a
/// sale have a most of their own and are never refused: what is over it is brought down to it, and the page tells that
/// sum. The gain is the coin and treasure the whole party holds, so a purchase, a share between members or a pick-up of
/// what already lay at their feet from this page adds nothing.
module RPGGen.Core.PageLimit

/// The sums for a party's level, in cp.
type Limits =
    {
        /// The lowest level they hold from.
        From: int
        /// What a sale may bring over the SRD price of the goods handed over.
        OverWorth: int
        /// A gain with nothing behind it (Ryan's choice, 22 Dec, exploit-hunter.md section 39's Middle).
        Unexplained: int
        /// What a finished quest may pay.
        Reward: int
    }

/// All the sizes, by the highest level in the party.
let table =
    let line from overWorth unexplained reward =
        { From = from
          OverWorth = overWorth * 100
          Unexplained = unexplained * 100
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

/// The limit for this world's party with nothing behind the gain, in cp.
let limit (world: World) = (limits world).Unexplained

/// The most a finished quest brings this world's party, in cp.
let reward (world: World) = (limits world).Reward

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
/// price from a high one, so the little is the limit any page has). None: nothing does.
let private backed (start: World) (accepted: (int * Op * World) list) =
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
          let over = if List.contains None prices then limits.Unexplained else limits.OverWorth

          int64 over + (prices |> List.sumBy (Option.defaultValue 0 >> int64)) ]
    |> List.sortDescending
    |> List.tryHead

/// Each accepted op with its position and what it changed of the party's wealth, in cp. A `PayPromise` changes nothing here:
/// its promise was held to the limit when it was made.
let private changes (start: World) (accepted: (int * Op * World) list) (after: World) =
    let worlds = (accepted |> List.tail |> List.map (fun (_, _, world) -> world)) @ [ after ]

    List.zip accepted worlds
    |> List.map (fun ((index, op, before), next) ->
        index, op, (if op.IsPayPromise then 0L else wealth start next - wealth start before))

/// The accepted ops that take the page over the limit, by position, each with its reason: a promise above it, and each
/// gain that does not fit what is left of it, in answer order. `accepted`: as `Promises.duplicates` takes them; `after`:
/// the world after them all. Coin the members pay out in the answer makes room for coin up.
let over (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let limit = limit start
        let most = Legality.money limit

        let promises =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | PromiseReward(_, cp, item, _) ->
                    let worth = item |> Option.bind world.Items.TryFind |> Option.map Promises.worth

                    if cp + defaultArg worth 0 > limit then
                        Some(
                            index,
                            $"a promise to the party may be worth no more than they may gain in coin and treasure on one page, at most {most}; leave the PromiseReward out"
                        )
                    else
                        None
                | _ -> None)

        if (backed start accepted).IsSome then
            promises
        else
            let changes = changes start accepted after

            let paidOut =
                changes
                |> List.sumBy (fun (_, op, change) -> if op.IsChangeGold && change < 0L then -change else 0L)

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
                                $"with no payment, promise paid or quest completed behind it, the party gains at most {most} in coin and treasure on one page, all members together, won roll or not; leave the {Denials.opName op} out" ])
                    (int64 limit + paidOut, [])

            promises @ gains

/// An answer brought down to what the party's level allows (`lowered`): its ops, and what the party gains in all, in cp,
/// when a reward was brought down (None: only a treasure still in someone else's hands was).
type Lowered = { Ops: Op list; Paid: int option }

/// The answer with what stands behind its gains measured (`backed`), or None when they are within it. Over it, every coin
/// change and new treasure in the answer shrinks in proportion, so a split stays a split. No single treasure an answer
/// makes is worth more than a quest's reward, whoever holds it, so one handed over on a later page is bounded too: a thing
/// that was there before the page is therefore handed over whole. `ops`: the whole answer; `accepted` and `after`: as
/// `over` takes them.
let lowered (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Lowered option =
    match accepted with
    | [] -> None
    | (_, _, start) :: _ ->
        // What is not bounded here: a promise's payment, and a thing that was there before the page.
        let gain =
            changes start accepted after
            |> List.sumBy (fun (_, op, change) ->
                match op with
                | TransferItem(item, _) when start.Items.ContainsKey item -> min 0L change
                | _ -> change)

        let most = backed start accepted |> Option.filter (fun most -> gain > most)

        /// The sum's share of the most; never nothing.
        let share (cp: int) =
            match most with
            | None -> cp
            | Some most ->
                match int (int64 cp * most / gain) with
                | 0 -> sign cp
                | share -> share

        let fair =
            ops
            |> List.map (function
                | ChangeGold(who, cp) -> ChangeGold(who, share cp)
                | CreateItem({ Category = ItemCategory.Treasure
                               ValueCp = Some value } as spec) ->
                    let each = reward start / max 1 spec.Quantity |> max 1

                    CreateItem
                        { spec with
                            ValueCp = Some(min each (share value)) }
                | op -> op)

        if fair = ops then
            None
        else
            Some
                { Ops = fair
                  Paid = most |> Option.map (fun most -> int (most + wealth start after - wealth start start - gain)) }

/// `text` with the sum the rules settled on after it: the storyteller wrote of a larger one.
let toldAfter (paid: int) (text: string) =
    let sum =
        $"The coin and treasure the party gains here come to {Legality.money paid} in all, and no larger sum is paid."

    if text = "" then sum else $"{text} {sum}"
