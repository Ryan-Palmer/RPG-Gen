// #367: which creatures the storyteller made in saved stories, and the stat block each one got (offline, no model).
// Usage: dotnet fsi spikes/stat-blocks-367/wanted.fsx <runs folder> [--names <word>]
// A person made on the opening page is the scenario's own and is left out; one made twice with one look counts once.
// Prints counts and kinds. --names lists the names behind one word (for reading by hand; never commit them).
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

type Made =
    { Name: string
      Look: string
      Block: string
      Attitude: string }

let args = fsi.CommandLineArgs |> Array.toList |> List.tail

let text (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
    | _ -> ""

let rec found (element: JsonElement) : JsonElement list =
    match element.ValueKind with
    | JsonValueKind.Object ->
        [ for property in element.EnumerateObject() do
              if property.Name = "CharacterCreated" then property.Value
              yield! found property.Value ]
    | JsonValueKind.Array -> [ for item in element.EnumerateArray() do yield! found item ]
    | _ -> []

let ofLine (line: string) =
    try
        use document = JsonDocument.Parse line
        let root = document.RootElement
        let page = match root.TryGetProperty "Page" with | true, page when page.ValueKind = JsonValueKind.Object -> page | _ -> root
        let opening = match page.TryGetProperty "Number" with | true, number -> number.GetInt32() = 0 | _ -> false

        if opening then
            []
        else
            found page
            |> List.filter (fun made -> text "Kind" made = "NonPlayer")
            |> List.map (fun made ->
                { Name = text "Name" made
                  Look = text "Concept" made + " | " + text "Visual" made
                  Block = (match text "StatBlock" made with "" -> "(none)" | key -> key)
                  Attitude = text "Attitude" made })
    with _ ->
        []

let made =
    Directory.EnumerateFiles(args.Head, "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.toArray
    |> Array.Parallel.collect (File.ReadLines >> Seq.collect ofLine >> Seq.toArray)
    |> Array.distinct
    |> Array.toList

let isSaid (word: string) (made: Made) =
    Regex.IsMatch(made.Name + " | " + made.Look, $@"\b({word})s?\b", RegexOptions.IgnoreCase)

match args.Tail with
| [ "--names"; word ] -> made |> List.filter (isSaid word) |> List.iter (fun one -> printfn $"{one.Block, -15} {one.Attitude, -11} {one.Name} | {one.Look}")
| [ "--block"; key ] -> made |> List.filter (fun one -> one.Block = key) |> List.iter (fun one -> printfn $"{one.Attitude, -11} {one.Name} | {one.Look}")
| _ ->
    printfn $"{made.Length} people and creatures made, each once"
    let table title key =
        printfn $"-- {title}"
        for name, count in made |> List.countBy key |> List.sortByDescending snd do printfn $"{count, 6}  {name}"
    table "by block" _.Block
    table "Hostile, by block" (fun one -> if one.Attitude = "Hostile" then one.Block else "(not hostile)")
    let kinds = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "kinds.txt")) |> Array.filter (fun line -> line <> "")
    printfn "-- by kind: named in the name | named in name or look, and the blocks those got"
    for kind in kinds do
        let inName = made |> List.filter (fun one -> isSaid kind { one with Look = "" })
        let all = made |> List.filter (isSaid kind)
        if not all.IsEmpty then
            let blocks = inName |> List.countBy _.Block |> List.sortByDescending snd |> List.truncate 5 |> List.map (fun (key, count) -> $"{key} {count}") |> String.concat ", "
            printfn $"{inName.Length, 6} {all.Length, 6}  {kind, -40} {blocks}"
