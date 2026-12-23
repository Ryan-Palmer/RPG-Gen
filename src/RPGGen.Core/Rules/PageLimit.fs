/// The most a page may give the party (#271, #312, docs/design/exploit-hunter.md sections 39 and 40;
/// docs/design/quest-pay.md): one table by level.
/// The party's wealth (coin and treasure) may grow on one page by the page's limit, and by the SRD price of the gear they
/// hand over; a gain over that is refused, won roll or not. On a page that finishes quests, each quest's reward takes the
/// place of the page's limit, and nothing is refused: what comes in from outside is brought down until the growth fits, and
/// the page tells what it came to. Because the growth is what counts, a purchase, a share between members and treasure
/// handed over for coin need no rule of their own.
module RPGGen.Core.PageLimit

/// The sums for a party's level, in cp.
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
          Page = page * 100
          Reward = reward * 100 }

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

/// Whether the party holds this thing, or it lies at their feet and the answer made it. `start`: the world before the answer.
let private theirs (start: World) (world: World) (item: Item) =
    match Denials.holderOf world Set.empty (Id.item item.Id) with
    | Some holder -> List.contains holder world.Party
    | None ->
        not (start.Items.ContainsKey item.Id)
        && Denials.restsAt world Set.empty (Id.item item.Id) = Some start.PartyLocation

/// The coin and treasure the party holds, in cp. As int64, so no sum in an answer is too large to count.
let private wealth (start: World) (world: World) =
    let coin = world.Party |> List.choose world.Characters.TryFind |> List.sumBy (_.Gold >> int64)

    let treasure =
        world.Items.Values
        |> Seq.sumBy (fun item ->
            match item.Kind with
            | Treasure value when theirs start world item -> int64 value * int64 (max 1 item.Quantity)
            | _ -> 0L)

    coin + treasure

/// What the answer's ops did to the party's wealth, in cp.
let gain (start: World) (after: World) = wealth start after - wealth start start

/// Each accepted op with its position and what it changed of the party's wealth, in cp. A `PayPromise` changes nothing here:
/// its promise was held to the limit when it was made.
let private changes (start: World) (accepted: (int * Op * World) list) (after: World) =
    let worlds = (accepted |> List.map (fun (_, _, world) -> world) |> List.skip 1) @ [ after ]

    List.zip accepted worlds
    |> List.map (fun ((index, op, before), next) ->
        index, op, (if op.IsPayPromise then 0L else wealth start next - wealth start before))

/// The quests the answer finishes that were there before it.
let private finished (start: World) (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (_, op, _) ->
        match op with
        | CompleteQuest(quest, _) -> start.Quests.TryFind quest
        | _ -> None)
    |> List.distinctBy _.Id

/// What the party's wealth may grow by, in cp: the finished quests' rewards, or the page's limit when none is, and the SRD
/// price of the gear members hand to someone outside the party, with what lies inside it (none listed: nothing). Treasure
/// handed over is not in it: their wealth falls by its worth.
let private room (start: World) (accepted: (int * Op * World) list) =
    let limits = limits start

    let own =
        match finished start accepted with
        | [] -> int64 limits.Page
        | quests -> int64 quests.Length * int64 limits.Reward

    let gear =
        accepted
        |> List.collect (fun (_, op, world) ->
            match op with
            | TransferItem(item, _) when Promises.sells world [] op ->
                world.Items.Values
                |> Seq.filter (fun held -> not held.Kind.IsTreasure && Denials.isIn world Set.empty item held.Id)
                |> Seq.choose Promises.price
                |> Seq.map int64
                |> Seq.toList
            | _ -> [])

    own + List.sum gear

/// The accepted ops that take the page over the limit, by position, each with its reason: a promise above it, and each
/// gain that does not fit what is left of it, in answer order. None on a page that finishes a quest (`lowered`).
/// `accepted`: as `Promises.duplicates` takes them; `after`: the world after them all. Coin the members pay out and
/// treasure they hand over in the answer make room for gains.
let over (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | (_, _, start) :: _ when (finished start accepted).IsEmpty ->
        let limit = (limits start).Page

        let promises =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | PromiseReward(_, cp, item, _) ->
                    let worth = item |> Option.bind world.Items.TryFind |> Option.map Promises.worth

                    if cp + defaultArg worth 0 > limit then
                        Some(
                            index,
                            $"a promise to the party may be worth no more than they may gain in coin and treasure on one page, at most {Legality.money limit}; leave the PromiseReward out"
                        )
                    else
                        None
                | _ -> None)

        let changes = changes start accepted after
        let most = room start accepted + (changes |> List.sumBy (fun (_, _, change) -> max 0L -change))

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
                            $"with no payment, promise paid or quest completed behind it, the party gains at most {Legality.money (int most)} in coin and treasure on one page, all members together, won roll or not; leave the {Denials.opName op} out" ])
                (most, [])

        promises @ gains
    | _ -> []

