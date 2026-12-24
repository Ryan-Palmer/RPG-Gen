// #276: marks 1 to 3 (docs/design/ordinary-ties.md section 6) of a pick run, from its key and the two readers' answers.
// A fault counts when either reader says so; a moment could have a tie when either reader says so. No model.
// Usage: dotnet fsi spikes/ties-276/marks.fsx <run folder>
open System.IO
open System.Text.Json

let folder = fsi.CommandLineArgs[1]

let lines (name: string) =
    File.ReadAllLines(Path.Combine(folder, name))
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.map (fun line -> JsonDocument.Parse(line).RootElement)

let text (name: string) (line: JsonElement) = line.GetProperty(name).GetString()

/// Each reader's answers by id.
let readers = [ for name in [ "reader1.jsonl"; "reader2.jsonl" ] -> lines name |> List.map (fun line -> text "id" line, line) |> Map.ofList ]

let says (field: string) (answer: string) (id: string) = readers |> List.exists (fun reader -> text field reader[id] = answer)

let ties =
    [ for line in lines "key.jsonl" ->
          text "Id" line, text "Words" line, [ for arm in line.GetProperty("Arms").EnumerateArray() -> arm.GetString() ] ]

let could = readers.Head |> Map.keys |> Seq.filter (fun id -> not (id.Contains '.') && says "could" "YES" id) |> Set.ofSeq
let percent (part: int) (whole: int) = if whole = 0 then "none" else $"{part} of {whole} ({100.0 * float part / float whole:F0}%%)"

for arm in [ "question"; "code" ] do
    let mine = ties |> List.filter (fun (_, _, arms) -> List.contains arm arms)
    let fits = mine |> List.filter (fun (id, _, _) -> not (says "fits" "NO" id))
    let away = mine |> List.filter (fun (id, _, _) -> says "away" "YES" id)
    let given = mine |> List.map (fun (id, _, _) -> id.Split('.')[0]) |> Set.ofList
    printfn $"{arm}: {mine.Length} ties"
    printfn $"  1 fits (90%% or more): {percent fits.Length mine.Length}"
    printfn $"  2 gives away (5%% or less): {percent away.Length mine.Length}"
    printfn $"  3 has one where one could be (50%% or more): {percent (Set.intersect given could).Count could.Count}"

    for id, words, _ in mine do
        for number, reader in List.indexed readers do
            if text "fits" reader[id] = "NO" || text "away" reader[id] = "YES" then
                let why = text "why" reader[id]
                printfn $"    {id} {words}: reader {number + 1}: {why}"
