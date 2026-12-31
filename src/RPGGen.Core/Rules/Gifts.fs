/// A gift or a promise with nothing behind it (#261, docs/design/honest-gains.md): one the player's own words told, one
/// a failed roll had just lost, or one that was to be paid for and was not. Read from the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.Gifts

let private party (world: World) who = List.contains who world.Party

/// Who holds the thing, when that is someone living outside the party: in their hands, or in a container they hold.
let private keeper (world: World) (item: ItemId) =
    Denials.holderOf world Set.empty (Id.item item)
    |> Option.filter (fun who ->
        not (party world who)
        && world.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead))

let private toParty (world: World) (Destination target as destination) =
    Denials.atTheirFeet world destination
    || Denials.holderOf world Set.empty target |> Option.exists (party world)

/// The person whose thing the op gives the party: their own, or a new one of its name made in its place (looked for among
/// `suspects`). `start`: the world before the answer, so a thing they put down first is still theirs.
let private giver (start: World) (world: World) (suspects: CharacterId list) (op: Op) =
    match op with
    | TransferItem(item, destination) when toParty world destination ->
        keeper start item |> Option.orElse (keeper world item)
    | CreateItem spec when toParty world spec.Destination ->
        suspects
        |> List.tryFind (fun who ->
            World.itemsHeldBy who start |> List.exists (fun item -> Names.isSameThing item.Name spec.Name))
    | _ -> None

/// The op hands over what `who` owes the party: the thing promised, or treasure worth no more than the coin promised.
let private isDebt (start: World) (who: CharacterId) (op: Op) =
    match op with
    | TransferItem(item, _) ->
        let worth = start.Items.TryFind item |> Option.map Promises.worth |> Option.defaultValue 0

        Promises.opened start
        |> List.exists (fun promise ->
            promise.From = who
            && match promise.Item with
               | Some owed -> owed = item
               | None -> worth > 0 && worth <= promise.Amount)
    | _ -> false

let private tooDear =
    "does not have the coin that they pay here, so what it was for is not handed over: leave out both the coin and what it buys, or let the others pay a part"

/// Whether a rejection is of a thing that the hero cannot pay for (`unearned`): the page may tell that they have it.
let isTooDear (errors: string list) = errors |> List.exists _.EndsWith(tooDear)

/// The members whose purse is too light for a thing that was refused to them for it (`Denials.Short`): a repair
/// likes to leave out the coin alone.
let short (world: World) (rejected: Rejection list) =
    let buyers =
        rejected
        |> List.choose (fun refused ->
            match refused.Op with
            | CreateItem { Destination = Destination target } when isTooDear refused.Errors ->
                Denials.holderOf world Set.empty target
            | _ -> None)

    rejected
    |> List.choose (fun refused ->
        match refused.Op with
        | ChangeGold(payer, gold) when
            List.contains payer buyers && int64 world.Characters[payer].Purse + int64 gold < 0L
            ->
            Some payer
        | _ -> None)
    |> List.distinct

