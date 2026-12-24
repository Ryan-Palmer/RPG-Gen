// #314: a head and a new labelled run side by side: right answers per line (blow sets: by id, never the text), and how
// often the blow question's result shows in the new run. No model.
// Usage: dotnet fsi lines.fsx <set file> <head run> <new run> [ids]   (ids: print ids, not the lines)
open System.IO
open System.Text.Json

let items =
    use doc = JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])
    [ for item in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = match item.TryGetProperty name with | true, value -> string (value.GetString()) | _ -> ""
          text "input", (text "id", text "kind", text "label") ]
    |> List.distinctBy fst

let outcomes run =
    File.ReadAllLines(Path.Combine(run, "outcomes.jsonl"))
    |> Array.filter ((<>) "")
    |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
    |> Array.groupBy (fun row -> string (row.GetProperty("Item").GetProperty("Input").GetString()))
    |> Map.ofArray

let head, next = outcomes fsi.CommandLineArgs[2], outcomes fsi.CommandLineArgs[3]
let onlyIds = Array.contains "ids" fsi.CommandLineArgs
let right (rows: JsonElement array) = rows |> Array.filter _.GetProperty("Correct").GetBoolean() |> Array.length
let holds (mark: string) (rows: JsonElement array) = rows |> Array.filter (fun row -> row.GetRawText().Contains mark) |> Array.length
let nobody, struck = "nobody here is its target", "striking a thing"

let shapes (rows: JsonElement array) =
    [ for row in rows ->
          let kinds = [ for action in row.GetProperty("Actions").EnumerateArray() -> (Seq.head (action.GetProperty("Kind").EnumerateObject())).Name ]
          String.concat "+" kinds ]
    |> String.concat ","

for kind, group in items |> List.groupBy (fun (_, (_, kind, label)) -> if kind = "" then label else kind) do
    let most (run: Map<string, JsonElement array>) = group |> List.filter (fun (input, _) -> 2 * right (Map.find input run) > 3) |> List.length
    printfn "%s: head %d, new %d of %d" kind (most head) (most next) group.Length

for input, (id, kind, label) in items do
    let before, after = head[input], next[input]
    if right before <> right after || right after < 2 || holds struck after > 0 || holds nobody before > 0 then
        printfn "%s %s %s | %d -> %d | nobody %d -> %d, struck %d | %s -> %s" (if onlyIds then id else input) kind label (right before) (right after)
            (holds nobody before) (holds nobody after) (holds struck after) (shapes before) (shapes after)
