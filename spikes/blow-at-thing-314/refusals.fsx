// #314: every act in the saved runs refused with "nobody here is its target": the player's words, the intent, and
// which run. Counts each stored action once (a story run's pages.jsonl, or a labelled run's outcomes.jsonl).
// No model. Usage: dotnet fsi refusals.fsx <runs folder>   (writes a tab-separated list to stdout)
open System.IO
open System.Text.Json

let mark = "no attack is made: nobody here is its target"
let runs = fsi.CommandLineArgs[1]

let property (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let text name element =
    property name element
    |> Option.filter (fun value -> value.ValueKind = JsonValueKind.String)
    |> Option.map (fun value -> value.GetString() |> string)
    |> Option.defaultValue ""

let refused (action: JsonElement) =
    property "Kind" action
    |> Option.bind (property "Impossible")
    |> Option.map (text "reason")
    |> Option.exists _.StartsWith(mark)

let actions (page: JsonElement) =
    [ for name in [ "Actions" ] do
          match property name page with
          | Some list when list.ValueKind = JsonValueKind.Array -> yield! list.EnumerateArray()
          | _ -> () ]

let files run =
    let outcomes = Path.Combine(run, "outcomes.jsonl")
    let pages = Path.Combine(run, "pages.jsonl")
    let stories = Path.Combine(run, "stories")

    if File.Exists outcomes then [ outcomes ]
    elif File.Exists pages then [ pages ]
    elif Directory.Exists stories then
        Directory.GetFiles(stories, "pages.jsonl", SearchOption.AllDirectories) |> Array.sort |> Array.toList
    else []

for run in Directory.GetDirectories runs |> Array.sort do
    for file in files run do
        for line in File.ReadLines file |> Seq.filter (fun line -> line.Contains mark) do
            use page = JsonDocument.Parse line
            let row = page.RootElement
            let root = property "Page" row |> Option.defaultValue row

            let input =
                match property "Item" root with
                | Some item -> text "Input" item
                | None -> text "Input" root

            for action in actions root |> List.filter refused do
                let source = text "Scenario" row
                let kind = if file.EndsWith "outcomes.jsonl" then "labelled" else "story"
                printfn "%s" (String.concat "\t" [ kind; Path.GetFileName run |> string; source; text "Intent" action; input.ReplaceLineEndings " "; text "Actor" action ])
