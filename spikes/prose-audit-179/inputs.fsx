open System.IO
open System.Text.Json
let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
for run in runs do
    for line in File.ReadAllLines(Path.Combine(run, "pages.jsonl")) |> Array.filter ((<>) "") do
        let page = JsonDocument.Parse(line).RootElement.GetProperty "Page"
        let input = page.GetProperty("Input").GetString() |> string
        if input.Contains "gull" || input.Contains "shoots at shadows" then
            let kinds =
                [ for action in page.GetProperty("Actions").EnumerateArray() ->
                    let kind = action.GetProperty "Kind"
                    if kind.ValueKind = JsonValueKind.String then kind.GetString() |> string
                    else
                        let first = kind.EnumerateObject() |> Seq.head
                        match first.Name with
                        | "Attack" -> $"Attack {first.Value.GetRawText()}"
                        | other -> other ]
            printfn "%s | %s | %s" (Path.GetFileName run) input (String.concat "; " kinds)
