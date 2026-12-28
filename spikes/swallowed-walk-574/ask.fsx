// #574: the walk question on the frozen lines, asked as play asks it, each line `repeats` times (Gemma, through gpu.sh).
//   dotnet fsi spikes/swallowed-walk-574/ask.fsx <runs folder> <half.tsv> <out.tsv> <repeats>
// Writes id, repeat, the odds of YES in each order asked (no story text).
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, set', out, repeats = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], int fsi.CommandLineArgs[4]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()
let words = [ NamedWalk.goes; NamedWalk.stays ]
let rows = File.ReadAllLines set' |> Array.map (_.Split('\t')) |> List.ofArray

for (run, name), rows in rows |> List.groupBy (fun row -> row[1], row[2]) do
    let story = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)
    let turns = Saved.turns (run, story) |> List.ofSeq
    for row in rows do
        let turn = turns |> List.find (fun turn -> turn.Page.Number = int row[3])
        for repeat in 1..repeats do
            // Every order, whatever the first says, so that another limit can be read from the file too.
            let answers =
                (Shared.askClosed engine "walkcheck" QuestionPrompts.namedWalkRule words Shared.everyOrder (WalkStep.question turn.Before (LocationId row[5]) turn.Page.Input) QuestionPrompts.yesNoOrders CancellationToken.None).Result
            let share (odds: Map<string, float> option, _) =
                match odds with
                | Some odds -> (let of' word = odds |> Map.tryFind word |> Option.defaultValue 0. in of' "YES" / max 1e-9 (of' "YES" + of' "NO"))
                | None -> nan
            File.AppendAllText(out, String.concat "\t" ([ row[0]; string repeat ] @ (answers |> List.map (share >> sprintf "%.3f"))) + "\n")
printfn $"{rows.Length} lines, {clock.Elapsed.TotalMinutes:F1} minutes"
