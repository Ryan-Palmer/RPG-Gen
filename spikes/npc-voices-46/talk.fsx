// Draw the confirmation set's pages (#46): every distinct page of the named runs that quotes someone, none left out.
//   dotnet fsi talk.fsx <runs folder> <run name,...> <items.jsonl> <sheet.txt>
// The sheet gives each page whole, its quotations numbered, with everyone the players could see. It never shows what the
// rules or the question say.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#load "Rules.fs"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Spikes

let args = fsi.CommandLineArgs |> Array.tail

let items =
    [ for run in args[1].Split ',' do
          for scenario, seed, pages in
              Images.readSet (Path.Combine(args[0], run, "pages.jsonl")) |> Result.defaultWith failwith do
              for page in pages do
                  if page.Number > 0 && not (Speakers.quotations page.Narration).IsEmpty then
                      let worldAt number = pages |> List.filter (fun page -> page.Number <= number) |> Evolve.ofPages
                      let after = worldAt page.Number

                      {| Source = $"{run} {scenario}/{seed} p{page.Number}"
                         Party = after.Party
                         People = Rules.people (worldAt (page.Number - 1)) after
                         Narration = page.Narration |} ]
    |> List.distinctBy _.Narration

/// The page with "[[n]]" before each quotation.
let numbered (narration: string) =
    Speakers.quotations narration
    |> List.indexed
    |> List.rev
    |> List.fold (fun (text: string) (index, quote) -> text.Insert(quote.Start, $"[[{index + 1}]]")) narration

File.WriteAllLines(args[2], items |> List.map Json.serialize)

File.WriteAllLines(
    args[3],
    [ for index, item in List.indexed items do
          let inParty (person: Character) = List.contains person.Id item.Party
          let names = item.People |> List.filter inParty |> List.map _.Name |> String.concat ", "
          $"\n## {index}\nParty (always narrator): {names}"

          for person in item.People |> List.filter (inParty >> not) do
              $"Person: {Id.character person.Id} | {person.Name} | {person.Visual}"

          numbered item.Narration ]
)

let quotes = items |> List.sumBy (fun item -> (Speakers.quotations item.Narration).Length)
printfn $"{items.Length} pages, {quotes} quotations"
