// #394 step 1: how often the same lore is stored twice, by replay over saved runs. No model; prints counts, never text.
//   dotnet fsi spikes/facts-394/lore.fsx <runs folder>
// Counted from the events, so it reads the same before and after the change; `stored` is what this build's world holds.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]

let loose (text: string) =
    Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim()

let stories =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let saved =
                  File.ReadAllLines file
                  |> Array.toList
                  |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)

              for (_, _), lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  lines |> List.map _.Page |> List.sortBy _.Number ]

let tokens (texts: string list) = texts |> List.sumBy (fun text -> float (text.Length + 3) / 4.0)

let row name (stories: Page list list) =
    let told =
        stories
        |> List.map (fun pages ->
            pages
            |> List.collect _.Events
            |> List.choose (function
                | LoreAdded text -> Some text
                | _ -> None))

    let worlds = stories |> List.map Evolve.ofPages
    let sum f = told |> List.sumBy (f: string list -> int)

    let factLikeLore =
        List.zip told worlds
        |> List.sumBy (fun (lore, world) ->
            let values = world.Facts.Values |> Seq.map loose |> Set.ofSeq
            lore |> List.distinct |> List.filter (loose >> values.Contains) |> List.length)

    let sameFact =
        stories
        |> List.sumBy (fun pages ->
            pages
            |> List.collect _.Events
            |> List.choose (function
                | FactSet(key, value) -> Some(key, value)
                | _ -> None)
            |> List.fold (fun (known: Map<string, string>, count) (key, value) ->
                known.Add(key, value), (if known.TryFind key = Some value then count + 1 else count)) (Map.empty, 0)
            |> snd)

    let end' f = worlds |> List.averageBy f

    printfn
        "%-10s stories %4d | lore told %5d, exact repeats %4d, repeats but for case and marks %4d, also a fact's value %3d | facts set again alike %3d | stored %5d | at the end of a story: lore %.0f tokens, without repeats %.0f, facts %.0f"
        name
        stories.Length
        (sum List.length)
        (sum (fun lore -> lore.Length - (List.distinct lore).Length))
        (sum (fun lore -> lore.Length - (List.distinctBy loose lore).Length))
        factLikeLore
        sameFact
        (worlds |> List.sumBy (fun world -> world.Lore.Length))
        (end' (fun world -> tokens world.Lore))
        (end' (fun world -> tokens (List.distinct world.Lore)))
        (end' (fun world -> tokens [ for KeyValue(key, value) in world.Facts -> $"{key} = {value}" ]))

let length (pages: Page list) = (List.last pages).Number
row "all" stories
row "1-12" (stories |> List.filter (fun pages -> length pages <= 12))
row "13-30" (stories |> List.filter (fun pages -> length pages > 12 && length pages <= 30))
row "31+" (stories |> List.filter (fun pages -> length pages > 30))
