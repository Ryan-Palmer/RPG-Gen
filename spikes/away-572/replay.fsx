// #572, marks M4 and M5: today's rule and the new one on every page of every saved story with a plan. No model.
//   dotnet fsi spikes/away-572/replay.fsx <first run stamp> <before this stamp>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// `StoryArc.awaited` as it was before #572.
let old (world: World) (pages: Page list) (beat: Beat) =
    match world.Arc with
    | None -> []
    | Some arc ->
        beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (fun entry ->
            match StoryArc.entityOf entry with
            | Some(EntityRef.Character id) ->
                World.tryCharacter id world |> Option.exists (fun one ->
                    one.Life <> Dead && one.Location <> world.PartyLocation
                    && pages |> List.exists (fun page -> page.Narration.Contains(one.Name, StringComparison.OrdinalIgnoreCase)))
            | _ -> false)
let since, until = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = string (Path.GetFileName folder)
          if run >= since && run < until then
              match (try StoryJudge.readStories folder with _ -> Error "") with
              | Error _ -> ()
              | Ok found ->
                  for one in found do
                      let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
                      for index in 1 .. one.Pages.Length - 1 do
                          let world, pages = worlds[index], List.truncate (index + 1) one.Pages
                          let place = world.PartyLocation
                          for beat in StoryArc.atParty world do
                              let before, now = old world pages beat, StoryArc.awaited world pages beat
                              let moved = StoryArc.foundThere world pages beat
                              let after = Evolve.fold world moved
                              let ids = moved |> List.choose (function CharacterMoved(id, _) -> Some id | _ -> None)
                              let onlyThem =
                                  after.PartyLocation = place && after.Party = world.Party
                                  && ids |> List.forall (fun id -> after.Characters[id].Location = place)
                                  && world.Characters |> Map.forall (fun id one -> List.contains id ids || after.Characters[id] = one)
                                  && (after.Items = world.Items) && ids |> List.forall (fun id -> not (List.contains id world.Party))
                              {| Story = $"{run} {one.Scenario}/{one.Seed}"; Page = index; Key = beat.Key; Turn = beat.Turn; Before = before.Length; Now = now.Length; Moved = moved.Length; OnlyThem = onlyThem
                                 // Held today, and freed for a person whom its words do name: rule 1 may not do that.
                                 Wrong = before |> List.exists (fun entry -> not (List.contains entry now) && StoryArc.nameWords beat.What |> List.exists (fun word -> word.Length > 3 && List.contains word (StoryArc.nameWords entry.Name))) |} ]
    |> List.distinctBy (fun row -> row.Story, row.Page, row.Key)
let events rows = rows |> List.distinctBy (fun (row: {| Story: string; Page: int; Key: BeatKey; Turn: bool; Before: int; Now: int; Moved: int; OnlyThem: bool; Wrong: bool |}) -> row.Story, row.Key) |> List.length
let stories rows = rows |> List.distinctBy (fun (row: {| Story: string; Page: int; Key: BeatKey; Turn: bool; Before: int; Now: int; Moved: int; OnlyThem: bool; Wrong: bool |}) -> row.Story) |> List.length
let held = rows |> List.filter (fun row -> row.Before > 0)
let freed = held |> List.filter (fun row -> row.Now = 0)
printfn $"event-and-page rows {rows.Length}, stories {stories rows}"
printfn $"held today {held.Length} rows, {events held} events, {stories held} stories"
printfn $"freed {freed.Length} rows, {events freed} events, {stories freed} stories, turning points {freed |> List.filter _.Turn |> events}"
printfn $"M4: newly held {rows |> List.filter (fun row -> row.Now > row.Before) |> List.length}; freed though the words name them {rows |> List.filter _.Wrong |> List.length}"
let moved = rows |> List.filter (fun row -> row.Moved > 0)
printfn $"M5: people moved in {events moved} events, {stories moved} stories; anything else changed {rows |> List.filter (_.OnlyThem >> not) |> List.length}"
