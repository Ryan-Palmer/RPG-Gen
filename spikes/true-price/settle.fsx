// docs/design/true-price.md: what this build's price rules make of every saved answer, one line each, so that two builds can be compared. No model.
//   RPGGEN_SINCE=20261224 dotnet fsi spikes/true-price/settle.fsx <file for the rows>   (the rows hold saved text: keep the file in .run)
#load "../gold-books/pages.fsx"

open System.IO
open RPGGen.Core
open Pages

let out = fsi.CommandLineArgs |> Array.last

let private social = set [ Persuasion; Deception; Intimidation; Performance ]

let isWon (page: Page) =
    page.Rolls
    |> List.exists (function
        | Checked(_, SkillCheck skill, _, _, true) -> social.Contains skill
        | Contested(_, _, _, _, true) -> true
        | _ -> false)

let coin (world: World) (ops: Op list) =
    ops
    |> List.choose (function
        | ChangeGold(who, gold) -> Some $"{Id.character who} {gold}"
        | _ -> None)
    |> List.sort
    |> String.concat ", "

let rows =
    [ for turn in all |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone) do
          let world, page = turn.Before, turn.Page

          for ops in page.Requested :: Option.toList page.FirstOps |> List.distinct do
              if
                  ops
                  |> List.exists (function
                      | ChangeGold(who, gold) -> gold < 0 && List.contains who world.Party
                      | _ -> false)
              then
                  let told = Rulings.lastTold turn.Earlier
                  let ops = ShopSlip.theirOwn world page.Beat ops

                  let answer =
                      match TypedDeal.settle world told (isWon page) None page.Input ops with
                      | Some deal when deal.IsRefused -> $"REFUSED {deal.Told}"
                      | Some deal -> $"DEAL {coin world deal.Ops}"
                      | None ->
                          let fixed', _ = Rulings.fixPrices world told [] page.Input ops
                          $"other {coin world fixed'}"

                  $"{turn.Run} {turn.Story} p{page.Number} | {page.Input} | wrote {coin world ops} | {answer}" ]

File.WriteAllLines(out, rows |> List.distinct |> List.map Text.oneLine)

printfn
    "%d answers with a hero's coin, %d settled as a deal"
    rows.Length
    (rows |> List.filter (fun row -> row.Contains "| DEAL" || row.Contains "| REFUSED") |> List.length)
