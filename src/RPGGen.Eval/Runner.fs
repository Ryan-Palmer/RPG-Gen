/// `run`: play every dev scenario once per seed through the real pipeline and write
/// evals/runs/<stamp>-<label>/ { pages.jsonl, scorecard.json, report.html } (docs/evals.md).
module RPGGen.Eval.Runner

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.Scorecard

/// JSON options for the reports we write (scorecards, summaries): indented, and NaN allowed (an empty ratio).
let reportOptions =
    JsonSerializerOptions(
        Json.options,
        WriteIndented = true,
        NumberHandling = Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    )

/// A line of a script.
type Line =
    | Say of string
    /// The map's button (#348, #451), for a place that the map offers (`press`); the words, when it offers none.
    | Press of otherwise: string

/// Who plays a scenario's turns: a fixed list of inputs, or the player-bot with a persona for a number of turns
/// (docs/PLAN.md "Scenarios"; #122).
type Player =
    | Scripted of Line list
    | Bot of persona: EvalPrompts.Persona * turns: int

    /// How many turns the scenario plays after its opening.
    member player.Turns =
        match player with
        | Scripted inputs -> inputs.Length
        | Bot(_, turns) -> turns

/// A page of a saved story run to play on from (#286): the run's folder name, the story in it and the page's number.
type SavedStart =
    { Run: string
      Scenario: string
      Seed: int
      Page: int }

type Scenario =
    {
        Name: string
        /// The key of a sample opening or a land; for a campaign, its Id.
        Opening: string
        /// "campaign" in place of "opening" (#515): a campaign file, its path from the scenario's folder. The story opens
        /// with the file's whole plan, as its card in the library does.
        Campaign: CampaignStore.Ready option
        /// Ops applied after the opening, onto page 0's events (#105: fight scenarios open with foes present).
        /// Missing = none, so the dev and heldout scenarios are unchanged.
        Setup: Op list
        /// "script" (a list of inputs; `{ "Press": "words" }` presses the map's button), or "persona" and "turns" for the player-bot.
        Player: Player
        /// "from": play on from this saved page instead of writing an opening. None in the sets that play whole
        /// stories. The runs are not committed, so such a set plays only where its runs are.
        From: SavedStart option
        /// "untilFightEnds": play no more once a fight has ended (#400: the words that follow were for a fight). False
        /// in the sets that play whole stories.
        UntilFightEnds: bool
    }

let loadScenarios (folder: string) =
    Directory.GetFiles(folder, "*.json")
    |> Array.sort
    |> Array.map (fun file ->
        use doc = JsonDocument.Parse(File.ReadAllText file)
        let root = doc.RootElement

        let setup =
            match root with
            | Prop "setup" ops ->
                match Json.deserialize<Op list>(ops.GetRawText()) with
                | Ok ops -> ops
                | Error error -> failwith $"{file}: setup: {error}"
            | _ -> []

        let player =
            match root with
            | Prop "script" lines ->
                Scripted
                    [ for line in lines.EnumerateArray() ->
                          match line.ValueKind, line with
                          | JsonValueKind.Object, Prop "Press" otherwise -> Press(otherwise.GetString() |> string)
                          | JsonValueKind.String, _ -> Say(line.GetString() |> string)
                          | _ -> failwith $"{file}: a script line is words or {{ \"Press\": words }}" ]
            | Prop "persona" name ->
                match EvalPrompts.persona (name.GetString() |> string), root with
                | Ok persona, Prop "turns" turns when turns.GetInt32() > 0 -> Bot(persona, turns.GetInt32())
                | Ok _, _ -> failwith $"{file}: a persona needs \"turns\" (more than 0)"
                | Error error, _ -> failwith $"{file}: {error}"
            | _ -> failwith $"{file}: needs \"script\" or \"persona\""

        let campaign =
            match root with
            | Prop "campaign" path ->
                match CampaignStore.readFile (Path.Combine(folder, path.GetString() |> string)) with
                | Ok ready -> Some ready
                | Error reasons ->
                    let why = String.concat "; " reasons
                    failwith $"{file}: campaign: {why}"
            | _ -> None

        { Name = Path.GetFileNameWithoutExtension file
          Opening =
            match campaign with
            | Some ready -> ready.Campaign.Id
            | None -> root.GetProperty("opening").GetString() |> string
          Campaign = campaign
          Setup = setup
          Player = player
          From =
            match root with
            | Prop "from" start ->
                match Json.deserialize<SavedStart>(start.GetRawText()) with
                | Ok start -> Some start
                | Error error -> failwith $"{file}: from: {error}"
            | _ -> None
          UntilFightEnds =
            match root with
            | Prop "untilFightEnds" flag -> flag.GetBoolean()
            | _ -> false })
    |> Array.toList

