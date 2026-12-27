// #529: the lines that the rule reaches, put to the strike question (#509) with the arguments of `SideQuestions.askStrike`.
// Gemma, through gpu.sh: dotnet fsi spikes/striker-529/ready.fsx <key.json> <tries>. Prints ids and odds, never a line.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let lines =
    use doc = JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])

    [ for entry in doc.RootElement.EnumerateArray() do
          if entry.GetProperty("Due").GetBoolean() then
              entry.GetProperty("N").GetInt32(), entry.GetProperty("Hero").GetString(), entry.GetProperty("Input").GetString() ]

let mode = (ModelGuard.detect "before the run").Result
let http = new HttpClient()
let engine = Shared.create http Llm.defaults
let clock = System.Diagnostics.Stopwatch.StartNew()

for attempt in 1 .. int fsi.CommandLineArgs[2] do
    for number, hero, input in lines do
        let answers =
            (Shared.askClosed
                engine
                "strikecheck"
                QuestionPrompts.strikeRule
                AttackChoice.strikeWords
                AttackChoice.noBlow
                (QuestionPrompts.strikeQuestion input hero)
                QuestionPrompts.strikeOrders
                CancellationToken.None)
                .Result

        let odds = answers |> List.map fst
        let shares = odds |> List.map (Option.bind (Map.tryFind AttackChoice.NoStrike) >> Option.map (sprintf "%.3f") >> Option.defaultValue "?") |> String.concat ", "
        printfn "try %d line %d %s: %s (NOT %s)" attempt number hero (if AttackChoice.noBlow odds then "no blow" else "STRIKE") shares

printfn "%.1f s" clock.Elapsed.TotalSeconds
(ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)").Wait()
