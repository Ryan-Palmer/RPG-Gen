/// The `sheets` command (#525, docs/design/sheet-talk.md): do the player's words to the DM write on the sheets? Each line goes
/// the way play has it: code's word check, then the closed question. Prints ids and odds, never a line's text.
module RPGGen.Eval.SheetsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Kind`: what sort of line. `Label`: CHANGE (no page), STORY (played as it is) or REMIND (a true slip; either will do).
type Item =
    { Id: string
      Kind: string
      Input: string
      Label: string }

type Outcome =
    { Item: Item
      Repeat: int
      Odds: Map<string, float> option list
      Stopped: bool }

let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (List.contains item.Label [ "CHANGE"; "STORY"; "REMIND" ]) then
              $"{item.Id}: unknown label {item.Label}" ]

/// Lines of each label and kind: how many, how many stopped in every repeat, how many in any.
let summary (outcomes: Outcome list) =
    outcomes
    |> List.groupBy (fun outcome -> outcome.Item.Label, outcome.Item.Kind)
    |> List.map (fun ((label, kind), own) ->
        let lines = own |> List.groupBy _.Item.Id |> List.map (snd >> List.map _.Stopped)

        {| Label = label
           Kind = kind
           Lines = lines.Length
           Always = lines |> List.filter (List.forall id) |> List.length
           Ever = lines |> List.filter (List.exists id) |> List.length |})

/// `check`: the set's own checks and what the word check picks, no model.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    match
        Json.deserialize<Item list>(File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "sheets", set + ".json")))
    with
    | Error error -> failwith $"{set}: {error}"
    | Ok items ->
        SetRun.whenSound (problems items) (fun () ->
            task {
                if check then
                    for (label, kind), own in items |> List.groupBy (fun item -> item.Label, item.Kind) do
                        let picked, passed = own |> List.partition (_.Input >> SheetTalk.worthAsking)

                        printfn
                            "%-7s %-9s %3d lines, asked about %d; not: %A"
                            label
                            kind
                            own.Length
                            picked.Length
                            (passed |> List.map _.Id)

                    return 0
                else
                    let! run = SetRun.start "sheets" set $"{items.Length} lines" repeats label

                    let! outcomes =
                        items
                        |> SetRun.ask run (fun repeat item ->
                            task {
                                let! stopped, answers =
                                    Interpret.writesOnSheets run.Engine item.Input CancellationToken.None

                                let odds = answers |> List.map fst
                                let wrong = stopped <> (item.Label = "CHANGE") && item.Label <> "REMIND"
                                let mark = if wrong then "MISS" else "ok  "

                                let shown =
                                    odds
                                    |> List.map (Option.map Json.serialize >> Option.defaultValue "no odds")
                                    |> String.concat " / "

                                printfn $"r{repeat} {mark} {item.Id} {item.Label} stopped {stopped} {shown}"

                                return
                                    { Item = item
                                      Repeat = repeat
                                      Odds = odds
                                      Stopped = stopped }
                            })

                    return SetRun.finish run (summary outcomes) (summary outcomes)
            })
