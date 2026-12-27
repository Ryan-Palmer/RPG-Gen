// #536: the places the map shows as in sight today, by who made them and whether a page has named them. No model.
//   dotnet fsi spikes/next-door-536/named.fsx <first run>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Core.PlayersView
open RPGGen.Eval

let rows =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if Path.GetFileName dir >= fsi.CommandLineArgs[1] && File.Exists $"{dir}/pages.jsonl" then
              for story in StoryJudge.readStories dir |> Result.defaultValue [] do
                  if story.Pages.Length >= 5 && story.Pages |> List.exists (_.Arced >> Option.isSome) then
                      let world = Evolve.ofPages story.Pages
                      let arc = (seen story.Pages "" world).ArcMade

                      for place in (Chart.ofPages story.Pages world).Places do
                          if place.State = Chart.InSight then
                              $"{Path.GetFileName dir}/{story.Scenario}/{story.Seed}",
                              place.Name,
                              arc.Contains(EntityRef.Location place.Id),
                              told story.Pages place.Name ]

printfn "in sight on the last page: %d" rows.Length

for (arc, isTold), rows in rows |> List.groupBy (fun (_, _, arc, isTold) -> arc, isTold) do
    printfn "\nmade by the arc %b, named in full %b: %d" arc isTold rows.Length

    for name, rows in
        rows |> List.countBy (fun (_, name, _, _) -> name) |> List.sortByDescending snd |> List.truncate 40 do
        printf "%s (%d); " name rows
