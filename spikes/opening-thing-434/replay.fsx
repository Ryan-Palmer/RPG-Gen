// #434: the 39 tries at the opening's thing (tries.txt) taken again by this build: the saved pages before the try, the saved
// line, then two pages with the player bot, each played as the server plays it (Runner.playInput: the page, the chronicle,
// the plot step). Writes cases.jsonl for sheet.fsx, the stories and summary.json to evals/runs/<stamp>-<label>.
// Every try's first page is played before any second, so a run cut short by the cap still has whole pages.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/opening-thing-434/replay.fsx check <runs folder>       (no model: every try reads; what the Resolver is told)
//   dotnet fsi spikes/opening-thing-434/replay.fsx cassette <out folder>     (no model: the compass cassette through the same steps)
//   dotnet fsi spikes/opening-thing-434/replay.fsx play <runs folder> <label> <pass: 1|2> <cap minutes>   (Gemma, through gpu.sh)
//   dotnet fsi spikes/opening-thing-434/replay.fsx resume <runs folder> <run> <label> <cap minutes>   (Gemma: the pages a cap cut off)
//   dotnet fsi spikes/opening-thing-434/replay.fsx missing <runs folder> <run>                        (no model: what resume would play)
#load "case.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

type Try =
    { Id: string
      Kind: string
      Line: string
      Header: StoryHeader
      Persona: EvalPrompts.Persona
      /// The page the try is on.
      Number: int
      /// The story so far.
      Pages: Page list }

let scenarios =
    [ for folder in Directory.GetDirectories(Path.Combine(root, "evals", "scenarios")) do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

/// Page 0 as this build would have saved it: #433 writes the event into its record, from the world before the plot step.
let today (page: Page) =
    { page with Summary = ArcPrompts.openingRecord (Evolve.ofPages [ { page with Arced = None } ]) page }

/// The two passes throw other dice.
let tries (runs: string) (pass: int) =
    let stories =
        Saved.stories runs |> Seq.map (fun (run, story) -> (run, story.Scenario, story.Seed), story) |> Map.ofSeq

    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "tries.txt")) do
          match line.Split '/' with
          | [| run; name; seed; page; kind |] ->
              let number = int (page.TrimStart 'p')
              let story = stories[run, name, int seed]
              let scenario = scenarios[name]

              { Id = line
                Kind = kind
                Line = (story.Pages |> List.find (fun page -> page.Number = number)).Input
                Header = Runner.header None scenario (int seed + 1000 * pass)
                Persona =
                  match scenario.Player with
                  | Runner.Bot(persona, _) -> persona
                  | Runner.Scripted _ -> failwith $"{name} has no player bot"
                Number = number
                Pages =
                  match story.Pages |> List.filter (fun page -> page.Number < number) with
                  | first :: later -> today first :: later
                  | [] -> failwith $"{line}: no page 0" }
          | _ -> failwith line ]

let event (story: Try) = (Evolve.ofPages story.Pages).Arc |> Option.map _.Opening.Situation |> Option.defaultValue ""

let brief (message: string) = message.Substring(0, min 200 message.Length).ReplaceLineEndings " "

/// The try with one page more, or None when the turn failed twice (logged).
let further (engine: Shared.Engine) (say: Try -> Task<string>) (story: Try) : Task<Try option> =
    task {
        try
            let! line = say story

            let telling: Runner.Telling =
                { Engine = engine
                  Header = story.Header
                  Log = fun page message -> printfn $"{story.Id} p{page} {brief message}" }

            match! Runner.playInput telling story.Pages line with
            | Ok pages, _ -> return Some { story with Pages = pages }
            | Error error, _ ->
                printfn $"{story.Id} FAILED: {brief error}"
                return None
        with error ->
            printfn $"{story.Id} FAILED: {brief error.Message}"
            return None
    }

/// Three pages of every try, a page of each at a time. A try whose turn fails stops there and keeps its pages.
/// A page that a try has already (`resume`) is not played again.
let playAll (step: Try -> Task<Try option>) (goOn: unit -> Task<bool>) (stories: Try list) =
    [ 1..3 ]
    |> TaskSeq.ofList
    |> TaskSeq.foldAsync
        (fun (stories: (Try * bool) list) wanted ->
            stories
            |> Shared.inOrder (fun (story, open') ->
                task {
                    let there = story.Pages.Length >= story.Number + wanted
                    let! may = if open' && not there then goOn () else Task.FromResult false

                    if there then
                        return story, open'
                    elif may then
                        match! step story with
                        | Some longer -> return longer, true
                        | None -> return story, false
                    else
                        return story, false
                }))
        (stories |> List.map (fun story -> story, true))

/// The cases of the tries whose own page was written, in the order of tries.txt.
let cases (stories: Try list) =
    [ for story in stories do
          let saved: StoryJudge.Story = { Scenario = story.Header.Id; Seed = 1; Pages = story.Pages }
          let turns = Saved.turns ("replay", saved)

          match turns |> List.tryFind (fun turn -> turn.Page.Number = story.Number) with
          | Some turn -> Case.caseOf story.Id story.Kind (event story) turns turn
          | None -> () ]

let save (folder: string) (stories: Try list) (summary: obj) =
    Directory.CreateDirectory folder |> ignore
    // Not pages.jsonl: these stories begin with copied pages, and counts over all runs must not read them.
    File.WriteAllLines(Path.Combine(folder, "stories.jsonl"), stories |> List.map (fun story -> Json.serialize {| Id = story.Id; Pages = story.Pages |}))
    File.WriteAllLines(Path.Combine(folder, "cases.jsonl"), cases stories |> List.map Json.serialize)
    File.WriteAllText(Path.Combine(folder, "summary.json"), Json.serialize summary)
    printfn $"{Json.serialize summary}\nwritten: {folder}"

let pagesPlayed (stories: Try list) =
    [ 0..2 ] |> List.map (fun later -> stories |> List.filter (fun story -> story.Pages.Length > story.Number + later) |> List.length)

/// The tries of a run that its cap cut short, as they stood, and its pass (for the same dice).
let saved (runs: string) (run: string) =
    let folder = Path.Combine(runs, run)
    let pass = (Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "summary.json")))).RootElement.GetProperty("Pass").GetInt32()

    let pages =
        File.ReadAllLines(Path.Combine(folder, "stories.jsonl"))
        |> Array.map (Json.deserialize<{| Id: string; Pages: Page list |}> >> Result.defaultWith failwith)
        |> Array.map (fun story -> story.Id, story.Pages)
        |> Map.ofArray

    tries runs pass |> List.map (fun story -> { story with Pages = pages[story.Id] }), pass

