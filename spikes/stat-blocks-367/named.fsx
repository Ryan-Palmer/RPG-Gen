// #367: how often a creature's own name or concept, as the storyteller wrote it, already names a stat block that waits.
// Code could then pick the block with no word to the storyteller. Offline, no model.
// Usage: dotnet fsi spikes/stat-blocks-367/named.fsx <runs folder> [--show]   (--show: the texts, for reading by hand)
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let waiting = Srd.statBlocks |> List.filter (fun block -> not (List.contains block.Key Srd.statBlockKeys))
let patterns = waiting |> List.map (fun block -> block, Regex($@"\b{Regex.Escape block.Name}\b", RegexOptions.IgnoreCase))

let pages =
    Directory.EnumerateFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.toArray
    |> Array.Parallel.collect (fun path ->
        match Images.readSet path with
        | Error _ -> [||]
        | Ok set -> set |> List.collect (fun (scenario, _, pages) -> pages |> List.map (fun page -> scenario, page)) |> List.toArray)

let made =
    pages
    |> Array.filter (fun (_, page) -> page.Number > 0)
    |> Array.map (fun (scenario, page) ->
        scenario,
        page.Events |> List.choose (function CharacterCreated one when one.Kind = NonPlayer -> Some one | _ -> None))

let withOne = made |> Array.filter (snd >> List.isEmpty >> not)
printfn $"{made.Length} pages after the opening, {withOne.Length} make someone ({100.0 * float withOne.Length / float made.Length:F1}%%)"

let people = made |> Array.collect (fun (_, made) -> made |> List.toArray) |> Array.distinctBy (fun one -> one.Name, one.Concept, one.Visual)
printfn $"{people.Length} people and creatures, each once"

for title, read in [ "in the name", (fun (one: Character) -> one.Name); "in the name or concept", (fun one -> one.Name + " | " + one.Concept) ] do
    let named = people |> Array.choose (fun one -> patterns |> List.tryFind (fun (_, pattern) -> pattern.IsMatch(read one)) |> Option.map (fun (block, _) -> block.Key, one))
    printfn $"-- {title}: {named.Length}"
    for key, group in named |> Array.groupBy fst |> Array.sortByDescending (snd >> Array.length) do
        let got = group |> Array.countBy (fun (_, one) -> one.StatBlock |> Option.defaultValue "none") |> Array.map (fun (block, count) -> $"{block} {count}") |> String.concat ", "
        printfn $"{group.Length, 5}  {key, -20} got {got}"
        if fsi.CommandLineArgs |> Array.contains "--show" then
            for _, one in group |> Array.truncate 12 do printfn $"         {one.Attitude} | {one.Name} | {one.Concept} | {one.Visual}"
