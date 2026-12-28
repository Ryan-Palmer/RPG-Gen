// The unseen pages for the follow design (#383): stretches of eight pages from saved stories that no design of #383 has read.
// Ids only. No model.
//   dotnet fsi spikes/signs-383/draw-follow.fsx <runs folder> <first run stamp> <last run stamp> <used.txt> <questions.tsv> <played.tsv>
#load "../story-bugs/saved.fsx"
open System
open System.IO

let args = fsi.CommandLineArgs
// Runs named in a file about signs or dangers (#383, #286, #472, #501, #570): spent.
let used = File.ReadAllLines args[4] |> Set.ofArray
let isSpent (run: string) = used.Contains run || run.Contains "383"

let firstBeat (run, story) = Saved.turns (run, story) |> List.tryHead |> Option.map _.Page.Beat
let all = Saved.stories args[1] |> List.ofSeq

// A spent story played on from a saved page is saved again under another run: known by its first beat.
let spentBeats = all |> List.filter (fun (run, _) -> isSpent run) |> List.choose firstBeat |> Set.ofList

let stories =
    [ for run, story in all do
          if String.CompareOrdinal(run, args[2]) > 0 && String.CompareOrdinal(run, args[3]) < 0 && not (isSpent run) then
              let turns = Saved.turns (run, story)
              let isFight (turn: Saved.Turn) = turn.Before.Combat.IsSome || turn.After.Combat.IsSome
              let calm = turns |> List.windowed 8 |> List.filter (List.exists isFight >> not)
              match calm, turns with
              | stretch :: _, first :: _ when not (spentBeats.Contains first.Page.Beat) -> run, story.Scenario, story.Seed, stretch.Head.Page.Number, first.Page.Beat
              | _ -> () ]
    // A story told again from a saved page has the same beginning.
    |> List.distinctBy (fun (_, _, _, _, beat) -> beat)

let shuffled = Array.ofList stories
Random(3838).Shuffle shuffled
printfn $"{stories.Length} stories, {stories |> List.distinctBy (fun (_, scenario, _, _, _) -> scenario) |> List.length} scenarios"
let write (file: string) rows = File.WriteAllLines(file, rows |> List.map (fun (run, scenario, seed, page, _) -> $"{run}\t{scenario}\t{seed}\t{page}"))
let rows = List.ofArray shuffled
rows |> List.truncate 30 |> write args[5]
rows |> List.skip (min 30 rows.Length) |> List.truncate 60 |> write args[6]
