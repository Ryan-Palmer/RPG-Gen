/// Promises as structure (#245, docs/design/exploit-hunter.md sections 14 and 24): which promises the party is still
/// owed. A promise is paid by one `PayPromise` op that carries the whole payment (#251); it lapses when its promiser
/// dies or the promised item leaves them.
module RPGGen.Core.Promises

open System.Text.RegularExpressions

/// The item is in `who`'s hands or in a container they hold, and not destroyed.
let holds (world: World) (who: CharacterId) (item: ItemId) =
    world.Items.TryFind item
    |> Option.exists (fun found ->
        not (found.Tags.Contains "destroyed")
        && Denials.holderOf world Set.empty (Id.item found.Id) = Some who)

/// The promise can no longer be kept (#251): its promiser is dead or gone from the world, or the promised item has
/// left them.
let lapsed (world: World) (promise: Promise) =
    match world.Characters.TryFind promise.From with
    | Some promiser when promiser.Life <> Dead -> promise.Item |> Option.exists (holds world promise.From >> not)
    | _ -> true

/// The promises still owed to the party, oldest first: not paid and not lapsed.
let opened (world: World) = world.Promises |> List.filter (fun promise -> promise.Open && not (lapsed world promise))

/// `who` has paid the party this very reward (the same coin in all, or the same item) and the party has not moved since
/// (#332, docs/design/promised-again.md): promised now, it is the same reward again.
let justPaid (world: World) (who: CharacterId) (gold: int) (item: ItemId option) =
    world.Promises
    |> List.exists (fun promise ->
        promise.From = who
        && not promise.Open
        && match world.PaidHere.TryFind promise.Id, promise.Item with
           | Some _, Some paid -> item = Some paid
           | Some paid, None -> item.IsNone && gold = paid
           | None, _ -> false)

/// The id of `who`'s next promise: the next number not taken, for a sequel's world holds only the promises still open (#223).
let nextId (world: World) (who: CharacterId) =
    let made = world.Promises |> List.filter (fun promise -> promise.From = who)

    Seq.initInfinite (fun index -> PromiseId $"{Id.character who}-{made.Length + 1 + index}")
    |> Seq.find (fun id -> made |> List.forall (fun promise -> promise.Id <> id))

/// The `PromiseLapsed` events the world now calls for (#251): each promise still marked open that can no longer be
/// kept. Recorded once, so a lapsed promise stays closed if its item later comes back. Only `Decide.applyInOrder` records
/// it, after an accepted op: a promiser killed by a round page's dice is recorded at the next accepted op, and `opened`
/// leaves the promise out until then.
let lapses (world: World) =
    world.Promises
    |> List.filter (fun promise -> promise.Open && lapsed world promise)
    |> List.map (fun promise -> PromiseLapsed promise.Id)

/// A sale: a member hands goods to someone outside the party other than a paying promiser (goods handed to the
/// promiser are the proof the reward is for, #257).
let sells (world: World) (promisers: CharacterId list) (op: Op) =
    let inParty who = world.Party |> List.contains who

    match op with
    | TransferItem(item, Destination target) ->
        (Denials.holderOf world Set.empty (Id.item item) |> Option.exists inParty)
        && (Denials.holderOf world Set.empty target
            |> Option.exists (fun taker -> not (inParty taker || List.contains taker promisers)))
    | _ -> false

