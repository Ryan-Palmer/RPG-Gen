// Draw the frozen speaker set's pages (#46): distinct quoting pages of the head story runs, leaving out the pages the
// rules were written on (every fifth, rules.fsx `5 1`, and #253's talk runs), one page a scenario and page number.
//   dotnet fsi draw.fsx <runs folder> <items.jsonl> <sheet.txt>
// The sheet shows each page with its quotes numbered and never what the rules say.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#load "../../src/RPGGen.Core/Speakers.fs"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let quote = Regex "[\"“][^\"“”]+[\"”]"

let drawn =
    [ for folder in Directory.GetDirectories(args[0], "2026*") |> Array.sort do
          let path = Path.Combine(folder, "pages.jsonl")

          if File.Exists path && not (folder.Contains "253-" && not (folder.Contains "head")) then
              for scenario, seed, pages in Images.readSet path |> Result.defaultValue [] do
                  for page in pages |> List.filter (fun page -> page.Number > 0 && page.Narration.Contains '"') do
                      Path.GetFileName folder, scenario, seed, pages, page ]
    |> List.distinctBy (fun (_, _, _, _, page) -> page.Narration)
    |> List.indexed
    |> List.filter (fun (index, (run, _, _, _, _)) -> index % 5 <> 1 && not (run.Contains "talk"))
    |> List.map snd
    // The newest run's page of each scenario and number: closest to what head writes now.
    |> List.rev
    |> List.distinctBy (fun (_, scenario, _, _, page) -> scenario, page.Number)
    |> List.rev

let items =
    [ for run, scenario, seed, pages, page in drawn do
          let worldAt number = pages |> List.filter (fun page -> page.Number <= number) |> Evolve.ofPages
          let after = worldAt page.Number

          {| Source = $"{run} {scenario}/{seed} p{page.Number}"
             Party = after.Party
             People = Speakers.people (worldAt (page.Number - 1)) after
             Narration = page.Narration |} ]

File.WriteAllLines(args[1], items |> List.map Json.serialize)

File.WriteAllLines(
    args[2],
    [ for index, item in List.indexed items do
          let people =
              item.People
              |> List.filter (fun person -> not (List.contains person.Id item.Party))
              |> List.map (fun person -> $"{Id.character person.Id} ({person.Visual})")
              |> String.concat "; "

          $"\n## {index} {item.Source} <{people}>"
          // Up to the paragraph after the last quote: enough to label by.
          let numbered =
              Regex.Split(item.Narration, "([\"“][^\"“”]+[\"”])")
              |> Array.mapi (fun part text -> if part % 2 = 1 then $"[[{part / 2 + 1}]]{text}" else text)
              |> String.concat ""

          let last = numbered.LastIndexOf "[["
          let stop = numbered.IndexOf('\n', last)
          if stop < 0 then numbered else numbered.Substring(0, stop) ]
)

printfn $"{items.Length} pages"
