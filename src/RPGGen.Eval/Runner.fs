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

/// JSON options for the reports we write (scorecards, summaries): indented, and NaN allowed (an empty ratio).
let reportOptions =
    JsonSerializerOptions(
        Json.options,
        WriteIndented = true,
        NumberHandling = Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    )

/// Who plays a scenario's turns: a fixed list of inputs, or the player-bot with a persona for a number of turns
/// (docs/PLAN.md "Scenarios"; #122).
type Player =
    | Scripted of string list
    | Bot of persona: Prompts.Persona * turns: int

    /// How many turns the scenario plays after its opening.
    member player.Turns =
        match player with
        | Scripted inputs -> inputs.Length
        | Bot(_, turns) -> turns

type Scenario =
    {
        Name: string
        Opening: string
        /// Ops applied after the opening, onto page 0's events (#105: fight scenarios open with foes present).
        /// Missing = none, so the dev and heldout scenarios are unchanged.
        Setup: Op list
        /// "script" (a list of inputs), or "persona" and "turns" for the player-bot.
        Player: Player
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
            | Prop "script" lines -> Scripted [ for line in lines.EnumerateArray() -> line.GetString() |> string ]
            | Prop "persona" name ->
                match Prompts.persona (name.GetString() |> string), root with
                | Ok persona, Prop "turns" turns when turns.GetInt32() > 0 -> Bot(persona, turns.GetInt32())
                | Ok _, _ -> failwith $"{file}: a persona needs \"turns\" (more than 0)"
                | Error error, _ -> failwith $"{file}: {error}"
            | _ -> failwith $"{file}: needs \"script\" or \"persona\""

        { Name = Path.GetFileNameWithoutExtension file
          Opening = root.GetProperty("opening").GetString() |> string
          Setup = setup
          Player = player })
    |> Array.toList

/// The opening page with a scenario's setup ops decided onto its events (fixed dice, like the fixtures). Every op
/// must be accepted: a frozen scenario whose setup the rules refuse is broken, not a story to play.
let withSetup (setup: Op list) (opening: Page) = Samples.withSetup setup opening

type StoryRun =
    { Scenario: string
      Seed: int
      Metrics: Metrics.StoryMetrics }

let git (args: string) =
    try
        let startInfo = ProcessStartInfo("git", args, RedirectStandardOutput = true, UseShellExecute = false)

        match Process.Start startInfo with
        | null -> "?"
        | started ->
            use gitProcess = started
            let out = gitProcess.StandardOutput.ReadToEnd().Trim()
            gitProcess.WaitForExit()
            out
    with _ ->
        "?"

/// LM Studio's view of the loaded model (Holly: it can silently reload at a smaller context).
let loadedModel (http: HttpClient) =
    task {
        try
            let! json = http.GetStringAsync("http://127.0.0.1:1234/api/v0/models")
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
type private Progress =
    { Pages: Page list
      Failures: int
      Retries: int }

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

/// The player-bot's user turn on the pages so far (the opening first), from what the players know: the party's
/// names, the non-players with them, the pages' one-line summaries and the latest page's words. Never the state
/// slice (hidden exits, facts, lore, the notebook).
let botPrompt (pages: Page list) =
    let world = pages |> List.fold (fun world page -> Evolve.fold world page.Events) Evolve.empty
    let named ids = ids |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name

    let people =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)
        |> List.map _.Name

    let summaries = pages |> List.map _.Summary |> List.filter (String.IsNullOrWhiteSpace >> not)
    let latest = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
    Prompts.playerBotUser (named world.Party) people summaries latest

/// A log line for a story run's step (`scenario` and `seed` in front), for the steps below.
let private log' (scenario: Scenario) (seed: int) (log: string -> unit) (page: int) (message: string) =
    log $"  {scenario.Name} s{seed} p{page} {message}"

/// `pages` with `seconds` under `stage` on the last page: a step that ran after that page (chronicle, remember,
/// plot), timed under the stage names the latency report reads (#34; docs/evals.md "Latency"). The page is stored as
/// it was; this is measurement only.
let withTiming (stage: string) (seconds: float) (pages: Page list) =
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
/// was written or not; a failed entry is logged and is due again after the next page. No entry due: the pages as they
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
                    return! Pipeline.chronicleEntry write title pages CancellationToken.None
                with error ->
                    return Some(Error $"transport: {error.Message}")
            }

        let seconds = elapsed stopwatch

        match entry, List.rev pages with
        | Some(Ok written), last :: earlier ->
            return List.rev ({ last with Chronicle = Some written } :: earlier) |> withTiming "chronicle" seconds
        | Some(Error error), last :: _ ->
            log last.Number $"NO CHRONICLE: {error.Split('\n')[0]}"
            return pages |> withTiming "chronicle" seconds
        | _ -> return pages
    }

