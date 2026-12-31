/// Lines that go by a way's own words ("up the stairs") and not by a place's name (second evening, find 2). No model.
///   dotnet fsi spikes/where-we-are/ways.fsx <runs> <first stamp> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) >= 0 && Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone && turn.Page.Round.IsNone)
    |> List.ofSeq

let flat (text: string) = text.Replace("\r", "").Replace("\n", " ").Replace("\t", " ")
let stair = Regex(@"\b(up|down)(?: the| those| these)?(?: [\w'-]+)? (?:stairs?|steps|ladder|staircase|stairway)\b|\b(?:up|down)stairs\b", RegexOptions.IgnoreCase)

let rows =
    [ for turn in turns do
          let world, input = turn.Before, turn.Page.Input
          let exits = world.Locations[world.PartyLocation].Exits
          let own = exits |> List.filter (fun way -> Regex.IsMatch(way.Label, @"^(up|down|through|across|over|into|along|out|in|past|under|behind|around)\b", RegexOptions.IgnoreCase) && input.Contains(way.Label, StringComparison.OrdinalIgnoreCase))
          let kind = if not own.IsEmpty then "label" elif stair.IsMatch input then "stairs" else ""
          if kind <> "" then
              let ways = exits |> List.map (fun way -> way.Label + " => " + World.placeName world way.To) |> String.concat "; "
              let went = if turn.After.PartyLocation = world.PartyLocation then "STAYED" else World.placeName turn.After turn.After.PartyLocation
              kind, went, turn, ways ]
    |> List.distinctBy (fun (_, _, turn, _) -> turn.Page.Input, turn.Before.PartyLocation)

let line (kind: string, went, turn: Saved.Turn, ways) =
    let here = World.placeName turn.Before turn.Before.PartyLocation
    String.concat "\t" [ kind; went; here; flat turn.Page.Input; ways; turn.Run + " " + turn.Story + " " + string turn.Page.Number ]

File.WriteAllLines(out, rows |> List.map line)
let counts = rows |> List.countBy (fun (kind, went, _, _) -> kind, (went = "STAYED"))
printfn $"{turns.Length} pages, %A{counts}"

// What is walked by the stairs, after "now" or "then", or past one of the dead that the words may name (31 December).
for turn in turns |> List.distinctBy (fun turn -> turn.Page.Input, turn.Before.PartyLocation) do
    let world, input = turn.Before, turn.Page.Input
    let walk words = PartyMove.walkFor turn.Earlier world words
    let isPrefixed = Regex.IsMatch(input, @"^\W*(?:and )?(?:now|then|so)\b", RegexOptions.IgnoreCase)
    let isPastDead = World.present world |> List.exists (fun person -> person.Life = Dead && Cues.namesSomeone person.Name (Id.character person.Id) input)

    let found =
        match walk input with
        | Some place when isPrefixed || isPastDead -> Some("words", place)
        | Some _ -> None
        | None -> PartyMove.byStairs world input |> Option.bind walk |> Option.map (fun place -> "stairs", place)

    match found with
    | Some(kind, place) ->
        printfn $"{kind}: {World.placeName world world.PartyLocation} => {World.placeName world place} (log {World.placeName turn.After turn.After.PartyLocation}) | {flat input}"
    | None -> ()
