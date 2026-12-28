// Where the plan's own people stand while an open event of the first act that needs them has another place. By page 0's state, and when the party gets there. No model.
//   dotnet fsi spikes/second-self/places.fsx <first run stamp>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let since = fsi.CommandLineArgs[1]
let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = string (Path.GetFileName folder)
          if run >= since then
              match (try StoryJudge.readStories folder with _ -> Error "") with
              | Ok found -> for one in found do if one.Pages.Length > 10 then run, one
              | Error _ -> () ]
    |> List.distinctBy (fun (_, one) -> one.Pages |> List.tryItem 8 |> Option.map _.Narration)
let rows =
    [ for run, one in stories do
          let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
          let last = List.last worlds
          match last.Arc with
          | None -> ()
          | Some arc ->
              for beat in arc.Beats do
                  if beat.Act = 1 then
                      match StoryArc.placeNeed arc.Cast beat |> Option.bind StoryArc.entityOf with
                      | Some(EntityRef.Location place) ->
                          for entry in arc.Cast do
                              match StoryArc.entityOf entry with
                              | Some(EntityRef.Character id) when entry.Kind = CastPerson && List.contains entry.Key beat.Needs ->
                                  // The first page on which the party comes to the event's place while the event is still open, and the person is alive elsewhere.
                                  let missed =
                                      List.zip one.Pages worlds
                                      |> List.tryFind (fun (page, world) ->
                                          world.PartyLocation = place && page.Number > 0
                                          && beat.Reached |> Option.forall (fun reached -> page.Number < reached)
                                          && world.Characters.TryFind id |> Option.exists (fun who -> who.Location <> place && who.Life <> Dead && not (List.contains id world.Party)))
                                  yield run, one, beat, entry, missed |> Option.map (fst >> _.Number)
                              | _ -> ()
                      | _ -> () ]
let of' (_, one: StoryJudge.Story, _, _, _) = one
let some = rows |> List.filter (fun (_, _, _, _, page) -> page.IsSome)
let reached list = list |> List.filter (fun (_, _, beat: Beat, _, _) -> beat.Reached.IsSome) |> List.length
printfn $"stories {stories.Length}; act 1 events that need a person and a place {rows.Length}, happened {reached rows}"
printfn $"the party was at the place, the person elsewhere, the event open: {some.Length} events in {some |> List.distinctBy (fun (run, one, _, _, _) -> run, one.Scenario, one.Seed) |> List.length} stories, happened later {reached some}"
for run, one, beat, entry, page in some do
    let turn = if beat.Turn then "TURN" else ""
    printfn $"  {run} {one.Scenario}/{one.Seed} p{Option.get page} {entry.Name} {turn} reached {beat.Reached}: {beat.What}"
