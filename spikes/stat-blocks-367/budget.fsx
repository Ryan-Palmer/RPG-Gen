// #406: on the saved pages that made the sets' creatures, how often does the encounter budget let the right block through?
// Offline, no model: the readers' first word stands in for the question. dotnet fsi budget.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Eval

let sets = Path.Combine(Context.repoRoot, "evals", "creatures")

let lacking =
    [ "tune"; "blind" ]
    |> List.collect (CreatureSet.load sets)
    |> List.filter (fun item -> item.Group = "lacking")
    |> List.map (fun item -> (item.Name, item.Look), all |> List.find (fun creature -> creature.Word = item.Want.Head))
    |> Map.ofList

let found =
    Directory.EnumerateFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.sort
    |> Seq.toArray
    |> Array.Parallel.collect (fun path ->
        match Images.readSet path with
        | Error _ -> [||]
        | Ok set ->
            [| for _, _, pages in set do
                   let befores = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                   for page, before in List.zip pages (List.truncate pages.Length befores) do
                       if page.Number > 0 then
                           for op in page.Requested do
                               match op with
                               | CreateCharacter spec when lacking.ContainsKey(spec.Name, spec.Visual) -> yield (spec.Name, spec.Visual), page, before, spec
                               | _ -> () |])
    |> Array.distinctBy (fun (key, _, _, _) -> key)

printfn $"{lacking.Count} creatures; {found.Length} found on a saved page"

for tier in [ Low; Moderate; High ] do
    let outcomes =
        found
        |> Array.map (fun (key, page, before, spec) ->
            let creature = lacking[key]
            let after = page.Requested |> settle tier before (fun one -> if one = spec then Some creature else None)
            let block = after |> List.pick (function CreateCharacter one when one.Name = spec.Name && one.Visual = spec.Visual -> Some one.StatBlock | _ -> None)
            if (asked before spec).IsNone then "not asked"
            elif block = Some creature.Blocks.Head then "right block"
            elif block <> spec.StatBlock then "stand-in"
            else "unchanged")
        |> Array.countBy id

    printfn "%A: %s" tier (outcomes |> Array.sort |> Array.map (fun (what, count) -> $"{what} {count}") |> String.concat ", ")
