// docs/design/true-price.md: how often a hero pays less than the list price, or than the price asked, and why it stood. No model.
//   dotnet build src/RPGGen.Eval, then
//   RPGGEN_SINCE=20261224 dotnet fsi spikes/true-price/count.fsx <file for the rows>   (the rows hold saved text: keep the file in .run)
#load "../gold-books/pages.fsx"

open System.IO
open RPGGen.Core
open Pages

let out = fsi.CommandLineArgs |> Array.last
let social = set [ Persuasion; Deception; Intimidation; Performance ]

type Row =
    { Kind: string
      Where: string
      Turn: Turn
      Goods: string
      Paid: int
      List: int option
      Asked: int list
      Purse: int
      Now: string }

let rowOf (turn: Turn) : Row option =
    let world, page = turn.Before, turn.Page
    let isIn who = List.contains who world.Party

    let paid =
        page.Events
        |> List.sumBy (function
            | GoldChanged(who, gold) when isIn who -> -gold
            | _ -> 0)

    let payers =
        page.Events
        |> List.choose (function
            | GoldChanged(who, gold) when isIn who && gold < 0 -> Some who
            | _ -> None)
        |> List.distinct

    let goods =
        page.Events
        |> List.choose (function
            | ItemCreated({ Holder = HeldBy who } as item) when isIn who -> Some(None, item)
            | ItemTransferred(id, HeldBy who) when isIn who ->
                match world.Items.TryFind id with
                | Some({ Holder = HeldBy giver } as item) when not (isIn giver) -> Some(Some giver, item)
                | _ -> None
            | _ -> None)

    if paid <= 0 || goods.IsEmpty || page.Round.IsSome || world.Combat.IsSome then
        None
    else
        let prices = goods |> List.map (snd >> Trade.priceOf)
        let list = if List.forall Option.isSome prices then Some(List.sumBy Option.get prices) else None
        let told = Rulings.lastTold turn.Earlier
        let last = turn.Earlier |> List.tryLast |> Option.map _.Beat |> Option.defaultValue ""
        let asked = Text.sums last |> Set.toList
        let count = goods |> List.sumBy (fun (_, item) -> item.Quantity)
        let isUnder = list |> Option.exists (fun list -> paid < list)
        let isUnderAsked = not asked.IsEmpty && List.forall ((<) paid) asked

        if not (isUnder || isUnderAsked) then
            None
        else
            let rolls =
                page.Rolls
                |> List.choose (function
                    | Checked(_, SkillCheck skill, _, _, isWon) when social.Contains skill -> Some isWon
                    | Contested(_, _, _, _, isWon) -> Some isWon
                    | _ -> None)

            let purse = payers |> List.sumBy (fun who -> world.Characters[who].Purse)
            let purses = world.Party |> List.sumBy (fun who -> world.Characters[who].Purse)
            let some = prices |> List.choose id

            let kind =
                if List.contains true rolls then
                    "roll won"
                elif not rolls.IsEmpty then
                    "roll lost"
                elif Rulings.namesSum page.Input then
                    "the player names a sum"
                elif Rulings.agreed (told |> List.map Text.sums |> Set.unionMany) count paid then
                    "told on the pages before"
                elif some.Length > 1 && List.contains paid some then
                    "pays for one of the things"
                elif list |> Option.exists (fun list -> list > purses) then
                    "purse: even all together too short"
                elif list |> Option.exists (fun list -> list > purse) then
                    "purse: the payer's too short"
                elif isUnder then
                    "nothing explains it"
                else
                    "under what was asked"

            let keeper =
                Asked.company world
                |> List.tryFind (fun one ->
                    world.Shops.ContainsKey one.Id
                    && (Cues.namesSomeone one.Name (Id.character one.Id) page.Input
                        || Cues.namesSomeone one.Name (Id.character one.Id) page.Beat))

            // The same answer through the rules of this build.
            let now =
                match TypedDeal.settle world told (List.contains true rolls) None page.Input page.Requested with
                | None -> "not read"
                | Some deal when deal.IsRefused -> "refused"
                | Some deal -> $"pays {deal.Coin}"

            Some
                { Kind = kind
                  Where = if keeper.IsSome then "shop" else "stranger"
                  Turn = turn
                  Goods = goods |> List.map (fun (from, item) -> $"{item.Quantity} {item.Name}") |> String.concat ", "
                  Paid = paid
                  List = list
                  Asked = asked
                  Purse = purse
                  Now = now }

let bought =
    all
    |> List.filter (fun turn ->
        turn.Page.Round.IsNone
        && turn.Page.Events
           |> List.exists (function
               | GoldChanged(who, gold) -> gold < 0 && List.contains who turn.Before.Party
               | _ -> false))

/// Coin and goods both come and go on the page.
let dealt =
    bought
    |> List.filter (fun turn ->
        turn.Page.Events
        |> List.exists (function
            | ItemCreated { Holder = HeldBy who }
            | ItemTransferred(_, HeldBy who) -> List.contains who turn.Before.Party
            | _ -> false))

let rows = all |> List.choose rowOf

printfn
    "%d turns, %d of play; coin leaves a hero on %d (play %d), and goods come on %d (play %d)"
    all.Length
    (all |> List.filter _.IsPlay |> List.length)
    bought.Length
    (bought |> List.filter _.IsPlay |> List.length)
    dealt.Length
    (dealt |> List.filter _.IsPlay |> List.length)

for (isPlay, where, kind), found in rows |> List.groupBy (fun row -> row.Turn.IsPlay, row.Where, row.Kind) |> List.sort do
    let lines = found |> List.distinctBy _.Turn.Page.Input
    printfn "%-5s %-8s %-38s %4d (%d lines)" (if isPlay then "play" else "set") where kind found.Length lines.Length

File.WriteAllLines(
    out,
    [ for row in rows |> List.sortBy (fun row -> row.Kind, row.Where, row.Turn.Page.Input) do
          let page = row.Turn.Page
          $"## {row.Kind} | {row.Where} | {row.Turn.Run} {row.Turn.Story} p{page.Number}"
          $"IN {page.Input}"
          $"GOODS {row.Goods} | paid {row.Paid} | list {row.List} | sums before {row.Asked} | purse {row.Purse} | now {row.Now}"
          $"BEAT {page.Beat}"
          "" ]
)
