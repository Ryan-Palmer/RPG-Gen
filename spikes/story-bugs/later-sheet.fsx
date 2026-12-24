// Mark 5 of #433: page 0 and pages 3 to 7 of the whole stories, as mixed sheets for blind readers. No model.
//   dotnet fsi spikes/story-bugs/later-sheet.fsx <runs folder> <older run,...> <new run,...> <sheets folder> <key.tsv> <number of sheets>
#load "saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs

let entries =
    [ for arm, names in [ "old", args[2]; "new", args[3] ] do
          for name in names.Split ',' do
              match StoryJudge.readStories (Path.Combine(args[1], name)) with
              | Error problem -> failwith $"{name}: {problem}"
              | Ok stories ->
                  for story in stories do
                      match (Evolve.ofPages [ List.head story.Pages ]).Arc with
                      | Some arc when arc.Opening.Situation <> "" -> arm, name, story, arc.Opening.Situation
                      | _ -> () ]
    |> List.randomShuffleWith (Random 4331)
    |> List.mapi (fun index entry -> $"t%03d{index + 1}", entry)

let written (page: Page) =
    let words = if page.Number = 0 then "" else $"THE PLAYER WROTE: {page.Input}\n"
    $"--- PAGE {page.Number}\n{words}{page.Narration}\n"

entries
|> List.splitInto (int args[6])
|> List.iteri (fun index part ->
    let texts =
        [ for id, (_, _, story, event) in part do
              let pages = story.Pages |> List.filter (fun page -> page.Number = 0 || (page.Number >= 3 && page.Number <= 7))
              let body = pages |> List.map written |> String.concat "\n"
              $"=== {id}\nTHE OPENING'S EVENT: {event}\n\n{body}" ]

    let folder = Directory.CreateDirectory(Path.Combine(args[4], string (index + 1))).FullName
    File.WriteAllText(Path.Combine(folder, "sheet.txt"), String.concat "\n" texts))

File.WriteAllLines(args[5], entries |> List.map (fun (id, (arm, run, story, _)) -> $"{id}\t{arm}\t{run}\t{story.Scenario}\t{story.Seed}"))
printfn $"%A{entries |> List.countBy (fun (_, (arm, _, _, _)) -> arm)}"
