/// Per-item comparison of labelled runs (docs/evals.md), in place of scripts/compare-labelled.py and
/// compare-resolver.py. Works on both kinds of run: Interpreter runs (one label per item, `Correct`) and Resolver runs
/// (`Results`: label/passed pairs). Several runs per side, joined with commas, are pooled per item and label. An item
/// (or a Resolver label on an item) counts as right if it is right in more than half of its pooled repeats.
module RPGGen.Eval.Compare

open System
open System.IO
open System.Text.Json

/// A run by its folder name under evals/runs, or by a suffix that names exactly one folder ("confirm-ownerq").
let resolve (runsDir: string) (name: string) =
    if Directory.Exists(Path.Combine(runsDir, name)) then
        name
    else
        let matches =
            Directory.GetDirectories runsDir
            |> Array.map Path.GetFileName
            |> Array.filter (fun d -> d.EndsWith("-" + name, StringComparison.Ordinal))

        match matches with
        | [| one |] -> one
        | [||] -> failwith $"no run '{name}' in {runsDir}"
        | many -> failwith $"""'{name}' names {many.Length} runs: {String.Join(", ", many)}"""

type private Tally = { Right: int; Total: int }

/// Interpreter outcomes: refused if any action is Impossible or any roll is Refused.
let private refused (o: JsonElement) =
    let has (prop: string) (key: string) =
        match o.TryGetProperty prop with
        | true, xs ->
            xs.EnumerateArray()
            |> Seq.exists (fun x ->
                let x = if prop = "Actions" then x.GetProperty "Kind" else x
                x.ValueKind = JsonValueKind.Object && (match x.TryGetProperty key with | true, _ -> true | _ -> false))
        | _ -> false

    has "Actions" "Impossible" || has "Rolls" "Refused"

let private outcomes (runsDir: string) (names: string) =
    [ for n in names.Split(',', StringSplitOptions.RemoveEmptyEntries) do
          let path = Path.Combine(runsDir, resolve runsDir n, "outcomes.jsonl")

          for line in File.ReadLines path do
              if not (String.IsNullOrWhiteSpace line) then
                  yield JsonDocument.Parse(line).RootElement.Clone() ]

let private text (o: JsonElement) (prop: string) =
    o.GetProperty("Item").GetProperty(prop).GetString() |> Option.ofObj |> Option.defaultValue ""

/// (input, label) -> passed in each repeat.
let private results (os: JsonElement list) =
    [ for o in os do
          match o.TryGetProperty "Results" with
          | true, rs ->
              for r in rs.EnumerateArray() do
                  yield (text o "Input", r[0].GetString() |> Option.ofObj |> Option.defaultValue ""), r[1].GetBoolean()
          | _ ->
              let label = text o "Label"
              // The 8 Dec rule: a no-roll item that was refused is wrong (older runs scored it right).
              let ok = o.GetProperty("Correct").GetBoolean() && not (label = "no-roll" && refused o)
              yield (text o "Input", label), ok ]
    |> List.groupBy fst
    |> List.map (fun (k, xs) -> k, { Right = xs |> List.filter snd |> List.length; Total = xs.Length })
    |> Map.ofList

let private majority (t: Tally) = t.Right * 2 > t.Total

let private falseRefusals (os: JsonElement list) =
    let interp = os |> List.filter (fun o -> not (fst (o.TryGetProperty "Results")))
    let others = interp |> List.filter (fun o -> text o "Label" <> "refuse")
    let n = others |> List.filter refused |> List.length
    $"{n}/{others.Length}"

let run (runsDir: string) (baseNames: string) (newNames: string) (all: bool) =
    let bo, no = outcomes runsDir baseNames, outcomes runsDir newNames
    let b, n = results bo, results no
    let resolver = bo |> List.exists (fun o -> fst (o.TryGetProperty "Results"))
    let kind (label: string) = label.Split(':')[0]
    let keys = Set.union (b.Keys |> Set.ofSeq) (n.Keys |> Set.ofSeq)

    if not resolver then
        printfn $"false refusals (non-refuse answers refused): base {falseRefusals bo}, new {falseRefusals no}"

    printfn "%-14s %8s %8s  (items right in a majority of repeats)" (if resolver then "label kind" else "class") "base" "new"

    for k, ks in keys |> Seq.groupBy (snd >> kind) |> Seq.sortBy fst do
        let count (m: Map<_, Tally>) =
            let present = ks |> Seq.choose m.TryFind |> Seq.toList
            $"{present |> List.filter majority |> List.length}/{present.Length}"

        printfn "%-14s %8s %8s" k (count b) (count n)

    let show (t: Tally option) = t |> Option.map (fun t -> $"{t.Right}/{t.Total}") |> Option.defaultValue "-"

    let changes =
        [ for key in keys do
              let bt, nt = b.TryFind key, n.TryFind key
              let br, nr = bt |> Option.exists majority, nt |> Option.exists majority
              let tag = if nr && not br then "GAINED" elif br && not nr then "LOST" else ""
              if (tag <> "" && bt.IsSome && nt.IsSome) || all then yield tag, key, bt, nt ]

    for title in [ "GAINED"; "LOST" ] do
        let xs = changes |> List.filter (fun (t, _, _, _) -> t = title)
        printfn $"\n{title} ({xs.Length}):"

        for _, (input, label), bt, nt in xs do
            printfn $"  [{label}] {input}  {show bt} -> {show nt}"

    if all then
        printfn "\nUNCHANGED:"

        for _, (input, label), bt, nt in changes |> List.filter (fun (t, _, _, _) -> t = "") do
            printfn $"  [{label}] {input}  {show bt} -> {show nt}"

    0
