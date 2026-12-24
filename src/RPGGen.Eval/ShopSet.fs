/// The sets for the question what a person sells (#328, docs/design/trade-1b.md section 3), asked through the code play
/// uses (`ShopStep.sells`). `tune` was used to word the question; the blind sets were written by an author who had not
/// seen it.
module RPGGen.Eval.ShopSet

open System.IO
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// `Sells`: one of `Trade.waresWords`.
type Item =
    { Id: string
      Name: string
      Concept: string
      Description: string
      Place: string
      Sells: string }

let load (folder: string) (set: string) : Item list =
    let path = Path.Combine(folder, $"{set}.json")

    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// The answer's word for what Core read.
let word (wares: Wares option) = Trade.waresWords |> List.find (snd >> (=) wares) |> fst

type Outcome =
    {
        Id: string
        Repeat: int
        Want: string
        Said: string
        /// The odds in each order asked.
        Odds: Map<string, float> option list
    }

/// Every item `repeats` times, in order. `record` is given each outcome.
let run (ask: ShopStep.Ask) (items: Item list) (repeats: int) (record: Outcome -> unit) : Task<Outcome list> =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let! wares, odds =
                ShopStep.sells ask item.Place item.Name item.Concept item.Description CancellationToken.None

            let outcome =
                { Id = item.Id
                  Repeat = repeat
                  Want = item.Sells
                  Said = word wares
                  Odds = odds }

            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

type Mark =
    { Name: string
      Found: Stats.Ratio
      Passed: bool
      Misses: string list }

/// Marks 1 and 2 of the design, by the majority of each item's repeats. A question without odds counts against both, as
/// it says nothing about the wording.
let marks (outcomes: Outcome list) : Mark list =
    let mark name (wrong: Outcome -> bool) (group: Outcome list) =
        let items = group |> List.groupBy _.Id

        let misses =
            items
            |> List.filter (fun (_, asked) ->
                2 * (asked |> List.filter (fun one -> wrong one || List.contains None one.Odds) |> List.length)
                >= asked.Length)
            |> List.map fst

        { Name = $"{name}, at most 2"
          Found = Stats.ratio misses.Length items.Length
          Passed = not items.IsEmpty && misses.Length <= 2
          Misses = misses }

    let nothing, traders = outcomes |> List.partition (fun outcome -> outcome.Want = "NOTHING")

    [ mark "1: a trader who gets no shop" (fun outcome -> outcome.Said = "NOTHING") traders
      mark "2: a shop for someone who sells nothing" (fun outcome -> outcome.Said <> "NOTHING") nothing ]

/// The traders who got a shop of another kind, by majority (reported, no mark).
let otherKind (outcomes: Outcome list) =
    outcomes
    |> List.filter (fun outcome -> outcome.Want <> "NOTHING")
    |> List.groupBy _.Id
    |> List.filter (fun (_, asked) ->
        2 * (asked |> List.filter (fun one -> one.Said <> "NOTHING" && one.Said <> one.Want) |> List.length) >
            asked.Length)
    |> List.map fst