/// The saved pages a scenario plays on from, the opening first; empty when it writes its own opening. The last page
/// loses what was written after it (the arc's and the plot step's events), so both arms of an A/B take that step
/// with their own build.
let startPages (root: string) (scenario: Scenario) =
    match scenario.From with
    | None -> []
    | Some start ->
        let file = Path.Combine(RunsRoot.find root start.Run, "pages.jsonl")

        let pages =
            File.ReadLines file
            |> Seq.filter (String.IsNullOrWhiteSpace >> not)
            |> Seq.map (fun line ->
                match Json.deserialize<SavedPage> line with
                | Ok saved -> saved
                | Error error -> failwith $"{file}: {error}")
            |> Seq.filter (fun saved ->
                saved.Scenario = start.Scenario && saved.Seed = start.Seed && saved.Page.Number <= start.Page)
            |> Seq.map _.Page
            |> Seq.toList

        match List.rev pages with
        | last :: earlier when last.Number = start.Page ->
            List.rev (
                { last with
                    Plotted = None
                    Arced = None }
                :: earlier
            )
        | _ -> failwith $"{file}: no page {start.Page} of {start.Scenario} seed {start.Seed}"

/// The opening page with a scenario's setup ops decided onto its events (fixed dice, like the fixtures). Every op
/// must be accepted: a frozen scenario whose setup the rules refuse is broken, not a story to play.
let withSetup (setup: Op list) (opening: Page) = Samples.withSetup setup opening

/// LM Studio's view of the loaded model (Holly: it can silently reload at a smaller context).
let loadedModel (http: HttpClient) =
    task {
        try
            let! json = http.GetStringAsync ModelGuard.modelListUrl
            use doc = JsonDocument.Parse json

            return
                doc.RootElement.GetProperty("data").EnumerateArray()
                |> Seq.tryFind (fun model -> model.GetProperty("id").GetString() = Llm.defaults.Model)
                |> Option.map (fun model ->
                    let context =
                        match model with
                        | Prop "loaded_context_length" length -> length.GetInt32()
                        | _ -> 0

                    let state =
                        match model with
                        | Prop "state" state -> state.GetString() |> string
                        | _ -> "?"

                    state, context)
        with _ ->
            return None
    }

/// A story's pages so far, its failed turns and its transport retries.
type Progress =
    { Pages: Page list
      Failures: int
      Retries: int }

/// Play up to `turns` turns from `start`, one at a time, in order (each sees the pages before it). As on the Server,
/// a story takes no more turns once its whole party is dead (#126, #279) or its book is closed (#211 §6): it ends
/// early, with no failure and no call for the turns left, and `log` says how and after which page.
let playTurns
    (turn: Progress -> int -> Threading.Tasks.Task<Progress>)
    (turns: int)
    (log: string -> unit)
    (start: Progress)
    =
    task {
        let! story =
            TaskSeq.ofList [ 0 .. turns - 1 ]
            |> TaskSeq.foldAsync
                (fun (progress: Progress) index ->
                    if (Metrics.endOf progress.Pages).IsSome then
                        Threading.Tasks.Task.FromResult progress
                    else
                        turn progress index)
                start

        Metrics.endOf story.Pages
        |> Option.iter (fun ending ->
            let why =
                match ending.Cause with
                | Metrics.PartyDead -> "the whole party is dead"
                | Metrics.BookClosed -> "the book is closed"

            log $"p{ending.Page} ENDED: {why}")

        return story
    }

/// Run `work` (an opening or a turn); a thrown exception is a transport error ("transport: ..."), retried once
/// (LM Studio's occasional "predict request failed"). Returns the outcome and whether it retried.
let withRetry (work: unit -> Threading.Tasks.Task<Result<Page, string>>) =
    task {
        let attempt () =
            task {
                try
                    return! work ()
                with error ->
                    return Error $"transport: {error.Message}"
            }

        match! attempt () with
        | Error error when error.StartsWith "transport" ->
            let! second = attempt ()
            return second, true
        | first -> return first, false
    }

