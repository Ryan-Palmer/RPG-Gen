// #338 live marks (docs/design/night-events.md §8). For each frozen place to sleep: the arc writer drafts the act's events
// in the night as play does (`NightStep.step`), then two pages in the arm `told` (one drafted event ready, all else as
// saved) and one in `quiet` (none ready). The first input is the same in both arms; the second is the player-bot's.
// Everyone's first page is played before any second, so a run cut short by the cap still has whole pages. Needs Gemma in
// eval mode.
//   dotnet build src/RPGGen.Eval -o .run/night-build
//   dotnet fsi --lib:.run/night-build -r:.run/night-build/<each dll> spikes/night-338/play.fsx <out.jsonl> <half: 0|1> <cap minutes> <set.json> [told]
// `told` plays only the rest's own page of the arm `told`.

open System
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Start =
    { Run: string
      Scenario: string
      Seed: int
      Page: int }

let args = fsi.CommandLineArgs |> Array.skip 1
let out = args[0]
let half = int args[1]
let cap = TimeSpan.FromMinutes(float args[2])
let toldOnly = args.Length > 4 && args[4] = "told"
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
let none = CancellationToken.None

let starts =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText args[3])

/// What the party does before it sleeps, in turn: the page must still play it (mark D).
let evenings =
    [ "We make camp here. We light a small fire, share some food and then sleep through the night."
      "We find a dry corner, check our gear by lamplight, and then we settle down and sleep until morning."
      "We talk over what we know so far, put out the light, and sleep for the night." ]

let emit (row: obj) = File.AppendAllText(out, Json.serialize row + "\n")

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do
          yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

let saved (start: Start) =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok stories ->
        stories
        |> Seq.pick (fun (name, seed, pages) ->
            if name = start.Scenario && seed = start.Seed then
                Some(pages |> List.ofSeq |> List.filter (fun page -> page.Number <= start.Page))
            else
                None)

/// The arc's events of the plot step added to the last page.
let arced (events: Event list) (pages: Page list) =
    let last = List.last pages

    List.truncate (pages.Length - 1) pages
    @ [ { last with
            Arced = Some((last.Arced |> Option.defaultValue []) @ events) } ]

let reply (scenario: Runner.Scenario) (pages: Page list) =
    task {
        let persona =
            match scenario.Player with
            | Runner.Bot(persona, _) -> persona
            | Runner.Scripted _ ->
                // An opening of its own, such as `lone`, has no player: any cooperative one will do.
                let player =
                    scenarios.TryFind $"{scenario.Opening}-cooperative"
                    |> Option.defaultValue scenarios["compass-cooperative"]

                match player.Player with
                | Runner.Bot(persona, _) -> persona
                | _ -> failwith "no player"

        let bot = Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (EvalPrompts.playerBot persona) 0.9f
        let! result, _, _ = Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt pages) none

        return
            match result with
            | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
            | Ok _ -> failwith "the player-bot wrote nothing"
            | Error error -> failwith error
    }

type Story =
    { Index: int
      Start: Start
      Arm: string
      Pages: Page list }

/// One page more, or None when it failed (recorded).
let step (number: int) (story: Story) : Task<Story option> =
    task {
        let scenario = scenarios[story.Start.Scenario]

        try
            let! said =
                if number = 1 then
                    Task.FromResult evenings[story.Index % evenings.Length]
                else
                    reply scenario story.Pages

            let before = Evolve.ofPages story.Pages
            let header = Runner.header None scenario story.Start.Seed
            let! outcome, retried = Runner.withRetry (fun () -> Pipeline.turn engine header story.Pages said ignore none)

            match outcome with
            | Error error ->
                emit {| Start = story.Index; Arm = story.Arm; Turn = number; Failed = error |}
                return None
            | Ok page ->
                emit
                    {| Start = story.Index
                       Arm = story.Arm
                       Turn = number
                       Input = said
                       Told = Night.told (Evolve.ofPages (story.Pages @ [ page ])) page.Events
                       Rested = page.Events |> List.exists _.IsLongRestEnded
                       Broken = Invariants.checkPage before page
                       Retried = retried
                       Page = page |}

                return Some { story with Pages = story.Pages @ [ page ] }
        with error ->
            emit {| Start = story.Index; Arm = story.Arm; Turn = number; Failed = error.Message |}
            return None
    }

/// Half the places take an event in the night if they have one, and half one on waking.
let wanted index = if index / 2 % 2 = 0 then InTheNight else OnWaking

/// This event is of that moment, and a rest here tells it once it is ready.
let isDue (pages: Page list) (events: Event list) (moment: NightMoment) (start: Start) (night: NightEvent) =
    let ready = arced (events @ [ NightReady(night.Key, start.Page) ]) pages
    night.Moment = moment && (Night.due (Evolve.ofPages ready)).IsSome

let written events =
    events
    |> List.collect (function
        | NightsWritten(_, nights) -> nights
        | _ -> [])

/// Half the places need an event on waking: drafted again, as in play, until there is one that is due.
let rec draft (start: Start) index pages tries : Task<Event list * string option * int> =
    task {
        let! events, problem = NightStep.step (ArcStep.writer engine) pages none
        let waking = written events |> List.exists (isDue pages events OnWaking start)

        if wanted index = OnWaking && not waking && tries < 6 then
            return! draft start index pages (tries + 1)
        else
            return events, problem, tries
    }

let clock = Stopwatch.StartNew()

let guarded (work: 'item -> Task<'result option>) (items: 'item list) =
    let rec go (items: 'item list) (done': 'result list) =
        task {
            match items with
            | item :: rest when clock.Elapsed < cap ->
                do! ModelGuard.ensure (ModelGuard.live mode) "before a call"
                let! result = work item
                return! go rest (done' @ Option.toList result)
            | _ -> return done'
        }

    go items []

(task {
    let! drafted =
        starts
        |> List.indexed
        |> List.filter (fun (index, _) -> index % 2 = half)
        |> guarded (fun (index, start) ->
            task {
                let pages = saved start
                let timer = Stopwatch.StartNew()

                let! events, problem, tries = draft start index pages 1
                let nights = written events

                emit
                    {| Start = index
                       Drafts = nights
                       Problem = problem
                       Tries = tries
                       Seconds = timer.Elapsed.TotalSeconds |}

                return Some(index, start, pages, events, nights)
            })

    printfn "half %d: drafts done at %.1f min" half clock.Elapsed.TotalMinutes

    let stories =
        [ for index, start, pages, events, nights in drafted do
              let chosen =
                  nights
                  |> List.sortBy (fun night -> night.Moment <> wanted index)
                  |> List.filter (fun night -> isDue pages events night.Moment start night)
                  |> List.tryHead

              match chosen with
              | None -> emit {| Start = index; Undue = nights |}
              | Some night ->
                  { Index = index
                    Start = start
                    Arm = "told"
                    Pages = arced (events @ [ NightReady(night.Key, start.Page) ]) pages }

              if not toldOnly then
                  { Index = index
                    Start = start
                    Arm = "quiet"
                    Pages = pages } ]

    let! first = stories |> guarded (step 1)
    printfn "half %d: first pages done at %.1f min" half clock.Elapsed.TotalMinutes
    let! second = first |> List.filter (fun story -> story.Arm = "told" && not toldOnly) |> guarded (step 2)
    printfn "half %d: %d second pages done at %.1f min" half second.Length clock.Elapsed.TotalMinutes
})
    .GetAwaiter()
    .GetResult()
