/// The `arrivals` command (#552, docs/design/walk-stays.md): saved pages whose answer had no move and whose line names a place
/// near by, or somebody who stands there, through play's own question (`Settle.askReached`). Labels: two blind readers for the
/// gate, one for the tuning set. Prints ids and odds, never a line's text.
module RPGGen.Eval.ArrivalsCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Id: string
      Party: string
      Here: string
      Place: string
      Who: string
      Input: string
      Beat: string }

type Outcome =
    { Id: string
      Label: string
      Repeat: int
      Reached: bool
      Yes: float list
      Seconds: float }

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "arrivals", name)

let private load (set: string) =
    JsonSerializer.Deserialize<Item list>(File.ReadAllText(file $"{set}.json"), Json.options)
    |> Option.ofObj
    |> Option.defaultValue []

/// The label that every reader gave: "unsure" when they differ, or one of them doubts.
let private labels (set: string) =
    Directory.GetFiles(Path.Combine(Context.repoRoot, "evals", "arrivals"), $"{set}-?.tsv")
    |> Array.toList
    |> List.collect (File.ReadAllLines >> Array.toList)
    |> List.map (fun line -> line.Split '\t')
    |> List.groupBy Array.head
    |> List.map (fun (id, lines) ->
        id,
        match lines |> List.map (fun line -> line[1].Trim()) |> List.distinct with
        | [ one ] -> one
        | _ -> "unsure")
    |> Map.ofList

let private labelOf (labels: Map<string, string>) (item: Item) =
    let label = labels |> Map.tryFind item.Id |> Option.defaultValue "none"
    // The party is one: a line that names only a person says less about the place.
    if item.Who = "" then label else $"{label}, by a person"

/// `arrivals --check`: the labels counted. No model.
let check (set: string) =
    let labels = labels set
    let counted = load set |> List.countBy (labelOf labels) |> List.sort
    printfn "%s: %A" set counted
    if counted |> List.exists (fst >> _.StartsWith("none")) then 2 else 0

let run (set: string) (isNamedOnly: bool) (repeats: int) (label: string) =
    task {
        let items, labels = load set, labels set
        // The lines that name the place itself: a round of wording that costs less.
        let items = if isNamedOnly then items |> List.filter (fun item -> item.Who = "") else items
        // Where a living hero has no act, code does not ask (`PartyMove.mayHaveReached`): spikes/walk-stays-552/alone.fsx.
        let alone = File.ReadAllLines(file $"{set}-alone.txt") |> Set.ofArray
        let! run = SetRun.start "arrivals" set $"{items.Length} items" repeats label

        let! outcomes =
            items
            |> SetRun.ask run (fun repeat item ->
                task {
                    let clock = Diagnostics.Stopwatch.StartNew()

                    let! reached, odds, _ =
                        Settle.askReached
                            run.Engine
                            item.Party
                            item.Here
                            item.Input
                            item.Beat
                            [ item.Id, item.Place ]
                            CancellationToken.None

                    let yesOf (order: Map<string, float> option) =
                        Odds.sharesInEveryOrder PartyMove.reachedWords [ order ]
                        |> Option.map (fun orders -> orders.Head PartyMove.allThere)
                        |> Option.defaultValue -1.0

                    return
                        { Id = item.Id
                          Label = labelOf labels item
                          Repeat = repeat
                          Reached = reached.IsSome && not (alone.Contains item.Id)
                          Yes = odds |> List.concat |> List.map yesOf
                          Seconds = clock.Elapsed.TotalSeconds }
                })

        let show (outcome: Outcome) =
            let odds = outcome.Yes |> List.map (sprintf "%.2f") |> String.concat "/"
            $"{outcome.Id} {odds}"

        let summary =
            outcomes
            |> List.groupBy _.Label
            |> List.sortBy fst
            |> List.map (fun (label, some) -> label, some |> List.filter _.Reached |> List.length, some.Length)

        let isWrong (outcome: Outcome) = outcome.Reached <> outcome.Label.StartsWith "yes"

        return
            SetRun.finish
                run
                summary
                {| Reached = summary |> List.map (fun (label, reached, all) -> $"{label}: {reached} of {all}")
                   Wrong =
                    outcomes
                    |> List.filter (fun outcome -> not (outcome.Label.StartsWith "unsure") && isWrong outcome)
                    |> List.map (fun outcome -> $"{outcome.Label}: {show outcome}")
                   SecondsP50 = outcomes |> List.map _.Seconds |> Stats.median
                   SecondsP95 = outcomes |> List.map _.Seconds |> Stats.percentile 0.95 |}
    }