/// The pages with their new memories embedded (#31; as the server does, Memories.recorder), the step's seconds on
/// the last page as "remember". A failure is logged; the next turn embeds what is missing, or recalls nothing.
let rememberStep (recaller: Recall.Recaller) (story: string) (log: int -> string -> unit) (pages: Page list) =
    task {
        let stopwatch = Diagnostics.Stopwatch.StartNew()
        let! result = Recall.remember recaller story pages CancellationToken.None
        let seconds = elapsed stopwatch

        match result with
        | Ok _ -> ()
        | Error error -> log (pages.Length - 1) $"NOT REMEMBERED: {error}"

        return pages |> withTiming "remember" seconds
    }

/// A run's story header for one scenario and seed. `difficulty` (#154, `run --difficulty`): None unless asked for,
/// so a plain run plays as before (the budget's High tier, death saves, morale at half HP, DCs as picked).
let header (difficulty: StoryDifficulty option) (scenario: Scenario) (seed: int) =
    { LogVersion = Store.currentLogVersion
      Id = $"{scenario.Name}-s{seed}"
      Title = Samples.openings[scenario.Opening].Bible.Title
      // The dice seed mixes the scenario's name with the seed number (#7), so two scenarios with the same number do
      // not share dice; scorecards and story ids keep the number.
      Seed = Rng.scenarioSeed scenario.Name seed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = difficulty }

/// `run --difficulty gentle|normal|hard` (#154), any case; no flag is None. Anything else is an error.
let difficultyOf (flagValue: string option) =
    match flagValue |> Option.map _.ToLowerInvariant() with
    | None -> Ok None
    | Some "gentle" -> Ok(Some StoryDifficulty.Gentle)
    | Some "normal" -> Ok(Some StoryDifficulty.Normal)
    | Some "hard" -> Ok(Some StoryDifficulty.Hard)
    | Some other -> Error $"unknown difficulty '{other}': gentle, normal or hard"

/// Play one scenario with one seed: its pages, failed turns and transport retries. A story whose opening fails
/// (after the retry) has no pages, and counts the opening and every turn as failed turns; the run goes on. A
/// player-bot that gives no input (after runJson's one resample) costs that turn, counted as a failed turn. With
/// `chronicle` (#29), after each page that makes an entry due the chronicler writes it onto that page, as the server
/// does (Chronicles.recorder); a failed entry is logged and is due again after the next page.
let playOne
    (engine: Pipeline.Engine)
    (chronicle: bool)
    (difficulty: StoryDifficulty option)
    (scenario: Scenario)
    (seed: int)
    (log: string -> unit)
    =
    task {
        let opening = Samples.openings[scenario.Opening]
        let header = header difficulty scenario seed

        let ignoreEvent (_: Pipeline.TurnEvent) = ()

        let turn pages input =
            withRetry (fun () -> Pipeline.turn engine header pages input ignoreEvent CancellationToken.None)

        // The pages with the chronicle entry written after the last of them, when one is due (#29).
        let chronicled (pages: Page list) =
            if chronicle then
                chronicleStep (Pipeline.chronicle engine) header.Title (log' scenario seed log) pages
            else
                Threading.Tasks.Task.FromResult pages

        // The pages with the DM's notebook as the plot step leaves it after the last of them (#30), when the engine's
        // notebook is on: as the server does (Plots.recorder), the opening included. Its seconds go on the page's
        // timings as "plot"; a plotter that wrote nothing is logged, and is asked again after the next page.
        let plotted (pages: Page list) =
            task {
                if not engine.Notebook then
                    return pages
                else
                    let stopwatch = Diagnostics.Stopwatch.StartNew()
                    let! step = Pipeline.plotStep (Pipeline.plotter engine) pages CancellationToken.None
                    let seconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 2)

                    match List.rev pages with
                    | last :: earlier ->
                        step.Problem
                        |> Option.iter (fun problem ->
                            log $"  {scenario.Name} s{seed} p{last.Number} NO PLOT: {problem}")

                        return
                            List.rev (
                                { last with
                                    Plotted = step.Notebook |> Option.orElse last.Plotted
                                    Timings = last.Timings.Add("plot", seconds) }
                                :: earlier
                            )
                    | [] -> return pages
            }

        // The pages' memories embedded after the last of them (#31), when the engine's retrieval is on: as the server
        // does (Memories.recorder), behind the chronicle entry.
        let remembered (pages: Page list) =
            match engine.Recall with
            | None -> Threading.Tasks.Task.FromResult pages
            | Some recaller -> rememberStep recaller header.Id (log' scenario seed log) pages

        let opened () =
            task {
                let! page = Pipeline.opening engine opening ignoreEvent CancellationToken.None
                return page |> Result.bind (withSetup scenario.Setup)
            }

        // The input for turn `index`: the script's line, or the player-bot's move on the pages so far. Only a bot
        // scenario makes the extra call, so scripted runs send the same requests as before.
        let inputFor =
            match scenario.Player with
            | Scripted inputs -> fun (_: Page list) (index: int) -> Threading.Tasks.Task.FromResult(Ok inputs[index])
            | Bot(persona, _) ->
                let bot =
                    Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" (Prompts.playerBot persona) 0.9f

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
                                    if input = "" then Error "the player-bot wrote nothing" else Ok input)
                        with error ->
                            return Error $"transport: {error.Message}"
                    }

        match! withRetry opened with
        | Error error, retried ->
            log $"  {scenario.Name} s{seed} OPENING FAILED: {error}"
            return [], 1 + scenario.Player.Turns, (if retried then 1 else 0)
        | Ok first, openingRetried ->
            let! rememberedOpening = remembered [ first ]
            // The DM's first plan, written after the opening (#30).
            let! opened = plotted rememberedOpening

            // One input at a time, in order: each turn sees the pages before it.
            let! story =
                TaskSeq.ofList [ 0 .. scenario.Player.Turns - 1 ]
                |> TaskSeq.foldAsync
                    (fun (progress: Progress) index ->
                        task {
                            match! inputFor progress.Pages index with
                            | Error error ->
                                log $"  {scenario.Name} s{seed} PLAYER-BOT FAILED: {error.Split('\n')[0]}"

                                return
                                    { progress with
                                        Failures = progress.Failures + 1 }
                            | Ok input ->
                                let! outcome, retried = turn progress.Pages input

                                let progress =
                                    if retried then
                                        { progress with
                                            Retries = progress.Retries + 1 }
                                    else
                                        progress

                                match outcome with
                                | Ok page ->
                                    let total = page.Timings.TryFind "total" |> Option.defaultValue 0.0
                                    log $"  {scenario.Name} s{seed} p{page.Number} {total:F1}s"
                                    let! pages = chronicled (progress.Pages @ [ page ])
                                    let! pages = remembered pages
                                    let! pages = plotted pages
                                    return { progress with Pages = pages }
                                | Error error ->
                                    log $"  {scenario.Name} s{seed} TURN FAILED: {error}"

                                    return
                                        { progress with
                                            Failures = progress.Failures + 1 }
                        })
                    { Pages = opened
                      Failures = 0
                      Retries = if openingRetried then 1 else 0 }

            return story.Pages, story.Failures, story.Retries
    }

