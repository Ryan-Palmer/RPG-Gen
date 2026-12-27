// #444: every line put to somebody who won a roll earlier the same day, from saved runs, as pairs for tune-again.fsx. No model.
//   dotnet fsi hunt-pairs.fsx <part of the run's name> <out.jsonl>       (the output holds story text: never commit it)
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
let part, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
        if run.Contains part then
            for turn in Saved.turns (run, story) do
                for person in PlayersView.present turn.Before do
                    if not (List.contains person.Id turn.Before.Party) then
                        for lost in Truths.lostToday turn.Before turn.Earlier person do
                            let before = turn.Earlier |> List.filter (fun page -> page.Number < lost.Number) |> List.last
                            {| id = $"{turn.Story} {lost.Number}-{turn.Page.Number} {person.Name}"
                               name = person.Name
                               concept = person.Concept
                               before = before.Narration
                               first = lost.Input
                               refused = (List.last turn.Earlier).Narration
                               second = turn.Page.Input
                               closed = turn.Page.Timings.TryFind "hidesclosed" |> Option.exists (fun count -> count > 0.0)
                               asked = turn.Page.Timings.ContainsKey "sameasked"
                               want = "-" |} ]
    |> List.distinctBy (fun row -> row.id, row.second)
File.WriteAllLines(out, rows |> List.map Json.serialize)
for row in rows do printfn $"{row.id} | closed {row.closed} asked {row.asked}\n   hides: {row.concept}\n   1 {row.first}\n   2 {row.second}"
