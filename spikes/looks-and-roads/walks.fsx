/// Every saved page with one move over a way that nobody had measured, and the time it took. No model.
/// `dotnet fsi spikes/looks-and-roads/walks.fsx <out.tsv> <folder>...`
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
/// A story as the server saves it holds events in other files too, which `Store.load` joins.
let storiesOf (file: string) =
    let folder = Path.GetDirectoryName file
    if File.Exists(Path.Combine(folder, "story.json")) then
        match RPGGen.Engine.Store.load (RPGGen.Engine.Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> [ "", story.Pages ]
        | Error _ -> []
    else read file
let rowsOf file =
    try
        [ for story, pages in storiesOf file do
              let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              for page, (before, after) in List.zip pages (List.pairwise folded) do
                  let moves = page.Events |> List.choose (function PartyMoved(toward, _) -> Some toward | _ -> None)
                  match moves with
                  | [ toward ] when page.Number > 0 && before.Combat.IsNone && not (page.Events |> List.exists (fun event -> event.IsLongRestEnded)) ->
                      let minutes = page.Events |> List.sumBy (function TimeAdvanced minutes -> minutes | _ -> 0)
                      let measured = page.Events |> List.tryPick (function WayMeasured way -> Some way | _ -> None)
                      let known = before.Ways |> List.exists (fun way -> way.Joins before.PartyLocation toward)
                      let wasThere = before.Locations.ContainsKey toward
                      let here, there = before.Locations[before.PartyLocation], after.Locations[toward]
                      let label = here.Exits |> List.tryFind (fun exit -> exit.To = toward) |> Option.map _.Label |> Option.defaultValue "-"
                      yield page.Beat, [ string minutes; (match measured with Some way -> $"{way.Miles}{way.Terrain}" | None -> "-"); (if known then "known" else "unmeasured"); (if wasThere then "old" else "new"); here.Name; there.Name; label; page.Input.Replace("\n", " "); page.Beat.Replace("\n", " "); $"{Path.GetRelativePath(arguments[1], file)} {story} p{page.Number}" ]
                  | _ -> () ]
    with error -> eprintfn "%s: %s" file error.Message; []
let all = files |> Array.Parallel.map rowsOf
let rows = all |> Seq.collect id |> Seq.distinctBy fst |> Seq.map snd |> Seq.toList
File.WriteAllLines(arguments.Head, rows |> List.map (String.concat "\t"))
printfn "%d different walks" rows.Length
let band minutes = if minutes < 10 then "a <10" elif minutes < 30 then "b 10-29" elif minutes < 60 then "c 30-59" elif minutes < 120 then "d 60-119" else "e 120+"
for key, group in rows |> List.groupBy (fun row -> row[2], row[1] <> "-") |> List.sortBy fst do
    printfn "%A %A" key (group |> List.countBy (fun row -> band (int row[0])) |> List.sort)
