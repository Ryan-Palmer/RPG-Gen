// #536: a place the map would newly show beside one it shows already, by the same rule for the same place that play uses. No model.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Core.PlayersView
open RPGGen.Eval

let bare (name: string) = Slug.ofPlace name

let rows =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if Path.GetFileName dir >= fsi.CommandLineArgs[1] && File.Exists $"{dir}/pages.jsonl" then
              for story in StoryJudge.readStories dir |> Result.defaultValue [] do
                  if story.Pages.Length >= 5 && story.Pages |> List.exists (_.Arced >> Option.isSome) then
                      let world = Evolve.ofPages story.Pages
                      let seen = seen story.Pages "" world
                      let been = story.Pages |> Seq.collect _.Events |> Evolve.visited
                      let shown = (Chart.ofPages story.Pages world).Places |> List.map _.Name

                      let next =
                          been
                          |> Seq.choose world.Locations.TryFind
                          |> Seq.collect _.Exits
                          |> Seq.filter (fun way -> seen.Unknown.Contains way.To && not (way.Tags.Contains "hidden"))
                          |> Seq.map (fun way -> world.Locations[way.To].Name)
                          |> Seq.distinct
                          |> List.ofSeq

                      Path.GetFileName dir, shown, next ]

let twins =
    [ for run, shown, next in rows do
          for name in next do
              for other in shown do
                  if bare name = bare other then
                      run, name, other ]

printfn
    "%d stories; %d places newly shown on the last page, %d with a twin"
    rows.Length
    (rows |> List.sumBy (fun (_, _, next) -> next.Length))
    twins.Length

for (name, other), rows in twins |> List.countBy (fun (_, name, other) -> name, other) do
    printfn "%s = %s: %d" name other rows

printfn
    "places on the map today: %.1f a story; %d stories with more than 14 after"
    (rows |> List.averageBy (fun (_, shown, _) -> float shown.Length))
    (rows |> List.filter (fun (_, shown, next) -> shown.Length + next.Length > 14) |> List.length)
