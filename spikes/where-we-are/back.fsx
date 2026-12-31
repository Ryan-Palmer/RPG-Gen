/// What moves or holds the party where page and map may part (rehearsal of 31 December)? Counts on saved pages, no model.
///   dotnet fsi spikes/where-we-are/back.fsx <runs> <first stamp> <out.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> System.String.CompareOrdinal(run, first) >= 0 && System.Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone)
    |> List.ofSeq

let words (text: string) = (Slug.ofName text).Split '-' |> Array.filter (fun word -> word.Length > 3) |> Set.ofArray

let rows =
    [ for turn in turns do
          let world, input = turn.Before, turn.Page.Input

          let moved =
              turn.Page.Events
              |> List.choose (function
                  | PartyMoved(toward, _) -> Some toward
                  | _ -> None)

          let isFar place = not (Road.isNear turn.Earlier world place)
          let says pattern = Regex.IsMatch(input, pattern, RegexOptions.IgnoreCase)
          let last = List.tryLast moved
          let known = last |> Option.filter world.Locations.ContainsKey

          if
              says
                  @"\b(we|the party|both)( \w+)? (stay|remain|wait|keep)( right| put)? (here|at|in|by|where)\b|^\W*(stay|remain|wait) (here|at|put|where)\b"
          then
              (if moved.IsEmpty then "stay, stays" else "STAY, MOVED"), turn, last

          // Back to a place visited, by its own name, over a road that code has measured.
          let visited = turn.Earlier |> Seq.collect _.Events |> Evolve.visited

          for place in world.Locations.Values do
              let name = Regex.Escape(StoryArc.bareName place.Name)

              if
                  place.Id <> world.PartyLocation
                  && visited.Contains place.Id
                  && isFar place.Id
                  && says
                      $@"\b(go|goes|walk|head|heads|hurry|return|run|ride|march|travel|climb|make our way|follow)\b[^.!?;""]*\b(to|for|toward|towards) (the )?{name}\b"
              then
                  let arrived = turn.After.PartyLocation = place.Id
                  (if arrived then "back, there" else "BACK, NOT THERE"), turn, Some place.Id

          // The answer took them over a road to a place that the words do not name.
          match known with
          | Some place when isFar place && place <> world.PartyLocation ->
              if
                  (Set.intersect (words (World.placeName world place)) (words input)).IsEmpty
                  && not (input.StartsWith "/")
              then
                  "FAR, UNNAMED", turn, last
          | _ -> () ]

File.WriteAllLines(
    out,
    [ for kind, turn, place in rows do
          let flat (text: string) = text.Replace("\r", "").Replace("\n", " ").Replace("\t", " ")
          let there = place |> Option.map (World.placeName turn.After) |> Option.defaultValue "-"
          $"{kind}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{World.placeName turn.Before turn.Before.PartyLocation}\t{there}\t{flat turn.Page.Input}\t{flat turn.Page.Beat}" ]
)

printfn $"{turns.Length} pages outside a fight"

for kind, group in rows |> List.groupBy (fun (kind, _, _) -> kind) do
    printfn
        $"{kind}: {group.Length} pages, {group
                                         |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Before.PartyLocation)
                                         |> List.length} different"
