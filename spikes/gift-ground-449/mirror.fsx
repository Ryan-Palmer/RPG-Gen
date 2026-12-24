/// #449, part 3: old things moved whose name nobody said (`LetGo.tells` on the player's words, the acts and the plan), by direction, on builds that hold
/// the payer's gear question (#280, from 22 Dec 13:00) and before. Rule A of #284 applied first.
///   dotnet fsi spikes/gift-ground-449/mirror.fsx <out folder>
#load "../condition-sources-281/pages.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "rows.jsonl")) |> Array.map (fun line -> JsonDocument.Parse(line).RootElement) |> Array.toList
let text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()
let side (place: string) = if place.StartsWith "hero" then "hero" elif place.StartsWith "person" then "person" else "place"
let moved =
    [ for row in rows do
          if text row "what" = "moved" then
              let item = { Id = ItemId(text row "item"); Name = text row "name"; Kind = Gear; Description = ""; Holder = InLocation(LocationId "x"); Quantity = 1; Tags = Set.empty }
              let told = LetGo.tells [ text row "input"; text row "beat" ] item
              row, side (text row "from"), side (text row "toward"), told, row.GetProperty("ruleA").GetBoolean() ]
for kind in [ "story"; "single" ] do
    for since in [ false; true ] do
        printfn "== %s, %s" kind (if since then "builds with #280's question" else "before")
        for (from, toward), group in moved |> List.filter (fun (row, _, _, _, _) -> text row "kind" = kind && (String.CompareOrdinal(text row "run", "20261222-13") >= 0 && not ((text row "run").Contains "250-1op")) = since) |> List.groupBy (fun (_, a, b, _, _) -> a, b) do
            let left = group |> List.filter (fun (_, _, _, _, a) -> not a)
            printfn "   %s -> %s: %d, rule A drops %d, of the rest nobody spoke of %d" from toward group.Length (group.Length - left.Length) (left |> List.filter (fun (_, _, _, told, _) -> not told) |> List.length)
printfn "== nobody spoke of it, with #280's question, not dropped"
for row, a, b, told, dropped in moved do
    if not told && not dropped && String.CompareOrdinal(text row "run", "20261222-13") >= 0 && not ((text row "run").Contains "250-1op") then
        printfn "  %s %s p%d asked %b %s: %s -> %s | IN %s | PLAN %s" (text row "run") (text row "scenario") (row.GetProperty("page").GetInt32()) (row.GetProperty("asked").GetBoolean()) (text row "name") (text row "from") (text row "toward") (text row "input") (text row "beat")
