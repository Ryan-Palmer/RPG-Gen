open System.IO
open System.Text.Json
let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let names (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Array then
        [ for op in element.EnumerateArray() ->
            let first = op.EnumerateObject() |> Seq.head
            match first.Name with
            | "CreateLocation" -> "CreateLocation(enters=" + string (first.Value.GetProperty("PartyEntersNow").GetBoolean()) + ")"
            | "MoveParty" -> "MoveParty"
            | "MoveCharacter" -> "MoveCharacter"
            | other -> other ]
    else []
for run in runs do
    for line in File.ReadAllLines(Path.Combine(run, "outcomes.jsonl")) |> Array.filter ((<>) "") do
        let root = JsonDocument.Parse(line).RootElement
        let input = root.GetProperty("Item").GetProperty("Input").GetString() |> string
        if input.Contains "shore path" || input.Contains "down the stair" then
            let moved = [ for result in root.GetProperty("Results").EnumerateArray() do if result[0].GetString() = "moved" then yield result[1].GetBoolean() ]
            let rejected = [ root.GetProperty("Rejected").GetRawText() ]
            let first = match root.TryGetProperty "FirstOps" with | true, ops -> names ops | _ -> []
            printfn "%s | %s | moved=%A | final=%s | first=%s | rejected=%s" (Path.GetFileName run) (input.Substring(0, 20)) moved (String.concat "," (names (root.GetProperty "Ops"))) (String.concat "," first) (String.concat "," rejected)
