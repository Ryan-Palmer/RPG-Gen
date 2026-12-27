// #544: the ticket's line, then the shot as the next line, each time from the saved story. NEEDS THE GPU: only through .run/gpu.sh.
//   dotnet fsi spikes/walk-then-act-544/play.fsx <times> <out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

let times = int fsi.CommandLineArgs[1]
let out = fsi.CommandLineArgs[2]
let run = "20261227-164052-hunt-typed-3"

let story =
    StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}"
    |> Result.defaultWith failwith
    |> List.find (fun story -> story.Pages |> List.exists _.Input.Contains("shoots at Corvin"))

let line = story.Pages |> List.find _.Input.Contains("shoots at Corvin")
let start = story.Pages |> List.filter (fun page -> page.Number < line.Number)
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "the presses").Result
let corvin = CharacterId "corvin-slate"

let play (time: int) (pages: Page list) (words: string) =
    let header: StoryHeader =
        { LogVersion = Store.currentLogVersion
          Id = $"{run}/{time}"
          Title = (Evolve.ofPages pages).Bible.Title
          Seed = Rng.scenarioSeed $"{run}/544" time
          Created = DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = Some StoryDifficulty.Normal
          Follows = None }

    let clock = Diagnostics.Stopwatch.StartNew()
    let page = (Pipeline.turn engine header pages words ignore CancellationToken.None).Result

    let after = page |> Result.map (fun page -> Evolve.ofPages (pages @ [ page ]))
    let say pick = after |> Result.map pick |> Result.defaultValue "ERROR"
    let where = say (fun world -> world.Locations[world.PartyLocation].Name)
    let hp = say (fun world -> $"{world.Characters[corvin].Hp.Current} {world.Characters[corvin].Life} at {Id.location world.Characters[corvin].Location}")
    let fights = page |> Result.map (fun page -> page.Round.IsSome || page.Events |> List.exists _.IsFightBegan) |> Result.defaultValue false
    printfn $"{time} \"{words}\": party at {where}; Corvin {hp}; fight {fights}; {clock.Elapsed.TotalSeconds:F1} s"
    File.AppendAllText(out, Json.serialize {| Time = time; Words = words; Where = where; Corvin = hp; Fight = fights; Error = (match page with Error error -> error | Ok _ -> ""); Page = Result.toOption page |} + "\n")
    page

for time in 1..times do
    match play time start line.Input with
    | Ok page -> play time (start @ [ page ]) "Mira shoots at Corvin." |> ignore
    | Error error -> printfn $"{time}: {error}"

printfn $"done %A{mode}"
