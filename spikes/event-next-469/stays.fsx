// docs/design/event-next-page-marks.md: how many turns in a row a party stands where the same event waits. No model. From the repository root, after
// dotnet build RPGGen.slnx: dotnet fsi spikes/event-next-469/stays.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if (name.StartsWith "20261224" || name.StartsWith "20261225") && File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for scenario, seed, pages in found do
                      yield name, scenario, string seed, List.ofSeq pages ]

// A stay: consecutive turn pages with the same event waiting where the party stands.
let private stays =
    [ for _, _, _, pages in stories do
          let at =
              pages
              |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
              |> List.map (fun page ->
                  let world = Evolve.ofPages (pages |> List.filter (fun one -> one.Number <= page.Number))
                  StoryArc.atParty world |> List.tryHead |> Option.map (fun beat -> beat.Key, world.PartyLocation))

          let lengths, open' =
              at
              |> List.fold
                  (fun (done', current: (_ * int) option) here ->
                      match current, here with
                      | Some(key, count), Some found when key = found -> done', Some(key, count + 1)
                      | Some(_, count), Some found -> count :: done', Some(found, 1)
                      | Some(_, count), None -> count :: done', None
                      | None, Some found -> done', Some(found, 1)
                      | None, None -> done', None)
                  ([], None)

          yield! lengths
          yield! open' |> Option.map snd |> Option.toList ]

printfn
    "%d stays, %.1f turns on average; of 1, 2, 3, 4, 5 or more turns: %A"
    stays.Length
    (stays |> List.averageBy float)
    [ for n in 1..5 -> stays |> List.filter (fun length -> if n = 5 then length >= 5 else length = n) |> List.length ]
