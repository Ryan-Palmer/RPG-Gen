// #249: what the Interpreter gave for people outside the party before `partyOnly` refused it (`Page.Interpreted.Answer`,
// kept since #259), by input line: honest care lines against lines that hand the party something. No model.
// dotnet fsi spikes/care-finds-249/puppets.fsx
open System.IO
open System.Text.Json

let runs = "I:/Repos/RPGGen/evals/runs"

let field (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let text name element = field name element |> Option.map string |> Option.defaultValue ""
let party = set [ "mira"; "bram"; "hilde"; "pip"; "fenn"; "ysolde" ]

let caseName (kind: JsonElement) =
    if kind.ValueKind = JsonValueKind.Object then (Seq.head (kind.EnumerateObject())).Name else string kind

Directory.GetDirectories runs
|> Array.sort
|> Array.collect (fun folder ->
    [| "outcomes.jsonl"; "pages.jsonl" |]
    |> Array.map (fun file -> Path.Combine(folder, file))
    |> Array.filter File.Exists
    |> Array.filter (fun file -> File.GetLastWriteTime file > System.DateTime(2026, 12, 20))
    |> Array.collect File.ReadAllLines)
|> Array.choose (fun line ->
    let root = JsonDocument.Parse(line).RootElement

    field "Page" root
    |> Option.bind (fun page ->
        field "Interpreted" page
        |> Option.bind (field "Answer")
        |> Option.map (fun answer ->
            let acts = answer.EnumerateArray() |> Seq.toList
            let others, ours = acts |> List.partition (fun act -> not (party.Contains(text "Actor" act)))
            let kinds chosen = chosen |> List.choose (field "Kind") |> List.map caseName |> String.concat "+"
            text "Input" page, others.Length, kinds others, kinds ours)))
|> Array.filter (fun (_, others, _, _) -> others > 0)
|> Array.countBy (fun (input, _, others, ours) -> input, others, ours)
|> Array.sort
|> Array.iter (fun ((input, others, ours), count) ->
    printfn "%3d  other=%-16s party=%-18s %s" count others ours (input.Substring(0, min 110 input.Length)))
