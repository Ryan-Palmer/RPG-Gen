/// #502, no model: on every saved page, does the plan have the heroes go to a place on the map that the player's line does not name?
///   dotnet fsi spikes/where-we-are/count.fsx <runs> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let small = set [ "the"; "of"; "a"; "an"; "and"; "to"; "in"; "on"; "at"; "s"; "by"; "for" ]

let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map _.Value |> Seq.filter (small.Contains >> not) |> Set.ofSeq

let turns = Saved.stories runs |> Seq.collect Saved.turns |> Seq.toList

/// One row for each different line and place: the same scripted line is played in many runs.
let hits =
    [ for turn in turns do
          if turn.Before.Combat.IsNone && turn.Before.Locations.ContainsKey turn.Before.PartyLocation then
              let line = words turn.Page.Input
              let plan = turn.Page.Actions |> List.map _.Intent |> String.concat ". "
              let planned = words plan
              for place in turn.Before.Locations.Values do
                  let name = words place.Name
                  if place.Id <> turn.Before.PartyLocation && not name.IsEmpty
                     && Set.isSubset name planned && (Set.intersect name line).IsEmpty then
                      turn, place, plan ]

let explore = turns |> List.filter _.Before.Combat.IsNone
printfn $"pages {explore.Length}, different lines {explore |> List.distinctBy _.Page.Input |> List.length}"
printfn $"it speaks on {hits |> List.distinctBy (fun (turn, _, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length} pages, {hits |> List.distinctBy (fun (turn, place, _) -> turn.Page.Input, place.Name) |> List.length} different"

File.WriteAllLines(out,
    [ for turn, place, plan in hits |> List.distinctBy (fun (turn, place, _) -> turn.Page.Input, place.Name) do
          let moved = World.placeName turn.After turn.After.PartyLocation
          [ turn.Run; turn.Story; string turn.Page.Number; World.placeName turn.Before turn.Before.PartyLocation; place.Name; moved; turn.Page.Input; plan ]
          |> List.map (fun cell -> Regex.Replace(cell, @"\s+", " ")) |> String.concat "\t" ])

// #604/#483: open quests that name somebody here in their goal with a word of care that is not one of bringing.
let quests =
    [ for turn in turns do
          for quest in turn.After.Quests.Values do
              for person in turn.After.Characters.Values do
                  let name = person.Name.Split ' ' |> Array.last
                  if person.Kind = NonPlayer && Regex.IsMatch(quest.Goal, @"(?i)\b(protect|guard|shield|save|rescue|keep)\s+(the\s+)?([a-z]+\s+)?" + Regex.Escape name + @"\b(?!['’]s)") then
                      turn.Run, turn.Story, quest.Title, quest.Goal, person.Name ]
    |> List.distinct
printfn $"quests to keep somebody safe: {quests.Length}"
for _, _, title, goal, person in quests |> List.distinctBy (fun (_, _, _, goal, _) -> goal) |> List.truncate 60 do printfn $"  {person} | {title}: {goal}"
