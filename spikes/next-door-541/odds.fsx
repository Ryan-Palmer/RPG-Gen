// #541: the saved threat questions (#286) of the runs since 23 December: does the page name the foe, was the foe with the party, and the answer. No model.
//   dotnet fsi spikes/next-door-541/odds.fsx [<run to print in full>]
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

type Call = { File: string; Number: int; Stage: string; Page: string; Foe: string; Yes: float; No: float }

let odds (text: string) word = Regex.Match(text, word + @" ([\d.]+)") |> fun found -> if found.Success then float found.Groups[1].Value else 0.0

let calls =
    Directory.GetFiles("I:/Repos/RPGGen/evals/runs", "calls.jsonl", SearchOption.AllDirectories)
    |> Seq.filter (fun file -> file.Contains "2026122" && not (file.Contains "20261220" || file.Contains "20261221"))
    |> Seq.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "\"threatcheck\"")
        |> Seq.choose (fun line ->
            let call = (JsonDocument.Parse line).RootElement
            let text (name: string) = match call.TryGetProperty name with | true, value -> string value | _ -> ""
            let found = Regex.Match(text "Question", @"Page: ([\s\S]*?)\nCharacter: (.+?) \(")
            if found.Success then
                Some { File = file; Number = int (text "Number"); Stage = "threatcheck"; Page = found.Groups[1].Value; Foe = found.Groups[2].Value; Yes = odds (text "Odds") "YES"; No = odds (text "Odds") "NO" }
            else None))
    |> List.ofSeq
    |> List.groupBy (fun call -> call.Page, call.Foe)
    |> List.map (fun ((page, foe), group) -> page, foe, group |> List.map (fun call -> call.Yes / max 0.0001 (call.Yes + call.No)) |> List.truncate 2, group.Head)

let sure (values: float list) = values.Length >= 2 && List.forall (fun value -> value >= 0.8) values

for named, group in calls |> List.groupBy (fun (page, foe, _, _) -> PlayersView.named foe page) do
    let yes = group |> List.filter (fun (_, _, values, _) -> sure values) |> List.length
    printfn $"named on the page {named}: asked {group.Length}, sure yes {yes}"

for page, foe, values, call in calls do
    if fsi.CommandLineArgs.Length > 1 && call.File.Contains fsi.CommandLineArgs[1] then
        printfn $"{Path.GetFileName(Path.GetDirectoryName call.File)} p{call.Number} {foe} named {PlayersView.named foe page} {values}"
