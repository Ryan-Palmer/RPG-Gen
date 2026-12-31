/// Every way that a saved story measured: its miles, the words of its label, and the places at its ends. No model.
/// `dotnet fsi spikes/looks-and-roads/ways.fsx <out.tsv> <folder>...`: stories saved as the server does, and the runs' pages.
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
let storiesOf (file: string) =
    let folder = Path.GetDirectoryName file
    if File.Exists(Path.Combine(folder, "story.json")) then
        match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> [ "", story.Pages ]
        | Error why -> eprintfn "%s: %A" file why; []
    else read file
let rowsOf file =
    try
        [ for story, pages in storiesOf file do
              if pages |> List.exists (fun page -> Evolve.pageEvents page |> List.exists _.IsWayMeasured) then
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
                  for page, world in List.zip pages worlds do
                      for event in Evolve.pageEvents page do
                          match event with
                          | WayMeasured way when world.Locations.ContainsKey way.One && world.Locations.ContainsKey way.Other ->
                              let one, other = world.Locations[way.One], world.Locations[way.Other]
                              let label (from: Location) (toward: Location) = from.Exits |> List.tryFind (fun exit -> exit.To = toward.Id) |> Option.map _.Label |> Option.defaultValue "-"
                              let inTime = pages |> List.filter (fun later -> later.Number > page.Number) |> List.length
                              yield [ string way.Miles; string way.Terrain; one.Name; label one other; other.Name; label other one; one.Description; other.Description; (if page.Number = 0 then "opening" else "later"); $"{Path.GetFileName(Path.GetDirectoryName file)} {story} p{page.Number}" ]
                          | _ -> () ]
    with error -> eprintfn "%s: %s" file error.Message; []
let all = files |> Array.Parallel.map rowsOf
let rows = all |> Seq.collect id |> Seq.distinctBy (fun (row: string list) -> row[0], row[2], row[3], row[4]) |> Seq.toList
File.WriteAllLines(arguments.Head, rows |> List.map (List.map (fun text -> text.Replace("\n", " ").Replace("\r", " ").Replace("\t", " ")) >> String.concat "\t"))
printfn "%d different measured ways" rows.Length
printfn "%A" (rows |> List.countBy (fun row -> let miles = int row[0] in (row[8], (if miles <= 2 then "a 1-2" elif miles <= 10 then "b 3-10" else "c more"))) |> List.sort)
