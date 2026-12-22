// #288 offline (no model). Per turn page of story runs: clues on offer, clues found, the input and its checks, as TSV.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/looks.fsx <run> [<run>...]
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error problem -> printfn "%A" problem
    | Ok stories ->
        for name, seed, story in stories do
            let worlds = story |> List.scan (fun w p -> Evolve.fold w (Evolve.pageEvents p)) Evolve.empty
            for i, (before, page) in List.indexed (List.zip (List.truncate story.Length worlds) story) do
                if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
                    let offered = Notebook.cluesOnOffer before page.Number
                    let after = worlds[i + 1]
                    let found =
                        after.Notebook.Secrets
                        |> List.sumBy (fun s -> s.Clues |> List.filter (fun c -> c.FoundOn = Some page.Number) |> List.length)
                    let clue (s: string) = s.Replace("\t", " ").Replace("\n", " ")
                    printfn "%s\t%s\t%d\t%d\t%d\t%d\t%s\t%A" run name seed page.Number offered.Length found (clue page.Input) (page.Actions |> List.map (fun a -> (sprintf "%A" a).Replace("\n", " ")))
