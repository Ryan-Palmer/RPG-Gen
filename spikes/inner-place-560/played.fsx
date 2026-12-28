// #560, part 2: played stories: pages, repaired pages, pages with a refused order, places made, and those not gone into on their page with the pages later spent there. No model.
//   dotnet fsi spikes/inner-place-560/played.fsx <run> [<run>...]
#load "../story-bugs/saved.fsx"
open RPGGen.Core
do
    for run in fsi.CommandLineArgs |> Array.tail do
          match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
          | Error error -> failwith error
          | Ok found ->
              for story in found do
                  let turns = Saved.turns (run, story)
                  let timing key (turn: Saved.Turn) = turn.Page.Timings.TryFind key |> Option.defaultValue 0.0
                  let sum key = turns |> List.sumBy (timing key)
                  let made =
                      [ for index, turn in List.indexed turns do
                            for event in turn.Page.Events do
                                match event with
                                | LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) && not (place.Name.StartsWith "Roadside") ->
                                    turn, place, turns |> List.skip index |> List.filter (fun later -> later.After.PartyLocation = place.Id) |> List.length
                                | _ -> () ]
                  let later = made |> List.filter (fun (turn, place, _) -> turn.After.PartyLocation <> place.Id)
                  printfn "%s %s/%d: %d pages | repaired %d, with a refused order %d | places made %d, not gone into then %d, pages later in those %d | asked %.0f, dropped %.0f, %.2f s in all | page seconds, median %.1f" run story.Scenario story.Seed turns.Length (turns |> List.filter (fun turn -> timing "repair" turn > 0.0) |> List.length) (turns |> List.filter (fun turn -> not turn.Page.Rejected.IsEmpty) |> List.length) made.Length later.Length (later |> List.sumBy (fun (_, _, pages) -> pages)) (sum "partasked") (sum "partdropped") (sum "partcheck") (turns |> List.map (timing "total") |> List.sort |> fun all -> all[all.Length / 2])
                  for turn, place, pages in later do printfn "     p%d %s | %d pages" turn.Page.Number place.Name pages
                  if story = found.Head && run = fsi.CommandLineArgs[1] then printfn "     timing keys: %s" (turns.Head.Page.Timings.Keys |> String.concat " ")
