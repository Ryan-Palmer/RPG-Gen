/// #493: whom the built Beside asks about over saved stories, as `run story page name how` (how: page or plan). No model.
/// dotnet fsi spikes/people-493/asked.fsx <first day> <out.tsv>
#r "../../.run/people/bin2/RPGGen.Core.dll"
#r "../../.run/people/bin2/RPGGen.Engine.dll"
#r "../../.run/people/bin2/RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let clock = Diagnostics.Stopwatch()

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let run = Path.GetFileName folder

          if String.CompareOrdinal(run, fsi.CommandLineArgs[1]) >= 0 then
              for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                  if story.Pages.Length >= 4 then
                      for number in 1 .. story.Pages.Length - 1 do
                          clock.Start()
                          let asked = Beside.asked (List.truncate (number + 1) story.Pages)
                          clock.Stop()

                          for person, words in asked do
                              let how = if words = story.Pages[number].Narration then "page" else "plan"
                              $"{run}\t{story.Scenario}:{story.Seed}\t{number}\t{person.Name}\t{how}" ]

printfn $"{rows.Length} asked in {clock.Elapsed.TotalSeconds:F0} s"
File.WriteAllLines(fsi.CommandLineArgs[2], rows)
