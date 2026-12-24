// #400, section 6: the check for a blow nobody rolled (`ToldBlows`) against the blind reader's sheet (no model). Usage:
//   dotnet fsi spikes/round-pages-400/blows.fsx <head run> <new run> <key.tsv> <sheet.tsv>
// The key and the pages come from noblow.fsx with the same runs; the sheet is the reader's.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ head; fresh; keyFile; sheetFile ] ->
    let columns (file: string) = File.ReadAllLines file |> Array.toList |> List.map _.Split('\t') |> List.filter (fun row -> row.Length > 1)
    let read = columns sheetFile |> List.map (fun row -> row[0].TrimStart('\uFEFF'), row[1]) |> Map.ofList
    let labels = columns keyFile |> List.map (fun row -> (row[1], row[2], int row[3], row[4]), read[row[0]]) |> Map.ofList

    let judged =
        [ for arm, run in [ "head", head; "new", fresh ] do
              match Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" with
              | Error error -> failwithf "%A" error
              | Ok stories ->
                  for scenario, _, pages in stories do
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for before, page in List.zip (List.truncate pages.Length worlds) pages do
                          let after = Evolve.fold before (Evolve.pageEvents page)

                          match before.Combat |> Option.orElse after.Combat with
                          | Some combat when page.Round.IsSome ->
                              let told = ToldBlows.find before combat page.Rolls page.Actions page.Narration

                              for who in combat.Order |> List.map _.Id do
                                  match labels.TryFind(arm, scenario, page.Number, Id.character who) with
                                  | Some label ->
                                      let place = told |> List.tryFind (fun blow -> blow.Who = who) |> Option.map _.At
                                      $"{arm} {scenario} p{page.Number} {Id.character who}", label, place, page.Narration
                                  | None -> ()
                          | _ -> () ]

    for (label, isTold), found in judged |> List.groupBy (fun (_, label, place, _) -> label, place.IsSome) |> List.sort do
        printfn "reader %s, code %s: %d" label (if isTold then "alarm" else "silent") found.Length

    for name, label, place, text in judged do
        match label, place with
        | "yes", None
        | "unsure", _ -> printfn "%s (%s, %s)" name label (if place.IsSome then "alarm" else "silent")
        | "yes", Some _ -> ()
        | _, Some at -> printfn "FALSE %s: ...%s..." name (text.Substring(max 0 (at - 80), min 170 (text.Length - max 0 (at - 80))).Replace('\n', ' '))
        | _ -> ()
| _ -> printfn "usage: blows.fsx <head run> <new run> <key.tsv> <sheet.tsv>"
