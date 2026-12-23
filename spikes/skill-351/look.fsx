// #351: every check the Interpreter wrote (its raw answer), each distinct intent and reason once, from all saved pages.
// No model. Usage: dotnet fsi spikes/skill-351/look.fsx <runs folder> <out.tsv>
open System.IO
open System.Text.Json

let get (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    else
        None

let words name element = get name element |> Option.map string |> Option.defaultValue "" |> _.Replace('\t', ' ').Replace('\n', ' ')

let rows =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          for file in Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories) do
              for line in File.ReadLines file |> Seq.filter _.Contains("\"Interpreted\"") do
                  use document = JsonDocument.Parse line
                  let root = document.RootElement
                  let page = get "Page" root |> Option.defaultValue root

                  match page |> get "Interpreted" |> Option.bind (get "Answer") with
                  | Some answer when answer.ValueKind = JsonValueKind.Array ->
                      for action in answer.EnumerateArray() do
                          match get "Kind" action |> Option.bind (get "Check") with
                          | Some check ->
                              let kind = (get "check" check).Value.EnumerateObject() |> Seq.head
                              let of' = if kind.Value.ValueKind = JsonValueKind.Object then (kind.Value.EnumerateObject() |> Seq.head).Value.ToString() else kind.Value.ToString()
                              let story = words "Scenario" root + "/" + words "Seed" root
                              let where = String.concat "\t" [ Path.GetFileName run |> string; story; words "Number" page ]
                              let fight = if (get "Round" page).IsSome then "fight" else "story"
                              kind.Name, of', words "difficulty" check, fight, words "Intent" action, words "reason" check, where, words "Actor" action, words "Input" page
                          | None -> ()
                  | _ -> () ]
    |> List.distinctBy (fun (_, _, _, _, intent, reason, _, _, _) -> intent, reason)

File.WriteAllLines(
    fsi.CommandLineArgs[2],
    rows |> List.map (fun (kind, of', difficulty, fight, intent, reason, where, actor, input) -> String.concat "\t" [ kind; of'; difficulty; fight; intent; reason; where; actor; input ])
)

for key, count in rows |> List.countBy (fun (kind, of', _, fight, _, _, _, _, _) -> fight, kind, of') |> List.sort do
    printfn "%A %d" key count