/// Totals over a set of story runs.
let overall (runs: StoryRun list) =
    let metrics = runs |> List.map _.Metrics
    let ratio = Stats.ratio
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

    let timing key =
        let seconds = metrics |> List.collect (fun story -> story.Timings.TryFind key |> Option.defaultValue [])

        {| P50 = Stats.median seconds
           P95 = Stats.percentile 0.95 seconds |}

    {| Stories = runs.Length
       Pages = total _.Pages
       TurnFailures = total _.TurnFailures
       TransportRetries = total _.TransportRetries
       InvariantViolations = metrics |> List.collect _.InvariantViolations
       OpRejectionFinal = ratio (total _.OpsRejected) (total _.OpsRequested)
       OpRejectionFirst = ratio (total _.FirstOpsRejected) (total _.FirstOpsRequested)
       OpsAcceptedPerPage = float (total _.OpsRequested - total _.OpsRejected) / float (max 1 (total _.Pages))
       RepairRate = ratio (total _.RepairPages) (total _.Pages)
       // Information only (#131; docs/evals.md "Rejections by kind"): first-attempt rejections on turn pages.
       FirstRejectedByKind =
        metrics
        |> List.collect _.FirstRejectedKinds
        |> List.groupBy fst
        |> List.map (fun (kind, counts) ->
            {| Kind = kind
               Count = counts |> List.sumBy snd |})
        |> List.sortBy (fun kind -> -kind.Count, kind.Kind)
       RollRate = ratio (total _.RollingActions) (total _.Actions)
       CheckSuccess = ratio (total _.ChecksPassed) (total _.Checks)
       DcHistogram = metrics |> List.collect _.Dcs |> List.countBy id |> List.sort
       GameWords = ratio (total _.GameWordPages) (total _.Pages)
       LengthOk = ratio (total _.LengthOkPages) (total _.Pages)
       WordsMedian = Stats.median (metrics |> List.collect _.Words |> List.map float)
       EchoMean = Stats.mean (metrics |> List.collect _.EchoRates)
       // Repetition (#33; docs/evals.md): information only until its noise is measured.
       RepetitionAcross =
        ratio
            (total (fun story -> story.Repetition.RepeatedAcross))
            (total (fun story -> story.Repetition.PhrasesAcross))
       RepetitionWithin =
        ratio
            (total (fun story -> story.Repetition.RepeatedWithin))
            (total (fun story -> story.Repetition.PhrasesWithin))
       RepetitionTop =
        metrics
        |> List.collect _.Repetition.Top
        |> List.groupBy _.Phrase
        |> List.map (fun (phrase, counts) ->
            {| Phrase = phrase
               PagesUsed = counts |> List.sumBy _.PagesUsed
               Stories = counts.Length |})
        |> List.sortBy (fun top -> -top.PagesUsed, top.Phrase)
        |> List.truncate 10
       // Stalled scenes (#122; docs/evals.md): information only until its noise is measured.
       StallSamePlace = ratio (total _.Stalls.SamePlacePages) (total _.Pages)
       StallNoNews = ratio (total _.Stalls.NoNewsPages) (total _.Pages)
       StallRepeated = ratio (total _.Stalls.RepeatedPages) (total _.Pages)
       StuckPages = ratio (total _.Stalls.StuckPages) (total _.Pages)
       Stalls = total _.Stalls.Runs.Length
       StalledPages = ratio (total (fun story -> List.sum story.Stalls.Runs)) (total _.Pages)
       LongestStuckRun = metrics |> List.map _.Stalls.LongestRun |> List.fold max 0
       StallStories = metrics |> List.filter (fun story -> not story.Stalls.Runs.IsEmpty) |> List.length
       // XP (#133; docs/evals.md "XP"): information only.
       Xp =
        let perMember (story: Metrics.StoryMetrics) =
            if story.Xp.Members = 0 then 0.0 else float story.Xp.Gained / float story.Xp.Members

        {| Gained = total _.Xp.Gained
           FromRounds = total _.Xp.FromRounds
           PerMemberPerStory = Stats.mean (metrics |> List.map perMember)
           LevelUps = total _.Xp.LevelUps
           StoriesWithXp = metrics |> List.filter (fun story -> story.Xp.Gained > 0) |> List.length |}
       // Failed rolls that change nothing (#30, fail forward; docs/evals.md "Failed rolls"): information only.
       FailedStuck = ratio (total _.Stalls.FailedUnchanged) (total _.Stalls.FailedPages)
       // The costs the fail-forward note named (#30 round 3; docs/evals.md "Failed rolls"): information only.
       Costs =
        {| Steps = total _.Costs.Steps
           StepsFilled = total _.Costs.StepsFilled
           PendingSteps = total _.Costs.PendingSteps
           Positions = total _.Costs.Positions
           Gear = total _.Costs.Gear |}
       // What the pages with a cost took from the party (#30 round 4; docs/evals.md "Failed rolls"): information
       // only. The two `Most` values are the most in one story.
       CostHarms =
        {| ItemsDestroyed = total _.CostHarms.ItemsDestroyed
           ItemsDropped = total _.CostHarms.ItemsDropped
           KitLost = total _.CostHarms.KitLost
           Conditions = total _.CostHarms.Conditions
           ConditionRepeats = total _.CostHarms.ConditionRepeats
           DamagePages = total _.CostHarms.DamagePages
           Downs = total _.CostHarms.Downs
           MostDestroyed = metrics |> List.map _.CostHarms.ItemsDestroyed |> List.fold max 0
           MostLost =
            metrics
            |> List.map (fun story -> story.CostHarms.ItemsDestroyed + story.CostHarms.ItemsDropped)
            |> List.fold max 0 |}
       // The DM's notebook (#30; docs/evals.md "The DM's notebook"): information only; all 0 with the notebook off.
       Notebook =
        {| PlotSteps = total _.Notebook.PlotSteps
           MissingPlotSteps = total _.Notebook.MissingPlotSteps
           ScenesAnswered = total _.Notebook.ScenesAnswered
           ClockSteps = total _.Notebook.ClockSteps
           ClocksFilled = total _.Notebook.ClocksFilled
           ClocksStopped = total _.Notebook.ClocksStopped
           Complications = total _.Notebook.Complications
           CluesFound = total _.Notebook.CluesFound
           SecretsEarned = total _.Notebook.SecretsEarned
           Secrets = total _.Notebook.Secrets
           SecretLeaks = ratio (total _.Notebook.SecretLeakPages) (total _.Pages)
           NoteEchoes = ratio (total _.Notebook.NoteEchoPages) (total _.Pages) |}
       // Sticky DCs (#135; docs/evals.md "Sticky DCs"): information only; all 0 before #135.
       Sticky =
        {| TargetQuestions = total _.Sticky.TargetQuestions
           AgainstChecks = total _.Sticky.AgainstChecks
           TiedThings = total _.Sticky.TiedThings
           TiedWays = total _.Sticky.TiedWays
           TiedPlaces = total _.Sticky.TiedPlaces
           TiedPeople = total _.Sticky.TiedPeople
           DcsSet = total _.Sticky.DcsSet
           DcsKept = total _.Sticky.DcsKept
           DcsChanged = total _.Sticky.DcsChanged
           DcsForgotten = total _.Sticky.DcsForgotten
           Retries = total _.Sticky.Retries |}
       // Soak (#32; docs/evals.md "Soak"): information only. Full windows pooled by position; drift = last - first.
       Soak =
        (let full =
            metrics
            |> List.map (fun story -> story.Soak |> List.filter (fun window -> window.Pages = Metrics.soakWindow))

         let deepest = full |> List.map List.length |> List.fold max 0

         let windows =
             [ for position in 0 .. deepest - 1 ->
                   let here = full |> List.choose (List.tryItem position)
                   let sum (count: Metrics.SoakWindow -> int) = here |> List.sumBy count
                   let pages = sum _.Pages

                   {| Window = position + 1
                      FirstPage = position * Metrics.soakWindow + 1
                      Stories = here.Length
                      Pages = pages
                      ViolationsPerPage = float (sum _.Violations) / float pages
                      Recreations = ratio (sum _.RecreationPages) pages
                      EchoMean = (here |> List.sumBy _.EchoSum) / float pages
                      UnknownNames = ratio (sum _.UnknownNamePages) pages
                      OpRejectionFirst = ratio (sum _.FirstOpsRejected) (sum _.FirstOpsRequested)
                      LengthOk = ratio (sum _.LengthOkPages) pages |} ]

         {| SoakPages = Metrics.soakPages
            // Turn and round pages: a fight's turns are round pages.
            ShortStories =
             metrics
             |> List.filter (fun story -> story.Pages + story.RoundMarks.Pages < Metrics.soakPages)
             |> List.length
            Windows = windows
            Drift =
             match windows with
             | first :: _ :: _ ->
                 let last = List.last windows

                 Some
                     {| From = first.Window
                        To = last.Window
                        ViolationsPerPage = last.ViolationsPerPage - first.ViolationsPerPage
                        Recreations = last.Recreations.Rate - first.Recreations.Rate
                        EchoMean = last.EchoMean - first.EchoMean
                        UnknownNames = last.UnknownNames.Rate - first.UnknownNames.Rate
                        OpRejectionFirst = last.OpRejectionFirst.Rate - first.OpRejectionFirst.Rate
                        LengthOk = last.LengthOk.Rate - first.LengthOk.Rate |}
             | _ -> None |})
       UnknownNames = ratio (total _.UnknownNamePages) (total _.Pages)
       UnknownNameSamples =
        metrics
        |> List.collect _.UnknownNames
        |> List.countBy id
        |> List.sortByDescending snd
        |> List.truncate 20
       // Proposed (docs/evals.md, "Re-creations"): descriptive until its noise is measured.
       Recreations = ratio (total _.RecreationPages) (total _.Pages)
       RecreationStories = metrics |> List.filter (fun story -> story.RecreationPages > 0) |> List.length
       RecreationSamples =
        metrics
        |> List.collect _.Recreations
        |> List.countBy id
        |> List.sortByDescending snd
        |> List.truncate 20
       // Information only (docs/evals.md, "Hostile NPCs created on calm pages"): no pass mark.
       CalmPages = total _.CalmPages
       CalmHostileCreated = total _.CalmHostileCreated
       CalmHostilePeople = total _.CalmHostilePeople.Length
       CalmHostileSamples =
        metrics
        |> List.collect _.CalmHostilePeople
        |> List.countBy id
        |> List.sortByDescending snd
        |> List.truncate 20
       // Round pages, apart from the marks above (#105; docs/evals.md "Fights"): descriptive until the noise runs.
       RoundPageMarks =
        let marks = metrics |> List.map _.RoundMarks
        let sum (count: Metrics.RoundMarks -> int) = marks |> List.sumBy count

        {| Pages = sum _.Pages
           OpRejectionFirst = ratio (sum _.FirstOpsRejected) (sum _.FirstOpsRequested)
           OpRejectionFinal = ratio (sum _.OpsRejected) (sum _.OpsRequested)
           GameWords = ratio (sum _.GameWordPages) (sum _.Pages)
           LengthOk = ratio (sum _.LengthOkPages) (sum _.Pages)
           WordsMedian = Stats.median (marks |> List.collect _.Words |> List.map float)
           UnknownNames = ratio (sum _.UnknownNamePages) (sum _.Pages) |}
       Fight =
        let fights = metrics |> List.map _.Fight
        let sum (count: Metrics.FightMetrics -> int) = fights |> List.sumBy count
        let rounds = fights |> List.collect _.RoundsPerFight

        // A count only a later ticket records: None (left out of the JSON) when no story recorded it, never 0.
        let recorded (count: Metrics.FightMetrics -> int option) =
            match fights |> List.choose count with
            | [] -> None
            | counts -> Some(List.sum counts)

        {| RoundPages = sum _.RoundPages
           FightsStarted = sum _.FightsStarted
           FightEnds = fights |> List.collect _.FightEnds |> List.countBy string |> List.sort
           RoundsPerFight =
            {| Median = Stats.median (rounds |> List.map float)
               Max = if rounds.IsEmpty then 0 else List.max rounds |}
           StuckFights = rounds |> List.filter (fun count -> count > 10) |> List.length
           UnfinishedFights = sum _.UnfinishedFights
           Defaulted = ratio (sum _.Defaulted) (sum _.PartyTurns)
           FoeTurns = sum _.FoeTurns
           FoeFallbacks = recorded _.FoeFallbacks |> Option.map (fun hits -> ratio hits (sum _.FoeTurns))
           HarmDropped =
            recorded _.HarmDropped |> Option.map (fun count -> float count / float (max 1 (sum _.RoundPages)))
           XpDropped = recorded _.XpDropped |> Option.map (fun count -> float count / float (max 1 (sum _.RoundPages)))
           FoeAttackAsHazard = sum _.FoeAttackAsHazard
           PcDowns = sum _.PcDowns
           PcDeaths = sum _.PcDeaths
           PartyFell = sum _.PartyFell
           RoundOrderNarration = Stats.mean (fights |> List.collect _.RoundOrderNarration)
           DownedRoundPages = sum _.DownedRoundPages
           DownedActing = ratio (sum _.DownedActing) (sum _.DownedRoundPages)
           DownedActingBeat = ratio (sum _.DownedActingBeat) (sum _.DownedRoundPages)
           ProneOnStanding = sum _.ProneOnStanding
           ProneDropped = recorded _.ProneDropped |}
       // Retrieval (#31; docs/evals.md "Retrieval"): information only; all 0 with the switch off.
       Recall =
        (let marks = metrics |> List.map (fun story -> Metrics.recallMarks story.Timings)
         let sum (count: Metrics.RecallMarks -> int) = marks |> List.sumBy count

         {| Pages = sum _.Pages
            WithCandidates = sum _.WithCandidates
            // Of the pages with a candidate, as `recall <run>` and the design's mark (retrieval.md section 10) count.
            Recalled = ratio (sum _.Recalled) (sum _.WithCandidates)
            Items = sum _.Items
            Characters = sum _.Characters
            Candidates = sum _.Candidates
            BelowFloor = sum _.BelowFloor
            Failures = sum _.Failures
            Seconds =
             (let seconds = marks |> List.collect _.Seconds

              {| P50 = Stats.median seconds
                 P95 = Stats.percentile 0.95 seconds |}) |})
       Interpret = timing "interpret"
       Resolve = timing "resolve"
       Repair = timing "repair"
       Narrate = timing "narrate"
       NarrateFirst = timing "narrate_first"
       Total = timing "total" |}

