// #511: is a new thing stored where the heroes are when its page ends? No model.
//   dotnet fsi spikes/slow-511/finds.fsx <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    let finds =
        [ for story in StoryJudge.readStories run |> Result.defaultWith failwith do
              let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for before, after, page in List.zip3 (List.truncate story.Pages.Length worlds) (List.tail worlds) story.Pages do
                  if page.Number > 0 then
                      for event in Evolve.pageEvents page do
                          match event with
                          | ItemCreated item ->
                              let moved = before.PartyLocation <> after.PartyLocation

                              let holder =
                                  match Map.tryFind item.Id after.Items with
                                  | Some now -> now.Holder
                                  | None -> item.Holder

                              let there =
                                  match holder with
                                  | InLocation place -> Some(place = after.PartyLocation)
                                  | _ -> None

                              story, page.Number, item, moved, there
                          | _ -> () ]

    let lying = finds |> List.filter (fun (_, _, _, _, there) -> there.IsSome)
    let elsewhere = lying |> List.filter (fun (_, _, _, _, there) -> there = Some false)
    printfn $"\n{Path.GetFileName run}: new things {finds.Length}; lying in a place {lying.Length}; stored in another place than the heroes' {elsewhere.Length}"

    for story, number, item, moved, _ in elsewhere do
        printfn $"  {story.Scenario}/{story.Seed} page {number}: {item.Name}, {item.Holder}, the heroes moved on this page: {moved}"
