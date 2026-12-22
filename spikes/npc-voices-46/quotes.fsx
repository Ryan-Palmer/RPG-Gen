// Every saved page that quotes someone, with who is present (#46). dotnet fsi quotes.fsx <runs folder> <out file>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let quote = Regex "[\"“][^\"“”]+[\"”]"

let found =
    Directory.GetDirectories args[0]
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.sort
    |> List.ofArray
    |> List.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> []
        | Ok stories ->
            [ for scenario, seed, pages in stories do
                  for page in pages do
                      if quote.IsMatch page.Narration then
                          let world =
                              pages |> List.filter (fun before -> before.Number <= page.Number) |> Evolve.ofPages

                          Path.GetFileName folder, scenario, seed, page, world ])
    |> List.distinctBy (fun (_, _, _, page, _) -> page.Narration)

let lines =
    [ for run, scenario, seed, page, world in found do
          let here =
              PlayersView.present world
              |> List.map (fun person -> (if List.contains person.Id world.Party then "*" else "") + person.Name)
              |> String.concat ", "

          yield $"## {run} {scenario}/{seed} p{page.Number} <{here}> > {page.Input}"
          yield page.Narration
          yield "" ]

File.WriteAllLines(args[1], lines)
printfn $"{found.Length} pages"
