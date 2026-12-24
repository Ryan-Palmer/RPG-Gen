// #403: the count again, each sampled roll weighted by how often it was rolled on the saved pages (draw.fsx takes each input,
// hero and kind once, and the set lines come back in every run). Same runs as the draw. No model.
//   dotnet fsi spikes/needless-403/weigh.fsx <runs folder> <out folder of draw.fsx>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let oneLine (text: string) = text.Replace('\t', ' ').Replace("\r", "").Replace('\n', ' ')
let kindName check =
    match check with
    | SkillCheck skill -> $"{skill}"
    | AbilityCheck ability -> $"plain {ability}"
    | SavingThrow ability -> $"{ability} save"

let stories =
    Directory.GetDirectories runs
    |> Array.filter (fun path ->
        let run = Path.GetFileName path |> string
        File.Exists(Path.Combine(path, "pages.jsonl")) && System.String.CompareOrdinal(run, "20261221") >= 0 && System.String.CompareOrdinal(run, "20261223-212") < 0
        && not (run.Contains "-228-") && not (run.Contains "-286-"))
    |> Array.Parallel.collect (fun path -> match Images.readSet (Path.Combine(path, "pages.jsonl")) with | Ok read -> List.toArray read | Error _ -> [||])

let inputs = File.ReadAllText(Path.Combine(folder, "read.txt")).Split("## ") |> Array.filter ((<>) "") |> Array.map (fun text -> (text.Substring(text.IndexOf "PLAYER:" + 7).Split('\n')[0]).Trim().ToLowerInvariant())

/// Only pages whose words are in the sample are folded.
let sampled = Set.ofArray inputs

let rolls =
    stories
    |> Array.Parallel.collect (fun (_, _, pages) ->
        let pages = List.toArray pages
        [| for index in 1 .. pages.Length - 1 do
             if sampled.Contains((oneLine pages[index].Input).Trim().ToLowerInvariant()) then
               let page = pages[index]
               let party = (pages |> Seq.truncate index |> Seq.toList |> Evolve.ofPages).Party
               for roll in page.Rolls do
                   match roll with
                   | Checked(actor, check, _, _, success) when List.contains actor party ->
                       (oneLine page.Input).ToLowerInvariant(), Id.character actor, (match check with SavingThrow _ -> "save" | _ -> "check"), kindName check
                   | Contested(actor, _, _, _, _) when List.contains actor party ->
                       match page.Actions |> List.tryPick (fun action -> match action.Kind with | Contest(check, _, _) when action.Actor = actor -> Some check | _ -> None) with
                       | Some check -> (oneLine page.Input).ToLowerInvariant(), Id.character actor, "contest", kindName check
                       | None -> ()
                   | _ -> () |])

let times = rolls |> Array.countBy id |> Map.ofArray
printfn "rolls on pages with sampled words: %d" rolls.Length
let labelled =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "tuning.tsv")) do
          let row = line.Trim().Split '\t'
          if row[5] <> "unrolled" then
              let needs (answer: string) = answer.StartsWith "yy"
              let verdict = match needs row[8], needs row[9] with | false, false -> "needless" | true, true -> "fair" | _ -> "split"
              let found = times |> Map.tryPick (fun (input, actor, group, kind) count -> if input.Trim() = inputs[int row[0] - 1] && actor = row[4] && group = row[5] && kind = row[6] then Some count else None)
              row[2], verdict, found ]
printfn "not found: %d" (labelled |> List.filter (fun (_, _, found) -> found.IsNone) |> List.length)
let weighed = labelled |> List.choose (fun (story, verdict, found) -> found |> Option.map (fun count -> story, verdict, float count))
let share lines = (lines |> List.sumBy (fun (_, verdict, count) -> if verdict = "needless" then count else 0.)) / (lines |> List.sumBy (fun (_, _, count) -> count))
for verdict, lines in weighed |> List.groupBy (fun (_, verdict, _) -> verdict) do printfn "%s: lines %d, rolls %.0f" verdict lines.Length (lines |> List.sumBy (fun (_, _, count) -> count))
let groups = weighed |> List.groupBy (fun (story, _, _) -> story) |> List.map snd |> List.toArray
let rng = System.Random 403
let shares = [| for _ in 1..4000 -> share [ for _ in groups do yield! groups[rng.Next groups.Length] ] |] |> Array.sort
printfn "needless share of rolls %.1f%% (%.0f-%.0f%%)" (100. * share weighed) (100. * shares[100]) (100. * shares[3899])
