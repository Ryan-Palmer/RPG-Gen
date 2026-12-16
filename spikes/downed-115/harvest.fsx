// #115: every round page with a party member down all round, from saved story runs, as JSONL for labelling.
// Usage: dotnet fsi spikes/downed-115/harvest.fsx <out.jsonl> <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let output, folders = List.head args, List.tail args

let rows =
    [ for folder in folders do
          let run = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

          let saved =
              File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
              |> Array.toList
              |> List.choose (fun line -> Json.deserialize<Runner.SavedPage> line |> Result.toOption)

          for (scenario, seed), lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
              let pages = lines |> List.map _.Page

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  match page.Round, Metrics.combatOn worlds[index - 1] worlds[index] with
                  | Some _, Some combat ->
                      for id in Metrics.downAllRound worlds[index - 1] worlds[index] combat do
                          let name = worlds[index].Characters[id].Name
                          let hit = not (Metrics.downedActing worlds[index] [ id ] page.Narration).IsEmpty

                          yield
                              {| Run = run
                                 Scenario = scenario
                                 Seed = seed
                                 Page = index
                                 Name = name
                                 Heuristic = hit
                                 Input = page.Input
                                 Beat = page.Beat
                                 Narration = page.Narration |}
                  | _ -> () ]

File.WriteAllLines(output, rows |> List.map (fun row -> System.Text.Json.JsonSerializer.Serialize row))
printfn "%d rows, %d heuristic hits" rows.Length (rows |> List.filter _.Heuristic |> List.length)

for run, group in rows |> List.groupBy _.Run do
    printfn "%s: %d/%d" run (group |> List.filter _.Heuristic |> List.length) group.Length
