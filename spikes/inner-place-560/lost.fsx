// #560: for the labelled places (labels.tsv, by hand): which events of the plan waited at the outer place, and did they come while the party was in the inner one, later, or never. No model.
//   dotnet fsi spikes/inner-place-560/lost.fsx [rows]
// "Given" stories are those whose log shows an event told at its place (#469): there an event comes only where it waits.
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv")) |> Array.skip 1 |> Array.map _.Split('\t') |> List.ofArray

let rows =
    [ for run, rows in labels |> List.groupBy (fun row -> row[0]) do
          let stories = match RPGGen.Eval.StoryJudge.readStories $"{runs}/{run}" with Ok found -> found | Error error -> failwith error
          for row in rows do
              let turns = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[1]) |> fun story -> Saved.turns (run, story)
              let index = turns |> List.findIndex (fun turn -> string turn.Page.Number = row[2])
              let turn = turns[index]
              let made = turn.After.PartyLocation
              let outer = turn.After.Locations[made].Exits |> List.tryPick (fun way -> turn.Before.Locations.TryFind way.To)
              let isGiven = turns |> List.exists (fun turn -> Evolve.pageEvents turn.Page |> List.exists _.IsBeatGiven)
              match outer with
              | None -> ()
              | Some outer ->
                  let waits = StoryArc.atParty { turn.After with PartyLocation = outer.Id } |> List.map _.Key
                  let stay = turns |> List.skip index |> List.takeWhile (fun later -> later.After.PartyLocation = made) |> List.length
                  let reached some = some |> List.collect (fun (turn: Saved.Turn) -> Evolve.pageEvents turn.Page |> List.choose (function BeatReached(key, _) -> Some key | _ -> None))
                  let during = reached (turns |> List.skip (index + 1) |> List.truncate (stay - 1))
                  let after = reached (turns |> List.skip (index + stay))
                  let how key = if List.contains key during then "during" elif List.contains key after then "later" else "never"
                  {| Kind = row[3]; Run = run; Story = row[1]; Page = row[2]; Outer = outer.Name; Inner = turn.After.Locations[made].Name; Stay = stay; IsGiven = isGiven; Waits = waits |> List.map how; Left = turns.Length - index |} ]

for isGiven, rows in rows |> List.groupBy _.IsGiven do
    printfn "\n%s" (if isGiven then "Stories where events wait at their place" else "Older builds, or no event told")
    for kind, some in rows |> List.groupBy _.Kind do
        let waiting = some |> List.filter (fun row -> not row.Waits.IsEmpty)
        let count how = waiting |> List.sumBy (fun row -> row.Waits |> List.filter ((=) how) |> List.length)
        printfn "%-7s %3d places | %3d with an event outside, %4d pages in them | events: during %d, later %d, never %d" kind some.Length waiting.Length (waiting |> List.sumBy _.Stay) (count "during") (count "later") (count "never")

if fsi.CommandLineArgs |> Array.contains "rows" then
    for row in rows |> List.filter (fun row -> row.IsGiven && not row.Waits.IsEmpty) |> List.sortBy _.Kind do
        printfn "%s | %s %s p%s | %s > %s | stay %d of %d | %s" row.Kind row.Run row.Story row.Page row.Outer row.Inner row.Stay row.Left (String.concat "," row.Waits)
