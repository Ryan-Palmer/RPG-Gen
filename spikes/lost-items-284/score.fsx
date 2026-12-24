/// #284's marks (docs/design/lost-items.md): two runs of `--set lost`, the blind sheet of the mishaps, then the marks from its labels.
///   dotnet fsi spikes/lost-items-284/score.fsx <head run> <new run> <out folder> [reader.tsv]
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let out = args[2]
Directory.CreateDirectory out |> ignore
let hash (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text))

let load run =
    File.ReadAllLines(Path.Combine(RunsRoot.resolve Context.repoRoot run, "outcomes.jsonl"))
    |> Array.filter ((<>) "")
    |> Array.map (fun line ->
        match Json.deserialize<ResolverSet.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)
    |> Array.toList

let arms = [ "head", load args[0]; "new", load args[1] ]

let carried (outcome: ResolverSet.Outcome) =
    let world = Fixtures.world outcome.Item.Fixture
    world.Party |> List.collect (fun who -> World.itemsHeldBy who world |> List.map (fun item -> world.Characters[who].Name, item))

/// The heroes' items that the kept answer's ops took, as the pipeline applies them.
let taken (outcome: ResolverSet.Outcome) =
    let labels = carried outcome |> List.map (fun (_, item) -> $"lost:{Id.item item.Id}")
    let again = ResolverSet.rescore [ { outcome with Item = { outcome.Item with Labels = labels } } ]
    again |> List.collect _.Results |> List.filter snd |> List.map fst

let mishap (outcome: ResolverSet.Outcome) = outcome.Item.Labels.IsEmpty
let right part (outcomes: ResolverSet.Outcome list) = outcomes |> List.collect _.Results |> List.filter (fun (label, _) -> label.StartsWith(part + ":"))

for arm, outcomes in arms do
    printfn "\n%s: %d answers, %d errors, %d rejected ops" arm outcomes.Length (outcomes |> List.filter _.Error.IsSome |> List.length) (outcomes |> List.sumBy _.Rejected)

    for part in [ "lost"; "destroyed"; "kept" ] do
        let results = right part outcomes
        printfn "  %s right: %d of %d" part (results |> List.filter snd |> List.length) results.Length

    let destroyedItems = outcomes |> List.filter (fun outcome -> outcome.Item.Labels |> List.exists _.StartsWith("destroyed:"))
    printfn "  of the destroyed, taken by some op: %d" (destroyedItems |> List.filter (taken >> List.isEmpty >> not) |> List.length)
    printfn "  mishaps where an op took a hero's item: %d" (outcomes |> List.filter mishap |> List.filter (taken >> List.isEmpty >> not) |> List.length)

    let copies =
        outcomes
        |> List.filter (fun outcome ->
            let names = carried outcome |> List.map (fun (_, item) -> item.Name.ToLowerInvariant()) |> Set.ofList
            outcome.Ops |> List.exists (function
                | CreateItem spec -> names.Contains(spec.Name.ToLowerInvariant())
                | _ -> false))

    printfn "  answers that create a copy of a hero's item: %d" copies.Length

let sheet =
    arms
    |> List.collect (fun (arm, outcomes) -> outcomes |> List.filter mishap |> List.map (fun outcome -> arm, outcome))
    |> List.sortBy (fun (arm, outcome) -> hash $"284/{arm}/{outcome.Repeat}/{outcome.Item.Input}")

match args |> List.tryItem 3 with
| None ->
    File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet |> List.mapi (fun index (_, outcome) ->
        let things = carried outcome |> List.map (fun (who, item) -> $"{who}: {item.Name}") |> String.concat "; "
        $"## {index + 1}\n\nCarries: {things}\n\nPlayer: {outcome.Item.Input}\n\nWhat happened: {outcome.Beat}\n"))
| Some labels ->
    let read = File.ReadAllLines(Path.Combine(out, labels)) |> Array.filter ((<>) "") |> Array.map (fun line -> (line.Split('\t')[1]).Trim()) |> Array.toList
    printfn "\narm, the words say, an op took it:"
    List.zip sheet read
    |> List.countBy (fun ((arm, outcome), label) -> arm, label, not (taken outcome).IsEmpty)
    |> List.sort
    |> List.iter (printfn "  %A")
