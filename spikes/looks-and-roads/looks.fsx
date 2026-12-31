/// Every new description that a saved page gave to somebody: whose, alive or dead, what it was and what it became. No model.
/// `dotnet fsi spikes/looks-and-roads/looks.fsx <out.tsv> <folder>...`: every pages.jsonl below the folders. The rows are for a person to read.
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
let oneLine (text: string) = text.Replace("\t", " ").Replace("\n", " ").Replace("\r", " ")

let rowsOf file =
    try
        [ for story, pages in read file do
              let folded = pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty
              for page, before in List.zip pages (List.truncate pages.Length folded) do
                  let worlds = page.Events |> List.scan (fun world event -> Evolve.fold world [ event ]) before
                  yield page.Beat + page.Summary, None
                  for event, world in List.zip page.Events (List.truncate page.Events.Length worlds) do
                      match event with
                      | DescriptionUpdated(EntityRef.Character id, text) when page.Number > 0 ->
                          match world.Characters.TryFind id with
                          | Some who ->
                              let kind = if List.contains id world.Party then "hero" elif who.Life = Dead then "dead" else "person"
                              yield page.Beat + page.Summary, Some(kind, $"{Path.GetRelativePath(arguments[1], file)} {story} p{page.Number}", who.Name, who.Visual, who.Description, text, page.Beat)
                          | None -> ()
                      | _ -> () ]
    with error -> eprintfn "%s: %s" file error.Message; []

let all = files |> Array.Parallel.map rowsOf
let found = all |> Seq.collect id |> Seq.toList
printfn "%d files, %d pages, %d different" files.Length (found |> List.filter (snd >> _.IsNone) |> List.length) (found |> List.map fst |> List.distinct |> List.length)
let rows = found |> List.choose snd
let different = rows |> List.distinctBy (fun (_, _, name, _, _, text, _) -> name, text)
printfn "all %A" (rows |> List.countBy (fun (kind, _, _, _, _, _, _) -> kind))
printfn "different %A" (different |> List.countBy (fun (kind, _, _, _, _, _, _) -> kind))
File.WriteAllLines(arguments.Head, different |> List.map (fun (kind, at, name, visual, old, text, beat) -> [ kind; at; name; visual; old; text; beat ] |> List.map oneLine |> String.concat "\t"))
