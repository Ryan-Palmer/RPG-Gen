// #400, section 6, limits c and d: every alarm of the check on round pages it was not written on, at most 60, and 100 turns
// with no attack where it is silent, mixed for one blind reader (no model). Usage:
//   dotnet fsi spikes/round-pages-400/unseen.fsx <out folder> <run not to use>[,<run not to use>...]
#load "turns.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
open Turns

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ out; seen ] ->
    Directory.CreateDirectory out |> ignore
    let seen = seen.Split ',' |> Set.ofArray
    let random = Random 400

    let judged =
        Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
        |> Array.toList
        |> List.sort
        |> List.filter (fun folder ->
            let run = Path.GetFileName folder
            String.CompareOrdinal(run, "20261216") > 0 && not (seen.Contains run) && File.Exists(Path.Combine(folder, "pages.jsonl")))
        |> List.collect (fun folder ->
            match (try Images.readSet (Path.Combine(folder, "pages.jsonl")) with error -> Error error.Message) with
            | Error _ -> []
            | Ok stories ->
                stories
                |> List.collect (fun (scenario, seed, pages) ->
                    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                    List.zip3 (List.truncate pages.Length worlds) pages (List.tail worlds)
                    |> List.collect (fun (before, page, after) ->
                        match before.Combat |> Option.orElse after.Combat with
                        | Some combat when page.Round.IsSome ->
                            let place = $"{Path.GetFileName folder}\t{scenario}\t{seed}\t{page.Number}"
                            let idle = turns (before, page, after)
                            let blamed = ToldBlows.withoutDice before combat page.Rolls page.Actions page.Narration

                            let alarms =
                                blamed
                                |> List.map (fun who ->
                                    let line =
                                        idle
                                        |> List.tryFind (fun turn -> turn.Who = who)
                                        |> Option.map _.Told
                                        |> Option.defaultValue $"{after.Characters[who].Name}: (struck no blow: fell, died or left before they could, or cast no spell that took effect)"

                                    true, place, who, line, page.Narration)

                            let silent =
                                idle
                                |> List.filter (fun turn -> not (List.contains turn.Who blamed))
                                |> List.map (fun turn -> false, place, turn.Who, turn.Told, page.Narration)

                            alarms @ silent
                        | _ -> [])))
        // A story saved in several runs is read once.
        |> List.distinctBy (fun (_, _, who, _, text) -> who, text)

    let alarms, silent = judged |> List.partition (fun (isAlarm, _, _, _, _) -> isAlarm)
    let pick count rows = rows |> List.sortBy (fun _ -> random.Next()) |> List.truncate count
    printfn "%d alarms, %d silent turns" alarms.Length silent.Length

    let sheet = pick 60 alarms @ pick 100 silent |> List.sortBy (fun _ -> random.Next())

    let texts =
        sheet
        |> List.mapi (fun index (_, _, _, line, text) -> $"=== t{index + 1:D3}\nTURN t{index + 1:D3} {line}\nTHE PAGE:\n{text}\n")

    File.WriteAllText(Path.Combine(out, "pages.txt"), String.concat "\n" texts)

    File.WriteAllLines(
        Path.Combine(out, "..", Path.GetFileName out + "-key.tsv"),
        sheet |> List.mapi (fun index (isAlarm, place, who, _, _) -> $"t{index + 1:D3}\t{isAlarm}\t{place}\t{Id.character who}")
    )
| _ -> printfn "usage: unseen.fsx <out folder> <run not to use>[,...]"