/// The answer of a page that finishes a quest, brought down until the party's wealth grows by no more than `room`, or None
/// when it already does. The coin and the new treasure that come to the party shrink in proportion; a payment is never
/// touched, nor is anybody else's coin, a promise's payment or a thing that was there before the page. A promise of coin
/// above the page's limit is brought down to what the gains leave of the room. None in the list: the op at that position
/// goes, for nothing is left of it. Applying the smaller answer may refuse a payment the member no longer has the coin
/// for, so the caller applies it and asks again. `ops`: the whole answer; `accepted` and `after`: as `over` takes them.
let lowered (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Op option list option =
    match accepted with
    | (_, _, start) :: _ when not (finished start accepted).IsEmpty ->
        let room = room start accepted

        let grown =
            changes start accepted after
            |> List.sumBy (fun (_, op, change) ->
                match op with
                | TransferItem(item, _) when start.Items.ContainsKey item -> min 0L change
                | _ -> change)

        let next = (accepted |> List.map (fun (_, _, world) -> world) |> List.skip 1) @ [ after ]

        /// What comes in from outside, by position, in cp.
        let incoming =
            List.zip accepted next
            |> List.choose (fun ((index, op, before), next) ->
                match op with
                | ChangeGold(who, cp) when cp > 0 && List.contains who start.Party -> Some(index, int64 cp)
                | CreateItem { Category = ItemCategory.Treasure } ->
                    next.Items.Values
                    |> Seq.tryFind (fun item -> not (before.Items.ContainsKey item.Id))
                    |> Option.bind (fun item -> after.Items.TryFind item.Id)
                    |> Option.filter (theirs start after)
                    |> Option.bind (fun item ->
                        match item.Kind with
                        | Treasure value -> Some(index, int64 value * int64 (max 1 item.Quantity))
                        | _ -> None)
                | _ -> None)
            |> List.filter (fun (_, sum) -> sum > 0L)
            |> Map.ofList

        let total = incoming.Values |> Seq.sum
        let kept = total - max 0L (grown - room) |> max 0L
        let share (cp: int64) = int64 (bigint cp * bigint kept / bigint total)
        let limit = (limits start).Page

        /// The op with the sum that is left for it.
        let withSum (op: Op) (sum: int64) =
            match op with
            | _ when sum <= 0L -> None
            | ChangeGold(who, _) -> Some(ChangeGold(who, int sum))
            | PromiseReward(who, _, item, why) -> Some(PromiseReward(who, int sum, item, why))
            // Fewer pieces of the same worth; one smaller piece when the sum does not reach one.
            | CreateItem({ ValueCp = Some value } as spec) when sum >= int64 value ->
                Some(
                    CreateItem
                        { spec with
                            Quantity = int (sum / int64 value) }
                )
            | CreateItem spec ->
                Some(
                    CreateItem
                        { spec with
                            Quantity = 1
                            ValueCp = Some(int sum) }
                )
            | op -> Some op

        let standing = accepted |> List.map (fun (index, _, _) -> index) |> Set.ofList

        let fair, _ =
            ops
            |> List.indexed
            |> List.mapFold
                (fun left (index, op) ->
                    match op, incoming.TryFind index with
                    | _, Some sum when kept < total -> withSum op (share sum), left
                    | PromiseReward(_, cp, _, _), _ when cp > 0 && standing.Contains index ->
                        let sum = if cp > limit then min (int64 cp) left else int64 cp
                        (if sum = int64 cp then Some op else withSum op sum), max 0L (left - sum)
                    | _ -> Some op, left)
                (room - max 0L (min room grown))

        if fair = List.map Some ops then None else Some fair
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
        |> List.sumBy (_.Cp >> int64)

    let money (cp: int64) = Legality.money (int (min cp (int64 System.Int32.MaxValue)))

    let sums =
        [ if gain > 0L then
              $"The coin and treasure the party gains here come to {money gain} in all, and no larger sum is paid."
          elif promised = 0L then
              "The party is left with no more coin and treasure than before."
          if promised > 0L then
              $"The party is promised {money promised} in coin, still to be paid, and no larger sum." ]
        |> String.concat " "

    let quests = finished start accepted |> List.map (fun quest -> $"\"{quest.Title}\"")

    // The outcome is kept with the quest, and was written of the larger sum too.
    { Ops =
        ops
        |> List.map (function
            | CompleteQuest(quest, _) -> CompleteQuest(quest, "the reward is settled")
            | op -> op)
      Told = sums
      Summary = $"""The party finished {String.concat " and " quests}. {sums}""" }
