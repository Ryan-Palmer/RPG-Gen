// docs/design/log-behind-2.md, sections 3 and 5: each stretch behind, its first line through today's walk rules, what it cost, and sign E by its parts. No model.
//   dotnet fsi spikes/log-behind/starts.fsx <folder in .run>      after signs.fsx
#load "drawn.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Drawn

let folder = fsi.CommandLineArgs |> Array.last

let rows =
    File.ReadAllLines(Path.Combine(folder, "behind.tsv"))
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun cells -> (cells[0], int cells[1]), cells)
    |> Map.ofArray

let place (world: World) (name: string) = world.Locations.Values |> Seq.tryFind (fun place -> place.Name = name) |> Option.map _.Id

let named (world: World) id =
    World.placeName world id

let sum =
    [ for index, (_, pages) in List.indexed whole do
          let story = $"S{index + 1:D2}"
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          for number, page in List.indexed pages do
              let cells = rows[story, number]
              let before, after = worlds[number], worlds[number + 1]
              let isBehind = cells[2] = "BEHIND"
              let wasBehind = number > 0 && rows[story, number - 1][2] = "BEHIND"
              if isBehind && not wasBehind then
                  let earlier = List.truncate number pages
                  let show = Option.map (named before) >> Option.defaultValue "-"
                  let walk = PartyMove.walkFor earlier before page.Input
                  let ends = PartyMove.endsAt earlier before page.Input
                  let is = cells[4]
                  let hasName = page.Input.Contains(StoryArc.bareName is, StringComparison.OrdinalIgnoreCase)
                  printfn $"{story} {number} log {cells[3]} reader {is} | words name it: {hasName} | walkFor {show walk} endsAt {show ends} going {PartyMove.goingFor earlier before page.Input |> show} | {Map.keys page.Timings |> Seq.filter (fun key -> page.Timings[key] > 0.0) |> Seq.filter (fun key -> not (key.EndsWith(string 's'))) |> String.concat (string ' ')}"
              // What the answer of this page worked at, against where the page ends.
              if number > 0 then
                  let truth = if cells[2] = "BEHIND" then place after cells[4] elif cells[2] = "agree" then Some after.PartyLocation else None
                  let isHere who = before.Characters.TryFind who |> Option.exists (fun person -> person.Location = before.PartyLocation)
                  for event in page.Events do
                      let work =
                          match event with
                          | TagSet(Location spot, _) -> Some("mark", spot)
                          | DescriptionUpdated(Location spot, _) -> Some("text", spot)
                          | CharacterMoved(who, spot) when isHere who -> Some("person", spot)
                          | _ -> None
                      match work with
                      | Some(kind, spot) when spot <> after.PartyLocation -> kind, truth = Some spot
                      | _ -> ()
                  for refused in page.Rejected do
                      match refused.Op with
                      | TransferItem(_, Destination spot) when after.Locations.ContainsKey(LocationId spot) && LocationId spot <> after.PartyLocation -> "refused thing", truth = Some(LocationId spot)
                      | _ -> ()
              "refused " + cells[2], page.Rejected.IsEmpty |> not
              let made = page.Events |> List.exists (function ItemCreated _ | CharacterCreated _ -> true | _ -> false)
              "made " + cells[2], made ]

for (kind, right), count in sum |> List.countBy id |> List.sort do printfn $"{kind}\t{right}\t{count}"
