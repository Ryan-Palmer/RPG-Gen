// #429, no model: what the two builds tell the storyteller on every saved page. Run it on each build, then compare the files:
//   bash build.sh <build> same.fsx <runs> 20261220 <out.tsv>
// A line for each turn page: is a harmless commoner here; a hash of the prompt's state and facts; the same with the club's
// words taken out. Where nobody harmless is here the first hash must agree, and everywhere else the second.
#load "people.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "same.fsx")) |> Array.tail
let runs, since, out = args[0], args[1], args[2]

let hash (text: string) =
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes text) |> System.Convert.ToHexString

let clubless (text: string) =
    let without = Regex.Replace(text, @"\nthere is Club: (?=\n)|\n[^\n]* readies Club(?=\n)", "")
    Regex.Replace(Regex.Replace(without, @"; carrying Club(?=\.)|, Club(?=[,.])", ""), @"(?<=; carrying )Club, ", "")

let rows =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder

          if run >= since then
              for story in People.readRun runs run do
                  let whole =
                      story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

                  let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, page in List.indexed whole do
                      if index > 0 then
                          let before, after = worlds[index], Evolve.fold worlds[index] page.Events
                          let earlier = List.take index whole
                          let seen = PlayersView.seenOn earlier page.Events page.Beat after

                          let text =
                              [ Slice.narratorsState seen earlier
                                Slice.resolversState after earlier
                                "\n" + String.concat "\n" (Slice.playersFacts seen before after page.Events) + "\n" ]
                              |> String.concat "\n"

                          let here = not (People.harmless after).IsEmpty
                          $"{run}\t{story.Scenario}\t{story.Seed}\t{page.Number}\t{here}\t{hash text}\t{hash (clubless text)}" ]

File.WriteAllLines(out, rows)
printfn "%d pages" rows.Length