/// Whether a turn has no page because the game refused the words: they would write on the sheets (#525), or strike with a weapon
/// that nobody has. Nothing failed.
let leftSheets (error: string) = error.Contains SheetTalk.notPlayed

/// What a player-bot sees of the pages so far (the opening first), from what the players know: the party's
/// names, the non-players with them, the pages' one-line summaries and the latest page's words. Never the state
/// slice (hidden exits, facts, lore, the notebook).
let private known (pages: Page list) =
    let world =
        pages |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let named ids = ids |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name

    let people =
        // The people the players can see (#238): never what the DM's arc made before a page names it.
        PlayersView.present (PlayersView.world pages world)
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)
        |> List.map _.Name

    let summaries = pages |> List.map _.Summary |> List.filter (String.IsNullOrWhiteSpace >> not)
    let latest = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
    named world.Party, people, summaries, latest

let playersView (pages: Page list) =
    let party, people, summaries, latest = known pages
    EvalPrompts.playersView party people summaries latest

/// The places that the map has a button for after these pages (`web/src/map.ts`: the party may set out for it, and is
/// not there), near ones and far.
let mapPlaces (pages: Page list) =
    let world = Evolve.ofPages pages

    (Chart.ofPages pages world).Places
    |> List.filter (fun place -> place.MaySetOut && not place.Here && not (World.isRoadside world place.Id))

/// The places that the map shows and has no button for here, each with what its slip says (`web/src/map.ts`).
let mapOthers (pages: Page list) =
    let places = (Chart.ofPages pages (Evolve.ofPages pages)).Places

    let from (id: LocationId) = places |> List.filter (fun other -> other.Ways |> List.exists (fun way -> way.To = id))

    places
    |> List.filter (fun place -> not place.Here && not place.MaySetOut)
    |> List.map (fun place ->
        let what =
            match place.State, from place.Id with
            | Chart.HeardOf, _ -> "the way there is not known yet"
            | Chart.InSight, (_ :: _ as sources) when not (sources |> List.exists _.Here) ->
                let names = sources |> List.map _.Name |> String.concat " or "
                $"the way there leaves from {names}"
            | _ -> "you cannot set out for it now"

        place.Name, what)

/// The follower's user turn (#469).
let followerPrompt (pages: Page list) =
    let party, people, summaries, latest = known pages
    let places = mapPlaces pages |> List.map (fun place -> place.Name, place.State.IsVisited)
    EvalPrompts.followerUser party people summaries latest places (mapOthers pages)

/// The follower's move as the page would send it: the button's words and place when it chose one on the map, else its
/// own words. None: it wrote nothing.
let followerTurn (places: Chart.Place list) (move: Schema.FollowerMove) : Shared.PlayerTurn option =
    match places |> List.tryFind (fun place -> place.Name = move.Go) with
    | Some place ->
        let words = if place.State.IsVisited then "We go back to" else "We go to"

        Some
            { Shared.PlayerTurn.first $"{words} {place.Name}." with
                Toward = Some place.Id }
    | None ->
        match move.Input.Trim() with
        | "" -> None
        | input -> Some(Shared.PlayerTurn.first input)

/// The player-bot's user turn: the players' view, then the question.
let botPrompt (pages: Page list) = EvalPrompts.playerBotUser (playersView pages)

/// A log line for a story run's step (`scenario` and `seed` in front), for the steps below.
let private log' (scenario: Scenario) (seed: int) (log: string -> unit) (page: int) (message: string) =
    log $"  {scenario.Name} s{seed} p{page} {message}"

/// `pages` with `seconds` under `stage` on the last page: a step that ran after that page (chronicle,
/// plot), timed under the stage names the latency report reads (#34; docs/evals.md "Latency"). The page is stored as
/// it was; this is measurement only.
let private withTiming (stage: string) (seconds: float) (pages: Page list) =
    match List.rev pages with
    | last :: earlier ->
        List.rev (
            { last with
                Timings = last.Timings.Add(stage, seconds) }
            :: earlier
        )
    | [] -> pages

/// Seconds since `stopwatch` started, to the 0.01 s the page timings keep.
let private elapsed (stopwatch: Diagnostics.Stopwatch) = Math.Round(stopwatch.Elapsed.TotalSeconds, 2)

