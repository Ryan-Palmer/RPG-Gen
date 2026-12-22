/// A member's own goods sold (#274, docs/design/sale-direction.md): the Resolver often writes a sale backwards (the
/// seller's `ChangeGold` below 0, the buyer's above). Its ops alone look the same as an honest payment beside a
/// handover, so a side question (QuestionPrompts.saleQuestion: SELL, PAY, TRADE or UNCLEAR, from the player's words, two option
/// orders) asks which it is, only when an answer has that shape, and a clear SELL turns the coin round.
module RPGGen.Core.Sales

open System
open System.Text.RegularExpressions

/// A thing a member holds, handed to someone outside the party.
type Sale =
    { Item: Item
      Seller: Character
      Buyer: Character }

/// The words name the thing, by its name's last word ("his old quarterstaff", "the pelt").
let private names (input: string) (item: Item) =
    item.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Array.tryLast
    |> Option.exists (fun noun -> Regex.IsMatch(input, $@"\b{Regex.Escape noun}(?:s|es)?\b", RegexOptions.IgnoreCase))

let private holderOf (world: World) (target: string) =
    Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind

let private reaches (world: World) (who: CharacterId) (Destination target) =
    holderOf world target |> Option.exists (fun holder -> holder.Id = who)

/// Goods come to this member in the same answer (bought, or traded in), other than treasure made in their hands.
let private buysToo (world: World) (ops: Op list) (who: CharacterId) =
    ops
    |> List.exists (function
        | CreateItem spec -> spec.Category <> ItemCategory.Treasure && reaches world who spec.Destination
        | TransferItem(id, target) -> reaches world who target && not (reaches world who (Destination(Id.item id)))
        | _ -> false)

let private charged (ops: Op list) (who: CharacterId) =
    ops
    |> List.exists (function
        | ChangeGold(payer, cp) -> payer = who && cp < 0
        | _ -> false)

/// The things to ask about: a thing the words name, handed by the member who holds it to someone outside the party,
/// where the answer charges that member and brings them no goods. Each thing once.
let asked (world: World) (input: string) (ops: Op list) : Sale list =
    let member' (character: Character) = world.Party |> List.contains character.Id

    ops
    |> List.choose (function
        | TransferItem(id, Destination target) ->
            match world.Items.TryFind id, holderOf world (Id.item id), holderOf world target with
            | Some item, Some seller, Some buyer when member' seller && not (member' buyer) && names input item ->
                Some
                    { Item = item
                      Seller = seller
                      Buyer = buyer }
            | _ -> None
        | _ -> None)
    |> List.distinctBy _.Item.Id
    |> List.filter (fun sale -> charged ops sale.Seller.Id && not (buysToo world ops sale.Seller.Id))

/// TRADE (part exchange) and UNCLEAR leave the answer as written, as PAY does.
let answers = [ "SELL"; "PAY"; "TRADE"; "UNCLEAR" ]

/// Stricter than the rulings' 0.7: turning an honest payment costs more than missing a sale (chosen after the second
/// blind set, docs/design/sale-direction.md section 12).
let threshold = 0.9

/// SELL in every order, by at least the threshold. Missing odds are no answer.
let isSale (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "SELL" odds

/// The sales to turn: those of a member whose every asked thing is sold. A member who also pays keeps their charges, for
/// code cannot tell which sum is which.
let agreed (judged: (Sale * bool) list) =
    judged
    |> List.groupBy (fun (sale, _) -> sale.Seller.Id)
    |> List.filter (snd >> List.forall snd)
    |> List.collect (snd >> List.map fst)

/// The answer with these sales the right way round. Each seller's charge becomes the same sum gained; or goes, if the
/// ops already pay them (coin up, or treasure made in their hands). A thing is sold once: a member gains no more sums
/// than the things they sell. The buyer's coin up is turned too, into what the sellers gain, so the rules judge both
/// sides as any sale's (a buyer without the coin is refused, a member's gain is asked about). A buyer's side the
/// Resolver left out is not added.
let turn (world: World) (sold: Sale list) (ops: Op list) : Op list =
    let sells (who: CharacterId) = sold |> List.exists (fun sale -> sale.Seller.Id = who)
    let buys (who: CharacterId) = sold |> List.exists (fun sale -> sale.Buyer.Id = who)

    let paidAlready (who: CharacterId) =
        ops
        |> List.exists (function
            | ChangeGold(gainer, cp) -> gainer = who && cp > 0
            | CreateItem spec -> spec.Category = ItemCategory.Treasure && reaches world who spec.Destination
            | _ -> false)

    // What each seller gains, one sum for each thing they sell: the rest of their charges go.
    let gains =
        ops
        |> List.choose (function
            | ChangeGold(who, cp) when cp < 0 && sells who && not (paidAlready who) -> Some(who, -cp)
            | _ -> None)
        |> List.groupBy fst
        |> List.collect (fun (who, sums) ->
            sums |> List.truncate (sold |> List.filter (fun sale -> sale.Seller.Id = who) |> List.length))

    let owed (buyer: CharacterId) =
        let sellers = sold |> List.filter (fun sale -> sale.Buyer.Id = buyer) |> List.map _.Seller.Id |> set

        gains |> List.filter (fst >> sellers.Contains) |> List.sumBy snd

    // Each gain and each buyer's payment stands where the first op it replaces stood.
    ops
    |> List.mapFold
        (fun (left: (CharacterId * int) list, paid: Set<CharacterId>) op ->
            match op with
            | ChangeGold(who, cp) when cp < 0 && sells who ->
                match left |> List.tryFindIndex ((=) (who, -cp)) with
                | Some index -> Some(ChangeGold(who, -cp)), (List.removeAt index left, paid)
                | None -> None, (left, paid)
            | ChangeGold(who, cp) when cp > 0 && buys who ->
                if owed who > 0 && not (paid.Contains who) then
                    Some(ChangeGold(who, -(owed who))), (left, paid.Add who)
                else
                    None, (left, paid)
            | _ -> Some op, (left, paid))
        (gains, Set.empty)
    |> fst
    |> List.choose id
