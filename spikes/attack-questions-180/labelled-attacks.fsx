// #180: the attack actions of a saved labelled Interpreter run, per item and repeat: target, weapon, and the outcome
// (rolled, refused with its reason, or the act code kept instead). The gate's weapon and target read on the frozen
// sets (docs/design/attack-questions.md section 4). Reads outcomes.jsonl only; no model.
// Usage: dotnet fsi labelled-attacks.fsx <run folder> [...]
open System.IO
open System.Text.Json

let text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | _ -> ""

for run in fsi.CommandLineArgs |> Array.skip 1 do
    printfn "== %s" (Path.GetFileName(run.TrimEnd('/', '\\')))

    let lines =
        File.ReadAllLines(Path.Combine(run, "outcomes.jsonl"))
        |> Array.filter ((<>) "")
        |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)

    // Items labelled attack, or whose answer holds an attack (a refuse item answered as an attack, a check gone wrong).
    for line in lines do
        let item = line.GetProperty "Item"
        let label = text item "Label"

        let attacks =
            [ for action in line.GetProperty("Actions").EnumerateArray() do
                  let kind = action.GetProperty "Kind"

                  if kind.ValueKind = JsonValueKind.Object then
                      match kind.TryGetProperty "Attack", kind.TryGetProperty "Impossible" with
                      | (true, attack), _ ->
                          yield $"""{text action "Actor"} -> {text attack "target"} ({text attack "weapon"})"""
                      | _, (true, refused) when (text refused "reason").StartsWith "no attack is made: nobody here is its target" ->
                          yield $"""{text action "Actor"} -> NOBODY"""
                      | _ -> () ]

        let refusals =
            [ for roll in line.GetProperty("Rolls").EnumerateArray() do
                  match roll.TryGetProperty "Refused" with
                  | true, refused -> yield text refused "reason"
                  | _ -> () ]

        if label.StartsWith "attack" || label.Contains ":attack:" || not attacks.IsEmpty then
            printfn
                "  %-5s r%s %-28s %s | %s%s"
                (if line.GetProperty("Correct").GetBoolean() then "ok" else "MISS")
                (line.GetProperty("Repeat").GetRawText())
                label
                (text item "Input")
                (if attacks.IsEmpty then "(no attack)" else String.concat "; " attacks)
                (if refusals.IsEmpty then "" else " | refused: " + String.concat "; " refusals)
