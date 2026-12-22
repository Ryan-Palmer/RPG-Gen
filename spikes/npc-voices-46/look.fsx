// Print a run's pages with who is present, to read and label (#46).
//   dotnet fsi look.fsx <run folder> <scenario/seed,...>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let wanted = args[1].Split ','

match Images.readSet (System.IO.Path.Combine(args[0], "pages.jsonl")) with
| Error error -> eprintfn $"{error}"
| Ok stories ->
    for scenario, seed, pages in stories do
        if wanted[0] = "all" || Array.contains $"{scenario}/{seed}" wanted then
            printfn $"===== {scenario}/{seed}"

            for page in pages do
                let world = pages |> List.filter (fun before -> before.Number <= page.Number) |> Evolve.ofPages

                let here =
                    PlayersView.present world
                    |> List.map (fun person -> (if List.contains person.Id world.Party then "*" else "") + person.Name)
                    |> String.concat ", "

                printfn $"\n[{page.Number}] <{here}>  > {page.Input}\n{page.Narration}"
