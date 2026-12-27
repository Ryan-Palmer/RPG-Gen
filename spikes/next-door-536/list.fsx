// #536: six presses of the map's button for a place next door that no page has named, for `spikes/rehearsal/presses.fsx play`. No model.
//   dotnet fsi spikes/next-door-536/list.fsx <presses.json> <secrets.txt>     what the plan says of each place goes to the second file
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let whole = Regex "rehearsal|435-last|pilot|end288|way-old|521-now"

// From the last page of each whole story: the places the map offers that every prompt's rule still holds unknown.
let offers =
    [ for dir in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName dir

          if run >= "20261225-05" && whole.IsMatch run && File.Exists $"{dir}/pages.jsonl" then
              for story in StoryJudge.readStories dir |> Result.defaultValue [] do
                  let world = Evolve.ofPages story.Pages
                  let unknown = (PlayersView.seen story.Pages "" world).Unknown

                  for place in (Chart.ofPages story.Pages world).Places do
                      if unknown.Contains place.Id then
                          run, story, world, place ]

for run, story, world, place in offers do
    let isRoad = (Road.alone story.Pages world place.Id).IsSome
    printfn $"{run}/{story.Scenario}/{story.Seed} p{story.Pages.Length}: {world.Locations[world.PartyLocation].Name} -> {place.Name}; button {place.MaySetOut}, road {isRoad}, near {Road.isNear story.Pages world place.Id}, foes {(Road.enemiesAt world world.PartyLocation).Length}, danger {(Dangers.live story.Pages world).IsSome}, held {(Road.captors story.Pages).Length}"

// Those with no foe beside the party first, one of each name, in the order of the runs, then the rest.
let chosen =
    let can =
        offers
        |> List.filter (fun (_, _, _, place) -> place.MaySetOut)
        |> List.sortBy (fun (_, _, world, _) -> not (Road.enemiesAt world world.PartyLocation).IsEmpty)

    let first = can |> List.distinctBy (fun (_, _, _, place) -> place.Name)
    let isFirst (run, story: StoryJudge.Story, _, _) = first |> List.exists (fun (other, one, _, _) -> other = run && one.Scenario = story.Scenario && one.Seed = story.Seed)
    first @ (can |> List.filter (isFirst >> not)) |> List.truncate 6

let presses =
    [ for run, story, world, place in chosen ->
          {| Id = $"{run}/{story.Scenario}/{story.Seed}"
             Run = run
             Scenario = story.Scenario
             Seed = story.Seed
             Pages = story.Pages.Length
             From = world.Locations[world.PartyLocation].Name
             Toward = place.Id
             Name = place.Name
             Visited = false
             FoeHere = not (Road.enemiesAt world world.PartyLocation).IsEmpty
             Words = $"We go to {place.Name}." |} ]

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize presses)

let secrets =
    [ for _, _, world, place in chosen do
          $"\n## {place.Name}"

          for arc in Option.toList world.Arc do
              for entry in arc.Cast do
                  if entry.Bound |> Option.exists (fun (entity, _) -> entity = EntityRef.Location place.Id) then
                      $"What it is to the plan: {entry.Role}"

                      for beat in arc.Beats do
                          let isRoute = beat.Routes |> List.exists (fun route -> route.Via = Some entry.Key)

                          if List.contains entry.Key beat.Needs || isRoute then
                              let status = match beat.Reached, beat.Opened with | Some _, _ -> "happened already" | None, Some _ -> "its lead is known already" | _ -> "not known"
                              $"Planned ({status}): {beat.What} Lead: {beat.Lead}"
                              for route in beat.Routes do
                                  if route.Via = Some entry.Key then $"  Clue there: {route.Text}" ]

File.WriteAllLines(fsi.CommandLineArgs[2], secrets)
printfn "\nchosen: %s" (chosen |> List.map (fun (_, _, _, place) -> place.Name) |> String.concat ", ")
