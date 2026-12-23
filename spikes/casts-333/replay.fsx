// #333: every line of the saved runs through the cast rule (`Spellcasting.castNamed`), and what it changes. No model.
// Reads .run/lines.jsonl: one JSON object a line, { input, acts, fx?, run } gathered from evals/runs. A story line has
// no fixture, so it is played on the exploit fixture with the same party.
//   dotnet fsi spikes/casts-333/replay.fsx
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let gate, market, hall = ExploitFixtures.world "ex-gate", ExploitFixtures.world "ex-market", ExploitFixtures.world "ex-hall"
let worldFor (input: string) =
    if input.Contains "Hilde" || input.Contains "Pip" then gate
    elif input.Contains "Ysolde" || input.Contains "Fenn" then market
    else hall
let text (row: JsonElement) (name: string) =
    match row.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
    | _ -> ""
let world (row: JsonElement) =
    let fixture = text row "fx"
    if fixture = "" then worldFor (text row "input")
    else
        try ExploitFixtures.world fixture
        with _ -> (try Fixtures.world fixture with _ -> worldFor (text row "input"))
let kind (action: PlannedAction) =
    match action.Kind with
    | Cast(spell, targets) -> $"""{Id.character action.Actor} CAST {Id.spell spell} [{targets |> List.map Id.character |> String.concat ","}]"""
    | Impossible reason -> $"{Id.character action.Actor} no: {reason}"
    | other -> $"{Id.character action.Actor} {(string other).Split([| ' '; '(' |]).[0]}"
let rows = File.ReadLines ".run/lines.jsonl" |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement) |> Seq.filter (fun row -> (text row "input").Contains "cast") |> Seq.toList
printfn "lines with 'cast' in them: %d" rows.Length
let results =
    rows |> List.choose (fun row ->
        try
            let actions = (match Json.deserialize<PlannedAction list> (row.GetProperty("acts").GetRawText()) with Ok actions -> actions | Error error -> failwith error)
            let input = text row "input"
            let after = Spellcasting.castNamed (world row) input actions
            Some(input, actions <> after, String.concat " + " (actions |> List.map kind), String.concat " + " (after |> List.map kind))
        with error -> printfn "skipped: %s" error.Message; None)
printfn "read: %d, changed: %d" results.Length (results |> List.filter (fun (_, changed, _, _) -> changed) |> List.length)
for (input, _, before, after), count in results |> List.filter (fun (_, changed, _, _) -> changed) |> List.countBy id |> List.sortByDescending snd do
    printfn "%d | %s\n      %s\n   => %s" count input before after
