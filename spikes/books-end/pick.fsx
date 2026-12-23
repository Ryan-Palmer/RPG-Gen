// #288 step 1 (docs/design/books-end.md §7). No model. The saved pages where act 1's front has just filled: the plot
// step after page N left "Meanwhile <last step>", so the next page would be told of the outcome as happening away.
// One start a story, in an order fixed by the seed, to <out.json>. Needs `dotnet build RPGGen.slnx`.
// dotnet fsi spikes/books-end/pick.fsx <out.json>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let names =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          for scenario in Runner.loadScenarios folder do
              if not scenario.Player.IsScripted then scenario.Name ]
    |> Set.ofList

let candidates =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")
          let run = Path.GetFileName folder

          if File.Exists file && not (run.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      if names.Contains name && (Evolve.ofPages pages).Arc.IsSome then
                          let worlds =
                              pages
                              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                              |> List.tail

                          let filled =
                              List.zip pages worlds
                              |> List.tryPick (fun (page, world) ->
                                  match world.Arc |> Option.bind StoryArc.current with
                                  | Some act when
                                      act.Number = 1
                                      && world.Combat.IsNone
                                      && not (World.partyDead world)
                                      && world.Notebook.Pending |> List.contains (Meanwhile(List.last act.Front.Steps))
                                      ->
                                      Some(page.Number, List.last act.Front.Steps)
                                  | _ -> None)

                          match filled with
                          | Some(number, outcome) ->
                              yield
                                  {| Run = run
                                     Scenario = name
                                     Seed = seed
                                     Page = number
                                     Outcome = outcome |}
                          | None -> () ]

let random = Random 288
let shuffled = candidates |> List.sortBy (fun _ -> random.Next())
printfn "%d candidates, %d distinct outcomes" shuffled.Length (shuffled |> List.distinctBy _.Outcome |> List.length)
let chosen = shuffled |> List.distinctBy _.Outcome |> List.truncate 48
File.WriteAllText(fsi.CommandLineArgs[1], JsonSerializer.Serialize(chosen, JsonSerializerOptions(WriteIndented = true)))
chosen |> List.iteri (fun index one -> printfn "%d. %s" (index + 1) one.Outcome)
