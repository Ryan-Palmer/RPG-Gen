// #429: plays the pages of pages.tsv again as whole turns with one build. NEEDS THE GPU (eval mode; two at once).
//   bash build.sh <build> play.fsx <runs> <pages.tsv> <repeat> <out.jsonl>
// The notebook is off after the page: only the page itself is judged. The dice follow the page and the repeat, so both
// builds roll the same.
#load "people.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "play.fsx")) |> Array.tail
let runs, pages, repeat, out = args[0], args[1], int args[2], args[3]
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let mode = (ModelGuard.detect "before the replay").Result

for line in File.ReadAllLines pages do
    let row = line.Split '\t'
    let set', run, scenario, seed, number = row[0], row[1], row[2], int row[3], int row[4]
    let story = People.readRun runs run |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
    let earlier, page = List.take number story.Pages, story.Pages[number]
    let key = $"{run}/{scenario}/{seed}/{number}"

    let header: StoryHeader =
        { LogVersion = Store.currentLogVersion
          Id = key
          Title = "A tale"
          Seed = Rng.scenarioSeed key repeat
          Created = DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = None
          Follows = None }

    let clock = Diagnostics.Stopwatch.StartNew()

    let played =
        try
            (Pipeline.turn engine header earlier page.Input ignore CancellationToken.None).Result
        with error ->
            Error error.Message

    let written =
        match played with
        | Error error -> {| Set = set'; Key = key; Repeat = repeat; Error = error; Page = None; Seconds = clock.Elapsed.TotalSeconds |}
        | Ok page -> {| Set = set'; Key = key; Repeat = repeat; Error = ""; Page = Some page; Seconds = clock.Elapsed.TotalSeconds |}

    File.AppendAllText(out, Json.serialize written + "\n")
    printfn "%s %s %.1f s %s" set' key clock.Elapsed.TotalSeconds written.Error

printfn "done %A" mode
