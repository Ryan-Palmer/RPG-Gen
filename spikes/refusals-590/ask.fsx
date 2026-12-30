// #590: the no-magic question of the player's own line, as play asks it after a refusal. Marks: docs/design/no-magic-question.md
// section 6. The blind set is spent, and mark 1 failed:
// the mend is out, so this runs only at 90450b9f8.
//   dotnet fsi spikes/refusals-590/ask.fsx <set.jsonl> <out.jsonl>   Gemma, through gpu.sh
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line = { Id: string; Kind: string; Input: string }

let lines =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.filter ((<>) "")
    |> Array.map (Json.deserialize<Line> >> Result.defaultWith (fun error -> failwith $"{error}"))
    |> List.ofArray

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let rule = QuestionPrompts.noMagicRule Samples.compass.Bible.Magic

let answers =
    [ for line in lines do
          let odds =
              (SideQuestions.noMagicOdds engine Mundane.needsNone rule (QuestionPrompts.noMagicQuestion line.Input) CancellationToken.None).Result
              |> List.map fst

          let isFreed = Mundane.needsNone odds
          File.AppendAllText(fsi.CommandLineArgs[2], Json.serialize {| Id = line.Id; Kind = line.Kind; Odds = odds; Freed = isFreed |} + "\n")
          line, isFreed ]

for kind, group in answers |> List.groupBy (fun (line, _) -> line.Kind) do
    let freed, kept = group |> List.partition snd
    let ids found = found |> List.map (fun (line: Line, _) -> line.Id) |> String.concat " "
    printfn $"{kind}: let go {freed.Length} of {group.Length}\n  let go: {ids freed}\n  refused: {ids kept}"
