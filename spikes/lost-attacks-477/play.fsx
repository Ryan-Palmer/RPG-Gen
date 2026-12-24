// #477: the 11 plain attack lines of #442's last set that began no fight, played again with every step's span saved.
//   bash spikes/harmless-clubs-429/build.sh <build> ../lost-attacks-477/play.fsx dry <runs> <lines.tsv>             no model: loads the pages only
//   ... play.fsx play <runs> <lines.tsv> <out.jsonl>                    NEEDS THE GPU: only through .run/gpu-front.sh (eval mode)
// "server": the pages as they are saved, through `Pipeline.turnOrAsk` as the server sends a turn. "set": the old Clubs taken
// out first, as #442's script did, for the four people whom the players can see.
#load "../harmless-clubs-429/people.fsx"

open System
open System.IO
open System.Diagnostics
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "play.fsx")) |> Array.tail

let withoutClubs (pages: Page list) =
    let gone =
        pages
        |> List.collect _.Events
        |> List.choose (function
            | ItemCreated item when item.Name = "Club" && item.Description = "" -> Some item.Id
            | _ -> None)
        |> Set.ofList

    pages
    |> List.map (fun page ->
        { page with
            Events =
                page.Events
                |> List.filter (function
                    | ItemCreated item -> not (gone.Contains item.Id)
                    | Equipped(_, id)
                    | Unequipped(_, id)
                    | ItemTransferred(id, _)
                    | ItemDestroyed(id, _) -> not (gone.Contains id)
                    | _ -> true) })

let lines = File.ReadAllLines args[2] |> Array.map _.Split('\t') |> List.ofArray

let rowsOf names =
    names |> List.map (fun name -> lines |> List.find (fun row -> row[5] = name))

let four = [ "Kaelen"; "Thistle"; "Gammer Wen"; "Silas" ]

let seven =
    [ "Slick-Eye"; "The Silent Toll"; "Silas the Mute"; "Captain Vane"; "Gravel-Tooth"; "Silas Vane"; "The Silversmith" ]

let turns =
    [ for row in rowsOf four do
          "server", row
      for row in rowsOf four do
          "set", row
      for row in rowsOf seven do
          "server", row ]
    |> List.map (fun (way, row) ->
        let run, scenario, seed, number = row[0], row[1], int row[2], int row[3]

        let story =
            People.readRun args[1] run |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)

        let pages = List.take number story.Pages
        way, row[5], $"{run}/{scenario}/{seed}/{number}/{row[4]}", row[7], (if way = "set" then withoutClubs pages else pages))

// "four": only the four real cases, as the server plays them (the replay with the fix).
let chosen = if args[0] = "four" then List.truncate 4 turns else turns

match args[0] with
| "four"
| "play" ->
    let spans = Collections.Concurrent.ConcurrentQueue<string * (string * string) list>()

    let listener =
        new ActivityListener(
            ShouldListenTo = (fun source -> source.Name = Telemetry.sourceName),
            Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
            ActivityStopped =
                Action<Activity>(fun activity ->
                    spans.Enqueue(activity.OperationName, [ for tag in activity.TagObjects -> tag.Key, string tag.Value ]))
        )

    ActivitySource.AddActivityListener listener
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the replay").Result

    for way, name, key, line, pages in chosen do
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = key
              Title = "A tale"
              Seed = Rng.scenarioSeed key 1
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        spans.Clear()
        let clock = Stopwatch.StartNew()

        let page, said =
            try
                match (Pipeline.turnOrAsk engine header pages (PlayerTurn.first line) ignore CancellationToken.None).Result with
                | Ok(Written page) -> Some page, ""
                | Ok(DmAsks(question, _)) -> None, "ASKS " + question
                | Error error -> None, "ERROR " + error
            with error ->
                None, "ERROR " + error.Message

        let fight = page |> Option.exists (fun page -> page.Events |> List.exists _.IsFightBegan)

        let steps =
            [ for step, tags in spans -> {| Name = step; Tags = Map.ofList (List.distinctBy fst tags) |} ]

        File.AppendAllText(
            args[3],
            Json.serialize {| Way = way; Who = name; Line = line; Fight = fight; Said = said; Page = page; Steps = steps |} + "\n"
        )

        printfn "%s %s fight %b %.1f s %s" way name fight clock.Elapsed.TotalSeconds said

    printfn "done %A" mode
| _ ->
    for way, name, _, line, pages in turns do
        printfn "%s | %s | %d pages | %s" way name pages.Length line
