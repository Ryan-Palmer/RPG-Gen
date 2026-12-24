/// #328: how much of the plain gear that eval stories make has an SRD price? Counts only, no text of any story.
/// dotnet fsi spikes/trade-screen-328/priced.fsx <evals/runs folder>
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"

open System.IO
open System.Text.Json
open RPGGen.Core

let runs =
    Directory.GetDirectories(fsi.CommandLineArgs[1])
    |> Array.filter (fun folder ->
        (folder.Contains "dev" || folder.Contains "long")
        && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.sortDescending
    |> Array.truncate 25

let rec made (element: JsonElement) : JsonElement list =
    match element.ValueKind with
    | JsonValueKind.Object ->
        [ for part in element.EnumerateObject() do
              if part.Name = "ItemCreated" then yield part.Value else yield! made part.Value ]
    | JsonValueKind.Array -> element.EnumerateArray() |> Seq.collect made |> Seq.toList
    | _ -> []

printfn "%d runs" runs.Length

let gear =
    [ for run in runs do
          for file in [ Path.Combine(run, "pages.jsonl") ] do
              for line in File.ReadLines file do
                  use page = JsonDocument.Parse line

                  let written =
                      match page.RootElement.TryGetProperty "Page" with
                      | true, inner -> inner
                      | _ -> page.RootElement

                  match written.TryGetProperty "Events" with
                  | true, events ->
                      let opening = written.GetProperty("Number").GetInt32() = 0

                      for item in made events do
                          if item.GetProperty("Kind").ToString() = "Gear" then
                              opening, item.GetProperty("Name").GetString()
                  | _ -> () ]

for label, names in
    [ "opening pages (kits and the start place)", gear |> List.filter fst
      "later pages", gear |> List.filter (fst >> not) ] do
    let priced = names |> List.filter (snd >> Srd.priceOf >> Option.isSome)
    printfn "%s: %d of %d plain things have a price" label priced.Length names.Length

printfn
    "most common without: %A"
    (gear
     |> List.map snd
     |> List.filter (Srd.priceOf >> Option.isNone)
     |> List.countBy id
     |> List.sortByDescending snd
     |> List.truncate 14)
