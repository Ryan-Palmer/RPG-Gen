// Where in the players' view the DM's words stand that no page told (leaks.fsx finds them). No model.
#load "leaks.fsx"
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open Leaks

let rec paths (at: string) (node: JsonElement) (text: string) : string list =
    match node.ValueKind with
    | JsonValueKind.Object -> [ for one in node.EnumerateObject() do yield! paths (at + "." + one.Name) one.Value text ]
    | JsonValueKind.Array -> [ for one in node.EnumerateArray() do yield! paths (at + "[]") one text ]
    | JsonValueKind.String -> if (plain (node.GetString() |> string)).Contains text then [ at ] else []
    | _ -> []

let stories = Map.ofList all

printfn "\nwhere"
[ for name, kind, text in found do
      if not (kind.Contains "look") && not (kind.StartsWith "THROWS") then
          let view = StoryView.ofStory { Header = header "20260101-000000-a-tale"; Pages = stories[name] }
          for path in paths "" (JsonDocument.Parse(Json.serialize view)).RootElement text |> List.distinct do
              (kind, path), text ]
|> List.groupBy fst
|> List.iter (fun ((kind, path), some) -> printfn "  %s at %s: %d, such as %s" kind path some.Length (let t = snd some.Head in t.Substring(0, min 90 t.Length)))

printfn "\nall that are no place's"
[ for name, kind, text in found do
      if not (kind.Contains "look") && not (kind.StartsWith "THROWS") then
          let view = StoryView.ofStory { Header = header "20260101-000000-a-tale"; Pages = stories[name] }
          for path in paths "" (JsonDocument.Parse(Json.serialize view)).RootElement text do
              if path.Contains "Shot" || path.Contains "Chronicle" || path.Contains "People[].Description" || path.Contains "Notes" || path.Contains "Items" || path.Contains "Actions[].Kind.Check.reason" then
                  $"  {kind} at {path}: {text}" ]
|> List.distinct
|> List.iter (printfn "%s")
