/// #399: the Hostile ones made on pages written since the creature question (#406) went live, each look once (no model).
///   dotnet fsi spikes/foe-aims-399/created.fsx <file>   -> <file>: name, concept, look, block (story text: out of the repo); prints counts
#load "items.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let made =
    [ for folder in Directory.GetDirectories runs do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok stories ->
                  for _, _, pages in stories do
                      for page in pages do
                          // Only a page that the question was asked on: a page copied from an older run has no such count.
                          if page.Timings.TryFind "creatureasked" |> Option.exists ((<) 0.0) then
                              let changed = page.Timings.TryFind "creaturechanged" |> Option.defaultValue 0.0 > 0.0

                              for event in page.Events do
                                  match event with
                                  | CharacterCreated foe when foe.Attitude = Hostile && foe.StatBlock.IsSome ->
                                      run, foe, changed
                                  | _ -> () ]
    |> List.distinctBy (fun (_, foe, _) -> foe.Concept, foe.StatBlock)

let line (text: string) = text.Replace('\n', ' ').Replace('\t', ' ')

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ out ] ->
    made
    |> List.mapi (fun index (run, foe, changed) -> $"{index + 1}\t{foe.StatBlock.Value}\t{changed}\t{line foe.Name}\t{line foe.Concept}\t{line foe.Visual}\t{run}")
    |> fun lines -> File.WriteAllLines(out, lines)

    printfn "%d foes; runs %d; blocks %A" made.Length (made |> List.distinctBy (fun (run, _, _) -> run) |> List.length) (made |> List.countBy (fun (_, foe, _) -> foe.StatBlock.Value) |> List.sortByDescending snd)
| other -> failwithf "unknown: %A" other
