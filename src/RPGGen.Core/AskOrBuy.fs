/// Asking what something costs does not buy it (#490, docs/design/ask-or-buy.md): when the player's words only ask, code takes
/// the sale out of the Resolver's answer, before the page is written. Any doubt leaves the answer as it is.
module RPGGen.Core.AskOrBuy

open System.Text.RegularExpressions

/// Stricter than most: an honest purchase refused costs more than a wrong charge.
let private threshold = 0.9

/// Do the player's words part with coin, only ask, or neither?
let words = [ "PAY"; "NOT"; "OTHER" ]

let onlyAsks (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NOT" odds

/// The answer holds a sale: the party ends with less coin, or somebody outside it gains some (a sale is sometimes written as
/// the seller's gain alone). Coin shared between members is none.
let sells (world: World) (ops: Op list) =
    let inParty who = List.contains who world.Party

    let coin =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | TendWound(_, _, payer, price) -> Some(payer, -price)
            | _ -> None)

    let ours, others = coin |> List.partition (fst >> inParty)

    ours |> List.sumBy (snd >> int64) < 0L || others |> List.exists (fun (_, gold) -> gold > 0)

let private speaksOfCoin =
    Regex(
        @"\b(?:gold|silver|coppers?|coins?|price[ds]?|fee|cost(?:s|ing)?|pay(?:s|ment|ing)?|sell|charges?|fare|rate|free)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The answer without its sale, and the ops that went. `heard`: the beat with the person's own words. When they speak of
/// coin, what it would have bought goes too; when they do not, the thing was a gift and stays. A promise kept always stays: an
/// honest reward must not be lost.
let private cut (world: World) (heard: string) (ops: Op list) : Op list * Op list =
    let inParty who = List.contains who world.Party
    let holder = Denials.holderOf world Set.empty
    let ours target = holder target |> Option.exists inParty
    let isPriced = speaksOfCoin.IsMatch heard

    let tended =
        ops
        |> List.choose (function
            | TendWound(_, patient, _, _) -> Some patient
            | _ -> None)

    let isMade (spec: NewItem) =
        let (Destination target) = spec.Destination
        isPriced && (ours target || Denials.atTheirFeet world spec.Destination)

    /// What is made here is gone, so nothing else can be done with it.
    let unmade =
        ops
        |> List.choose (function
            | CreateItem spec when isMade spec -> Some(ItemId(Slug.ofName spec.Name))
            | _ -> None)
        |> List.filter (world.Items.ContainsKey >> not)
        |> Set.ofList

    ops
    |> List.partition (function
        | ChangeGold(who, gold) -> if inParty who then gold > 0 else gold <= 0
        | TendWound _ -> false
        | Heal(who, _, _) -> not (List.contains who tended)
        | CreateItem spec -> not (isMade spec)
        | TransferItem(item, _)
        | DestroyItem(item, _)
        | UpdateDescription(Item item, _)
        | SetTag(Item item, _) when unmade.Contains item -> false
        | TransferItem(item, Destination target) -> not (isPriced && ours target && not (ours (Id.item item)))
        // "His strap is mended": the work they only asked about.
        | UpdateDescription(Character who, _) -> not (isPriced && inParty who)
        | _ -> true)

let private paysNothing = "The heroes pay nothing on this page"

/// What the storyteller and later pages read after the beat and the summary.
let told (isGift: bool) =
    if isGift then
        $"{paysNothing}."
    else
        $"{paysNothing}: they have only asked, and what is for sale stays with its owner."

let reason = "the player's words only ask what it costs"

/// `answer` to words that only ask, and the ops that went. One without a sale stays as it is.
let withoutSale (world: World) (heard: string) (answer: Resolution) : Resolution * Op list =
    if not (sells world answer.Ops) then
        answer, []
    else
        let ops, gone = cut world heard answer.Ops
        let line = told (not (speaksOfCoin.IsMatch heard))

        { answer with
            Ops = ops
            Beat = $"{answer.Beat} {line}".Trim()
            Summary = $"{answer.Summary} {line}".Trim() },
        gone
