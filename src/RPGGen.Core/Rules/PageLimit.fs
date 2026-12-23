/// The most a page may give the party (#271, #312, #261, docs/design/exploit-hunter.md sections 39 and 40;
/// docs/design/quest-pay.md; docs/design/honest-gains.md): one table by level.
/// How much depends on what is behind the gain: nothing, a won roll, or a finished quest. A gain over the first two is
/// refused. A finished quest's reward and a sale's price are never refused: what is over is brought down to the most, and
/// the page tells that sum. The gain is the coin and treasure the whole party holds, so a purchase, a share between members
/// or a pick-up of what already lay at their feet from this page adds nothing. Nor does treasure that was in the world
/// before the page and that nobody living held: it is theirs to take.
module RPGGen.Core.PageLimit

/// The most the party gains on a page, in cp, by what is behind it.
type Limits =
    {
        /// Nothing (#261).
        Bare: int
        /// A roll a member won, or a new promise: neither is a licence for any sum (Ryan's choice, 22 Dec, section 39's Middle).
        Won: int
        /// A finished quest (#312).
        Reward: int
    }

let private gold bare won reward =
    { Bare = bare * 100
      Won = won * 100
      Reward = reward * 100 }

/// By the highest level in the party: the lowest level a line holds from, and its limits (written in gp).
let table =
    [ 1, gold 50 200 500
      5, gold 250 1_000 2_500
      11, gold 2_500 10_000 25_000
      17, gold 10_000 40_000 100_000 ]

/// The table's line for a party whose highest level is `level`.
let atLevel (level: int) = table |> List.findBack (fun (from, _) -> from <= max 1 level) |> snd

/// The limits for this world's party.
let limits (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.map _.Level
    |> List.fold max 1
    |> atLevel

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

/// The answer completes a quest open before it.
let private finishes (start: World) (accepted: (int * Op * World) list) =
    accepted
    |> List.exists (fun (_, op, _) ->
        match op with
        | CompleteQuest(quest, _) -> start.Quests.ContainsKey quest
        | _ -> false)

/// What the goods sold in the answer are worth by the SRD, in cp; None when nothing is sold. Treasure counts nothing here:
/// the party's wealth falls by its worth when it goes.
let private sold (accepted: (int * Op * World) list) =
    let worth (item: Item) =
        match item.Kind with
        | Weapon key
        | Armor key -> Srd.priceOfKey key
        | Gear -> Srd.priceOf item.Name
        | Treasure _ -> None
        |> Option.map (Srd.lotPrice (Srd.bundleOf item.Name) item.Quantity)
        |> Option.defaultValue 0

    let goods =
        accepted
        |> List.choose (fun (_, op, world) ->
            match op with
            | TransferItem(item, _) when Promises.sells world [] op -> world.Items.TryFind item
            | _ -> None)

    if goods.IsEmpty then None else Some(goods |> List.sumBy worth)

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

/// The most this answer's gains may come to with no quest finished: `won`, a party roll was won on the page.
let private unfinished (won: bool) (start: World) = if won then (limits start).Won else (limits start).Bare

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

        if finishes start accepted || (sold accepted).IsSome then
            promises
        else
            let limit = unfinished won start
            let changes = changes start accepted after

            let paidOut =
                changes
                |> List.sumBy (fun (_, op, change) -> if op.IsChangeGold && change < 0L then -change else 0L)

            let behind =
                if won then
                    "with no payment, promise paid or quest completed behind it"
                else
                    "with no payment, promise paid, won roll or quest completed behind it"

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
                                $"{behind}, the party gains at most {Text.money limit} in coin and treasure on one page, all members together; leave the {Denials.opName op} out" ])
                    (int64 limit + paidOut, [])

            promises @ gains

/// An answer brought down to what the party's level allows (`lowered`): its ops, and what the party gains in all, in cp,
/// when a reward was brought down (None: only a treasure still in someone else's hands was).
type Lowered = { Ops: Op list; Paid: int option }

/// The answer with its rewards brought down to what the party's level allows, or None when they are within it. When a
/// finished quest brings the party more than the reward, or a sale more than an ordinary gain and its goods' worth, every coin change and new treasure in the answer
/// shrinks in proportion, so a split stays a split. No single treasure an answer makes is worth more than the reward,
/// whoever holds it, so one handed over on a later page is bounded too: a thing that was there before the page is
/// therefore handed over whole. `ops`: the whole answer; `accepted` and `after`: as `over` takes them.
let lowered (won: bool) (accepted: (int * Op * World) list) (after: World) (ops: Op list) : Lowered option =
    match accepted with
    | [] -> None
    | (_, _, start) :: _ ->
        let reward = (limits start).Reward

        let most =
            match finishes start accepted, sold accepted with
            | true, goods -> Some(int64 (reward + defaultArg goods 0))
            | false, Some goods -> Some(int64 (unfinished won start + goods))
            | false, None -> None

        // Nor is a thing that was there before the page bounded, whoever held it.
        let gain =
            changes start accepted after
            |> List.sumBy (fun (_, op, change) ->
                match op with
                | TransferItem(item, _) when start.Items.ContainsKey item -> min 0L change
                | _ -> change)

        let over = most |> Option.exists (fun most -> gain > most)

        /// The sum's share of the reward; never nothing.
        let share (cp: int) =
            if not over then
                cp
            else
                match int (int64 cp * defaultArg most gain / gain) with
                | 0 -> sign cp
                | share -> share

        let fair =
            ops
            |> List.map (function
                | ChangeGold(who, cp) -> ChangeGold(who, share cp)
                | CreateItem({ Category = ItemCategory.Treasure
                               ValueCp = Some value } as spec) ->
                    let each = reward / max 1 spec.Quantity |> max 1

                    CreateItem
                        { spec with
                            ValueCp = Some(min each (share value)) }
                | op -> op)

        if fair = ops then
            None
        else
            Some
                { Ops = fair
                  Paid =
                    if over then
                        Some(int (defaultArg most gain + wealth start after - wealth start start - gain))
                    else
                        None }

/// `text` with the sum the rules settled on after it: the storyteller wrote of a larger one.
let toldAfter (paid: int) (text: string) =
    let sum =
        $"The coin and treasure the party gains here come to {Text.money paid} in all, and no larger sum is paid."

    if text = "" then sum else $"{text} {sum}"
