// #188, offline: the section 11 marks (and section 13's round 1 marks on moves-blind-2) of a move-set run, by item (the majority of its repeats), tallied from the run's
// outcomes.jsonl (the summary does not group items by id). No model.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/party-move-188/tally.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let read (file: string) =
    File.ReadAllLines file
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<MoveSet.Outcome> line with
        | Ok value -> value
        | Error error -> failwith error)

/// One item: its label, whether most repeats left, were asked where, were right; the choice of most repeats; YES's
/// share in each order (first repeat).
type Row =
    { Id: string
      Label: string
      Left: bool
      Asked: bool
      Right: bool
      Moved: bool
      Choice: string
      Shares: string }

let mostly (repeats: MoveSet.Outcome list) (hit: MoveSet.Outcome -> bool) =
    2 * (repeats |> List.filter hit |> List.length) > repeats.Length

let rows (outcomes: MoveSet.Outcome list) =
    outcomes
    |> List.groupBy _.Item.Id
    |> List.map (fun (id, repeats) ->
        let first = List.head repeats

        // The first word's share in each order: YES for the first question (since #188 section 13, YES means someone
        // is still here), then GONE for the gone question when it was asked.
        let share (word: string) (other: string) (orders: Map<string, float> option list) =
            orders
            |> List.map (function
                | Some odds ->
                    let first = odds.TryFind word |> Option.defaultValue 0.0
                    let second = odds.TryFind other |> Option.defaultValue 0.0
                    if first + second > 0.0 then $"%.2f{first / (first + second)}" else "-"
                | None -> "-")
            |> String.concat "/"

        let shares =
            match first.Check.GoneOdds with
            | Some gone -> $"""{share "YES" "NO" first.Check.Odds} gone {share "GONE" "PLANNED" gone}"""
            | None -> share "YES" "NO" first.Check.Odds

        { Id = id
          Label = first.Item.Label
          Left = mostly repeats _.Left
          Asked = mostly repeats _.Check.WhereOdds.IsSome
          Right = mostly repeats _.Right
          Moved = mostly repeats (fun outcome -> outcome.Check.Choice <> "STAY")
          Choice = repeats |> List.countBy _.Check.Choice |> List.maxBy snd |> fst
          Shares = shares })
    |> List.sortBy _.Id

let count (chosen: Row list) (hit: Row -> bool) =
    $"{chosen |> List.filter hit |> List.length}/{chosen.Length}"

let ids (from: int) (until: int) (drop: string list) =
    [ for n in from..until -> $"c%02d{n}" ] |> List.except drop

for run in runs do
    let all = rows (read (Path.Combine(run, "outcomes.jsonl")))
    let pick (chosen: string list) = all |> List.filter (fun row -> chosen |> List.contains row.Id)
    let stays = all |> List.filter (fun row -> row.Label = "stay")
    let moves = all |> List.filter (fun row -> row.Label <> "stay")

    printfn "%s: %d items" (Path.GetFileName run) all.Length
    printfn "  false moves (stay items moved): %s %A" (count stays _.Moved) (stays |> List.filter _.Moved |> List.map _.Id)
    printfn "  left recall (move items YES): %s, missed %A" (count moves _.Left) (moves |> List.filter (_.Left >> not) |> List.map _.Id)

    if all |> List.exists (fun row -> row.Id.StartsWith "c") then
        let shape13 = pick (ids 1 10 [] @ ids 19 28 [ "c21" ])
        let shape5 = pick (ids 37 48 [ "c42" ]) |> List.filter (fun row -> row.Label <> "stay")
        printfn "  change 1 mark 1, going inside and following (c01-c10, c19-c28): left %s" (count shape13 _.Left)
        printfn "  change 1 mark 3, shape 5 moves: left %s" (count shape5 _.Left)

    if all |> List.exists (fun row -> row.Id.StartsWith "n") then
        let group (from: int) (until: int) =
            pick [ for n in from..until -> $"n%02d{n}" ]

        printfn "  round 1 mark 1, inside and toward (n01-n22): left %s" (count (group 1 22) _.Left)
        printfn "  round 1 mark 2, stays moved (n37-n72): %s" (count (group 37 72) _.Moved)
        printfn "  round 1 mark 3, other moves (n23-n36): left %s" (count (group 23 36) _.Left)

        printfn
            "  by group: one member %s, planned %s, near %s moved; follow-on n31-n36 left %s"
            (count (group 37 48) _.Moved)
            (count (group 49 62) _.Moved)
            (count (group 63 72) _.Moved)
            (count (group 31 36) _.Left)

    let onTheWay = pick [ "c19"; "c20"; "c22"; "c23"; "c37"; "c38"; "c39"; "c40"; "c41"; "b29"; "b30"; "b31"; "b32" ]
    let enters = all |> List.filter (fun row -> row.Label.StartsWith "enter:")

    printfn
        "  change 2: on-the-way items asked %s, right among asked %s; enter items asked %s, right among asked %s"
        (count onTheWay _.Asked)
        (count (onTheWay |> List.filter _.Asked) _.Right)
        (count enters _.Asked)
        (count (enters |> List.filter _.Asked) _.Right)

    for row in all do
        if row.Label <> "stay" || row.Moved then
            printfn "    %s %-28s left=%b asked=%b right=%b %s [%s]" row.Id row.Label row.Left row.Asked row.Right row.Choice row.Shares
