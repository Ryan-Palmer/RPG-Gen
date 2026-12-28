// #574: which lines of a set the rule asks about in play (WalkStep.candidate on the saved acts and dice). No model.
//   dotnet fsi spikes/swallowed-walk-574/would-ask.fsx <runs folder> <set.tsv> <out.txt: the ids>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, set', out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

[ for row in File.ReadAllLines set' |> Array.map (_.Split('\t')) do
      let story = StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
      let turn = Saved.turns (row[1], story) |> List.find (fun turn -> turn.Page.Number = int row[3])
      if (WalkStep.candidate turn.Earlier turn.Before turn.Page.Actions turn.Page.Rolls turn.Page.Input).IsSome then row[0] ]
|> fun ids -> File.WriteAllLines(out, ids); printfn $"{ids.Length} asked in play"
