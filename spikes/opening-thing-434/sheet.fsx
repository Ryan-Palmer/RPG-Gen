// #434: the readers' sheet of the cases that wanted.fsx found. No model.
// Usage: dotnet fsi spikes/opening-thing-434/sheet.fsx <folder with cases.jsonl>   (writes read.md there)
open System.IO
open System.Text.Json

let folder = fsi.CommandLineArgs[1]

let cases =
    File.ReadAllLines(Path.Combine(folder, "cases.jsonl")) |> Array.toList |> List.map (fun line -> JsonDocument.Parse(line).RootElement)

let text (name: string) (case: JsonElement) = case.GetProperty(name).GetString()
let raw (longest: int) (name: string) (case: JsonElement) = case.GetProperty(name).GetRawText() |> fun json -> json.Substring(0, min longest json.Length)
let many (name: string) (case: JsonElement) = [ for item in case.GetProperty(name).EnumerateArray() -> item.GetString() ]
let listed name case = many name case |> String.concat "; " |> sprintf "[%s]"

let sheet =
    [ for index, case in List.indexed cases do
          yield $"""## C{index + 1} ({text "Kind" case}) {text "Id" case}"""
          yield $"""EVENT: {text "Event" case}"""
          for page in many "Between" case do
              yield $"EARLIER PAGE: {page}"
          yield $"""PLAYER: {text "Input" case}"""
          yield $"""ACTIONS: {raw 900 "Actions" case}"""
          yield $"""ROLLS: {raw 500 "Rolls" case}"""
          yield $"""OPS: {many "Requested" case |> String.concat " ; "}"""
          yield $"""REFUSED OPS: {raw 600 "Rejected" case}"""
          yield $"""IN THE STATE before: {listed "HeldBefore" case} after: {listed "HeldAfter" case} by page 6: {listed "HeldLater" case}"""
          yield $"""NEW ITEMS on this page: {listed "NewItems" case} later: {listed "NextItems" case}"""
          yield $"""PAGE: {text "Narration" case}"""
          for page in many "Next" case do
              yield $"NEXT PAGE: {page}"
          yield "" ]

File.WriteAllLines(Path.Combine(folder, "read.md"), sheet)
printfn $"{cases.Length} cases"
