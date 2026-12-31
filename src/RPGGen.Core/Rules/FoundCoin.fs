/// Found coin leaves where it lay (docs/design/found-coin.md). The Resolver gives the heroes the coin and leaves the stash on the floor, or
/// the dead man's purse as full as it was. Read from the answer and the log: coin to heroes that nobody in the answer pays, and one place
/// that it can be from. `TreasureCoin` judges a treasure that the answer puts in a hero's hands.
module RPGGen.Core.FoundCoin

let private goneReason = "its coin was taken out"

/// The coin that heroes get, when nothing in the answer pays for it: no payer, no reward, no sale.
let private unpaid (world: World) (ops: Op list) : (CharacterId * int) list option =
    let party who = List.contains who world.Party

    let isFromElsewhere =
        ops
        |> List.exists (fun op ->
            match op with
            | ChangeGold(who, gold) -> gold < 0 || not (party who)
            | PayPromise _
            | KeepPromise _
            | PromiseReward _
            | CompleteQuest _ -> true
            | _ -> Promises.sells world [] op)

    if isFromElsewhere then
        None
    else
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)
        |> Some
        |> Option.filter (fun coin -> not coin.IsEmpty && (List.distinctBy fst coin).Length = coin.Length)

/// The coin is the treasure's worth: one sum, shares that add up to it, or an equal share each with less over than one more share.
let private isAllOf (worth: int) (coin: (CharacterId * int) list) =
    let total = coin |> List.sumBy (snd >> int64)

    total = int64 worth
    || coin.Length > 1 && coin |> List.forall (fun (_, gold) -> gold = worth / coin.Length)

/// Where the coin was: the answer with that treasure gone, and its worth. A worth of 1 gold is no sign, as in `TreasureCoin`.
let private emptied (world: World) (input: string) (ops: Op list) (coin: (CharacterId * int) list) =
    let isWithNobody target =
        match Denials.holderOf world Set.empty target with
        | None -> true
        | Some who -> world.Characters.TryFind who |> Option.exists (fun person -> person.Life = Dead)

    let isMoved id =
        ops
        |> List.exists (function
            | TransferItem(moved, _)
            | DestroyItem(moved, _) -> moved = id
            | _ -> false)

    let made =
        ops
        |> List.choose (fun op ->
            match op with
            | CreateItem { Category = ItemCategory.Treasure
                           Worth = Some worth
                           Destination = Destination target } when
                worth > 1 && isAllOf worth coin && isWithNobody target
                ->
                Some(List.filter ((<>) op) ops, worth)
            | _ -> None)

    let isInReach (item: Item) =
        match Denials.holderOf world Set.empty (Id.item item.Id) with
        // One hero's coin beside their own purse may be from anybody; shares of just that sum are the purse counted out.
        | Some who when List.contains who world.Party && world.Characters[who].Life <> Dead -> coin.Length > 1
        | _ ->
            isWithNobody (Id.item item.Id)
            && Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation

    let there =
        world.Items.Values
        |> Seq.filter (fun item ->
            Worth.treasure item > 1
            && isAllOf (Worth.treasure item) coin
            && not (item.Tags.Contains "destroyed" || isMoved item.Id)
            && world.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer item.Id)
            && isInReach item
            && Cues.namesThing input item)
        |> Seq.map (fun item -> ops @ [ DestroyItem(item.Id, goneReason) ], Worth.treasure item)
        |> Seq.toList

    match made, there with
    | [ one ], _
    | [], [ one ] -> Some one
    | _ -> None

/// The purses that `settle` emptied and whose coin was then refused, by position: they are as they were.
let stranded (accepted: (int * Op * World) list) (left: Op list) : int list =
    if
        left
        |> List.exists (function
            | ChangeGold(_, gold) -> gold > 0
            | _ -> false)
    then
        accepted
        |> List.choose (function
            | index, DestroyItem(_, reason), _ when reason = goneReason -> Some index
            | _ -> None)
    else
        []

/// What is over goes to the first of those who share.
let private withRest (world: World) (coin: (CharacterId * int) list) (ops: Op list, worth: int) =
    let front = world.Party |> List.tryFind (fun who -> coin |> List.exists (fst >> (=) who))
    let rest = worth - (coin |> List.sumBy snd)

    ops
    |> List.map (function
        | ChangeGold(who, gold) when Some who = front -> ChangeGold(who, gold + rest)
        | op -> op)

/// The one body here that the words name and that has the coin. Not what somebody has promised the heroes.
let private fromBody (world: World) (input: string) (coin: (CharacterId * int) list) =
    let total = coin |> List.sumBy (snd >> int64)

    let isOwed = Promises.opened world |> List.exists (fun promise -> int64 promise.Amount >= total)

    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Life = Dead
        && not (coin |> List.exists (fst >> (=) person.Id))
        && person.Location = world.PartyLocation
        && int64 person.Purse >= total
        && not isOwed
        && Cues.namesSomeone person.Name (Id.character person.Id) input)
    |> Seq.toList
    |> function
        | [ body ] -> Some(ChangeGold(body.Id, -(int total)))
        | _ -> None

/// The answer with the coin gone from where it was. `world`: before the answer. Not for a round page.
let settle (world: World) (input: string) (ops: Op list) : Op list =
    match unpaid world ops with
    | None -> ops
    | Some coin ->
        match emptied world input ops coin with
        | Some found -> withRest world coin found
        | None -> ops @ (fromBody world input coin |> Option.toList)
