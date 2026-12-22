/// The scorecard of a story run (docs/evals.md): the totals over a set of stories, by code from each story's metrics.
module RPGGen.Eval.Scorecard

open RPGGen.Core

/// One story played (or rescored): its scenario, seed and metrics.
type StoryRun =
    { Scenario: string
      Seed: int
      Metrics: Metrics.StoryMetrics }

/// One line of a run's pages.jsonl.
type SavedPage =
    { Scenario: string
      Seed: int
      Page: Page }

let private ratio = Stats.ratio

let private timing (metrics: Metrics.StoryMetrics list) key =
    let seconds = metrics |> List.collect (fun story -> story.Timings.TryFind key |> Option.defaultValue [])

    {| P50 = Stats.median seconds
       P95 = Stats.percentile 0.95 seconds |}

/// The 20 most common samples, most first.
let private commonSamples (samples: string list) =
    samples |> List.countBy id |> List.sortByDescending snd |> List.truncate 20

/// First-attempt rejections on turn pages by kind (#131; docs/evals.md "Rejections by kind"): information only.
let private firstRejectedByKind (metrics: Metrics.StoryMetrics list) =
    metrics
    |> List.collect _.FirstRejectedKinds
    |> List.groupBy fst
    |> List.map (fun (kind, counts) ->
        {| Kind = kind
           Count = counts |> List.sumBy snd |})
    |> List.sortBy (fun kind -> -kind.Count, kind.Kind)

/// Pooled from every phrase of every story, not from each story's own top 10 (#215).
let private repetitionTop (metrics: Metrics.StoryMetrics list) =
    metrics
    |> List.collect (fun story -> Map.toList story.Repetition.PagesByPhrase)
    |> List.groupBy fst
    |> List.map (fun (phrase, counts) ->
        {| Phrase = phrase
           PagesUsed = counts |> List.sumBy snd
           Stories = counts.Length |})
    |> List.filter (fun top -> top.PagesUsed >= 2)
    |> List.sortBy (fun top -> -top.PagesUsed, top.Phrase)
    |> List.truncate 10

/// XP (#133; docs/evals.md "XP"): information only.
let xp (metrics: Metrics.StoryMetrics list) =
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

    let perMember (story: Metrics.StoryMetrics) =
        if story.Xp.Members = 0 then 0.0 else float story.Xp.Gained / float story.Xp.Members

    {| Gained = total _.Xp.Gained
       FromRounds = total _.Xp.FromRounds
       PerMemberPerStory = Stats.mean (metrics |> List.map perMember)
       LevelUps = total _.Xp.LevelUps
       StoriesWithXp = metrics |> List.filter (fun story -> story.Xp.Gained > 0) |> List.length |}

/// The DM's notebook (#30; docs/evals.md "The DM's notebook"): information only; all 0 with the notebook off.
let notebook (metrics: Metrics.StoryMetrics list) =
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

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

/// Story threads (docs/evals.md "Threads"): information only.
let threads (metrics: Metrics.StoryMetrics list) =
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

    {| ThreadsOpened = total _.Threads.ThreadsOpened
       ThreadsClosed = total _.Threads.ThreadsClosed
       Callbacks = total _.Threads.Callbacks
       LongestUnlinkedRun = metrics |> List.map _.Threads.LongestUnlinkedRun |> List.fold max 0
       LongestUnlinkedOutsideSafe = metrics |> List.map _.Threads.LongestUnlinkedOutsideSafe |> List.fold max 0 |}

