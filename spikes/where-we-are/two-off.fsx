/// How often do typed words go to a place that the players know, have not been to, and that no way from here leads to? No model.
///   dotnet fsi spikes/where-we-are/two-off.fsx <runs> <first stamp> <out.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> System.String.CompareOrdinal(run, first) >= 0 && System.Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone)
    |> List.ofSeq

let visited (turn: Saved.Turn) = turn.Earlier |> Seq.collect _.Events |> Evolve.visited

let isTwoOff (turn: Saved.Turn) place =
    match Travel.maySetOut (PlayersView.seenOnMap turn.Earlier turn.Before) (visited turn) place with
    | Error Travel.NotNextToHere -> true
    | _ -> false

/// Is there a way there over the ways that the players know, and through how many places?
let steps (turn: Saved.Turn) place =
    let seen = (PlayersView.seenOnMap turn.Earlier turn.Before).World
    let rec go reached frontier count =
        if Set.contains place frontier then Some count
        elif Set.isEmpty frontier then None
        else
            let next =
                frontier
                |> Seq.choose seen.Locations.TryFind
                |> Seq.collect _.Exits
                |> Seq.filter (fun way -> not (way.Tags.Contains "locked"))
                |> Seq.map _.To
                |> Set.ofSeq
            go (reached + next) (next - reached) (count + 1)
    go (Set.singleton turn.Before.PartyLocation) (Set.singleton turn.Before.PartyLocation) 0

let rows =
    [ for turn in turns do
          let named = PartyMove.walkFor turn.Earlier turn.Before turn.Page.Input |> Option.filter (isTwoOff turn)
          let isKnown place = not ((PlayersView.seenOnMap turn.Earlier turn.Before).Unknown.Contains place)
          match named with
          | Some place when isKnown place -> "named", turn, place
          | _ ->
              // In other words: the check of #502 speaks, and the log goes to such a place.
              let went = turn.After.PartyLocation
              if went <> turn.Before.PartyLocation && turn.Before.Locations.ContainsKey went && isKnown went && isTwoOff turn went then
                  let players = Sought.known turn.Earlier turn.Before
                  (if (Sought.find turn.Earlier players turn.Page.Input).IsSome then "other words" else "log only"), turn, went ]

File.WriteAllLines(
    out,
    [ for kind, turn, place in rows do
          let name = World.placeName turn.Before
          let ended = World.placeName turn.After turn.After.PartyLocation
          let log = if turn.After.PartyLocation = place then "there" elif turn.After.PartyLocation = turn.Before.PartyLocation then "stays" else ended
          let flat (text: string) = text.Replace("\n", " ").Replace("\t", " ")
          let ways = match steps turn place with Some count -> string count | None -> "none"
          $"{kind}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{name turn.Before.PartyLocation}\t{name place}\t{ways}\t{log}\t{flat turn.Page.Input}\t{flat turn.Page.Narration}" ]
)

let distinct = rows |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Before.PartyLocation)
printfn $"{turns.Length} pages outside a fight, {(turns |> List.distinctBy (fun turn -> turn.Page.Input)).Length} different lines"
for kind, group in rows |> List.groupBy (fun (kind, _, _) -> kind) do
    let different = distinct |> List.filter (fun (other, _, _) -> other = kind) |> List.length
    printfn $"{kind}: {group.Length} pages, {different} different"
printfn "found by the check of #502: %d" (turns |> List.filter (fun turn -> (Sought.find turn.Earlier (Sought.known turn.Earlier turn.Before) turn.Page.Input).IsSome) |> List.length)
