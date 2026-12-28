// The beings that a sign fits and the party did not meet within four pages (#383): where they were, and what the party did. No model.
//   dotnet fsi spikes/signs-383/unmet.fsx <runs folder> <named.tsv: id, run, story, page, being> <out folder>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs
let like (x: string) (y: string) = let x, y = x.ToLowerInvariant(), y.ToLowerInvariant() in x.Contains y || y.Contains x

/// How many ways lie between two places: 0 the same, None when no way is known.
let steps (world: World) (from: LocationId) (goal: LocationId) =
    let rec walk (seen: Set<LocationId>) (edge: LocationId list) count =
        if List.contains goal edge then Some count
        elif edge.IsEmpty || count > 6 then None
        else
            let next = edge |> List.collect (fun place -> world.Locations.TryFind place |> Option.map (_.Exits >> List.map _.To) |> Option.defaultValue []) |> List.distinct |> List.filter (seen.Contains >> not)
            walk (Set.union seen (Set.ofList next)) next (count + 1)
    walk (Set.singleton from) [ from ] 0

let rows =
    [ for line in File.ReadAllLines args[2] do
          let row = line.Split '\t'
          let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
          let turns = Saved.turns (row[1], story)
          let turn = turns |> List.find (fun turn -> turn.Page.Number = int row[3])
          let isParty (world: World) id = List.contains id world.Party
          let find (world: World) = world.Characters.Values |> Seq.tryFind (fun one -> like one.Name row[4] && not (isParty world one.Id))
          let later = turns |> List.filter (fun later -> later.Page.Number > turn.Page.Number)
          let four = later |> List.truncate 4
          let isMet (after: World) = after.Characters.Values |> Seq.exists (fun one -> like one.Name row[4] && one.Location = after.PartyLocation && not (isParty after one.Id))
          if not four.IsEmpty && not (four |> List.exists (fun later -> isMet later.After)) then
              let world = turn.After
              let arc = world.Arc
              let entry = arc |> Option.bind (fun arc -> arc.Cast |> List.tryFind (fun one -> like one.Name row[4]))
              let beats = match arc, entry with | Some arc, Some entry -> arc.Beats |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone && List.contains entry.Key beat.Needs) | _ -> []
              let act = arc |> Option.bind StoryArc.current |> Option.map _.Number
              // The place of the being's own event: made or not, and how far.
              let eventPlace = match arc with Some arc -> beats |> List.tryPick (StoryArc.placeNeed arc.Cast) | None -> None
              let distance place = steps world world.PartyLocation place |> Option.map string |> Option.defaultValue "no way"
              let where =
                  match find world with
                  | Some one when one.Location = world.PartyLocation -> "here"
                  | Some one -> $"in the world, {distance one.Location} away"
                  | None -> "not made"
              let event =
                  match beats, eventPlace with
                  | [], _ -> "no event"
                  | beat :: _, _ when Some beat.Act <> act -> "event of a later act"
                  | _, None -> "event with no place"
                  | _, Some place ->
                      match StoryArc.entityOf place with
                      | Some(Location id) when id = world.PartyLocation -> "event here"
                      | Some(Location id) -> $"event {distance id} away"
                      | _ -> "event's place not made"
              let place (world: World) = World.placeName world world.PartyLocation
              let moved = four |> List.exists (fun later -> later.After.PartyLocation <> world.PartyLocation)
              let reached =
                  let goal = match find world, eventPlace |> Option.bind StoryArc.entityOf with | Some one, _ -> Some one.Location | _, Some(Location id) -> Some id | _ -> None
                  goal |> Option.exists (fun goal -> goal <> world.PartyLocation && four |> List.exists (fun later -> later.After.PartyLocation = goal))
              let everMet = later |> List.tryFind (fun later -> isMet later.After) |> Option.map (fun one -> $"p+{one.Page.Number - turn.Page.Number}") |> Option.defaultValue "never"
              let facts = String.concat "\t" [ row[0]; where; (entry |> Option.map (fun one -> string one.Kind) |> Option.defaultValue "of the world only"); event; (if moved then "moved" else "stayed"); (if reached then "went to its place" else "-"); everMet; string later.Length ]
              let block =
                  [ $"## {row[0]}"
                    $"THE BEING: {row[4]}" + (entry |> Option.map (fun one -> $" ({one.Role})") |> Option.defaultValue (find world |> Option.map (fun one -> $" ({one.Concept})") |> Option.defaultValue ""))
                    $"WHERE THE GAME HAS IT: {where}" + (find world |> Option.map (fun one -> $", at {World.placeName world one.Location}") |> Option.defaultValue "") + $"; {event}" + (eventPlace |> Option.map (fun one -> $" ({one.Name})") |> Option.defaultValue "")
                    $"SIGN PAGE, at {place turn.Before}. The player: {turn.Page.Input}"
                    $"  came of it: {turn.Page.Beat}"
                    for later in four do
                        $"PAGE +{later.Page.Number - turn.Page.Number}, at {place later.After}. The player: {later.Page.Input}"
                        $"  came of it: {later.Page.Beat}"
                    "" ]
              facts, String.concat "\n" block ]

File.WriteAllLines(Path.Combine(args[3], "unmet.tsv"), "id\twhere\tkind\tevent\tparty\tgoal\tmet later\tpages left" :: List.map fst rows)
File.WriteAllText(Path.Combine(args[3], "unmet.md"), rows |> List.map snd |> String.concat "\n")
printfn $"{rows.Length}"
