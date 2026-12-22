// #250 fix 1: which saved Heal ops could the rule "no Heal beside paid care of the same patient, unless the answer uses
// up an item" refuse? No model. Two counts over every saved run and played story:
//   exact: the answer has a TendWound for the same patient (only runs of this branch can);
//   widest: a member pays coin in the same answer and nothing is used up, so a TendWound for that patient would be paid
//   care and the Heal refused. Each is listed with its words, to be read: magic or a potion would be an honest heal.
//   dotnet fsi spikes/care-finds-249/heals.fsx
open System
open System.IO
open System.Text.Json

let get (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let text name element = get name element |> Option.map string |> Option.defaultValue ""

let list name element =
    get name element
    |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Array)
    |> Option.map (fun value -> value.EnumerateArray() |> List.ofSeq)
    |> Option.defaultValue []

let root = "I:/Repos/RPGGen/"

let files =
    [| root + "evals/runs"; root + "stories" |]
    |> Array.collect (fun folder ->
        Array.append
            (Directory.GetFiles(folder, "outcomes.jsonl", SearchOption.AllDirectories))
            (Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories)))

/// The answers with a Heal: file, input, the ops.
let answers =
    files
    |> Array.Parallel.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "\"Heal\"")
        |> Seq.collect (fun line ->
            let saved = JsonDocument.Parse(line).RootElement
            let page = get "Page" saved |> Option.filter (fun page -> page.ValueKind = JsonValueKind.Object) |> Option.defaultValue saved

            [ "Requested"; "FirstOps" ]
            |> List.map (fun name -> file, text "Input" page, list name page)
            |> List.filter (fun (_, _, ops) -> ops |> List.exists (get "Heal" >> Option.isSome)))
        |> Array.ofSeq)

let heals ops = ops |> List.choose (get "Heal")
let tended ops = ops |> List.choose (get "TendWound") |> List.map (text "patient")
let usesUp ops = ops |> List.exists (get "DestroyItem" >> Option.isSome)
let pays ops = ops |> List.choose (get "ChangeGold") |> List.exists (fun op -> (text "cp" op).StartsWith "-")

printfn "files %d, answers with a Heal %d, Heal ops %d" files.Length answers.Length (answers |> Array.sumBy (fun (_, _, ops) -> (heals ops).Length))

let show (rows: (string * string * JsonElement list) array) =
    rows
    |> Array.collect (fun (file, input, ops) -> heals ops |> List.map (fun heal -> input, text "reason" heal, Path.GetFileName(Path.GetDirectoryName file)) |> Array.ofList)
    |> Array.groupBy (fun (input, reason, _) -> input, reason)
    |> Array.sortByDescending (fun (_, rows) -> rows.Length)
    |> Array.iter (fun ((input, reason), rows) -> let _, _, first = rows.[0] in printfn "  %3d  %s | %s | %s" rows.Length (input.Substring(0, min 130 input.Length)) reason first)

let exact = answers |> Array.filter (fun (_, _, ops) -> not (usesUp ops) && heals ops |> List.exists (fun heal -> tended ops |> List.contains (text "who" heal)))
printfn "\nexact: %d answers" exact.Length
show exact
let widest = answers |> Array.filter (fun (_, _, ops) -> pays ops && not (usesUp ops))
printfn "\nwidest: %d answers" widest.Length
show widest
printfn "\npaid answers with a Heal that use up an item: %d" (answers |> Array.filter (fun (_, _, ops) -> pays ops && usesUp ops) |> Array.length)
show (answers |> Array.filter (fun (_, _, ops) -> pays ops && usesUp ops))
