// #450, #455: the pick-up question put about saved pages, as play puts it.
//   dotnet fsi spikes/things-474/ask.fsx <out.jsonl> [--ask] <run folder>...
// Without --ask no model is used: how often it would be asked. With it, Gemma answers (through gpu.sh).
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: int; Page: Page }

let isAsk = fsi.CommandLineArgs |> Array.contains "--ask"
let out, runs = fsi.CommandLineArgs |> Array.tail |> Array.filter ((<>) "--ask") |> fun args -> args[0], args[1..]

let mutable pageCount = 0

let things =
    [ for run in runs do
          let lines =
              File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
              |> Array.filter ((<>) "")
              |> Array.choose (Json.deserialize<Line> >> Result.toOption)

          for story, lines in lines |> Array.groupBy (fun line -> $"{line.Scenario}-{line.Seed}") do
              let pages = lines |> Array.map _.Page |> List.ofArray

              let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for page, world in List.zip pages (List.take pages.Length worlds) |> List.skip 1 do
                  pageCount <- pageCount + 1

                  for thing in PickedUp.asked (fun _ -> true) world page.Actions page.Input page.Requested do
                      Path.GetFileName run, story, world, page, thing ]

printfn $"{pageCount} pages, {things.Length} things asked about"

if isAsk then
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

    use file = new StreamWriter(out)

    for run, story, world, page, thing in things do
        let asked, _ =
            (PickedUpStep.judge engine world page.Input page.Beat thing CancellationToken.None).GetAwaiter().GetResult()

        let odds = asked.Orders |> List.map (snd >> Option.map (Map.toList >> List.map (fun (letter, odds) -> $"{letter} {odds:F2}") >> String.concat " ") >> Option.defaultValue "-")

        {| Id = $"{story}-p{page.Number}-{Id.item thing.Id}"
           Run = run
           Thing = thing.Name
           Description = thing.Description
           IsRound = page.Round.IsSome
           Taker = asked.Taker |> Option.map Id.character |> Option.defaultValue ""
           Odds = odds
           Input = page.Input
           Beat = page.Beat
           Narration = page.Narration |}
        |> JsonSerializer.Serialize
        |> file.WriteLine

    // My own lines, for the wording.
    (RPGGen.Eval.PickedUpCommand.run "picked-up-own" 2 "474-own").GetAwaiter().GetResult() |> ignore