/// Retrieval for an eval (#31): the nomic embedder in LM Studio over `http`, or with `lexical` the word-hash stand-in
/// (no model: the offline baseline), with a memo kept in memory for the run.
let recaller (http: HttpClient) (lexical: bool) : Recall.Recaller =
    { Embedder = if lexical then Recall.lexical else Recall.embedder http Llm.defaults Recall.model
      Model = if lexical then "lexical" else Recall.model
      Shelf = Recall.inMemory ()
      Settings = Recall.defaults }

/// One line of a run's pages.jsonl.
type SavedPage =
    { Scenario: string
      Seed: int
      Page: Page }

/// `rescore <run> [--out <file>]`: the story metrics recomputed from a saved run's pages with the current code
/// (no model calls), written to `output` (by default `rescore.json` beside the original scorecard, which is left
/// alone). Failures and retries are not in the pages; they come from the original scorecard. Fails on runs whose
/// pages no longer read as `Page` (then `spikes/phase1/recreations.fsx` is the instrument for re-creations).
let rescore (folder: string) (output: string) =
    let lines = File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))

    let saved =
        lines
        |> Array.toList
        |> List.mapi (fun index line ->
            Json.deserialize<SavedPage> line |> Result.mapError (sprintf "line %d: %s" (index + 1)))
        |> List.sequenceResultM

    // ((scenario, seed), (turn failures, transport retries)) in the original scorecard's order.
    let counted =
        let path = Path.Combine(folder, "scorecard.json")

        if not (File.Exists path) then
            []
        else
            use doc = JsonDocument.Parse(File.ReadAllText path)

            match doc.RootElement with
            | Prop "Stories" stories ->
                [ for story in stories.EnumerateArray() do
                      let metrics = story.GetProperty "Metrics"

                      (story.GetProperty("Scenario").GetString() |> string, story.GetProperty("Seed").GetInt32()),
                      (metrics.GetProperty("TurnFailures").GetInt32(),
                       metrics.GetProperty("TransportRetries").GetInt32()) ]
            | _ -> []

    match saved with
    | Error error ->
        eprintfn
            "rescore: %s does not read as the current Page type (%s); use spikes/phase1/*.fsx for old runs"
            folder
            error

        2
    | Ok saved ->
        let pages =
            saved
            |> List.groupBy (fun line -> line.Scenario, line.Seed)
            |> List.map (fun (key, lines) -> key, lines |> List.map _.Page)

        let counts = Map.ofList counted
        let pagesOf = Map.ofList pages

        // Every story of the original scorecard, a failed opening too (no pages, #140), then any story with pages
        // the scorecard does not list.
        let keys = (counted |> List.map fst) @ (pages |> List.map fst) |> List.distinct

        let runs =
            keys
            |> List.map (fun (scenario, seed) ->
                let failures, retries = counts.TryFind(scenario, seed) |> Option.defaultValue (0, 0)

                let story = pagesOf.TryFind(scenario, seed) |> Option.defaultValue []

                ({ Scenario = scenario
                   Seed = seed
                   Metrics = Metrics.ofStory story failures retries }
                : StoryRun))

        let rescored =
            {| RunId = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)
               Rescored = DateTime.Now.ToString("yyyyMMdd-HHmmss")
               GitCommit = git "rev-parse --short HEAD"
               Overall = overall runs
               ByScenario =
                runs
                |> List.groupBy _.Scenario
                |> List.map (fun (name, stories) ->
                    {| Scenario = name
                       Metrics = overall stories |}) |}

        File.WriteAllText(output, JsonSerializer.Serialize(rescored, reportOptions))
        let recreations = rescored.Overall.Recreations

        printfn
            "%s: %d stories, %d pages; Recreations %d/%d pages (%.1f%%), stories with one %d; calm pages %d, hostile created on them %d, of them people %d; repetition across %.1f%% within %.1f%%; stalls %d (%d pages, %d stories), stuck pages %d, longest stuck run %d; written %s"
            rescored.RunId
            rescored.Overall.Stories
            rescored.Overall.Pages
            recreations.Hits
            recreations.Of
            (100.0 * recreations.Rate)
            rescored.Overall.RecreationStories
            rescored.Overall.CalmPages
            rescored.Overall.CalmHostileCreated
            rescored.Overall.CalmHostilePeople
            (100.0 * rescored.Overall.RepetitionAcross.Rate)
            (100.0 * rescored.Overall.RepetitionWithin.Rate)
            rescored.Overall.Stalls
            rescored.Overall.StalledPages.Hits
            rescored.Overall.StallStories
            rescored.Overall.StuckPages.Hits
            rescored.Overall.LongestStuckRun
            output

        let xp = rescored.Overall.Xp

        printfn
            "  XP %d (round pages %d), %.0f per member per story, stories with XP %d, level-ups %d"
            xp.Gained
            xp.FromRounds
            xp.PerMemberPerStory
            xp.StoriesWithXp
            xp.LevelUps

        let first = rescored.Overall.OpRejectionFirst
        let repairs = rescored.Overall.RepairRate

        printfn
            "  first-attempt rejections %d/%d (%.1f%%), repair pages %d/%d (%.1f%%); by kind:"
            first.Hits
            first.Of
            (100.0 * first.Rate)
            repairs.Hits
            repairs.Of
            (100.0 * repairs.Rate)

        for kind in rescored.Overall.FirstRejectedByKind do
            printfn "    %3d  %s" kind.Count kind.Kind

        let failedStuck = rescored.Overall.FailedStuck

        printfn
            "  failed-roll pages that change nothing %d/%d (%.1f%%)"
            failedStuck.Hits
            failedStuck.Of
            (100.0 * failedStuck.Rate)

        let costs = rescored.Overall.Costs

        printfn
            "  failed-roll costs named: clock steps %d (filled after the page %d), pending steps %d, position %d, gear %d"
            costs.Steps
            costs.StepsFilled
            costs.PendingSteps
            costs.Positions
            costs.Gear

        let harms = rescored.Overall.CostHarms

        printfn
            "  failed-roll costs took: items destroyed %d (most in a story %d), dropped %d (most lost in a story %d), weapons and armour %d, conditions %d (repeated %d), damage on %d pages, downs %d"
            harms.ItemsDestroyed
            harms.MostDestroyed
            harms.ItemsDropped
            harms.MostLost
            harms.KitLost
            harms.Conditions
            harms.ConditionRepeats
            harms.DamagePages
            harms.Downs

        let notebook = rescored.Overall.Notebook

        printfn
            "  notebook: plot steps %d (missing %d), scenes answered %d, clock steps %d (filled %d, stopped %d), complications %d, clues found %d, secrets earned %d/%d, secret leaks %d/%d pages, note echoes %d"
            notebook.PlotSteps
            notebook.MissingPlotSteps
            notebook.ScenesAnswered
            notebook.ClockSteps
            notebook.ClocksFilled
            notebook.ClocksStopped
            notebook.Complications
            notebook.CluesFound
            notebook.SecretsEarned
            notebook.Secrets
            notebook.SecretLeaks.Hits
            notebook.SecretLeaks.Of
            notebook.NoteEchoes.Hits

        let sticky = rescored.Overall.Sticky

        printfn
            "  sticky DCs: target questions %d, %d checks tied (things %d, ways %d, the place %d, people and creatures %d), DCs set %d, kept %d (changed %d), forgotten %d, retries %d"
            sticky.TargetQuestions
            sticky.AgainstChecks
            sticky.TiedThings
            sticky.TiedWays
            sticky.TiedPlaces
            sticky.TiedPeople
            sticky.DcsSet
            sticky.DcsKept
            sticky.DcsChanged
            sticky.DcsForgotten
            sticky.Retries

        let recall = rescored.Overall.Recall

        printfn
            "  recall: ran on %d pages (%d with candidates), recalled on %d, %d items, %d characters, %d of %d candidates under the floor, %d failures"
            recall.Pages
            recall.WithCandidates
            recall.Recalled.Hits
            recall.Items
            recall.Characters
            recall.BelowFloor
            recall.Candidates
            recall.Failures

        let soak = rescored.Overall.Soak

        printfn
            "  soak: turn failures %d, invariant violations %d, stories under %d pages %d; by window of %d turn pages (stories, breaks per page, re-creations, echo, unknown names, first rejections, length ok):"
            rescored.Overall.TurnFailures
            rescored.Overall.InvariantViolations.Length
            soak.SoakPages
            soak.ShortStories
            Metrics.soakWindow

        for window in soak.Windows do
            printfn
                "    pages %3d-%3d  %d  %.2f  %.1f%%  %.1f%%  %.1f%%  %.1f%%  %.1f%%"
                window.FirstPage
                (window.FirstPage + Metrics.soakWindow - 1)
                window.Stories
                window.ViolationsPerPage
                (100.0 * window.Recreations.Rate)
                (100.0 * window.EchoMean)
                (100.0 * window.UnknownNames.Rate)
                (100.0 * window.OpRejectionFirst.Rate)
                (100.0 * window.LengthOk.Rate)

        match soak.Drift with
        | Some drift ->
            printfn
                "    drift (window %d - window %d, points): breaks per page %+.2f, re-creations %+.1f, echo %+.1f, unknown names %+.1f, first rejections %+.1f, length ok %+.1f"
                drift.To
                drift.From
                drift.ViolationsPerPage
                (100.0 * drift.Recreations)
                (100.0 * drift.EchoMean)
                (100.0 * drift.UnknownNames)
                (100.0 * drift.OpRejectionFirst)
                (100.0 * drift.LengthOk)
        | None -> printfn "    drift: fewer than two full windows"

        0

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
        WornNote: bool
        /// The rolling chronicle (#29) written during play.
        Chronicle: bool
        /// The DM's notebook (#30): the plot step after each page and the Resolver's note.
        Notebook: bool
        /// The fail-forward note (#30).
        FailForward: bool
        /// Retrieval (#31): the Resolver's slice ends with the older records closest to the action. Needs the
        /// embedder loaded in LM Studio.
        Recall: bool
        /// The story difficulty every story is played at (#154): None unless `--difficulty` is given.
        Difficulty: StoryDifficulty option
    }

