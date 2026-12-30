// The parting question (#604), asked of a set as play asks it. Marks: docs/design/companions-read.md. The blind set is run once.
//   dotnet fsi spikes/parting-604/ask.fsx check <set.json>              no model: counts only, never a line
//   dotnet fsi spikes/parting-604/ask.fsx ask <set.json> <out.jsonl>    Gemma, through gpu.sh
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line = { Id: string; Kind: string; Name: string; IsAnimal: bool; Party: string list; Input: string }

let lines =
    Json.deserialize<Line list> (File.ReadAllText fsi.CommandLineArgs[2])
    |> Result.defaultWith (fun error -> failwith $"{error}")

for kind, group in lines |> List.groupBy _.Kind do
    printfn $"{kind}: {group.Length}, animals {group |> List.filter _.IsAnimal |> List.length}"

if fsi.CommandLineArgs[1] = "ask" then
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    let answers =
        [ for line in lines do
              let odds =
                  Shared.askClosed engine "sendcheck" CompanionPrompts.foodRule CompanionCheck.yesNo Shared.everyOrder
                      (CompanionPrompts.sent line.Party line.Name line.Input) QuestionPrompts.yesNoOrders CancellationToken.None
                  |> _.Result
                  |> List.map fst

              let sent = CompanionCheck.isYes odds
              File.AppendAllText(fsi.CommandLineArgs[3], Json.serialize {| Id = line.Id; Kind = line.Kind; Sent = sent; Odds = odds |} + "\n")
              line, sent ]

    for kind, group in answers |> List.groupBy (fst >> _.Kind) do
        let sent = group |> List.filter snd |> List.map (fun (line, _) -> line.Id)
        printfn $"""{kind}: sent away {sent.Length} of {group.Length}: {String.concat " " sent}"""
