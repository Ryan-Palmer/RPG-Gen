/// On the pages behind of docs/design/log-behind-2.md: would "We are already there" have set the place that the reader names? No model.
///   dotnet fsi spikes/log-behind/pressed.fsx <folder in .run>      after signs.fsx
#load "drawn.fsx"

open System.IO
open RPGGen.Core
open Drawn

let rows =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs |> Array.last, "behind.tsv"))
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun cells -> (cells[0], int cells[1]), cells)
    |> Map.ofArray

let answers =
    [ for index, (_, pages) in List.indexed whole do
          let story = $"S{index + 1:D2}"

          for number, _ in List.indexed pages do
              let cells = rows[story, number]

              if cells[2] = "BEHIND" then
                  let told = List.truncate (number + 1) pages
                  let world = Evolve.ofPages told
                  let place = world.Locations.Values |> Seq.tryFind (fun place -> place.Name = cells[4]) |> Option.map _.Id
                  let isOffered = place |> Option.exists (fun id -> (Chart.ofPages told world).Places |> List.exists (fun shown -> shown.Id = id && shown.IsNear))

                  let answer =
                      match place |> Option.map (AlreadyThere.may told world) with
                      | None -> "the log has no such place"
                      | Some(Ok()) -> "set"
                      | Some(Error bar) -> $"{bar}"

                  printfn $"{story} {number} {cells[3]} -> {cells[4]} | on the map {isOffered} | {answer}"
                  answer.Split(' ')[0], isOffered ]

for (answer, isOffered), count in answers |> List.countBy id |> List.sortByDescending snd do
    printfn $"{answer}\toffered {isOffered}\t{count}"
