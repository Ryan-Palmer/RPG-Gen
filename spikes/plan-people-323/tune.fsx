// The recast (`Recast.people`) on the plans of saved runs, each in its own world (docs/design/plan-people.md). No model.
// Run: dotnet fsi spikes/plan-people-323/tune.fsx <runs folder> <first day, yyyymmdd> [--show N]
#load "../refs.fsx"
#load "checks.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let plans =
    [ for dir in Directory.EnumerateDirectories runs do
          if String.CompareOrdinal(Path.GetFileName dir, first) >= 0 then
              for file in Directory.EnumerateFiles(dir, "pages.jsonl", SearchOption.AllDirectories) do
                  match File.ReadLines file |> Seq.tryHead with
                  | Some line when line.Contains "\"ArcDrafted\"" ->
                      let root = Text.Json.JsonDocument.Parse(line).RootElement

                      let body =
                          match root.TryGetProperty "Page" with
                          | true, page when page.ValueKind = Text.Json.JsonValueKind.Object -> page.GetRawText()
                          | _ -> line

                      match Json.deserialize<Page> body |> Result.toOption with
                      | Some page ->
                          let before = page.Events |> List.takeWhile (_.IsArcDrafted >> not)
                          let plan = page.Events |> List.filter (fun event -> event.IsArcDrafted || event.IsActDetailed)
                          yield Evolve.fold Evolve.empty before, plan
                      | None -> ()
                  | _ -> () ]
    |> List.distinctBy (snd >> Checks.linesOf)

let results = plans |> List.map (fun (world, plan) -> world, plan, Recast.people world [] plan)

Checks.report results

match fsi.CommandLineArgs |> Array.tryFindIndex ((=) "--show") with
| Some at -> Checks.show (int fsi.CommandLineArgs[at + 1]) results
| None -> ()
