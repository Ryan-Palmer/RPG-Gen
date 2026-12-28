// #383, part 2: the danger questions as the run kept them (calls.jsonl), about the plan's foe of each point: does the page show
// a threat (threatcheck), and is the foe an enemy on it (enemycheck). Both orders must give YES at 0.8. No model.
// dotnet fsi asked.fsx <run folder name>
open System.IO
open System.Text.Json

let foes =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "foes.tsv")) do
          let cells = line.Trim().Split '\t'
          cells[0], cells[2] ]

let folder = Path.Combine("I:/Repos/RPGGen/evals/runs", fsi.CommandLineArgs[1], "stories")

let rows =
    [ for scenario, name in foes do
          let calls =
              [ for line in File.ReadAllLines(Path.Combine(folder, $"{scenario}-s1", "calls.jsonl")) do
                    let call = JsonDocument.Parse(line).RootElement
                    let stage = call.GetProperty("Stage").GetString()

                    if (stage = "threatcheck" || stage = "enemycheck") && call.GetProperty("Question").GetString().Contains $"Character: {name}" then
                        // "NO 0.99, YES 0.01"
                        let yes =
                            match call.TryGetProperty "Odds" with
                            | true, odds ->
                                odds.GetString().Split ','
                                |> Array.map (fun one -> one.Trim().Split ' ')
                                |> Array.tryFind (fun one -> one[0] = "YES")
                                |> Option.map (fun one -> float one[1])
                                |> Option.defaultValue 0.0
                            | _ -> nan

                        (call.GetProperty("Number").GetInt32(), stage), yes ]
              |> List.groupBy fst
              |> List.map (fun ((page, stage), group) -> page, stage, group |> List.map snd)

          for page, stage, odds in calls do
              scenario, name, page, stage, odds ]

for scenario, name, page, stage, odds in rows do
    printfn "%s %s p%d %s %A" scenario name page stage (odds |> List.map (fun one -> System.Math.Round(one, 2)))

for stage in [ "threatcheck"; "enemycheck" ] do
    let these = rows |> List.filter (fun (_, _, _, one, _) -> one = stage)
    let sure = these |> List.filter (fun (_, _, _, _, odds) -> odds |> List.forall (fun one -> one >= 0.8))
    printfn "%s: asked on %d pages, sure on %d" stage these.Length sure.Length
