// #187, live (Gemma in LM Studio): replay compass-trouble seed 2 page 9 ("We try to climb the cliff without the rope")
// N times on the world a saved dev run had before it, through the app's own Pipeline.turn (the same page number, so
// the same dice). Each try's Resolver call is counted: clean, resampled, salvaged (both samples looped and the second
// was kept without its repeats: a turn that failed before #187), or failed. Since the salvage acts only where the
// head build fails, "salvaged + failed" is head's failure count on the same tries.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/resolver-loop-187/repeat.fsx <dev run folder> <tries> <out folder>
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let run, tries, out = args[0], int args[1], args[2]
let input = "We try to climb the cliff without the rope."
Directory.CreateDirectory out |> ignore

let pages =
    File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
    |> Array.filter (fun line -> line.Contains "\"Scenario\":\"compass-trouble\",\"Seed\":2")
    |> Array.map (fun line ->
        use document = Text.Json.JsonDocument.Parse line
        Json.deserialize<Page> (document.RootElement.GetProperty("Page").GetRawText()) |> Result.defaultWith failwith)
    |> Array.filter (fun page -> page.Number < 9)
    |> Array.toList

let header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "compass-trouble-s2"
      Title = "The Silver Compass"
      Seed = Rng.scenarioSeed "compass-trouble" 2
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None }

let log (line: string) =
    printfn "%s" line
    File.AppendAllText(Path.Combine(out, "log.txt"), line + "\n")

let results =
    task {
        let! mode = ModelGuard.detect "before the tries"
        log $"#187 repeat: {tries} tries of compass-trouble s2 p9 on {Path.GetFileName run} pages 0-{pages.Length - 1}; mode {ModelGuard.modeName mode}"
        use http = Cassette.httpClient Cassette.Live
        let engine = { Pipeline.create http Llm.defaults with WornNote = true }

        let rec loop (index: int) (acc: string list) =
            task {
                if index > tries then
                    return List.rev acc
                else
                    let! result = Pipeline.turn engine header pages input ignore CancellationToken.None

                    let outcome =
                        match result with
                        | Ok(page: Page) ->
                            let count name = page.Timings.TryFind name |> Option.defaultValue 0.0
                            File.AppendAllText(Path.Combine(out, "pages.jsonl"), Json.serialize page + "\n")

                            if count "salvaged" > 0.0 then "salvaged"
                            elif count "resampled" > 0.0 then "resampled"
                            else "clean"
                        | Error error ->
                            File.AppendAllText(Path.Combine(out, "errors.txt"), $"try {index}\n{error}\n\n")
                            "failed"

                    log $"  try {index}: {outcome}"
                    return! loop (index + 1) (outcome :: acc)
            }

        return! loop 1 []
    }
    |> fun running -> running.GetAwaiter().GetResult()

let tally = results |> List.countBy id |> Map.ofList
let count name = tally.TryFind name |> Option.defaultValue 0
let clean, resampled, salvaged, failed = count "clean", count "resampled", count "salvaged", count "failed"
log $"clean {clean}, resampled {resampled}, salvaged {salvaged}, failed {failed} of {tries}"
log $"head would have failed {salvaged + failed} of {tries}; this build failed {failed}"
