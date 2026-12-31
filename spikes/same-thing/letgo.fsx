// What `FoundTwice.letGo` does on the saved turns with this build: every page where it takes a hero's own thing for a made one. No model.
//   dotnet fsi spikes/same-thing/letgo.fsx <evals/runs> <first run> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open Saved
let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let mutable pages = 0
let hits =
    [ for story in stories runs do
          if fst story >= first && not ((fst story).Contains "sheet") then
              for turn in (try turns story with _ -> []) do
                  pages <- pages + 1
                  let ops = turn.Page.Requested
                  if ops |> List.exists _.IsCreateItem then
                      match (try FoundTwice.letGo turn.Page.Input (ops |> List.mapi (fun index op -> index, op, turn.Before)) with _ -> []) with
                      | [] -> ()
                      | found -> turn, [ for index, take in found -> ops[index], take ] ]
let lines =
    [ $"{pages} pages, {hits.Length} hits"
      for turn, found in hits do
          let ops = (sprintf "%A" found).Replace('\n', ' ')
          $"== {turn.Run} {turn.Story} p{turn.Page.Number} fight={turn.Page.Round.IsSome}"
          $"   SAID {turn.Page.Input}"
          $"   OPS {ops}"
          $"   BEAT {turn.Page.Beat}" ]
File.WriteAllLines(report, lines)
printfn "%s" lines.Head
