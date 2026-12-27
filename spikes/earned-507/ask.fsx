// Step A (#507): is an earned truth asked for? The real question, in both orders, on written and saved lines.
//   dotnet fsi spikes/earned-507/ask.fsx <tuning.jsonl> <out folder> [<blind.jsonl>]     (Gemma, through gpu.sh)
// The blind set is asked, once, only when the tuning set meets the bar below, fixed before the run.
//   dotnet fsi spikes/earned-507/ask.fsx <blind.jsonl> <out folder> blind     the blind set alone: the tuning set missed the
// bar on vague asks only, and the coordinator said to go on with the first question alone (25 Dec).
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
      /// ask, other (put to the same person), none (put to nobody), real, look or swap (tune2.fsx).
      Kind: string
      Asks: bool
      Truth: string
      People: string list
      Page: string
      Input: string }

let itemsOf (file: string) =
    File.ReadAllLines file
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Item> line with
        | Ok item -> item
        | Error problem -> failwith problem)

let plotter = PlotStep.plotter (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let run (name: string) (file: string) =
    let answered =
      [ for item in itemsOf file do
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

            File.AppendAllText(Path.Combine(fsi.CommandLineArgs[2], $"{name}-out.jsonl"), Json.serialize row + "\n")
            row ]

    for kind, rows in answered |> List.groupBy (fun row -> row.Kind, row.Asks) do
        printfn $"{name} %A{kind}: YES {rows |> List.filter _.Yes |> List.length} of {rows.Length}"

    for row in answered do
        if row.Yes <> row.Asks then
            printfn $"{row.Id} {row.Kind} asks={row.Asks} least={row.Least:F2} | {row.Truth} | {row.Input}"

    printfn $"{name}: median {answered |> List.map _.Seconds |> List.sort |> List.item (answered.Length / 2):F2} s"

    /// The share of YES among the lines of these kinds with this label.
    fun kinds asks ->
        let some = answered |> List.filter (fun row -> List.contains row.Kind kinds && row.Asks = asks)
        float (some |> List.filter _.Yes |> List.length) / float (max 1 some.Length)

if Array.last fsi.CommandLineArgs = "blind" then
    run "blind" fsi.CommandLineArgs[1] |> ignore
    exit 0

let share = run "tune" fsi.CommandLineArgs[1]
let isReady = share [ "ask" ] true >= 0.85 && share [ "real" ] true >= 0.5 && share [ "other"; "none"; "look" ] false <= 0.05 && share [ "swap" ] false <= 0.15
printfn $"the tuning set meets the bar: {isReady}"

if isReady && fsi.CommandLineArgs.Length > 3 then
    run "blind" fsi.CommandLineArgs[3] |> ignore
