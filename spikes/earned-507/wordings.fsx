// Result (25 Dec): missed the bar, so `asksOpenlyQuestion` is no longer in the code (it is in commit 6297fc63) and this does not run on a later build.
// Step A (#507): the open question alone on the tuning lines, beside the first question's saved answers.
//   dotnet fsi spikes/earned-507/wordings.fsx <tuning.jsonl> <folder with tune-out.jsonl>     (Gemma, through gpu.sh)
// Two wordings of the first question that let it take open lines too were tried before (25 Dec): saved asking lines 9 of 21,
// another truth 11 and 12 of 66, so both were dropped.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: string; Kind: string; Asks: bool; Truth: string; People: string list; Page: string; Input: string }
type Answer = { Id: string; Yes: bool }

let folder = fsi.CommandLineArgs[2]
let read<'row> file = File.ReadAllLines file |> Array.toList |> List.map (Json.deserialize<'row> >> Result.defaultWith failwith)
let first = read<Answer> (Path.Combine(folder, "tune-out.jsonl")) |> List.map (fun answer -> answer.Id, answer.Yes) |> Map.ofList
let plotter = PlotStep.plotter (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let answered =
    [ for item in read<Item> fsi.CommandLineArgs[1] do
          let odds =
              (plotter.Odds
                  "askedforcheck"
                  NotebookPrompts.asksOpenlyRule
                  (NotebookPrompts.asksOpenlyQuestion item.People item.Page item.Input)
                  CancellationToken.None)
                  .Result

          let least = odds |> List.map (Option.map (fun shares -> shares["YES"]) >> Option.defaultValue 0.0) |> List.min
          item, Notebook.yes odds, least ]

for kind, rows in answered |> List.groupBy (fun (item, _, _) -> item.Kind, item.Asks) do
    let count test = rows |> List.filter test |> List.length
    printfn $"%A{kind}: open {count (fun (_, isOpen, _) -> isOpen)}, either {count (fun (item, isOpen, _) -> isOpen || first[item.Id])} of {rows.Length}"

for item, isOpen, least in answered do
    if isOpen || (item.Kind = "real" && not first[item.Id]) then
        printfn $"  {item.Id} open={isOpen} asks={item.Asks} least={least:F2} | {item.Input}"
