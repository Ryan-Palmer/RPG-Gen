// #490, step 1: the question alone on the 40 purchase lines of buys.json. Needs Gemma in eval mode and the GPU queue; `--check` needs none.
//   dotnet fsi spikes/ask-or-buy-490/step1.fsx <label | --check>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let lines =
    [ for entry in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "buys.json")))).RootElement.EnumerateArray() ->
          string (entry.GetProperty "id"), string (entry.GetProperty "line") ]

type Outcome = { Id: string; Line: string; Judged: bool; Odds: Map<string, float> option list }

let ask (engine: Shared.Engine) (id: string, line: string) =
    task {
        let! answers =
            Shared.askClosed engine "paycheck" QuestionPrompts.payRule AskOrBuy.words Shared.everyOrder (QuestionPrompts.payQuestion line) QuestionPrompts.payOrders CancellationToken.None

        let odds = List.map fst answers
        return { Id = id; Line = line; Judged = AskOrBuy.onlyAsks odds; Odds = odds }
    }

match Array.last fsi.CommandLineArgs with
| "--check" -> printfn "%d lines\n%s\n%s" lines.Length QuestionPrompts.payRule (QuestionPrompts.payQuestion (snd lines.Head) QuestionPrompts.payOrders.Head)
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-or-buy step 1" "buys" $"{lines.Length} lines" 1 label
            let! outcomes = SetRun.ask run (fun _ line -> ask run.Engine line) lines
            let refused = outcomes |> List.filter _.Judged
            let least outcome = outcome.Odds |> List.map (Option.bind (Map.tryFind "NOT") >> Option.defaultValue 0.0) |> List.min
            let blank = outcomes |> List.filter (_.Odds >> List.exists Option.isNone)
            for outcome in outcomes |> List.sortByDescending least |> List.truncate 5 do printfn "%s NOT %.3f in the lower order: %s" outcome.Id (least outcome) outcome.Line
            printfn "%s 1. purchases judged NOT: %d of %d (0 allowed); no odds on %d" (if refused.IsEmpty && blank.IsEmpty then "GO  " else "STOP") refused.Length outcomes.Length blank.Length
            return SetRun.finish run [ "refused", refused.Length ] "see the output"
        }

    exit (work.GetAwaiter().GetResult())