let playLive (stories: Try list) (label: string) (pass: int) (minutes: float) =
    task {
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let clock = Stopwatch.StartNew()
        let cap = TimeSpan.FromMinutes minutes

        let bot (story: Try) =
            task {
                let agent = Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot story.Persona) 0.9f
                let! move, _, _ = Llm.runJson<Schema.PlayerMove> agent "playermove" Schema.playerMove (Runner.botPrompt story.Pages) CancellationToken.None

                return
                    match move with
                    | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                    | Ok _ -> failwith "the player bot wrote nothing"
                    | Error error -> failwith error
            }

        let say (story: Try) = if story.Pages.Length = story.Number then Task.FromResult story.Line else bot story

        let goOn () =
            task {
                if clock.Elapsed > cap then
                    return false
                else
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                    return true
            }

        let! played = stories |> playAll (further engine say) goOn
        let stories = List.map fst played

        save
            (Path.Combine(RunsRoot.folder root, RunsRoot.runId label))
            stories
            {| Settings = ModelGuard.recorded mode
               Tries = stories.Length
               Pages = pagesPlayed stories
               Pass = pass
               Seconds = clock.Elapsed.TotalSeconds |}
    }
    |> _.GetAwaiter().GetResult()

match arguments with
| [ "check"; runs ] ->
    let stories = tries runs 1

    let told =
        stories |> List.filter (fun story -> (Slice.resolversState (Evolve.ofPages story.Pages) story.Pages).Contains(event story))

    let recorded = stories |> List.filter (fun story -> story.Pages.Head.Summary.Contains(event story))
    printfn $"{recorded.Length} of {stories.Length} have the event in page 0's record"
    printfn $"{stories.Length} tries read; on {told.Length} the Resolver is told of the event"

    for story in List.except (told |> List.map _.Id) (stories |> List.map _.Id) do
        printfn $"  not told: {story}"

    for story in List.except (recorded |> List.map _.Id) (stories |> List.map _.Id) do
        printfn $"  not in the record: {story}"
| [ "cassette"; folder ] ->
    task {
        let cassette = Path.Combine(root, "tests", "RPGGen.Engine.Tests", "cassettes", "compass")
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults
        let! opened = Pipeline.opening engine Samples.compass ignore CancellationToken.None

        let story =
            { Id = "cassette/compass/42/p1/box"
              Kind = "box"
              Line = Samples.smokeScript.Head
              // As the recording: its dice.
              Header = { Runner.header None scenarios["compass-cooperative"] 1 with Seed = 42UL }
              Persona = EvalPrompts.persona "cooperative" |> Result.defaultWith failwith
              Number = 1
              Pages = [ Result.defaultWith failwith opened ] }

        let next (story: Try) = Task.FromResult Samples.smokeScript[story.Pages.Length - 1]

        /// The recording has no plot step: its calls miss, and what code adds without them is dropped again.
        let step (story: Try) =
            task {
                let! longer = further engine next story
                return longer |> Option.map (fun story -> { story with Pages = story.Pages |> List.map (fun page -> { page with Arced = None; Plotted = None }) })
            }

        let! played = playAll step (fun () -> Task.FromResult true) [ story ]

        save folder (List.map fst played) {| Pages = pagesPlayed (List.map fst played) |}
    }
    |> _.GetAwaiter().GetResult()
| [ "play"; runs; label; pass; minutes ] -> playLive (tries runs (int pass)) label (int pass) (float minutes)
| [ "resume"; runs; run; label; minutes ] ->
    let stories, pass = saved runs run
    playLive stories label pass (float minutes)
| [ "missing"; runs; run ] ->
    let stories, pass = saved runs run
    let missing = stories |> List.sumBy (fun story -> story.Number + 3 - story.Pages.Length)
    printfn $"pass {pass}: {stories.Length} tries, pages {Json.serialize (pagesPlayed stories)}, {missing} pages missing"
| _ -> eprintfn "usage: replay.fsx check <runs> | cassette <out> | play <runs> <label> <pass> <cap minutes> | resume <runs> <run> <label> <cap minutes> | missing <runs> <run>"
