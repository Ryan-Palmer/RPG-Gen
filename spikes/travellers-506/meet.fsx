// #506: how often could a slow explorer meet somebody of the road tables? Saved eval stories since 23 December, no model.
//   dotnet fsi spikes/travellers-506/meet.fsx <runs folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

type Row =
    { Group: string
      Story: string
      Page: int
      Text: string
      Journey: bool
      Stopped: bool
      StopPeople: bool
      NewPlace: bool
      Alone: bool
      Kind: string
      Name: string
      Look: bool
      LookLost: bool }

let group (run: string) =
    if run.Contains "roads" then "map button (run roads)"
    elif run.Contains "511-stories" || run.Contains "481" then "exploring slowly"
    else "all other runs"

let rows =
    [ for folder in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          let run = Path.GetFileName folder

          if String.CompareOrdinal(run, "20261223") >= 0 && run.StartsWith "2026" && File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Error _ -> ()
              | Ok stories ->
                  for story in stories do
                      let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for (before, after), page in List.zip (List.pairwise worlds) story.Pages do
                          if page.Number > 0 && page.Round.IsNone then
                              let stop = page.Events |> List.tryPick (function RoadStopped stop -> Some stop | _ -> None)
                              let place = after.PartyLocation

                              let company =
                                  World.present after |> List.filter (fun who -> who.Kind = NonPlayer && who.Life <> Dead)

                              let looks =
                                  page.Rolls
                                  |> List.choose (function
                                      | Checked(_, SkillCheck(Perception | Investigation | Survival), _, _, success) -> Some success
                                      | _ -> None)

                              { Group = group run
                                Story = $"{run}/{story.Scenario}/{story.Seed}"
                                Page = page.Number
                                Text = page.Input + page.Narration
                                Journey = page.Events |> List.exists _.IsRoadTaken
                                Stopped = stop.IsSome
                                StopPeople = stop.IsSome && not company.IsEmpty
                                NewPlace = not (before.Locations.ContainsKey place)
                                Alone = company.IsEmpty
                                Kind = (after.Kinds.TryFind place |> Option.map string |> Option.defaultValue "not judged")
                                Name = (World.tryLocation place after |> Option.map (fun (found: Location) -> found.Name) |> Option.defaultValue "")
                                Look = not looks.IsEmpty
                                LookLost = not looks.IsEmpty && not (List.contains true looks) } ]

for name, all in rows |> List.groupBy _.Group do
    let distinct = all |> List.distinctBy _.Text
    let count test = distinct |> List.filter test |> List.length
    let stories = all |> List.map _.Story |> List.distinct |> List.length
    printfn $"{name}: {stories} stories, {distinct.Length} different turn pages outside fights"
    printfn $"  journeys {count _.Journey}, stopped {count _.Stopped}, stopped by people {count _.StopPeople}"
    printfn $"  came to a new place {count (fun row -> row.NewPlace && not row.Journey)}, nobody there {count (fun row -> row.NewPlace && not row.Journey && row.Alone)}"
    printfn $"  a look rolled {count _.Look}, nobody there {count (fun row -> row.Look && row.Alone)}; all lost {count _.LookLost}, nobody there {count (fun row -> row.LookLost && row.Alone)}"
    printfn $"  any page with nobody there {count _.Alone}"
    let places = distinct |> List.filter (fun row -> row.NewPlace && row.Alone && not row.Journey)
    printfn $"  kinds of those new empty places: {places |> List.countBy _.Kind |> List.sortByDescending snd}"
    for row in places |> List.distinctBy _.Name |> List.truncate 40 do printfn $"     {row.Kind}: {row.Name}"

// A slow story: does it have a page where the heroes have been alone for a while, outside a dungeon world?
let slow = rows |> List.filter (fun row -> row.Group = "exploring slowly") |> List.groupBy _.Story

for need in [ 1; 2; 3; 4 ] do
    let has (pages: Row list) =
        pages |> List.windowed need |> List.exists (List.forall _.Alone)

    let which = slow |> List.filter (snd >> has) |> List.map fst
    let worlds = which |> List.countBy (fun story -> (story.Split('/')[1]).Split('-')[0])
    printfn $"alone for {need} pages in a row: {which.Length} of {slow.Length} slow stories; by world {worlds}"
