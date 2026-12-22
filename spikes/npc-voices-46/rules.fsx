// What the text rules make of every quoted line on saved pages (#46): each distinct quoting page once, one line in
// `step` from `from` (so rules can be written on some pages and scored on others).
//   dotnet fsi rules.fsx <runs folder> <run name part> <step> <from>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#load "../../src/RPGGen.Core/Speakers.fs" // the rules as they stand, without a build

open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let step, from = int args[2], int args[3]

let found =
    [ for folder in Directory.GetDirectories(args[0], $"*{args[1]}*") |> Array.sort do
          let path = Path.Combine(folder, "pages.jsonl")

          // #253's own pages quote people by code, which play never does.
          if File.Exists path && not (folder.Contains "253-" && not (folder.Contains "head")) then
              for scenario, seed, pages in Images.readSet path |> Result.defaultValue [] do
                  for page in pages |> List.filter (fun page -> page.Number > 0 && page.Narration.Contains '"') do
                      Path.GetFileName folder, scenario, seed, pages, page ]
    |> List.distinctBy (fun (_, _, _, _, page) -> page.Narration)
    |> List.indexed
    |> List.filter (fun (index, _) -> index % step = from)

for index, (run, scenario, seed, pages, page) in found do
    let worldAt number = pages |> List.filter (fun page -> page.Number <= number) |> Evolve.ofPages
    let after = worldAt page.Number
    let people = Speakers.people (worldAt (page.Number - 1)) after
    let names = people |> List.map _.Name |> String.concat ", "
    printfn $"\n#{index} {run} {scenario}/{seed} p{page.Number} <{names}>"

    for quote in Speakers.quotes after.Party people page.Narration do
        let from = max 0 (quote.Start - 90)
        let length = min (quote.Length + 150) (page.Narration.Length - from)
        let who = quote.Speaker |> Option.map Id.character |> Option.defaultValue "-"
        printfn $"""  [{who}] {page.Narration.Substring(from, length).Replace('\n', ' ')}"""
