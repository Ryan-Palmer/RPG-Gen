// #601: how often does a worn or wielded thing leave a hero, and the player's words do not name it? Over the saved pages, no model.
//   dotnet fsi spikes/deals-586/worn.fsx <runs root> <report in .run>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let report = new StreamWriter(fsi.CommandLineArgs[2])

let found =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          match (try StoryJudge.readStories run with _ -> Ok []) with
          | Error _ -> ()
          | Ok stories ->
              for story in stories do
                  for page in story.Pages do
                      let moved =
                          page.Events
                          |> List.choose (function
                              | ItemTransferred(id, holder) -> Some(id, holder)
                              | _ -> None)

                      if page.Number > 0 && not moved.IsEmpty then
                          let earlier = story.Pages |> List.takeWhile (fun one -> one.Number < page.Number)
                          let world = Evolve.ofPages earlier

                          for id, holder in moved do
                              match world.Items.TryFind id with
                              | Some({ Holder = HeldBy owner } as item) when
                                  List.contains owner world.Party
                                  && world.Characters[owner].Equipped.Contains id
                                  && holder <> HeldBy owner
                                  && not (Cues.namesThing page.Input item)
                                  ->
                                  let kind =
                                      match holder with
                                      | InLocation _ -> "the ground"
                                      | HeldBy who when List.contains who world.Party -> "another hero"
                                      | HeldBy who ->
                                          match world.Characters.TryFind who with
                                          | Some one when one.Attitude = Hostile -> "a foe"
                                          | Some one when one.Joined.IsSome -> "a companion"
                                          | _ -> "somebody"
                                      | _ -> "a bag or chest"

                                  let toward =
                                      match holder with
                                      | HeldBy who -> Id.character who
                                      | InLocation(LocationId place) -> place
                                      | InContainer(ItemId bag) -> bag

                                  // What the rules of today leave out (#284, #457), and what a dead hero leaves.
                                  let op = TransferItem(id, Destination toward)
                                  let told = [ page.Beat ]

                                  let isDropped =
                                      (LetGo.dropUntold world page.Input told [ op ] |> fst).IsEmpty
                                      || (BetweenHeroes.dropUntold world page.Input told [ op ] |> fst).IsEmpty

                                  let kind =
                                      if isDropped then "(dropped today)"
                                      elif world.Characters[owner].Life = Dead then "(of the dead)"
                                      else kind

                                  let isFight = world.Combat.IsSome
                                  let isAsked = (PayerGear.sold world earlier page.Input page.Requested (TransferItem(id, Destination(match holder with HeldBy who -> Id.character who | _ -> "here")))).IsSome
                                  report.WriteLine $"## {Path.GetFileName run} {story.Scenario} p{page.Number} | {kind} fight {isFight} asked {isAsked}\n   > {page.Input}\n   {item.Name} of {Id.character owner} -> %A{holder}\n   {page.Beat}\n"
                                  yield kind, isFight, isAsked, page.Input
                              | _ -> () ]

report.Dispose()

for (kind, isFight, isAsked), group in found |> List.groupBy (fun (kind, isFight, isAsked, _) -> kind, isFight, isAsked) do
    let lines = group |> List.map (fun (_, _, _, input) -> input) |> List.distinct |> List.length
    printfn "%-15s fight %-5b asked now %-5b %4d things, %3d lines" kind isFight isAsked group.Length lines
