// #403: the sample's acts that played with no roll: who stopped the roll (the Interpreter, code or the roll question), and what
// the readers said. No model.
//   dotnet fsi spikes/needless-403/missed.fsx <runs folder> <out folder of draw.fsx>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows (path: string) = File.ReadAllLines(Path.Combine(folder, path)) |> Array.map _.Trim().Split('\t') |> List.ofArray
let needs reader =
    [ for part in 1..3 do
          for row in rows $"readers/{reader}{part}.tsv" -> int row[0], (row[1] = "y" && row[2] = "y") ] |> Map.ofList
let first, second = needs "A", needs "B"
let intents = File.ReadAllText(Path.Combine(folder, "read.txt")).Split("## ") |> Array.filter ((<>) "")

let results =
    [ for row in rows "key.tsv" do
          if row[5] = "unrolled" then
              let read = match Images.readSet (Path.Combine(runs, row[1], "pages.jsonl")) with | Ok read -> read | Error error -> failwith $"{error}"
              let _, _, pages = read |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = row[2])
              let page = pages |> List.find (fun page -> page.Number = int row[3])
              let number = int row[0]
              let text = intents[number - 1]
              let act = text.Substring(text.IndexOf "ACT:" + 4).Trim()
              let reason = page.Actions |> List.pick (fun action -> match action.Kind with | NoRoll reason when Id.character action.Actor = row[4] && action.Intent.Trim() = act -> Some reason | _ -> None)
              let source = if reason.StartsWith "ordinary, no roll" then "roll question" elif reason.StartsWith "very easy" then "very easy" else "Interpreter"
              let verdict = match first[number], second[number] with | false, false -> "needless" | true, true -> "needed" | _ -> "split"
              source, verdict, number, act, reason ]

for key, lines in results |> List.countBy (fun (source, verdict, _, _, _) -> source, verdict) |> List.sort do printfn "%A %d" key lines
for source, verdict, number, act, reason in results do if verdict = "needed" then printfn "%d %s: %s | %s" number source act reason
