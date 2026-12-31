// A deal that code could not read whole until the price rule had put the sum right (trade-01): settled then, on saved turns. No model.
// A page keeps the answer as the price rule left it, so what `TypedDeal.settle` settles of it now is what a second try would.
//   dotnet fsi spikes/same-thing/resettle.fsx <evals/runs> <first run> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Saved
let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let hits =
    [ for story in stories runs do
          if fst story >= first && not ((fst story).Contains "sheet") then
              for turn in (try turns story with _ -> []) do
                  let before, page = turn.Before, turn.Page
                  let party who = List.contains who before.Party
                  let pays = page.Requested |> List.exists (function ChangeGold(who, gold) -> gold < 0 && party who | _ -> false)
                  let paid = Evolve.pageEvents page |> List.exists (function GoldChanged(who, gold) -> gold > 0 && not (party who) | ShopSet _ -> true | _ -> false)
                  if pays && not paid && before.Combat.IsNone then
                      match (try TypedDeal.settle before (Rulings.lastTold turn.Earlier) false None page.Input page.Requested with _ -> None) with
                      | Some deal -> turn, deal
                      | None -> () ]
let lines =
    [ $"{hits.Length} pages, {hits |> List.map (fun (turn, _) -> turn.Page.Input) |> List.distinct |> List.length} lines"
      for turn, deal in hits |> List.distinctBy (fun (turn, _) -> turn.Page.Input) do
          let was, now = (sprintf "%A" turn.Page.Requested).Replace('\n', ' '), (sprintf "%A" (deal.Ops, deal.Left, deal.Coin, deal.Told, deal.IsRefused)).Replace('\n', ' ')
          $"== {turn.Run} {turn.Story} p{turn.Page.Number}"
          $"   SAID {turn.Page.Input}"
          $"   WAS {was}"
          $"   NOW {now}"
          $"   BEAT {turn.Page.Beat}" ]
File.WriteAllLines(report, lines)
printfn "%s" lines.Head
