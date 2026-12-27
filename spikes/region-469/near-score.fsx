/// #469 step B, the second shape's marks (docs/design/region-plan.md section 9). No model.
///   dotnet fsi near-score.fsx <run folder> <labels of reader 1> <labels of reader 2> [<pack folder>]
/// A label file has one line for each world: its id, then the numbers of the lands (Regions.regions, from 1) that can lie near it.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let read (file: string) = File.ReadAllLines(Path.Combine(args[0], file)) |> List.ofArray |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let word (name: string) (node: JsonElement) = string (node.GetProperty(name).GetString())
let rows = Regions.regions
let fresh = [ "raft"; "ledger"; "goose"; "fen"; "kites"; "chalk"; "ember"; "dusk" ]
let old = [ "bell"; "canopy"; "dyers"; "glacier"; "springs"; "underland" ]

/// The least YES of the two orders.
let yes = read "near.jsonl" |> List.map (fun near -> (word "World" near, word "Land" near), [ for share in near.GetProperty("Yes").EnumerateArray() -> share.GetDouble() ] |> List.min) |> Map.ofList
let labels (file: string) =
    File.ReadAllLines file |> List.ofArray |> List.filter ((<>) "")
    |> List.map (fun line -> let parts = line.Split([| ' '; ','; ':'; '\t' |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray in parts.Head, parts.Tail |> List.map (fun number -> rows[int number - 1].Id) |> Set.ofList)
    |> Map.ofList
let one, two = labels args[1], labels args[2]

let agree = [ for world in fresh do for row in rows -> one[world].Contains row.Id = two[world].Contains row.Id ]
printfn "readers agree on %d of %d pairs of the new worlds" (agree |> List.filter id |> List.length) agree.Length

let through world limit = rows |> List.filter (fun row -> yes[world, row.Id] >= limit)
let refused world (row: RegionRow) = not (one[world].Contains row.Id) && not (two[world].Contains row.Id)
let share limit = let passed = old |> List.collect (fun world -> through world limit |> List.map (refused world)) in float (passed |> List.filter id |> List.length) / float (max 1 passed.Length), passed.Length
for limit in [ 0.5; 0.8; 0.95 ] do printfn "old worlds at %.2f: %.3f of %d let through are refused by both" limit (fst (share limit)) (snd (share limit))
let limit = [ 0.5; 0.8; 0.95 ] |> List.tryFind (fun limit -> fst (share limit) <= 0.05 && snd (share limit) > 0) |> Option.defaultValue 0.95
printfn "limit %.2f" limit
for world in old @ fresh do printfn "%-10s let through %2d, reader 1 %2d, reader 2 %2d, both refuse %d of them" world (through world limit).Length one[world].Count two[world].Count (through world limit |> List.filter (refused world) |> List.length)

let hash (said: string) = said |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 4690

/// The land for a plan and a seed, and how many lands are asked about up to it.
let choose (plan: JsonElement) seed =
    let world, aim, nature = word "World" plan, word "Aim" plan, word "Nature" plan
    let rng = Random(hash $"""{world}{word "Way" plan}{plan.GetProperty("Story").GetInt32()}-{seed}""")
    let order = Map [ for row in rows -> row.Id, rng.Next() ]
    rows
    |> List.filter (fun row -> not (row.Ties.Value.Never |> List.exists (fun never -> string never = nature)))
    |> List.sortBy (fun row -> (if row.Ties.Value.Aims |> List.exists (fun other -> string other = aim) then 0 else 1), (if row.Ties.Value.Has |> List.exists (fun has -> string has = nature) then 0 else 1), order[row.Id])
    |> List.indexed
    |> List.tryFind (fun (_, row) -> yes[world, row.Id] >= limit)

let plans = read "plans.jsonl"
printfn "aims %A natures %A" (plans |> List.countBy (word "Aim")) (plans |> List.countBy (word "Nature"))
let first = plans |> List.map (fun plan -> plan, choose plan 1)
let chosen = first |> List.choose (fun (plan, land) -> land |> Option.map (fun (asked, row) -> plan, asked, row))
printfn "S4: no land for %d of %d plans" (plans.Length - chosen.Length) plans.Length

let kinds = plans |> List.map (fun plan -> [ 1..8 ] |> List.choose (choose plan >> Option.map (snd >> _.Id)) |> List.distinct |> List.length) |> List.sort
printfn "S2: median %d different lands of 8 seeds; %d of %d plans with one; all %A" kinds[kinds.Length / 2] (kinds |> List.filter ((=) 1) |> List.length) kinds.Length (kinds |> List.countBy id)

let said (label: Map<string, Set<string>>) = chosen |> List.filter (fun (plan, _, row) -> label[word "World" plan].Contains row.Id) |> List.length
printfn "S3: of %d chosen, reader 1 says YES to %d, reader 2 to %d, both NO to %d" chosen.Length (said one) (said two) (chosen |> List.filter (fun (plan, _, row) -> refused (word "World" plan) row) |> List.length)
let asks = chosen |> List.map (fun (_, asked, _) -> asked + 1) |> List.sort
printfn "asked before a YES: median %d, most %d; a question pair %.2f s" asks[asks.Length / 2] (List.last asks) (read "near.jsonl" |> List.averageBy _.GetProperty("Seconds").GetDouble())
for world, all in chosen |> List.groupBy (fun (plan, _, _) -> word "World" plan) do printfn "%-8s %A" world (all |> List.map (fun (_, _, row) -> row.Id))

match args with
| [ _; _; _; pack ] ->
    Directory.CreateDirectory pack |> ignore
    let rng = Random 4692
    let told (row: RegionRow) =
        let places = row.Places |> List.map (fun place -> $"{place.Name}: {place.See}") |> String.concat " / "
        let dangers = row.Dangers |> List.map _.Text |> String.concat " / "
        $"{row.Land} {row.Tone}\n   Places: {places}\n   Dangers: {dangers}"
    let pairs =
        [ for plan, _, row in chosen do
              match through (word "World" plan) limit |> List.filter (fun other -> other.Id <> row.Id) with
              | [] -> ()
              | others -> plan, row, others[rng.Next others.Length] ]
    printfn "S1: %d pairs" pairs.Length
    for reader in 1..2 do
        let shuffled = pairs |> List.sortBy (fun _ -> rng.Next()) |> List.map (fun pair -> pair, rng.Next 2 = 0)
        File.WriteAllText(Path.Combine(pack, $"pairs-{reader}.md"),
            [ for number, ((plan, row, other), ours) in List.indexed shuffled do
                  let x, y = if ours then row, other else other, row
                  $"""## {number + 1}{"\n"}{word "Plan" plan}{"\n\n"}X: {told x}{"\n\n"}Y: {told y}""" ] |> String.concat "\n\n---\n\n")
        File.WriteAllLines(Path.Combine(pack, $"key-{reader}.tsv"), [ for number, ((plan, row, other), ours) in List.indexed shuffled -> $"""{number + 1}	{(if ours then "X" else "Y")}	{word "World" plan}	{row.Id}	{other.Id}""" ])
| _ -> ()
