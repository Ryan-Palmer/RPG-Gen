// #314: the acts refusals.fsx lists, put to the blow question as play asks it (both orders), each distinct act once and
// counted as often as it was refused. Says what the change does to each class of tally.fsx: played, or still refused.
// Needs LM Studio with Gemma in eval mode; about two short calls for each distinct act.
// Usage: dotnet fsi replay.fsx <refusals.tsv> <out.tsv>
#r "../../.run/eval-new-314/RPGGen.Core.dll"
#r "../../.run/eval-new-314/RPGGen.Engine.dll"
#r "../../.run/eval-new-314/RPGGen.Eval.dll"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let mode = (ModelGuard.detect "before the replay").Result
printfn "mode %s" (ModelGuard.modeName mode)
if ModelGuard.modeName mode <> "eval" then failwith "not in eval mode"

let engine = Shared.create (new HttpClient()) Llm.defaults
let title (id: string) = string (System.Char.ToUpperInvariant id[0]) + id.Substring 1

/// `settleBlow`'s rule for a refused act.
let verdict (odds: Map<string, float> option list) =
    if (Odds.sharesInEveryOrder AttackChoice.blowWords odds).IsNone then "no odds"
    elif Odds.allAtLeast AttackChoice.blowThreshold AttackChoice.blowWords AttackChoice.AtSomeone odds then "refused"
    elif Odds.allAtLeast AttackChoice.blowThreshold AttackChoice.blowWords AttackChoice.AtThing odds then "played: a thing"
    else "played: in doubt"

let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map _.Split('\t')
    |> Array.countBy (fun row -> row[0], row[3], row[4], row[5])

let answered =
    [| for (kind, intent, input, actor), times in rows do
           let odds =
               QuestionPrompts.blowOrders
               |> List.map (fun order ->
                   let question = QuestionPrompts.blowQuestion input (title actor) intent order
                   let odds, _ = (Shared.askOdds engine "blowcheck" QuestionPrompts.blowRule question order CancellationToken.None).Result
                   odds)

           kind, intent, input, actor, times, verdict odds |]

File.WriteAllLines(
    fsi.CommandLineArgs[2],
    answered
    |> Array.collect (fun (kind, intent, input, actor, times, verdict) ->
        Array.replicate times (String.concat "\t" [ kind; ""; verdict; intent; input; actor ]))
)

printfn "%d distinct acts, %d in all: %A" answered.Length (answered |> Array.sumBy (fun (_, _, _, _, times, _) -> times))
    (answered |> Array.groupBy (fun (_, _, _, _, _, verdict) -> verdict) |> Array.map (fun (verdict, group) -> verdict, group |> Array.sumBy (fun (_, _, _, _, times, _) -> times)))