/// The story arc (#211; docs/evals.md "The story arc"): information only; all 0 without an arc.
let arc (metrics: Metrics.StoryMetrics list) =
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count
    let revisions = metrics |> List.collect _.Arc.Revisions

    {| Arcs = total _.Arc.Arcs
       ActsEnded = total _.Arc.ActsEnded
       ActEnds = metrics |> List.map _.Arc.ActEnds
       BeatsReached = total _.Arc.BeatsReached
       BeatsLost = total _.Arc.BeatsLost
       BeatsOpened = total _.Arc.BeatsOpened
       CastDue = total _.Arc.CastDue
       CastBound = total _.Arc.CastBound
       NearMisses = metrics |> List.collect _.Arc.NearMisses
       // Bound over bound and missed, both in cast entries (#234).
       BindRate =
        ratio (total _.Arc.CastBound) (total _.Arc.CastBound + total (fun story -> story.Arc.NearMisses.Length))
       Pushes = total _.Arc.Pushes
       WaitPushes = total _.Arc.WaitPushes
       Revisions = revisions |> List.countBy fst
       RevisionsInferred = total _.Arc.RevisionsInferred
       MeanEdits = if revisions.IsEmpty then 0.0 else revisions |> List.averageBy (snd >> float)
       ThroughlineMidAct = total _.Arc.ThroughlineMidAct
       PlacesJudged = total _.Arc.PlacesJudged
       PlacesSafe = total _.Arc.PlacesSafe
       SafePages = total _.Arc.SafePages
       ArcLeaks = ratio (total _.Arc.ArcLeakPages) (total _.Pages)
       ArcLeakPages = metrics |> List.map _.Arc.ArcLeaks
       Closed = total _.Arc.Closed
       LooksWritten = total _.Arc.LooksWritten
       LooksRefused = total _.Arc.LooksRefused |}

/// Sticky DCs (#135; docs/evals.md "Sticky DCs"): information only; all 0 before #135.
let sticky (metrics: Metrics.StoryMetrics list) =
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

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

/// Soak (#32; docs/evals.md "Soak"): information only. Full windows pooled by position; drift = last - first.
let soak (metrics: Metrics.StoryMetrics list) =
    let full =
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
       // Turn and round pages: a fight's turns are round pages. A story that ended is over, not short (#279).
       ShortStories =
        metrics
        |> List.filter (fun story -> story.Ended.IsNone && story.Pages + story.RoundMarks.Pages < Metrics.soakPages)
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
        | _ -> None |}

/// Round pages, apart from the marks above (#105; docs/evals.md "Fights"): descriptive until the noise runs.
let private roundPageMarks (metrics: Metrics.StoryMetrics list) =
    let marks = metrics |> List.map _.RoundMarks
    let sum (count: Metrics.RoundMarks -> int) = marks |> List.sumBy count

    {| Pages = sum _.Pages
       OpRejectionFirst = ratio (sum _.FirstOpsRejected) (sum _.FirstOpsRequested)
       OpRejectionFinal = ratio (sum _.OpsRejected) (sum _.OpsRequested)
       GameWords = ratio (sum _.GameWordPages) (sum _.Pages)
       LengthOk = ratio (sum _.LengthOkPages) (sum _.Pages)
       WordsMedian = Stats.median (marks |> List.collect _.Words |> List.map float)
       UnknownNames = ratio (sum _.UnknownNamePages) (sum _.Pages) |}

/// Fights (#105; docs/evals.md "Fights"): descriptive until the noise runs.
let private fight (metrics: Metrics.StoryMetrics list) =
    let fights = metrics |> List.map _.Fight
    let sum (count: FightMetrics.FightMetrics -> int) = fights |> List.sumBy count
    let rounds = fights |> List.collect _.RoundsPerFight

    // A count only a later ticket records: None (left out of the JSON) when no story recorded it, never 0.
    let recorded (count: FightMetrics.FightMetrics -> int option) =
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
       HarmDropped = recorded _.HarmDropped |> Option.map (fun count -> float count / float (max 1 (sum _.RoundPages)))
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
       UnarmedTurnPages = sum _.UnarmedTurnPages
       AttackWithoutDice = ratio (sum _.AttackWithoutDice) (sum _.UnarmedTurnPages)
       AttackWithoutDiceBeat = ratio (sum _.AttackWithoutDiceBeat) (sum _.UnarmedTurnPages)
       ProneDropped = recorded _.ProneDropped |}