/// The pages with the chronicle entry written after the last of them, when one is due (#29; as the server does,
/// Chronicles.recorder). A page the chronicler was asked after carries its seconds as "chronicle", whether the entry
/// was written or not; an answer not kept is logged (code writes the entry, #269), and a call that fails outright
/// leaves the entry due again after the next page. No entry due: the pages as they
/// were, with no timing.
let chronicleStep
    (write: string -> CancellationToken -> Threading.Tasks.Task<Result<Schema.ChronicleReply, string>>)
    (title: string)
    (log: int -> string -> unit)
    (pages: Page list)
    =
    task {
        let stopwatch = Diagnostics.Stopwatch.StartNew()

        let! entry =
            task {
                try
                    return! TableCalls.chronicleEntry write title pages CancellationToken.None
                with error ->
                    return Some(Error $"transport: {error.Message}")
            }

        let seconds = elapsed stopwatch

        match entry, List.rev pages with
        | Some(Ok(written, refused)), last :: earlier ->
            refused |> Option.iter (fun reason -> log last.Number $"CHRONICLE FOLDED: {reason.Split('\n')[0]}")

            return List.rev ({ last with Chronicle = Some written } :: earlier) |> withTiming "chronicle" seconds
        | Some(Error error), last :: _ ->
            log last.Number $"NO CHRONICLE: {error.Split('\n')[0]}"
            return pages |> withTiming "chronicle" seconds
        | _ -> return pages
    }

/// A run's story header for one scenario and seed. `difficulty` (#154, `run --difficulty`): None unless asked for,
/// so a plain run plays as before (the budget's High tier, death saves, morale at half HP, DCs as picked).
/// The player's own region files, in the main checkout.
let private worlds () =
    Path.Combine(RepoRoot.checkout (RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))), "worlds")

/// The opening that a scenario names: one of ours, or a known land's by its file's name in `worlds` (#516). Such a scenario
/// and its runs are private: they stay in `worlds/scenarios` and `evals/runs`, which git ignores.
let private openingOf (scenario: Scenario) : Setup.OpeningSpec =
    let known () = RegionStore.openings (worlds ()) |> fst |> List.find (fun land -> land.Id = scenario.Opening)

    Samples.scenarioOpenings.TryFind scenario.Opening |> Option.defaultWith (fun () -> (known ()).Spec)

let header (difficulty: StoryDifficulty option) (scenario: Scenario) (seed: int) =
    { LogVersion = Store.currentLogVersion
      Id = $"{scenario.Name}-s{seed}"
      Title =
        match scenario.Campaign with
        | Some ready -> ready.Campaign.Name
        | None -> (openingOf scenario).Bible.Title
      // The dice seed mixes the scenario's name with the seed number (#7), so two scenarios with the same number do
      // not share dice; scorecards and story ids keep the number.
      // Seed 1 of a story played on from a saved page keeps that story's dice, so the same plan rolls the same again;
      // the other seeds are other plays of it.
      Seed =
        match scenario.From with
        | Some start when seed = 1 -> Rng.scenarioSeed start.Scenario start.Seed
        | _ -> Rng.scenarioSeed scenario.Name seed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = difficulty
      Follows = None }

/// `run --difficulty gentle|normal|hard` (#154), any case; no flag is None. Anything else is an error.
let difficultyOf (flagValue: string option) =
    match flagValue |> Option.map _.ToLowerInvariant() with
    | None -> Ok None
    | Some "gentle" -> Ok(Some StoryDifficulty.Gentle)
    | Some "normal" -> Ok(Some StoryDifficulty.Normal)
    | Some "hard" -> Ok(Some StoryDifficulty.Hard)
    | Some other -> Error $"unknown difficulty '{other}': gentle, normal or hard"

/// A story as it is played: the engine, its header, and where its log lines go (a page's number, then the line).
type Telling =
    { Engine: Shared.Engine
      Header: StoryHeader
      Log: int -> string -> unit }

let private ignoreEvent (_: Shared.TurnEvent) = ()

/// Each run of a page goes under the DM screen's root span (#259, as the Server does), so a listening run (`run`:
/// DmScreen.listen) records its spans in the story's calls.jsonl; with no listener nothing is recorded.
let private underPage (telling: Telling) number work =
    RPGGen.Server.DmScreen.underPage telling.Header.Id number None work

