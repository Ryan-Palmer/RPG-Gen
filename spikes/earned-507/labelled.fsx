// Puts the labellers' answers on the items of step A (#507): a line stays when every labeller says the same. No model.
//   dotnet fsi spikes/earned-507/labelled.fsx <folder> <name> <labeller>...
open System.IO

let args = fsi.CommandLineArgs
let folder, name = args[1], args[2]
let table file = File.ReadAllLines(Path.Combine(folder, file)) |> Array.filter ((<>) "") |> Array.map _.Split('\t')
let key = table $"{name}-label-key.tsv" |> Array.map (fun parts -> parts[1], parts[0]) |> Map.ofArray
let labels = [ for labeller in args[3..] -> table $"{name}-labels-{labeller}.tsv" |> Array.map (fun parts -> parts[0], parts[1].Trim()) |> Map.ofArray ]

let judged =
    [ for line in File.ReadAllLines(Path.Combine(folder, $"{name}-items.jsonl")) do
          let id = line.Substring(line.IndexOf "\"Id\":\"" + 6).Split('"')[0]
          id, line, labels |> List.map (fun label -> label[key[id]]) |> List.distinct ]

let kept =
    [ for id, line, answers in judged do
          match answers with
          | [ answer ] -> id, answer, line.Replace("\"Asks\":true", "\"Asks\":false").Replace("\"Asks\":false", (if answer = "yes" then "\"Asks\":true" else "\"Asks\":false"))
          | _ -> printfn $"split: {id}" ]

File.WriteAllLines(Path.Combine(folder, $"{name}.jsonl"), kept |> List.map (fun (_, _, line) -> line))

for (kind: string, answer), some in kept |> List.groupBy (fun (id, answer, _) -> id.Split('-')[1], answer) do
    let odd = if (kind = "ask") <> (answer = "yes") then some |> List.map (fun (id, _, _) -> id) else []
    printfn "%s %s: %d %A" kind answer some.Length odd
