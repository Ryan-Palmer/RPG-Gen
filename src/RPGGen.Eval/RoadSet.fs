/// The road questions' sets (#348, docs/design/travel.md section 13), asked through the code play uses (`RoadStep`): how
/// long is a new way, and is its land rough. `tune` was used to word the questions; `blind` was written and labelled by
/// others. The `going` files beside them wait for a new design of typed words.
module RPGGen.Eval.RoadSet

open System.IO
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type LengthItem =
    {
        Id: string
        From: string
        FromIs: string
        To: string
        ToIs: string
        Way: string
        Beat: string
        /// One of Road.stretchWords.
        Length: string
        /// Only for ROAD and DAYS.
        Rough: bool option
    }

let load (folder: string) (set: string) : LengthItem list =
    let path = Path.Combine(folder, $"lengths-{set}.json")

    match Json.deserialize<LengthItem list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// One item as asked: `Part` is length or land; `Want` the right answer.
type Asked =
    { Part: string
      Id: string
      Want: string
      Ask: RoadStep.Ask -> Task<string> }

let asked (set: LengthItem list) : Asked list =
    [ for item in set do
          let way: RoadStep.NewWay =
              { From = item.From, item.FromIs
                Toward = item.To, item.ToIs
                Label = item.Way
                Beat = item.Beat }

          { Part = "length"
            Id = item.Id
            Want = item.Length
            Ask = fun ask -> RoadStep.stretch ask way |> Task.map (fun said -> (string said).ToUpperInvariant()) }

          match item.Rough with
          | Some rough ->
              { Part = "land"
                Id = item.Id
                Want = string (if rough then Terrain.Rough else Terrain.Open)
                Ask = fun ask -> RoadStep.land ask way |> Task.map string }
          | None -> () ]

type Outcome =
    {
        Part: string
        Id: string
        Repeat: int
        Want: string
        Said: string
        /// The odds in each order asked.
        Odds: (string * Map<string, float> option) list
        Seconds: float
    }

/// Every item `repeats` times, in order. `record` is given each outcome.
let run (odds: RoadStep.Ask) (items: Asked list) (repeats: int) (record: Outcome -> unit) =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let seen = System.Collections.Concurrent.ConcurrentQueue<string * Map<string, float> option>()
            let clock = System.Diagnostics.Stopwatch.StartNew()

            let! said =
                item.Ask(fun agent rule question words ->
                    task {
                        let! found = odds agent rule question words
                        seen.Enqueue(agent, found)
                        return found
                    })

            let outcome =
                { Part = item.Part
                  Id = item.Id
                  Repeat = repeat
                  Want = item.Want
                  Said = said
                  Odds = List.ofSeq seen
                  Seconds = clock.Elapsed.TotalSeconds }

            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

/// One mark on its worst repeat. `Misses`: every item that went wrong on any repeat, with what was said.
type Mark =
    { Name: string
      Found: Stats.Ratio
      Passed: bool
      Misses: string list }

/// The marks of travel.md section 13, L1 to L4. On a smaller set each is the same share.
let marks (outcomes: Outcome list) : Mark list =
    // `bad`: is this outcome a fault; at most `most` of every `among` may be.
    let atMost name (most: int) (among: int) (belongs: Outcome -> bool) (bad: Outcome -> bool) =
        let group = outcomes |> List.filter belongs

        let worst =
            group
            |> List.groupBy _.Repeat
            |> List.map (fun (_, repeat) -> (repeat |> List.filter bad).Length, repeat.Length)

        let wrong, total = if worst.IsEmpty then 0, 0 else List.max worst

        { Name = name
          Found = Stats.ratio wrong total
          Passed = total > 0 && wrong * among <= most * total
          Misses =
            group
            |> List.filter bad
            |> List.map (fun outcome -> $"{outcome.Id}:{outcome.Want}->{outcome.Said}")
            |> List.distinct }

    let part name (outcome: Outcome) = outcome.Part = name
    let wrong (outcome: Outcome) = outcome.Said <> outcome.Want
    let isFar word = word = "ROAD" || word = "DAYS"

    [ atMost "L1 lengths wrong, at most 8 in 48" 8 48 (part "length") wrong
      atMost
          "L2 steps read as a road or days, none"
          0
          1
          (fun outcome -> part "length" outcome && outcome.Want = "STEPS")
          (_.Said >> isFar)
      atMost
          "L3 a road or days read as steps, at most 2 in 24"
          2
          24
          (fun outcome -> part "length" outcome && isFar outcome.Want)
          (fun outcome -> outcome.Said = "STEPS")
      atMost "L4 land wrong, at most 4 in 24" 4 24 (part "land") wrong ]