/// The accepted ops that nothing stands behind, by position, each with its reason:
/// - a thing or a promise from the person whose gift the player's words told (`Denials.Told`);
/// - a thing of a person a party member just failed to rob or sway (`Denials.FailedAgainst`), in a member's hands or pack, unless that person agreed to it;
/// - a thing handed to a member whose own payment in the answer was rejected: it was to be paid for;
/// - a thing made for a member who does not have the coin that the answer has them pay ("Ilse's Bundle", #597), or a reward made for one whom the first answer
///   charged, when the same sum comes in coin.
/// A debt is never one, nor is anything when a member pays or hands goods over. The first two also yield to a roll won
/// against that same person, and to a finished quest that was open before the page.
/// `accepted`: as `Promises.duplicates` takes them; `rejected`: the answer's other ops.
let unearned (denials: Denials.Denials) (accepted: (int * Op * World) list) (rejected: Op list) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let payer op = Op.payer op |> Option.filter (party start)
        let name who = start.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

        let bought =
            accepted |> List.exists (fun (_, op, world) -> (payer op).IsSome || Promises.sells world [] op)

        let thanks =
            accepted
            |> List.exists (fun (_, op, _) ->
                match op with
                | CompleteQuest(quest, _) -> denials.Open.Contains quest
                | _ -> false)

        let unpaid = denials.Short @ (rejected |> List.choose payer)

        let gainedBy who =
            accepted
            |> List.sumBy (function
                | _, ChangeGold(taker, gold), _ when taker = who && gold > 0 -> int64 gold
                | _ -> 0L)

        /// More than the hero's purse holds, also with what the answer gives them.
        let isShort who =
            let gained = gainedBy who

            List.contains who denials.Short
            || rejected
               |> List.exists (function
                   | ChangeGold(payer, gold) ->
                       payer = who && int64 start.Characters[who].Purse + gained + int64 gold < 0L
                   | _ -> false)

        let worthOf op =
            match op with
            | CreateItem { Category = ItemCategory.Treasure
                           Worth = Some worth } -> int64 worth
            | _ -> 0L

        /// A quest ends on the page and this hero pays nothing, so the treasure made for them is its reward, though the first answer charged
        /// them for it by mistake (quest-12).
        let isReward who op = thanks && worthOf op > 0L && not (List.contains who (List.choose payer rejected))

        /// The heroes' coin in the answer is as much as this treasure, or as all that it makes.
        let isInCoin op =
            let gains = start.Party |> List.map gainedBy |> List.filter (fun gold -> gold > 0L)
            let made = accepted |> List.sumBy (fun (_, op, _) -> worthOf op)

            List.contains (worthOf op) gains
            || (not gains.IsEmpty && (List.sum gains = worthOf op || List.sum gains = made))

        /// The member the op puts something in the hands or pack of.
        let receiver (world: World) op =
            match op with
            | TransferItem(_, Destination target) -> Denials.holderOf world Set.empty target
            | CreateItem { Destination = Destination target } -> Denials.holderOf world Set.empty target
            | _ -> None

        let reason world who (op: Op) =
            let out = $"leave the {Denials.opName op} out"
            let earned = thanks || denials.WonAgainst.Contains who

            if isDebt start who op then
                None
            elif denials.Told = Some who && not earned then
                Some
                    $"only the player's words say that {name who} gives or promises this, and {name who} has not; {out}"
            elif
                denials.FailedAgainst.Contains who
                && not earned
                && receiver world op |> Option.exists (party start)
                && not (Asked.grants denials.Answer op)
            then
                Some $"a party roll against {name who} failed on this page, so what they hold stays with them; {out}"
            elif receiver world op |> Option.exists (fun taker -> List.contains taker unpaid) then
                Some $"the payment for {name who}'s thing was rejected, so it is not handed over; {out}"
            else
                None

        if bought then
            []
        else
            let suspects = Option.toList denials.Told @ Set.toList denials.FailedAgainst

            accepted
            |> List.choose (fun (index, op, world) ->
                let from =
                    match op with
                    | PromiseReward(who, _, _, _) -> Some who
                    | _ -> giver start world suspects op

                let why =
                    match from, receiver world op with
                    | Some who, _ -> reason world who op
                    | None, Some taker when op.IsCreateItem && party start taker && isShort taker ->
                        if isReward taker op then
                            // The coin is what stays: a thing handed over later would be paid again for a purse (`QuestTerms.paidOnce`).
                            if isInCoin op then
                                Some "the heroes get this sum in coin already: leave the CreateItem out"
                            else
                                None
                        else
                            Some $"{name taker} {tooDear}"
                    | _ -> None

                why |> Option.map (fun why -> index, why))

/// The coin the members pay, and the seller gets, for a thing that was refused (#465), by position, each with its reason: nothing
/// is bought, so nothing is paid. Only in an answer of which nothing but this coin stands: whatever else it does, a passage
/// or a promise, may be what was paid for. So too in a repair, when the goods were refused before it because the hero's purse is too
/// light (`Denials.Short`), and it holds only the last coin of that hero ("Fenn has 5 gold, and pays them", #586), with who gets it: what else there is may be what it bought. `accepted` and `rejected`: as `unearned` takes them.
let paidForNothing (denials: Denials.Denials) (accepted: (int * Op * World) list) (rejected: Op list) =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let asked = denials.Answer |> Option.map _.Ask.Person |> Option.toList
        let sellers = rejected |> List.choose (giver start start asked)

        let isPrice (_, op, _) =
            match op with
            | ChangeGold(who, gold) -> if gold < 0 then party start who else List.contains who sellers
            | _ -> false

        let isLastCoin (_, op, _) =
            match op with
            | ChangeGold(who, gold) ->
                gold < 0 && List.contains who denials.Short && int64 start.Characters[who].Purse + int64 gold = 0L
            | _ -> false

        let isGain (_, op, _) =
            match op with
            | ChangeGold(who, gold) -> gold > 0 && not (party start who)
            | _ -> false

        if not sellers.IsEmpty && List.forall isPrice accepted then
            accepted
            |> List.map (fun (index, _, _) ->
                index, "the thing this pays for was refused, so no coin changes hands: write both or neither")
        elif accepted |> List.forall (fun one -> isLastCoin one || isGain one) then
            // The coin of each hero, with the reason, and with it all that somebody gets for it.
            match accepted |> List.filter isLastCoin |> List.choose (fun (_, op, _) -> Op.payer op) with
            | [] -> []
            | first :: _ ->
                accepted
                |> List.map (fun (index, op, _) ->
                    let who = Op.payer op |> Option.defaultValue first
                    index, $"{start.Characters[who].Name} {tooDear}")
        else
            []
