// #551: every different event of an act 2 or 3 in the saved stories, with the world as the act was written, for a rule in code. No model.
// Writes .run/551/events.jsonl. dotnet fsi spikes/act-places-551/gather.fsx
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let bare (name: string) = if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

let rows =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName run
          let file = Path.Combine(run, "pages.jsonl")
          if name >= "20261217" && name < "20261227-2330" && File.Exists file then
              let found = try (match Images.readSet file with Ok found -> found |> List.map (fun (a, b, pages) -> a, b, List.ofSeq pages) | Error _ -> []) with _ -> []
              for scenario, seed, pages in found do
                  let worlds = Pacing.worldsOf pages
                  for page, world in List.zip pages worlds do
                      for event in Evolve.pageEvents page do
                          match event, world.Arc with
                          | ActDetailed(number, beats, _), Some arc when number > 1 ->
                              let cast = arc.Cast
                              for beat in beats do
                                  let place = StoryArc.placeNeed cast beat
                                  let where (entry: CastEntry) =
                                      match entry.Bound with
                                      | Some(EntityRef.Character id, _) -> World.tryCharacter id world |> Option.map _.Location
                                      | Some(EntityRef.Item id, _) ->
                                          let rec at (id: ItemId) depth =
                                              match world.Items.TryFind id |> Option.map _.Holder with
                                              | Some(InLocation place) -> Some place
                                              | Some(HeldBy who) -> World.tryCharacter who world |> Option.map _.Location
                                              | Some(InContainer other) when depth < 5 -> at other (depth + 1)
                                              | _ -> None
                                          at id 0
                                      | _ -> None
                                  let nameOf id = world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue ""
                                  {| Story = $"{name} {scenario}/{seed}"; Page = page.Number; Act = number; Key = StoryArc.beatKey beat.Key; Turn = beat.Turn
                                     What = beat.What; Lead = beat.Lead; Throughline = arc.Throughline
                                     Plan = place |> Option.map _.Name |> Option.toObj
                                     PlanBound = place |> Option.exists _.Bound.IsSome
                                     Here = nameOf world.PartyLocation; HereIs = world.Locations.TryFind world.PartyLocation |> Option.map _.Description |> Option.toObj
                                     Next = world.Locations.TryFind world.PartyLocation |> Option.map (fun here -> here.Exits |> List.map (_.To >> nameOf)) |> Option.defaultValue []
                                     CastPlaces = cast |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.map _.Name
                                     Places = world.Locations.Values |> Seq.map _.Name |> List.ofSeq
                                     Needs = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (fun entry -> entry.Kind <> CastPlace) |> List.map (fun entry -> {| Name = entry.Name; Kind = $"{entry.Kind}"; At = where entry |> Option.map nameOf |> Option.toObj |}) |}
                          | _ -> () ]
    |> List.distinctBy (fun row -> row.What, row.Act)

File.WriteAllLines(".run/551/events.jsonl", [ for row in rows -> Text.Json.JsonSerializer.Serialize row ])
printfn "%d different events of acts 2 and 3; %d with a place in the plan, %d of them made by then" rows.Length (rows |> List.filter (fun row -> not (isNull row.Plan)) |> List.length) (rows |> List.filter _.PlanBound |> List.length)
