/// #469 step B, the probe's marks (docs/design/region-plan.md section 6). No model.
///   dotnet fsi score.fsx <probe folder> [<pack folder>]    counts A1 and A3, and writes the blind readers' packs and their key
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let read (file: string) = File.ReadAllLines(Path.Combine(args[0], file)) |> List.ofArray |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let word (name: string) (node: JsonElement) = match node.TryGetProperty name with | true, value when value.ValueKind = JsonValueKind.String -> string (value.GetString()) | _ -> ""
let words (name: string) (node: JsonElement) = [ for item in node.GetProperty(name).EnumerateArray() -> string (item.GetString()) ]

let worlds = read "worlds.jsonl"
for world in worlds do
    let found, label = words "Found" world, words "Labelled" world
    let extra = List.except label found
    let note = if extra.IsEmpty then "" else $"  EXTRA {extra}"
    let none = if List.exists (fun setting -> List.contains setting label) found then "" else "  NONE RIGHT"
    printfn "%-12s found %A labelled %A%s%s" (word "World" world) found label note none

let plans = read "plans.jsonl"
let full = plans |> List.filter (fun plan -> (words "Offered" plan).Length = 4)
let same = full |> List.filter (fun plan -> (words "ByOrder" plan |> List.distinct).Length = 1)
printfn "A3: the same land in all four orders %d of %d (plans %d)" same.Length full.Length plans.Length
printfn "aims %A" (plans |> List.countBy (word "Aim"))
printfn "natures %A" (plans |> List.countBy (word "Nature"))
printfn "picks %A" (plans |> List.countBy (word "Pick") |> List.sortByDescending snd)
printfn "seconds for a plan %.1f" (plans |> List.averageBy _.GetProperty("Seconds").GetDouble())

match args with
| [ _; pack ] ->
    Directory.CreateDirectory pack |> ignore
    let rng = Random 4691
    let told (id: string) =
        let row = Regions.regions |> List.find (fun row -> row.Id = id)
        let places = row.Places |> List.map (fun place -> $"{place.Name}: {place.See}") |> String.concat " / "
        let dangers = row.Dangers |> List.map _.Text |> String.concat " / "
        $"{row.Land} {row.Tone}\n   Places: {places}\n   Dangers: {dangers}"

    let pairs =
        [ for index, plan in List.indexed plans do
              let pick, last = word "Pick" plan, word "Last" plan
              let others = words "Offered" plan |> List.except [ pick ]
              if pick <> "" then
                  // A4: against another of the four; A5: against the land the ties refuse or put last.
                  if not others.IsEmpty then index, "A4", pick, others[rng.Next others.Length]
                  if last <> "" && last <> pick then index, "A5", pick, last ]

    for reader in 1..2 do
        let shuffled = pairs |> List.sortBy (fun _ -> rng.Next()) |> List.map (fun pair -> pair, rng.Next 2 = 0)
        File.WriteAllText(Path.Combine(pack, $"aims-{reader}.md"),
            plans |> List.indexed |> List.sortBy (fun _ -> rng.Next()) |> List.map (fun (index, plan) -> $"""## P{index}{"\n"}{word "Plan" plan}""") |> String.concat "\n\n")
        for part, chunk in shuffled |> List.indexed |> List.chunkBySize 48 |> List.indexed do
            File.WriteAllText(Path.Combine(pack, $"lands-{reader}-{part + 1}.md"),
                [ for number, ((index, _, pick, other), first) in chunk do
                      let one, two = if first then pick, other else other, pick
                      $"""## {number + 1}{"\n"}{word "Plan" plans[index]}{"\n\n"}X: {told one}{"\n\n"}Y: {told two}""" ]
                |> String.concat "\n\n---\n\n")
        File.WriteAllLines(Path.Combine(pack, $"key-{reader}.tsv"), [ for number, ((index, mark, pick, other), first) in List.indexed shuffled -> $"""{number + 1}	{index}	{mark}	{(if first then "X" else "Y")}	{pick}	{other}""" ])
    File.WriteAllLines(Path.Combine(pack, "aims-key.tsv"), [ for index, plan in List.indexed plans -> $"""P{index}	{word "Aim" plan}""" ])
    printfn "pairs: A4 %d, A5 %d" (pairs |> List.filter (fun (_, mark, _, _) -> mark = "A4") |> List.length) (pairs |> List.filter (fun (_, mark, _, _) -> mark = "A5") |> List.length)
| _ -> ()
