/// #329: read real saved files with CopperLogs.read. Every line must stay the same JSON but for the old amounts, and a
/// page put back under the old names (until the types have the new ones) must still load as a Page.
/// Offline: dotnet fsi spikes/gold-only-329/read.fsx <file or folder>...   (build tests/RPGGen.Engine.Tests first)
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let ceiling (copper: int64) = int64 (ceil (decimal copper / 100m))

/// Pairs the two trees; counts the amounts read, and None if anything else differs.
let rec compare (old: JsonElement) (now: JsonElement) : int option =
    let all (parts: int option list) = if List.forall Option.isSome parts then Some(parts |> List.sumBy Option.get) else None

    if old.ValueKind <> now.ValueKind then
        None
    else
        match old.ValueKind with
        | JsonValueKind.Object ->
            let before, after = List.ofSeq (old.EnumerateObject()), List.ofSeq (now.EnumerateObject())

            if before.Length <> after.Length then
                None
            else
                List.zip before after
                |> List.map (fun (a, b) ->
                    match CopperLogs.names.TryFind a.Name with
                    | Some name when a.Value.ValueKind = JsonValueKind.Number ->
                        if b.Name = name && b.Value.GetInt64() = ceiling (a.Value.GetInt64()) then Some 1 else None
                    | _ -> if a.Name = b.Name then compare a.Value b.Value else None)
                |> all
        | JsonValueKind.Array ->
            let before, after = List.ofSeq (old.EnumerateArray()), List.ofSeq (now.EnumerateArray())
            if before.Length <> after.Length then None else List.map2 compare before after |> all
        | _ -> if old.GetRawText() = now.GetRawText() then Some 0 else None

let oldNames (read: string) =
    CopperLogs.names
    |> Map.fold (fun text old now -> Regex.Replace(text, $"\"{now}\"(\\s*:\\s*-?\\d)", $"\"{old}\"$1")) read

let check (file: string) =
    let texts = if file.EndsWith ".jsonl" then List.ofSeq (File.ReadLines file) else [ File.ReadAllText file ]

    let results =
        [ for text in texts |> List.filter (String.IsNullOrWhiteSpace >> not) do
              match (try Some(JsonDocument.Parse text) with _ -> None) with
              | None -> ()
              | Some old ->
                  let read = CopperLogs.read text
                  use now = JsonDocument.Parse read
                  let page = Path.GetFileName file = "pages.jsonl" && (Json.deserialize<Page> text).IsOk
                  let loads = not page || (Json.deserialize<Page>(oldNames read)).IsOk
                  yield compare old.RootElement now.RootElement, page, loads ]

    results.Length,
    results |> List.sumBy (fun (amounts, _, _) -> defaultArg amounts 0),
    results |> List.filter (fun (amounts, _, _) -> amounts.IsNone) |> List.length,
    results |> List.filter (fun (_, page, _) -> page) |> List.length,
    results |> List.filter (fun (_, _, loads) -> not loads) |> List.length

let files =
    [ for path in fsi.CommandLineArgs |> Array.skip 1 do
          if File.Exists path then
              yield path
          else
              yield! Directory.GetFiles(path, "*.json*", SearchOption.AllDirectories) ]

printfn "%-22s %6s %8s %8s %6s %8s %6s" "file" "files" "texts" "amounts" "wrong" "pages" "unread"

for name, group in files |> List.groupBy Path.GetFileName |> List.sortBy fst do
    let results = group |> List.map check
    let sum pick = results |> List.sumBy pick
    printfn "%-22s %6d %8d %8d %6d %8d %6d" name group.Length (sum (fun (a, _, _, _, _) -> a)) (sum (fun (_, a, _, _, _) -> a)) (sum (fun (_, _, a, _, _) -> a)) (sum (fun (_, _, _, a, _) -> a)) (sum (fun (_, _, _, _, a) -> a))
