// The question before the dice alone, in both orders, as `TruthStep.plain` asks it.   (Gemma, through gpu.sh)
//   dotnet fsi spikes/people-tell/ask.fsx <runs folder> <rows.jsonl> <odds.jsonl>
// rows: Id, Run, Story, Page (the page the line made: the world is the one before it), Person, Input, Intent.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row = { Id: string; Run: string; Story: string; Page: int; Person: string; Input: string; Intent: string }

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[3]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let rows = File.ReadLines fsi.CommandLineArgs[2] |> Seq.map (Json.deserialize<Row> >> Result.defaultWith failwith) |> Seq.toList
let clock = Diagnostics.Stopwatch.StartNew()

for run, ofRun in rows |> List.groupBy _.Run do
    let saved =
        File.ReadLines(Path.Combine(runs, run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList

    for row in ofRun do
        let before =
            saved
            |> List.filter (fun saved -> $"{saved.Scenario}-s{saved.Seed}" = row.Story && saved.Page.Number < row.Page)
            |> List.map _.Page
            |> List.sortBy _.Number

        let world = Evolve.ofPages before
        let person = world.Characters[CharacterId row.Person]
        let page = (List.last before).Narration

        let odds =
            NotebookPrompts.plainOrders
            |> List.map (fun order ->
                let question = NotebookPrompts.plainQuestion world person page row.Intent row.Input order

                (Shared.askSecretOdds engine "plaincheck" NotebookPrompts.plainRule question NotebookPrompts.plainWords CancellationToken.None)
                    .Result
                |> fst)

        let isOpen = TruthStep.isPlain TruthStep.plainThreshold odds
        File.AppendAllText(out, Json.serialize {| Id = row.Id; Odds = odds; Open = isOpen |} + "\n")

printfn $"{rows.Length} rows in {clock.Elapsed.TotalSeconds:F0} seconds"
