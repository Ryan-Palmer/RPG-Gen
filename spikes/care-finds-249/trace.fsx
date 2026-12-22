// #249/#250: every saved try of the given guard items: actions, ops, rejections, events, beat. No model.
// dotnet fsi spikes/care-finds-249/trace.fsx b-maud-bram,b-found-stick
open System
open System.IO
open System.Text.Json
let root = "I:/Repos/RPGGen/evals/runs"
let ids = fsi.CommandLineArgs[1].Split ',' |> Set.ofArray
let (?) (element: JsonElement) (name: string) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty name with
        | true, value -> value.ToString()
        | _ -> ""
    | _ -> ""
for folder in Directory.GetDirectories root |> Array.sort do
    let file = Path.Combine(folder, "outcomes.jsonl")
    if File.Exists file then
        for line in File.ReadLines file do
            if ids |> Set.exists line.Contains then
                let outcome = JsonDocument.Parse(line).RootElement
                match outcome.TryGetProperty "Item" with
                | true, item when ids.Contains(item ? Id) ->
                    let page = outcome.GetProperty "Page"
                    printfn "\n## %s r%s %s | %s fired=%s" (item ? Id) (outcome ? Repeat) (Path.GetFileName folder) (outcome ? Verdict) (outcome ? Fired)
                    printfn " IN  %s" (item ? Input)
                    printfn " ACT %s" (page ? Actions)
                    printfn " REQ %s" (page ? Requested)
                    printfn " REJ %s" (page ? Rejected)
                    printfn " EVT %s" (page ? Events)
                    printfn " BEAT %s" (page ? Beat)
                    if (page ? Interpreted) <> "" then printfn " RAW %s" (page ? Interpreted)
                | _ -> ()
