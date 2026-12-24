/// Per-item comparison of labelled runs (docs/evals.md), in place of scripts/compare-labelled.py and
/// compare-resolver.py. Works on both kinds of run: Interpreter runs (one label per item, `Correct`) and Resolver runs
/// (`Results`: label/passed pairs). Several baseline runs, joined with commas, are each compared on their own (#236:
/// "against both baselines"); several new runs are pooled per item and label. An item (or a Resolver label on an
/// item) counts as right if it is right in more than half of its (pooled) repeats.
module RPGGen.Eval.Compare

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// A run's folder: by its name, or by a suffix that names exactly one folder ("confirm-ownerq"), in the first of
/// `runsDirs` that has it (#202: the shared runs folder, then the local one). A folder that does not exist is skipped.
let resolve (runsDirs: string list) (name: string) =
    let existing = runsDirs |> List.filter Directory.Exists

    let bySuffix (runsDir: string) =
        Directory.GetDirectories runsDir
        |> Array.filter (fun folder -> Path.GetFileName(folder).EndsWith("-" + name, StringComparison.Ordinal))
        |> Array.toList

    match existing |> List.map (fun runsDir -> Path.Combine(runsDir, name)) |> List.tryFind Directory.Exists with
    | Some folder -> folder
    | None when Path.IsPathRooted name && Directory.Exists name -> name
    | None ->
        match existing |> List.map bySuffix |> List.tryFind (List.isEmpty >> not) with
        | Some [ one ] -> one
        | Some many ->
            failwith $"""'{name}' names {many.Length} runs: {String.Join(", ", many |> List.map Path.GetFileName)}"""
        | None -> failwith $"""no run '{name}' in {String.Join(" or ", runsDirs)}"""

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

let private outcomes (runsDirs: string list) (names: string) =
    [ for name in names.Split(',', StringSplitOptions.RemoveEmptyEntries) do
          let path = Path.Combine(resolve runsDirs name, "outcomes.jsonl")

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

/// The runs named on one side, comma-joined.
let private names (joined: string) = joined.Split(',', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

/// An item's standing on one side: right in more than half its repeats, wrong in more than half, or a tie (pooled runs
/// with an even repeat count, 3/6), which is evidence neither way (#236).
type private Standing =
    | Right
    | Wrong
    | Tied

let private standing (tally: Tally) =
    if tally.Right * 2 > tally.Total then Right
    elif tally.Right * 2 = tally.Total then Tied
    else Wrong

/// Over items both sides have: gained (wrong -> right), lost (right -> wrong) and tied (a tie on either side and a
/// change), so a tie is never counted as LOST or GAINED.
let private changesBetween (before: Map<string * string, Tally>) (after: Map<string * string, Tally>) =
    let both =
        before
        |> Map.toList
        |> List.choose (fun (key, was) -> after.TryFind key |> Option.map (fun now -> key, standing was, standing now))

    let where (pick: Standing * Standing -> bool) =
        both |> List.filter (fun (_, was, now) -> pick (was, now)) |> List.map (fun (key, _, _) -> key)

    where (fun (was, now) -> was = Wrong && now = Right),
    where (fun (was, now) -> was = Right && now = Wrong),
    where (fun (was, now) -> was <> now && (was = Tied || now = Tied))

/// Each baseline run is compared on its own (docs/evals.md: accept only against **both** baselines, #236); the new
/// side's runs are pooled per item and label.
let run (runsDirs: string list) (baseNames: string) (newNames: string) (all: bool) =
    names baseNames @ names newNames
    |> List.map (resolve runsDirs)
    |> SameEngine.warn SameEngine.runFiles

    let baseRuns = names baseNames |> List.map (fun name -> name, outcomes runsDirs name)
    let newOutcomes = outcomes runsDirs newNames
    let baseTallies = baseRuns |> List.map (fun (name, runOutcomes) -> name, results runOutcomes)
    let newTallies = results newOutcomes
    let resolver = baseRuns |> List.exists (snd >> List.exists isResolver)
    let kind (label: string) = label.Split(':')[0]
    let single = baseRuns.Length = 1

    // "base" with one baseline (as before #236), "base 1", "base 2" ... with several.
    let title index = if single then "base" else $"base {index + 1}"

    let keys =
        baseTallies
        |> List.map (snd >> _.Keys >> Set.ofSeq)
        |> List.fold Set.union (newTallies.Keys |> Set.ofSeq)

    if not single then
        for index, (name, _) in List.indexed baseRuns do
            printfn $"{title index} = {name}"

    if not resolver then
        let bases =
            baseRuns
            |> List.mapi (fun index (_, runOutcomes) -> $"{title index} {falseRefusals runOutcomes}")
            |> String.concat ", "

        printfn $"false refusals (non-refuse answers refused): {bases}, new {falseRefusals newOutcomes}"

    let header = baseTallies |> List.mapi (fun index _ -> sprintf "%8s" (title index)) |> String.concat " "

    printfn
        "%-14s %s %8s  (items right in a majority of repeats)"
        (if resolver then "label kind" else "class")
        header
        "new"

    for labelKind, kindKeys in keys |> Seq.groupBy (snd >> kind) |> Seq.sortBy fst do
        let count (tallies: Map<_, Tally>) =
            let present = kindKeys |> Seq.choose tallies.TryFind |> Seq.toList
            $"{present |> List.filter majority |> List.length}/{present.Length}"

        let bases =
            baseTallies |> List.map (fun (_, tallies) -> sprintf "%8s" (count tallies)) |> String.concat " "

        printfn "%-14s %s %8s" labelKind bases (count newTallies)

    let show (tally: Tally option) =
        tally |> Option.map (fun tally -> $"{tally.Right}/{tally.Total}") |> Option.defaultValue "-"

    let line (baseTally: Tally option) ((input, label): string * string) =
        let newTally = newTallies.TryFind(input, label)
        printfn $"  [{label}] {input}  {show baseTally} -> {show newTally}"

    for index, (_, tallies) in List.indexed baseTallies do
        let gained, lost, tied = changesBetween tallies newTallies
        let against = if single then "" else $" vs {title index}"

        for heading, changed in [ "GAINED", gained; "LOST", lost; "TIED", tied ] do
            printfn $"\n{heading}{against} ({changed.Length}):"

            for key in changed do
                line (tallies.TryFind key) key

    // The baselines' own spread: what an unchanged build moves by (docs/evals.md "Accepting an Interpreter change").
    if not single then
        printfn ""

        for first in 0 .. baseTallies.Length - 2 do
            for second in first + 1 .. baseTallies.Length - 1 do
                let gained, lost, _ = changesBetween (snd baseTallies[first]) (snd baseTallies[second])

                printfn
                    $"between {title first} and {title second}: +{gained.Length} -{lost.Length} ({gained.Length + lost.Length} items differ)"

    if all then
        let changedAgainst (tallies: Map<_, Tally>) =
            let gained, lost, tied = changesBetween tallies newTallies
            Set.ofList (gained @ lost @ tied)

        let changed = baseTallies |> List.map (snd >> changedAgainst) |> Set.unionMany

        printfn "\nUNCHANGED:"

        for key in keys |> Set.filter (changed.Contains >> not) do
            line (snd baseTallies.Head |> Map.tryFind key) key

    0
