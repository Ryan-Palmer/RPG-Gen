// #444: the readers' sheets of what people.fsx found: every near row and a random 120 of the rest, mixed, in parts. No model.
//   dotnet fsi spikes/told-secrets/people-sheet.fsx <rows.jsonl> <out folder> <parts>
open System
open System.IO
open System.Text.Json

let rows, folder, parts = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3]

let all = File.ReadAllLines rows |> Array.toList |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let near, far = all |> List.partition _.GetProperty("Near").GetBoolean()
let rng = Random 444
let shuffled (list: 'item list) = list |> List.toArray |> fun items -> rng.Shuffle items; List.ofArray items
let chosen = shuffled (near @ List.truncate 120 (shuffled far))

let text (name: string) (row: JsonElement) = row.GetProperty(name).GetString()
let many (name: string) (row: JsonElement) = [ for item in row.GetProperty(name).EnumerateArray() -> item.GetString() ]
let joined name row = many name row |> String.concat " ; "

Directory.CreateDirectory folder |> ignore
File.WriteAllLines(Path.Combine(folder, "key.jsonl"), chosen |> List.mapi (fun index row -> JsonSerializer.Serialize {| id = $"S{index + 1}"; row = row |}))

for part, group in chosen |> List.indexed |> List.splitInto parts |> List.indexed do
    File.WriteAllLines(
        Path.Combine(folder, $"part{part + 1}.md"),
        [ for index, row in group do
              $"## S{index + 1}"
              $"""PERSON: {text "Who" row}"""
              $"""SECRET: {text "Secret" row}"""
              if not (many "Clues" row).IsEmpty then $"""CLUES TO IT: {joined "Clues" row}"""
              if not (many "Before" row).IsEmpty then $"""EARLIER PAGES: {joined "Before" row}"""
              $"""PLAYER: {text "Input" row}"""
              $"""DICE: {joined "Rolls" row}"""
              $"""PAGE: {text "Narration" row}"""
              "" ]
    )

    printfn $"part {part + 1}: {group.Length} rows"
