/// Pages on which the answer works at another known place and nobody moves the party (rehearsal, pages 19, T34 and T38). No model.
///   dotnet fsi spikes/where-we-are/elsewhere.fsx <runs> <first stamp> <out.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> System.String.CompareOrdinal(run, first) >= 0 && System.Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone && turn.Page.Round.IsNone)
    |> List.ofSeq

let words (text: string) =
    (Slug.ofName text).Split '-' |> Array.filter (fun word -> word.Length > 3) |> Set.ofArray

let rows =
    [ for turn in turns do
          let world, here = turn.Before, turn.Before.PartyLocation
          if not (turn.Page.Events |> List.exists (fun event -> event.IsPartyMoved || event.IsFightBegan)) then
              let isHere who = world.Characters.TryFind who |> Option.exists (fun person -> person.Location = here)
              let at =
                  [ for event in turn.Page.Events do
                        match event with
                        | TagSet(Location place, _) -> "tag", place
                        | CharacterMoved(who, toward) when isHere who -> "person", toward
                        | DescriptionUpdated(Location place, _) -> "text", place
                        | _ -> ()
                    for rejected in turn.Page.Rejected do
                        match rejected.Op with
                        | TransferItem(_, toward) when world.Locations.ContainsKey(LocationId toward) -> "thing refused", LocationId toward
                        | _ -> () ]
                  |> List.filter (fun (_, place) -> place <> here && world.Locations.ContainsKey place)
              for (why, place) in at |> List.distinctBy snd do
                  let isNamed = not (Set.intersect (words (World.placeName world place)) (words turn.Page.Input)).IsEmpty
                  (why, isNamed), turn, place ]

File.WriteAllLines(
    out,
    [ for (why, isNamed), turn, place in rows do
          let flat (text: string) = text.Replace("\r", "").Replace("\n", " ").Replace("\t", " ")
          $"{why}\t{isNamed}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{World.placeName turn.Before turn.Before.PartyLocation}\t{World.placeName turn.Before place}\t{flat turn.Page.Input}\t{flat turn.Page.Beat}" ]
)

printfn $"{turns.Length} pages"
for key, group in rows |> List.groupBy (fun (key, _, _) -> key) do
    printfn $"{key}: {group.Length} pages, {group |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Before.PartyLocation) |> List.length} different"
