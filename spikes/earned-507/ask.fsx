// Step A (#507): is an earned truth asked for? The real question, in both orders, on written and saved lines.
//   dotnet fsi spikes/earned-507/ask.fsx <items.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Id: string
      /// ask, other (put to the same person) or none (put to nobody).
      Kind: string
      Asks: bool
      Truth: string
      People: string list
      Page: string
      Input: string }

let items =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Item> line with
        | Ok item -> item
        | Error problem -> failwith problem)

let plotter = PlotStep.plotter (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let answered =
    [ for item in items do
          let clock = Diagnostics.Stopwatch.StartNew()

          let odds =
              (plotter.Odds
                  "askedforcheck"
                  NotebookPrompts.askedForRule
                  (NotebookPrompts.askedForQuestion item.Truth item.People item.Page item.Input)
                  CancellationToken.None)
                  .Result

          let least = odds |> List.map (Option.map (fun shares -> shares["YES"]) >> Option.defaultValue 0.0) |> List.min

          let row =
              {| Id = item.Id; Kind = item.Kind; Asks = item.Asks; Yes = Notebook.yes odds; Least = least; Seconds = clock.Elapsed.TotalSeconds; Input = item.Input; Truth = item.Truth |}

          File.AppendAllText(fsi.CommandLineArgs[2], Json.serialize row + "\n")
          row ]

for kind, rows in answered |> List.groupBy (fun row -> row.Kind, row.Asks) do
    printfn $"%A{kind}: YES {rows |> List.filter _.Yes |> List.length} of {rows.Length}"

for row in answered do
    if row.Yes <> row.Asks then
        printfn $"{row.Id} {row.Kind} asks={row.Asks} least={row.Least:F2} | {row.Truth} | {row.Input}"

printfn $"median {answered |> List.map _.Seconds |> List.sort |> List.item (answered.Length / 2):F2} s"