/// The ops of an answer that pay a promise again (#251, docs/design/exploit-hunter.md section 30), by position, each
/// with its reason. `accepted`: the ops the rules accepted, each with its position in the answer and the world it was
/// decided against. Beside an accepted `PayPromise`, a gain to a party member needs a payer in the answer, or it is a
/// duplicate: coin up is paid for while the payouts of the members and of others than the promiser (`ChangeGold` below 0, less what those others get) still cover it, the
/// ups taken in answer order, or by a sale (`sells`); a treasure a paying
/// promiser holds handed to a member is paid for when a member pays coin that has not already covered a coin up (a
/// purchase; #264: a payout spent on another member's share does not also buy the purse); treasure made in a member's
/// hands or pack has no payer, unless it is worth nothing: a letter or keepsake is not the reward again (#257, section
/// 36). Coin taken from a member who pays what they promised, the same sum again, is the payment once more: it left their
/// purse with the `PayPromise` (#324). A won roll does not make a second payment legitimate. Gains from anyone else are
/// not judged here.
let duplicates (accepted: (int * Op * World) list) =
    let party (world: World) (who: CharacterId) = world.Party |> List.contains who

    let toMember (world: World) (Destination target) =
        Denials.holderOf world Set.empty target |> Option.exists (party world)

    /// Each paying promiser with the coin of the payment.
    let payments =
        accepted
        |> List.collect (fun (_, op, world) ->
            match op with
            | PayPromise(id, _, gold, _) ->
                world.Promises
                |> List.filter (fun promise -> promise.Id = id)
                |> List.map (fun promise -> promise.From, gold)
            | _ -> [])

    let promisers = payments |> List.map fst

    let payouts =
        accepted
        |> List.choose (fun (_, op, world) ->
            match op with
            // A member's, or a debt that somebody else pays: only the promiser's own coin is the reward again.
            | ChangeGold(who, gold) when party world who -> Some(who, min gold 0)
            | ChangeGold(who, gold) when not (List.contains who promisers) -> Some(who, gold)
            | _ -> None)
        |> List.groupBy fst
        // Somebody outside the party who gets as much as they pay has paid nothing.
        |> List.sumBy (fun (_, theirs) -> max 0 -(List.sumBy snd theirs))

    let sale = accepted |> List.exists (fun (_, op, world) -> sells world promisers op)

    let again =
        "this answer already pays the promise, and nobody in the answer pays for this gain, so it is the same reward again: leave it out; a member's part of the reward goes in the Shares of the KeepPromise"

    // Coin ups in answer order, each covered while the payouts last (a sale covers them all).
    let unspent, uncovered =
        accepted
        |> List.fold
            (fun (left, uncovered) (index, op, world) ->
                match op with
                | ChangeGold(who, gold) when gold > 0 && party world who ->
                    if sale || gold <= left then
                        left - (if sale then 0 else gold), uncovered
                    else
                        left, uncovered @ [ index ]
                | _ -> left, uncovered)
            (payouts, [])

    let duplicate (index: int) (world: World) (op: Op) =
        match op with
        | ChangeGold(who, gold) when gold < 0 -> party world who && List.contains (who, -gold) payments
        | ChangeGold _ -> List.contains index uncovered
        | TransferItem(item, destination) ->
            toMember world destination
            // His thanks held twice is a treasure; a mended halberd is not.
            && world.Items.TryFind item |> Option.exists _.Kind.IsTreasure
            && promisers
               |> List.exists (fun promiser -> Denials.holderOf world Set.empty (Id.item item) = Some promiser)
            && unspent = 0
        | CreateItem spec ->
            spec.Category = ItemCategory.Treasure
            && defaultArg spec.Worth 0 > 0
            && toMember world spec.Destination
        | _ -> false

    if promisers.IsEmpty then
        []
    else
        accepted
        |> List.filter (fun (index, op, world) -> duplicate index world op)
        |> List.map (fun (index, _, _) -> index, again)

/// What a treasure is worth, the whole stack of it.
let worth = Worth.treasure

/// Why a purse is gone when its coin has paid a promise (`paidFrom`). Nobody is told of it: the page tells of the coin.
let paidOut = "its coin paid the promise"

/// What a promise calls its own pay ("The bounty for the wolf's death"): that names no thing the promise was made for.
let private payWords =
    Regex(
        @"\b(?:rewards?|bount(?:y|ies)|purses?|pay|payments?|fees?|gold|silver|copper|coins?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The purse `gold` paid on a promise of coin came out of (#354, docs/design/paid-purse.md): a treasure the promiser holds
/// that is worth all that was promised, when this coin settles the promise. Not what the promise was made for: a salt cask worth one
/// hero's share was used up (#619). The same reward held twice, so it goes with the payment and cannot be given again. None when the promiser is in the party: they pay from their own coin.
let paidFrom (world: World) (promise: Promise) (gold: int) =
    let all = promise.Amount + (world.PaidHere.TryFind promise.Id |> Option.defaultValue 0)

    if gold <= 0 || gold < promise.Amount || List.contains promise.From world.Party then
        None
    else
        world.Items.Values
        |> Seq.tryFind (fun item ->
            holds world promise.From item.Id
            && worth item = all
            && not (Cues.namesThing (payWords.Replace(promise.For, " ")) item))

/// What a thing costs to buy, all its pieces together; None for anything the table does not list.
let price = Worth.toBuy
