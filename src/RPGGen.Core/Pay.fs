/// Pay made as an item (#282, docs/design/item-pay.md): the Resolver sometimes writes a sale's price as treasure ("Silver
/// Coins") in the seller's hands, where it cannot be spent, or writes it there as well as in the purse.
module RPGGen.Core.Pay

open System.Text.RegularExpressions

/// A name that ends as coin does: "Silver Coins", "Ilse's Silver", "Gold Piece"; not "Silver Locket".
let private coin =
    Regex(
        @"\b(?:coins?|coinage|coppers?|silvers?|golds?|(?:copper|silver|gold) pieces?)$",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A sale with coins made in the seller's hands: the sale, the op that makes them, their worth in all, and the seller's
/// own coin changes. Only when the answer moves nothing else: one thing handed over, one made, no promise, and coin
/// only between these two.
let private inCoins (world: World) (input: string) (ops: Op list) =
    let goods, coinChanges = ops |> List.filter Sales.exchanges |> List.partition (_.IsChangeGold >> not)

    let changes =
        coinChanges
        |> List.choose (function
            | ChangeGold(who, cp) -> Some(who, cp)
            | _ -> None)

    let between (sale: Sales.Sale) =
        changes |> List.forall (fun (who, _) -> who = sale.Seller.Id || who = sale.Buyer.Id)

    match goods |> List.sortBy _.IsCreateItem with
    | [ handover; CreateItem spec as made ] when spec.Category = ItemCategory.Treasure && coin.IsMatch(spec.Name.Trim()) ->
        match Sales.handedOver world input handover, spec.ValueCp with
        | Some sale, Some each when
            each > 0 && spec.Destination = Destination(Id.character sale.Seller.Id) && between sale
            ->
            let own = changes |> List.filter (fun (who, _) -> who = sale.Seller.Id) |> List.map snd
            Some(sale, made, each, each * max 1 spec.Quantity, own)
        | _ -> None
    | _ -> None

/// The answer without coins that write the seller's gain a second time. The Resolver gives `ValueCp` for one coin or for
/// them all, so either may be the same sum; another sum may be a find, and is left.
let once (world: World) (input: string) (ops: Op list) : Op list =
    match inCoins world input ops with
    | Some(_, made, each, total, [ gain ]) when gain = each || gain = total -> ops |> List.filter (fun op -> op <> made)
    | _ -> ops

/// The sale to ask about (`QuestionPrompts.saleQuestion`), and the answer if it is one: the coins go into the seller's
/// purse, or, when the seller is charged their sum, they go and the charge is turned round (`Sales.turn`).
let asked (world: World) (input: string) (ops: Op list) : (Sales.Sale * Op list) option =
    match inCoins world input ops with
    | Some(sale, made, _, total, []) ->
        let paid = ops |> List.map (fun op -> if op = made then ChangeGold(sale.Seller.Id, total) else op)
        Some(sale, paid)
    | Some(sale, made, each, total, [ charge ]) when -charge = each || -charge = total ->
        Some(sale, ops |> List.filter (fun op -> op <> made) |> Sales.turn)
    | _ -> None
