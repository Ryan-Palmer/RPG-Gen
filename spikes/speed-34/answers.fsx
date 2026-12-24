/// What the model writes in each structured answer (#34): the tokens by field, and the tokens its line breaks and indents
/// cost. From LM Studio's server log, offline; prints counts only.
/// dotnet fsi spikes/speed-34/answers.fsx <from hh:mm:ss> <to hh:mm:ss> <server log>...
open System
open System.IO
open System.Text.Json

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let from, until, logs = arguments[0], arguments[1], arguments[2..]

let answers =
    logs
    |> Seq.collect File.ReadLines
    |> Seq.fold
        (fun (found, at, content: string option) (line: string) ->
            if line.Contains "Running chat completion on" then found, line.Substring(12, 8), None
            else
                let text = line.Trim()
                if text.StartsWith "\"content\": \"" then
                    found, at, Some(JsonSerializer.Deserialize<string>(text.Substring(11).TrimEnd(',')))
                elif text.StartsWith "\"completion_tokens\":" && content.IsSome then
                    (at, content.Value, Int32.Parse(text.Substring(20).Trim().TrimEnd(','))) :: found, at, None
                else found, at, content)
        ([], "", None)
    |> fun (found, _, _) -> found |> List.filter (fun (at, content, _) -> at >= from && at <= until && content.StartsWith "{")

/// tokens = first x + second x', least squares through the origin.
let fit2 (rows: (float * float * float) list) =
    let sum f = rows |> List.sumBy f
    let aa, ab, bb = sum (fun (a, _, _) -> a * a), sum (fun (a, b, _) -> a * b), sum (fun (_, b, _) -> b * b)
    let at, bt = sum (fun (a, _, t) -> a * t), sum (fun (_, b, t) -> b * t)
    let det = aa * bb - ab * ab
    (at * bb - bt * ab) / det, (aa * bt - ab * at) / det

for first, group in answers |> List.groupBy (fun (_, content, _) -> content.Split('"')[1]) |> List.filter (fun (_, group) -> group.Length >= 8) |> List.sortByDescending (snd >> List.length) do
    let parsed =
        group
        |> List.choose (fun (_, content, tokens) ->
            try
                use document = JsonDocument.Parse content
                let compact (element: JsonElement) = JsonSerializer.Serialize(element, JsonSerializerOptions(Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)).Length
                let fields = [ for field in document.RootElement.EnumerateObject() -> field.Name, field.Name.Length + 4 + compact field.Value ]
                Some(fields, content.Split('\n').Length - 1, content.Length, tokens)
            with _ -> None)
    let count = float parsed.Length
    let chars (fields, _, _, _) = fields |> List.sumBy snd |> float
    let perChar, perLine = fit2 (parsed |> List.map (fun (fields, lines, _, tokens) -> chars (fields, 0, 0, 0), float lines, float tokens))
    let mean f = parsed |> List.averageBy f
    printfn "\n%s: %d answers, %.0f tokens, %.0f lines, %.0f compact characters; fit %.3f tokens a character + %.2f a line -> about %.0f tokens of layout"
        first parsed.Length (mean (fun (_, _, _, tokens) -> float tokens)) (mean (fun (_, lines, _, _) -> float lines)) (mean chars) perChar perLine (perLine * mean (fun (_, lines, _, _) -> float lines))
    for name in parsed |> List.collect (fun (fields, _, _, _) -> List.map fst fields) |> List.distinct do
        let size = parsed |> List.sumBy (fun (fields, _, _, _) -> fields |> List.filter (fun (field, _) -> field = name) |> List.sumBy (snd >> float))
        printfn "   %s: %.0f characters, about %.0f tokens" name (size / count) (size / count * perChar)