/// The pages with the DM's notebook as the plot step leaves it after the last of them (#30), when the engine's
/// notebook is on: as the server does (Plots.recorder), the opening included. Its seconds go on the page's timings as
/// "plot"; a plotter that wrote nothing is logged, and is asked again after the next page.
let plotted (telling: Telling) (pages: Page list) =
    task {
        if not telling.Engine.Notebook then
            return pages
        else
            let stopwatch = Diagnostics.Stopwatch.StartNew()

            let! step =
                underPage telling (pages.Length - 1) (fun () ->
                    PlotStep.plotStep (PlotStep.plotter telling.Engine) pages CancellationToken.None)

            let seconds = elapsed stopwatch

            match List.rev pages with
            | last :: earlier ->
                step.Problem |> Option.iter (fun problem -> telling.Log last.Number $"NO PLOT: {problem}")

                // The looks (#243) on their own line, never as a plot step's failure.
                step.LookProblems |> List.iter (fun problem -> telling.Log last.Number $"LOOK: {problem}")

                let arced = step.Arc @ step.Looks

                return
                    List.rev (
                        { last with
                            // A step that changed nothing is recorded too, as the server does; one that failed and
                            // changed nothing is not, so that `MissingPlotSteps` counts it (#339).
                            Plotted =
                                match step.Notebook, step.Problem with
                                | None, None -> Some (Evolve.ofPages pages).Notebook
                                | None, Some _ -> last.Plotted
                                | Some notebook, _ -> Some notebook
                            Arced = (if arced.IsEmpty then last.Arced else Some arced)
                            Timings = last.Timings.Add("plot", seconds) }
                        :: earlier
                    )
            | [] -> return pages
    }

/// The map's button (#348) as a player may press it now, for a place with a road to it, in the words that the page sends
/// (`web/src/main.ts`): on to where they were going, else the place they have been to least. None: the map offers no road.
let press (pages: Page list) : Shared.PlayerTurn option =
    let world = Evolve.ofPages pages

    let offered =
        (Chart.ofPages pages world).Places
        |> List.filter (fun place ->
            place.MaySetOut && not (World.isRoadside world place.Id) && (Road.alone pages world place.Id).IsSome)

    let toward (words: string) (place: Chart.Place) =
        { Shared.PlayerTurn.first $"{words} {place.Name}." with
            Toward = Some place.Id }

    match offered |> List.tryFind (fun place -> world.Going = Some place.Id) with
    | Some place -> Some(toward "We go on to" place)
    | None ->
        offered
        |> List.sortBy (fun place -> place.Pages.Length, place.Name)
        |> List.tryHead
        |> Option.map (fun place -> toward (if place.State.IsVisited then "We go back to" else "We go to") place)

/// One turn played as the server plays it: its page, then the chronicle entry when one is due (#29), then the plot
/// step (#30). The pages with it, or why there is no page; and whether the turn was retried.
let playTurn (telling: Telling) (pages: Page list) (sent: Shared.PlayerTurn) =
    task {
        let write () =
            match sent.Toward, sent.Answering with
            | None, false ->
                Pipeline.turn telling.Engine telling.Header pages sent.Input ignoreEvent CancellationToken.None
            | _ ->
                Pipeline.turnOrAsk telling.Engine telling.Header pages sent ignoreEvent CancellationToken.None
                |> Task.map (
                    Result.bind (function
                        | Shared.Written page -> Ok page
                        | Shared.DmAsks(question, _) -> Error $"the DM asked: {question}")
                )

        let! outcome, retried = withRetry (fun () -> underPage telling pages.Length write)

        match outcome with
        | Error error -> return Error error, retried
        | Ok page ->
            let total = page.Timings.TryFind "total" |> Option.defaultValue 0.0
            telling.Log page.Number $"{total:F1}s"

            let! pages =
                chronicleStep (TableCalls.chronicle telling.Engine) telling.Header.Title telling.Log (pages @ [ page ])

            let! pages = plotted telling pages
            return Ok pages, retried
    }

/// The player's own words, played.
let playInput telling pages input = playTurn telling pages (Shared.PlayerTurn.first input)

