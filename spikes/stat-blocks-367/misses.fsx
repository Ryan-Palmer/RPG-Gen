// #406: the odds behind each miss of a creatures run (offline). dotnet fsi misses.fsx <outcomes.jsonl> <id>... | low
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Engine
open RPGGen.Eval
let ids = fsi.CommandLineArgs[2..] |> Set.ofArray
let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (fun line -> match Json.deserialize<CreatureSet.Outcome> line with Ok row -> row | Error e -> failwith e)
let show label (found: (string * float) list) =
    found |> List.sortByDescending snd |> List.truncate 4 |> List.map (fun (word, share) -> $"{word} {share:F2}") |> String.concat ", " |> printfn "   %s: %s" label
let read options (odds: Map<string, float> option list) =
    let listed = [ options; List.rev options ] |> List.truncate odds.Length
    let per = List.zip listed odds
    per, shares per
for row in rows do
    let want = row.Item.Want
    if row.Repeat = 1 && (ids.Contains row.Item.Id || (ids.Contains "low")) then
        let kind = row.Odds |> List.filter (fst >> (=) "kindcheck") |> List.map snd
        let second = row.Odds |> List.filter (fst >> (=) "creaturecheck") |> List.map snd
        let kindPer, kindShares = read kinds kind
        let top = kindOf kindPer
        let creature = top |> Option.map (fun kind -> read (within kind) second)
        let best = creature |> Option.bind snd |> Option.map (List.map snd >> List.max) |> Option.defaultValue 1.0
        if ids.Contains row.Item.Id || best < 0.75 then
            printfn "%s %s [%s] want %A said %A" row.Item.Id row.Item.Name row.Item.Group want row.Said
            printfn "   look: %s | %s" row.Item.Concept row.Item.Look
            kindShares |> Option.iter (List.map (fun (k, s) -> $"{k}", s) >> show "kind")
            match creature with
            | Some(per, _) ->
                for order in per do
                    shares [ order ] |> Option.iter (List.map (fun (c, s) -> (c |> Option.map _.Word |> Option.defaultValue "none"), s) >> show "order")
            | None -> ()
let flips = rows |> Array.groupBy _.Item.Id |> Array.filter (fun (_, group) -> (group |> Array.distinctBy _.Said).Length > 1)
printfn "items whose answer changed between repeats: %d" flips.Length