let run (root: string) (set: string) (seeds: int) (label: string) (arm: Arm) =
    let wornNote, chronicle = arm.WornNote, arm.Chronicle

    task {
        let scenarios = loadScenarios (Path.Combine(root, "evals", "scenarios", set))
        use http = Cassette.httpClient Cassette.Live

        let engine =
            { Pipeline.create http Llm.defaults with
                WornNote = wornNote
                Notebook = arm.Notebook
                FailForward = arm.FailForward
                Recall = if arm.Recall then Some(recaller http false) else None }

        let stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss")
        let runId = $"{stamp}-{label}"
        let folder = Path.Combine(root, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        let pagesFile = Path.Combine(folder, "pages.jsonl")
        let logFile = Path.Combine(folder, "log.txt")

        let log (line: string) =
            printfn "%s" line
            File.AppendAllText(logFile, line + "\n")

        let! mode = ModelGuard.detect "before the run"

        // The mode on disk from the start, so `latency` can tell an unfinished run's mode (#173).
        File.WriteAllText(
            Path.Combine(folder, "settings.json"),
            JsonSerializer.Serialize(ModelGuard.recorded mode, reportOptions)
        )

        if arm.Recall then
            do! ModelGuard.ensureHas Recall.model "before the run"

        let! model = loadedModel http
        let difficultyName = arm.Difficulty |> Option.map string |> Option.defaultValue "none"

        log
            $"run {runId}: {scenarios.Length} scenarios x {seeds} seeds; model {model}; mode {ModelGuard.modeName mode}; worn note {wornNote}; chronicle {chronicle}; notebook {arm.Notebook}; fail forward {arm.FailForward}; recall {arm.Recall}; difficulty {difficultyName}"

        match model with
        | Some(_, context) when context > 0 && context < (ModelGuard.settings mode).Context ->
            log $"WARNING: Gemma loaded at {context} context, expected {(ModelGuard.settings mode).Context}"
        | None -> log "WARNING: could not read LM Studio's loaded model"
        | _ -> ()

        // Every scenario once per seed, one story at a time (one model), pages written as each story ends.
        let! played =
            TaskSeq.ofList
                [ for scenario in scenarios do
                      for seed in 1..seeds -> scenario, seed ]
            |> TaskSeq.mapAsync (fun (scenario, seed) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {scenario.Name} seed {seed}"
                    let! pages, failures, retries = playOne engine chronicle arm.Difficulty scenario seed log

                    for page in pages do
                        File.AppendAllText(
                            pagesFile,
                            Json.serialize
                                {| Scenario = scenario.Name
                                   Seed = seed
                                   Page = page |}
                            + "\n"
                        )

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
               GitCommit = git "rev-parse --short HEAD"
               GitDirty = git "status --porcelain" <> ""
               Model = Llm.defaults.Model
               Loaded = model |> Option.map (fun (state, context) -> {| State = state; Context = context |})
               Settings = ModelGuard.recorded mode
               WornNote = wornNote
               Chronicle = chronicle
               Notebook = arm.Notebook
               FailForward = arm.FailForward
               // #154: omitted when the run had no `--difficulty`.
               Difficulty = arm.Difficulty
               Recall =
                engine.Recall
                |> Option.map (fun recaller ->
                    {| Embedder = recaller.Model
                       Settings = recaller.Settings |})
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
        log $"\nOVERALL\n{summary}\nwritten: {folder}"
        return if scorecard.Overall.InvariantViolations.IsEmpty then 0 else 1
    }
