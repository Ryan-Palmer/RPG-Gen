// The plotter's half of docs/design/plan-steps.md (#561): the stories that both runs have finished, side by side.
// No model. Usage: dotnet fsi spikes/plan-steps/plays.fsx <today's run folder> <new run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let private read (run: string) =
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Ok stories -> [ for scenario, seed, pages in stories -> (scenario, seed), pages ]
    | Error problem -> failwithf "%s: %A" run problem

let private sets = runs |> List.map read
let private shared = sets |> List.map (List.map fst >> Set.ofList) |> Set.intersectMany

for run, stories in List.zip runs sets do
    let stories = stories |> List.filter (fun (key, _) -> shared.Contains key)
    let own = stories |> List.map (fun (_, pages) -> PlotMetrics.notebookMarks pages)
    let worlds = stories |> List.map (snd >> Evolve.ofPages)
    let sum (count: PlotMetrics.NotebookMarks -> int) = List.sumBy count own

    let names =
        [ for scenario, seed in shared -> $"  {scenario} s{seed} " ]

    let failed =
        File.ReadAllLines(Path.Combine(run, "log.txt"))
        |> Array.filter (fun line -> line.Contains "NO PLOT" && names |> List.exists line.StartsWith)

    printfn "%s: %d stories, %d pages" (Path.GetFileName run) stories.Length (stories |> List.sumBy (snd >> List.length))

    printfn
        "  steps %d, missing %d, scenes answered %d, clues found %d, secrets earned %d, leak pages %d, echo pages %d"
        (sum _.PlotSteps)
        (sum _.MissingPlotSteps)
        (sum _.ScenesAnswered)
        (sum _.CluesFound)
        (sum _.SecretsEarned)
        (sum _.SecretLeakPages)
        (sum _.NoteEchoPages)

    printfn
        "  at the end: open secrets %d, earned %d, scenes %d, aims standing %d, owned %d, agendas %d"
        (worlds |> List.sumBy (_.Notebook.Secrets >> List.filter _.EarnedOn.IsNone >> List.length))
        (worlds |> List.sumBy (_.Notebook.Secrets >> List.filter _.EarnedOn.IsSome >> List.length))
        (worlds |> List.filter _.Notebook.Scene.IsSome |> List.length)
        (worlds |> List.sumBy (_.Notebook >> Notebook.runningClocks >> List.length))
        (worlds |> List.sumBy (_.Notebook >> Notebook.runningClocks >> List.filter (snd >> _.Owner.IsSome) >> List.length))
        (worlds |> List.sumBy _.Notebook.Agendas.Count)

    printfn "  problems in the log %d" failed.Length
    failed |> Array.iter (printfn "%s")
