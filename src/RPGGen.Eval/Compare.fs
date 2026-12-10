/// Per-item comparison of labelled runs (docs/evals.md), in place of scripts/compare-labelled.py and
/// compare-resolver.py. Works on both kinds of run: Interpreter runs (one label per item, `Correct`) and Resolver runs
/// (`Results`: label/passed pairs). Several runs per side, joined with commas, are pooled per item and label. An item
/// (or a Resolver label on an item) counts as right if it is right in more than half of its pooled repeats.
module RPGGen.Eval.Compare

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// A run by its folder name under evals/runs, or by a suffix that names exactly one folder ("confirm-ownerq").
let resolve (runsDir: string) (name: string) =
    if Directory.Exists(Path.Combine(runsDir, name)) then
        name
    else
        let matches =
            Directory.GetDirectories runsDir
            |> Array.map Path.GetFileName
            |> Array.filter (fun folder -> folder.EndsWith("-" + name, StringComparison.Ordinal))

        match matches with
        | [| one |] -> one
        | [||] -> failwith $"no run '{name}' in {runsDir}"
        | many -> failwith $"""'{name}' names {many.Length} runs: {String.Join(", ", many)}"""

type private Tally = { Right: int; Total: int }

/// A Resolver outcome (label/passed pairs in `Results`), not an Interpreter one.
let private isResolver (outcome: JsonElement) =
    match outcome with
    | Prop "Results" _ -> true
    | _ -> false

/// Interpreter outcomes: refused if any action is Impossible or any roll is Refused.
let private refused (outcome: JsonElement) =
    let has (prop: string) (key: string) =
        match outcome with
        | Prop prop values ->
            values.EnumerateArray()
            |> Seq.exists (fun value ->
                let value = if prop = "Actions" then value.GetProperty "Kind" else value

                match value with
                | Prop key _ -> true
                | _ -> false)
        | _ -> false

    has "Actions" "Impossible" || has "Rolls" "Refused"

let private outcomes (runsDir: string) (names: string) =
    [ for name in names.Split(',', StringSplitOptions.RemoveEmptyEntries) do
          let path = Path.Combine(runsDir, resolve runsDir name, "outcomes.jsonl")

          for line in File.ReadLines path do
              if not (String.IsNullOrWhiteSpace line) then
                  yield JsonDocument.Parse(line).RootElement.Clone() ]

let private text (outcome: JsonElement) (prop: string) =
    outcome.GetProperty("Item").GetProperty(prop).GetString() |> Option.ofObj |> Option.defaultValue ""

/// (input, label) -> passed in each repeat.
let private results (outcomes: JsonElement list) =
    [ for outcome in outcomes do
          match outcome with
          | Prop "Results" results ->
              for pair in results.EnumerateArray() do
                  yield
                      (text outcome "Input", pair[0].GetString() |> Option.ofObj |> Option.defaultValue ""),
                      pair[1].GetBoolean()
          | _ ->
              let label = text outcome "Label"
              // The 8 Dec rule: a no-roll item that was refused is wrong (older runs scored it right).
              let ok = outcome.GetProperty("Correct").GetBoolean() && not (label = "no-roll" && refused outcome)
              yield (text outcome "Input", label), ok ]
    |> List.groupBy fst
    |> List.map (fun (key, passes) ->
        key,
        { Right = passes |> List.filter snd |> List.length
          Total = passes.Length })
    |> Map.ofList

let private majority (tally: Tally) = tally.Right * 2 > tally.Total

let private falseRefusals (outcomes: JsonElement list) =
    let interpreter = outcomes |> List.filter (isResolver >> not)
    let others = interpreter |> List.filter (fun outcome -> text outcome "Label" <> "refuse")
    let refusedCount = others |> List.filter refused |> List.length
    $"{refusedCount}/{others.Length}"

let run (runsDir: string) (baseNames: string) (newNames: string) (all: bool) =
    let baseOutcomes, newOutcomes = outcomes runsDir baseNames, outcomes runsDir newNames
    let baseTallies, newTallies = results baseOutcomes, results newOutcomes
    let resolver = baseOutcomes |> List.exists isResolver
    let kind (label: string) = label.Split(':')[0]
    let keys = Set.union (baseTallies.Keys |> Set.ofSeq) (newTallies.Keys |> Set.ofSeq)

    if not resolver then
        printfn
            $"false refusals (non-refuse answers refused): base {falseRefusals baseOutcomes}, new {falseRefusals newOutcomes}"

    printfn
        "%-14s %8s %8s  (items right in a majority of repeats)"
        (if resolver then "label kind" else "class")
        "base"
        "new"

    for labelKind, kindKeys in keys |> Seq.groupBy (snd >> kind) |> Seq.sortBy fst do
        let count (tallies: Map<_, Tally>) =
            let present = kindKeys |> Seq.choose tallies.TryFind |> Seq.toList
            $"{present |> List.filter majority |> List.length}/{present.Length}"

        printfn "%-14s %8s %8s" labelKind (count baseTallies) (count newTallies)

    let show (tally: Tally option) =
        tally |> Option.map (fun tally -> $"{tally.Right}/{tally.Total}") |> Option.defaultValue "-"

    let changes =
        [ for key in keys do
              let baseTally, newTally = baseTallies.TryFind key, newTallies.TryFind key
              let baseRight, newRight = baseTally |> Option.exists majority, newTally |> Option.exists majority

              let tag =
                  if newRight && not baseRight then "GAINED"
                  elif baseRight && not newRight then "LOST"
                  else ""

              if (tag <> "" && baseTally.IsSome && newTally.IsSome) || all then
                  yield tag, key, baseTally, newTally ]

    for title in [ "GAINED"; "LOST" ] do
        let titled = changes |> List.filter (fun (tag, _, _, _) -> tag = title)
        printfn $"\n{title} ({titled.Length}):"

        for _, (input, label), baseTally, newTally in titled do
            printfn $"  [{label}] {input}  {show baseTally} -> {show newTally}"

    if all then
        printfn "\nUNCHANGED:"

        for _, (input, label), baseTally, newTally in changes |> List.filter (fun (tag, _, _, _) -> tag = "") do
            printfn $"  [{label}] {input}  {show baseTally} -> {show newTally}"

    0
