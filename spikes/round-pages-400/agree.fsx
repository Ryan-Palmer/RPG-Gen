// #400: Core's check (`Losses.tells`) against a reader's answers on a sample that told.fsx wrote (no model). Usage:
//   dotnet fsi spikes/round-pages-400/agree.fsx <sample file> <reader.tsv: number, Y or N, note>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let answers = File.ReadAllLines args[1] |> Array.map _.Split('\t') |> Array.map (fun cells -> cells[0], cells[1].StartsWith "Y") |> Map.ofArray

let items =
    Regex.Matches(File.ReadAllText args[0], @"### (\d+)\r?\nWHAT HAPPENED: (.+) \((hero|foe)\) (\w+)\r?\nPAGE: ([\s\S]*?)(?=\r?\n### |\z)")
    |> Seq.map (fun found -> found.Groups |> Seq.map _.Value |> Seq.toArray)
    |> Seq.toList

let heroes = items |> List.filter (fun item -> item[3] = "hero") |> List.map (Array.item 2) |> List.distinct
let lossOf word = match word with "fell" -> Losses.Fell | "died" -> Losses.Died | "yielded" -> Losses.Yielded | _ -> Losses.Fled

for item in items do
    let told = Losses.tells item[5] (heroes |> List.filter ((<>) item[2])) item[2] (item[3] = "foe") (lossOf item[4])
    if told <> answers[item[1]] then printfn "%s %s %s: reader %b, check %b\n   %s" item[1] item[2] item[4] answers[item[1]] told (if told then "" else item[5].Substring(max 0 (item[5].Length - 500)))

printfn "%d items" items.Length
