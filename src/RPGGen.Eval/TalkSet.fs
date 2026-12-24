/// The tuning set for the deal question (#328, docs/design/trade-1b.md, question B), asked through the code play uses
/// (`Settle.judgeDeal`): words after a deal at the counter, and an answer that charges the party a gold. Both mistakes are
/// counted: a finished deal charged again, and a new trade (or something else) whose coin is dropped.
module RPGGen.Eval.TalkSet

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Want`: one of `DealTalk.answers`. The rest as in `DealSet.Scene`.
type Item =
    { Id: string
      Want: string
      Opening: string
      Trader: string
      Bought: Map<string, int>
      Sold: string list
      Receiver: string
      Input: string }

let load (path: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// The page with the item's deal struck on it, or why there is none.
let page (item: Item) =
    DealSet.page
        { Id = item.Id
          Kind = DealSet.Speaks
          Opening = item.Opening
          Trader = item.Trader
          Concept = "a travelling trader"
          Look = "a trader with a laden cart"
          Bought = item.Bought
          Sold = item.Sold
          Receiver = item.Receiver
          Narration = $"{item.Trader} stands beside a laden cart."
          Input = item.Input
          Second = None }

type Outcome =
    {
        Id: string
        Want: string
        Repeat: int
        /// The coin was dropped.
        Dropped: bool
        Odds: Map<string, float> option list
    }

let ask (engine: Shared.Engine) (repeat: int) (item: Item) =
    task {
        let page = page item |> Result.defaultWith (fun error -> failwith $"{item.Id}: {error}")
        let world = Evolve.ofPages [ page ]
        let ops = [ ChangeGold(CharacterId(Slug.ofName item.Receiver), -100) ]

        let! kept, odds, _ =
            Settle.judgeDeal engine world (Trade.settledSince [ page ]) item.Input ops CancellationToken.None

        return
            { Id = item.Id
              Want = item.Want
              Repeat = repeat
              Dropped = kept.IsEmpty
              Odds = odds |> Option.defaultValue [] }
    }

/// The items got wrong in any repeat: ENDED kept, NEW dropped, OTHER dropped, each of how many.
let mistakes (outcomes: Outcome list) =
    DealTalk.answers
    |> List.map (fun want ->
        let items = outcomes |> List.filter (fun outcome -> outcome.Want = want) |> List.groupBy _.Id

        let wrong =
            items
            |> List.filter (snd >> List.exists (fun outcome -> outcome.Dropped <> (want = "ENDED")))
            |> List.map fst

        want, Stats.ratio wrong.Length items.Length, wrong)