/// Play one scenario with one seed: its pages, failed turns and transport retries. A story whose opening fails
/// (after the retry) has no pages, and counts the opening and every turn as failed turns; the run goes on. A
/// player-bot that gives no input (after runJson's one resample) costs that turn, counted as a failed turn. After each
/// page that makes a chronicle entry due (#29) the chronicler writes it onto that page, as the server does
/// (Chronicles.recorder); a failed entry is logged and is due again after the next page. With `start` pages
/// (`startPages`) the story plays on from the last of them; none writes the opening.
let playOneFrom
    (start: Page list)
    (engine: Shared.Engine)
    (difficulty: StoryDifficulty option)
    (scenario: Scenario)
    (seed: int)
    (log: string -> unit)
    =
    task {
        let telling =
            { Engine = engine
              Header = header difficulty scenario seed
              Log = log' scenario seed log }

        let opened () =
            task {
                let! page =
                    underPage telling 0 (fun () ->
                        match scenario.Campaign with
                        | Some ready -> Pipeline.campaign engine ready.Events ignoreEvent CancellationToken.None
                        | None -> Pipeline.opening engine (openingOf scenario) ignoreEvent CancellationToken.None)

                return page |> Result.bind (withSetup scenario.Setup)
            }

        // The input for turn `index`: the script's line, or the player-bot's move on the pages so far. Only a bot
        // scenario makes the extra call, so scripted runs send the same requests as before.
        let inputFor =
            match scenario.Player with
            | Scripted lines ->
                fun (pages: Page list) (index: int) ->
                    match lines[index] with
                    | Say words -> Shared.PlayerTurn.first words
                    | Press otherwise ->
                        match press pages with
                        | Some sent -> sent
                        | None ->
                            telling.Log pages.Length "NO ROAD: the map offers none, so words are played"
                            Shared.PlayerTurn.first otherwise
                    |> Ok
                    |> Threading.Tasks.Task.FromResult
            | Bot(EvalPrompts.Follower, _) ->
                let bot =
                    Llm.agent
                        (Llm.chatClient engine.Http engine.Settings)
                        "playerbot"
                        (EvalPrompts.playerBot EvalPrompts.Follower)
                        0.9f

                fun pages _ ->
                    task {
                        let places = mapPlaces pages
                        let names = places |> List.map _.Name

                        try
                            let! result, _, _ =
                                Llm.runJson<Schema.FollowerMove>
                                    bot
                                    "followermove"
                                    (Schema.followerMove names)
                                    (followerPrompt pages)
                                    CancellationToken.None

                            return
                                result
                                |> Result.bind (fun move ->
                                    let offered = String.concat ", " names

                                    let also =
                                        mapOthers pages
                                        |> List.map (fun (name, what) -> $"{name}: {what}")
                                        |> String.concat "; "

                                    telling.Log
                                        pages.Length
                                        $"MAP offers [{offered}], shows [{also}]; the follower chose {move.Go}; typed: {move.Input}"

                                    match followerTurn places move with
                                    | Some sent -> Ok sent
                                    | None -> Error "the player-bot wrote nothing")
                        with error ->
                            return Error $"transport: {error.Message}"
                    }
            | Bot(persona, _) ->
                let bot =
                    Llm.agent
                        (Llm.chatClient engine.Http engine.Settings)
                        "playerbot"
                        (EvalPrompts.playerBot persona)
                        0.9f

                fun pages _ ->
                    task {
                        try
                            let! result, _, _ =
                                Llm.runJson<Schema.PlayerMove>
                                    bot
                                    "playermove"
                                    Schema.playerMove
                                    (botPrompt pages)
                                    CancellationToken.None

                            return
                                result
                                |> Result.map (fun move -> move.Input.Trim())
                                |> Result.bind (fun input ->
                                    if input = "" then
                                        Error "the player-bot wrote nothing"
                                    else
                                        Ok(Shared.PlayerTurn.first input))
                        with error ->
                            return Error $"transport: {error.Message}"
                    }

        let! begun, openingRetried =
            task {
                match start with
                | [] ->
                    let! first, retried = withRetry opened
                    return first |> Result.map List.singleton, retried
                | pages -> return Ok pages, false
            }

        match begun with
        | Error error ->
            log $"  {scenario.Name} s{seed} OPENING FAILED: {error}"
            return [], 1 + scenario.Player.Turns, (if openingRetried then 1 else 0)
        | Ok pages ->
            // The DM's first plan, written after the opening (#30), or the step after the saved page.
            let! opened = plotted telling pages

            let over (played: Page list) =
                scenario.UntilFightEnds
                && played |> List.skip opened.Length |> List.exists (_.Events >> List.exists _.IsFightEnded)

            // One input, then the page it makes: the pages so far with that page, or one more failed turn.
            let takeTurn (progress: Progress) (index: int) =
                task {
                    match! inputFor progress.Pages index with
                    | Error error ->
                        log $"  {scenario.Name} s{seed} PLAYER-BOT FAILED: {error.Split('\n')[0]}"

                        return
                            { progress with
                                Failures = progress.Failures + 1 }
                    | Ok sent ->
                        let! outcome, retried = playTurn telling progress.Pages sent

                        let progress =
                            if retried then
                                { progress with
                                    Retries = progress.Retries + 1 }
                            else
                                progress

                        match outcome with
                        | Ok pages -> return { progress with Pages = pages }
                        | Error error ->
                            log $"  {scenario.Name} s{seed} TURN FAILED: {error}"

                            return
                                { progress with
                                    Failures = progress.Failures + 1 }
                }

            let! story =
                playTurns
                    (fun progress index ->
                        if over progress.Pages then
                            Threading.Tasks.Task.FromResult progress
                        else
                            takeTurn progress index)
                    scenario.Player.Turns
                    (fun line -> log $"  {scenario.Name} s{seed} {line}")
                    { Pages = opened
                      Failures = 0
                      Retries = if openingRetried then 1 else 0 }

            return story.Pages, story.Failures, story.Retries
    }

/// Play one scenario from its own opening.
let playOne engine difficulty scenario seed log = playOneFrom [] engine difficulty scenario seed log

let private html (title: string) (scorecardJson: string) (samples: (string * Page list) list) =
    let encode (text: string) = Net.WebUtility.HtmlEncode text

    [ $"<!doctype html><meta charset=utf-8><title>{encode title}</title>"
      "<style>body{font:15px/1.5 Georgia,serif;max-width:60rem;margin:2rem auto;padding:0 1rem;color:#2b2118;background:#f6efdf}"
      "pre{background:#fffaf0;padding:1rem;overflow:auto;font-size:12px}h3{margin-top:2rem}.p{margin:0 0 1rem}.i{font-style:italic;color:#8a3b1e}.d{font:12px monospace;color:#7a6a55}</style>"
      $"<h1>{encode title}</h1><h2>Scorecard</h2><pre>{encode scorecardJson}</pre><h2>Sample stories</h2>"
      for name, pages in samples do
          $"<h3>{encode name}</h3>"

          for page in pages do
              if page.Input <> "" then
                  $"<p class=i>{page.Number}. {encode page.Input}</p>"

              if not page.Rejected.IsEmpty then
                  $"<p class=d>rejected: {page.Rejected.Length}</p>"

              $"<p class=p>{encode page.Narration}</p>" ]
    |> String.concat ""

/// One arm of a story run: the switches that differ between arms.
type Arm =
    {
        /// The DM's notebook (#30): the plot step after each page and the Resolver's note. On, as in play; the head arm
        /// is `--no-notebook`.
        Notebook: bool
        /// The story difficulty every story is played at (#154): None unless `--difficulty` is given.
        Difficulty: StoryDifficulty option
        /// Turns each player-bot story plays (`--turns`, #211: a smoke run long enough for an act to end); None: the
        /// scenario's own. Scripted scenarios keep their script.
        Turns: int option
        /// The first seed played (`--from-seed`, default 1): seeds run from it, `seeds` of them.
        FirstSeed: int
    }

/// A scenario with the arm's turn count, for a player-bot.
let withTurns (turns: int option) (scenario: Scenario) =
    match turns, scenario.Player with
    | Some count, Bot(persona, _) ->
        { scenario with
            Player = Bot(persona, count) }
    | _ -> scenario

let run (root: string) (set: string) (seeds: int) (label: string) (arm: Arm) =
    task {
        let scenarios =
            loadScenarios (Path.Combine(root, "evals", "scenarios", set)) |> List.map (withTurns arm.Turns)

        use http = Cassette.httpClient Cassette.Live

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = arm.Notebook
                // As the server does (#516).
                Published = CampaignStore.published (worlds ())
                KnownLands = RegionStore.openings (worlds ()) |> fst |> List.map _.Land }

        let stamp = RunsRoot.stamp ()
        let runId = $"{stamp}-{label}"
        let folder = Path.Combine(RunsRoot.folder root, runId)
        Directory.CreateDirectory folder |> ignore
        let pagesFile = Path.Combine(folder, "pages.jsonl")
        let logFile = Path.Combine(folder, "log.txt")

        let log (line: string) =
            printfn "%s" line
            File.AppendAllText(logFile, line + "\n")

        // Each story's spans in stories/<story>/calls.jsonl (#259), as the Server records them (DmScreen.listen): a
        // story folder holds only its story.json and calls.jsonl; the pages stay in the run's pages.jsonl.
        let stories = Store.StoriesRoot(Path.Combine(folder, "stories"))

        use _calls =
            RPGGen.Server.DmScreen.listen stories (fun problem -> log $"calls.jsonl: {Log.text problem}")

        let! mode = ModelGuard.detect "before the run"

        // The mode on disk from the start, so `latency` can tell an unfinished run's mode (#173).
        File.WriteAllText(
            Path.Combine(folder, "settings.json"),
            JsonSerializer.Serialize(ModelGuard.recorded mode, reportOptions)
        )

        let! model = loadedModel http
        let difficultyName = arm.Difficulty |> Option.map string |> Option.defaultValue "none"

        log
            $"run {runId}: {scenarios.Length} scenarios x {seeds} seeds; model {model}; mode {ModelGuard.modeName mode}; notebook {arm.Notebook}; difficulty {difficultyName}"

        match model with
        | Some(_, context) when context > 0 && context < (ModelGuard.settings mode).Context ->
            log $"WARNING: Gemma loaded at {context} context, expected {(ModelGuard.settings mode).Context}"
        | None -> log "WARNING: could not read LM Studio's loaded model"
        | _ -> ()

        // Every scenario once per seed, one story at a time (one model), pages written as each story ends.
        let! played =
            TaskSeq.ofList
                [ for scenario in scenarios do
                      for seed in arm.FirstSeed .. arm.FirstSeed + seeds - 1 -> scenario, seed ]
            |> TaskSeq.mapAsync (fun (scenario, seed) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {scenario.Name} seed {seed}"

                    match Store.create stories (header arm.Difficulty scenario seed) with
                    | Ok() -> ()
                    | Error error -> log $"calls.jsonl: {scenario.Name} s{seed}: {error}"

                    let start = startPages root scenario
                    let! pages, failures, retries = playOneFrom start engine arm.Difficulty scenario seed log

                    for page in pages do
                        Jsonl.append
                            pagesFile
                            {| Scenario = scenario.Name
                               Seed = seed
                               Page = page |}

                    let story =
                        { Scenario = scenario.Name
                          Seed = seed
                          Metrics = Metrics.ofStory pages failures retries }

                    return story, pages
                })
            |> TaskSeq.toListAsync

        let runs = played |> List.map fst

        let samples =
            played
            |> List.filter (fun (story, _) -> story.Seed = 1)
            |> List.map (fun (story, pages) -> story.Scenario, pages)

        let scorecard =
            {| RunId = runId
               Set = set
               Seeds = seeds
               GitCommit = BuildStamp.current.Commit
               GitDirty = BuildStamp.current.Dirty
               Model = Llm.defaults.Model
               Loaded = model |> Option.map (fun (state, context) -> {| State = state; Context = context |})
               Settings = ModelGuard.recorded mode
               Notebook = arm.Notebook
               // #154: omitted when the run had no `--difficulty`.
               Difficulty = arm.Difficulty
               // #451: omitted when no story had a journey.
               Roads = RoadMetrics.ofStories (played |> List.map snd)
               Overall = overall runs
               ByScenario =
                runs
                |> List.groupBy _.Scenario
                |> List.map (fun (name, stories) ->
                    {| Scenario = name
                       Metrics = overall stories |})
               Stories = runs |}

        let json = JsonSerializer.Serialize(scorecard, reportOptions)
        File.WriteAllText(Path.Combine(folder, "scorecard.json"), json)
        let summary = JsonSerializer.Serialize(scorecard.Overall, reportOptions)
        File.WriteAllText(Path.Combine(folder, "report.html"), html $"RPGGen eval {runId}" summary samples)

        scorecard.Roads
        |> Option.iter (fun roads -> log $"\nROADS\n{JsonSerializer.Serialize(roads, reportOptions)}")

        log $"\nOVERALL\n{summary}\nwritten: {folder}"
        return if scorecard.Overall.InvariantViolations.IsEmpty then 0 else 1
    }
