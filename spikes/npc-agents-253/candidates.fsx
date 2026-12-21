// #253: pages from saved runs where the words likely address someone present, with WHO as the sheet shows it, for
// choosing the reader's controls by hand (docs/design/npc-agents.md §11). No model.
//   dotnet fsi spikes/npc-agents-253/candidates.fsx <out.txt> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let talkWords = [ "ask"; "tell"; "say"; "speak"; "talk"; "greet"; "question"; "persuade"; "bargain"; "offer"; "buy"; "pay"; "threaten"; "convince"; "plead"; "haggle"; "hire" ]

/// WHO as the sheet shows it: name, concept, attitude, and the notebook's agenda if any.
let who (world: World) (person: Character) =
    let agenda =
        world.Notebook.Agendas.TryFind person.Id |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""

    $"{person.Name}: {person.Concept}. Attitude toward the party: {person.Attitude}.{agenda}"

let lines =
    [ for folder in List.tail args do
          match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
          | Error error -> failwith error
          | Ok stories ->
              for scenario, seed, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone && page.Input <> "" then
                          let world = worlds[index]
                          let lower = page.Input.ToLowerInvariant()

                          let named =
                              Npc.candidates world |> List.filter (fun person -> PlayersView.named person.Name page.Input)

                          let people =
                              match named with
                              | [] when talkWords |> List.exists lower.Contains -> Npc.candidates world |> List.truncate 1
                              | named -> named

                          for person in people |> List.truncate 1 do
                              yield
                                  $"### {Path.GetFileName folder} {scenario}/{seed} p{page.Number}\nINPUT: {page.Input}\nWHO: {who world person}\nNARRATION: {page.Narration}\n" ]

File.WriteAllText(List.head args, String.concat "\n" lines)
printfn "%d pages" lines.Length