/// Totals over a set of story runs.
let overall (runs: StoryRun list) =
    let metrics = runs |> List.map _.Metrics
    let total (count: Metrics.StoryMetrics -> int) = metrics |> List.sumBy count

    {| Stories = runs.Length
       Pages = total _.Pages
       // The stories that ended before their turns ran out, or on the last one (#279).
       Ended =
        runs
        |> List.choose (fun run ->
            run.Metrics.Ended
            |> Option.map (fun ending ->
                {| Scenario = run.Scenario
                   Seed = run.Seed
                   Cause = ending.Cause
                   Page = ending.Page |}))
       TurnFailures = total _.TurnFailures
       TransportRetries = total _.TransportRetries
       InvariantViolations = metrics |> List.collect _.InvariantViolations
       OpRejectionFinal = ratio (total _.OpsRejected) (total _.OpsRequested)
       OpRejectionFirst = ratio (total _.FirstOpsRejected) (total _.FirstOpsRequested)
       OpsAcceptedPerPage = float (total _.OpsRequested - total _.OpsRejected) / float (max 1 (total _.Pages))
       RepairRate = ratio (total _.RepairPages) (total _.Pages)
       // Information only (#131; docs/evals.md "Rejections by kind"): first-attempt rejections on turn pages.
       FirstRejectedByKind = firstRejectedByKind metrics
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
       // Far reuse (#31; docs/evals.md "Repetition"): phrases found on pages more than ProseMetrics.farGap back.
       FarReuse = ratio (total (fun story -> story.FarReuse.Reused)) (total (fun story -> story.FarReuse.Phrases))
       RepetitionWithin =
        ratio
            (total (fun story -> story.Repetition.RepeatedWithin))
            (total (fun story -> story.Repetition.PhrasesWithin))
       RepetitionTop = repetitionTop metrics
       // Stalled scenes (#122; docs/evals.md): information only until its noise is measured.
       StallSamePlace = ratio (total _.Stalls.SamePlacePages) (total _.Pages)
       StallNoNews = ratio (total _.Stalls.NoNewsPages) (total _.Pages)
       StallRepeated = ratio (total _.Stalls.RepeatedPages) (total _.Pages)
       StuckPages = ratio (total _.Stalls.StuckPages) (total _.Pages)
       SafeStuckPages = total _.Stalls.SafeStuckPages
       Stalls = total _.Stalls.Runs.Length
       StalledPages = ratio (total (fun story -> List.sum story.Stalls.Runs)) (total _.Pages)
       LongestStuckRun = metrics |> List.map _.Stalls.LongestRun |> List.fold max 0
       StallStories = metrics |> List.filter (fun story -> not story.Stalls.Runs.IsEmpty) |> List.length
       // The marks above count every turn page (#235); beside them, the share judged safe and the outside-safe view
       // (#211 §7), which moves with the place judge as well as with the stalls.
       SafePageShare = ratio (total _.Stalls.SafePages) (total _.Pages)
       StuckOutsideSafe =
        ratio (total _.Stalls.StuckPages - total _.Stalls.SafeStuckPages) (total _.Pages - total _.Stalls.SafePages)
       StallsOutsideSafe = total _.Stalls.RunsOutsideSafe.Length
       LongestStuckRunOutsideSafe = metrics |> List.map _.Stalls.LongestRunOutsideSafe |> List.fold max 0
       Xp = xp metrics
       // Failed rolls that change nothing (#30; docs/evals.md "Failed rolls"): information only.
       FailedStuck = ratio (total _.Stalls.FailedUnchanged) (total _.Stalls.FailedPages)
       Notebook = notebook metrics
       Sticky = sticky metrics
       Threads = threads metrics
       Arc = arc metrics
       Soak = soak metrics
       UnknownNames = ratio (total _.UnknownNamePages) (total _.Pages)
       UnknownNameSamples = metrics |> List.collect _.UnknownNames |> commonSamples
       // Proposed (docs/evals.md, "Re-creations"): descriptive until its noise is measured.
       Recreations = ratio (total _.RecreationPages) (total _.Pages)
       RecreationStories = metrics |> List.filter (fun story -> story.RecreationPages > 0) |> List.length
       RecreationSamples = metrics |> List.collect _.Recreations |> commonSamples
       // Information only (docs/evals.md, "Hostile NPCs created on calm pages"): no pass mark.
       CalmPages = total _.CalmPages
       CalmHostileCreated = total _.CalmHostileCreated
       CalmHostilePeople = total _.CalmHostilePeople.Length
       CalmHostileSamples = metrics |> List.collect _.CalmHostilePeople |> commonSamples
       RoundPageMarks = roundPageMarks metrics
       Fight = fight metrics
       // Net counters (#259; docs/evals.md "Nets"): information only.
       Nets = NetMetrics.overall (metrics |> List.map _.Nets)
       Interpret = timing metrics "interpret"
       Resolve = timing metrics "resolve"
       Repair = timing metrics "repair"
       Narrate = timing metrics "narrate"
       NarrateFirst = timing metrics "narrate_first"
       Total = timing metrics "total" |}
