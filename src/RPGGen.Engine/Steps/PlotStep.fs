/// The plot step (#30): the DM plans between pages.
module RPGGen.Engine.PlotStep

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

// ---------- The plot step (#30, docs/design/dm-notebook.md §3) ----------

/// The plot step's model calls, so a fake can stand in for them (the server's fake engine, the tests).
type Plotter =
    {
        /// A yes/no side question about the page just written: the agent's name, the rule, and the question for an
        /// option order. The odds in each order (QuestionPrompts.yesNoOrders); None where there were none.
        Odds:
            string
                -> string
                -> (string list -> string)
                -> CancellationToken
                -> Threading.Tasks.Task<Map<string, float> option list>
        /// The plotter's whole plan for a world, from NotebookPrompts.plotUser.
        Plan: World -> string -> CancellationToken -> Threading.Tasks.Task<Result<Plot.Plan, string>>
        /// The plotter's next scene alone, from NotebookPrompts.plotUser.
        Scene: string -> CancellationToken -> Threading.Tasks.Task<Result<Plot.NextScene, string>>
        /// The story arc's writer (#211). None: the step moves no arc (fakes and tests that predate it).
        Arc: ArcStep.ArcWriter option
        /// The look writer (#243): what the arc made gets its look. None: no looks are written (fakes, older tests).
        Looks: LookStep.Writer option
        /// The question what a new person sells (#328). None: nobody is asked about (fakes, older tests).
        Shops: ShopStep.Ask option
        /// The questions about the ways a page made (#348, RoadStep). None: they stay short walks (fakes, older tests).
        Ways: (CancellationToken -> RoadStep.Ask) option
        /// The question where the page leaves the party (docs/design/page-place-2.md). None: it is not asked (fakes, older tests).
        Place: BesideStep.Ask option
        /// The question where somebody is whom the log has elsewhere (#573). None: nobody is asked about (fakes, older tests).
        Beside: BesideStep.Ask option
        /// The questions what the plan's dangers are in a fight (docs/design/real-dangers.md). None: nobody is asked about, and
        /// nobody turns on the heroes (fakes, older tests).
        Menaces: (CancellationToken -> MenaceStep.Ask) option
    }

/// The plot step's calls against the model. Never part of a turn: none is queued in `engine.Calls`.
let plotter (engine: Engine) : Plotter =
    { Odds = fun agent rule question ct -> yesNoOdds engine agent rule question ct
      Plan =
        fun world prompt ct ->
            task {
                use span = Telemetry.span "plot"
                let! result, _, _ = Llm.runJson<Plot.Plan> engine.Plotter "plan" (Schema.plan world) prompt ct
                return result |> Result.mapError firstLine
            }
      Scene =
        fun prompt ct ->
            task {
                use span = Telemetry.span "plot"
                let! result, _, _ = Llm.runJson<Plot.NextScene> engine.Plotter "scene" Schema.nextScene prompt ct
                return result |> Result.mapError firstLine
            }
      Arc = Some(ArcStep.writer engine)
      Looks = Some(LookStep.writer engine)
      Shops = Some(ShopStep.asker engine)
      Ways =
        Some(fun ct agent rule question words ->
            task {
                let! odds, _ = askSecretOdds engine agent rule question words ct
                return odds
            })
      Place = Some(PagePlaceStep.asker engine)
      Beside = Some(BesideStep.asker engine)
      Menaces = Some(MenaceStep.asker engine) }

/// What the plot step did after a page.
type PlotStep =
    {
        /// The notebook to record after the page; None when nothing changed (and the arc did not move).
        Notebook: DmNotebook option
        /// The story arc's events of this step (#211): recorded with the notebook, folded before it.
        Arc: Event list
        /// Why the plotter wrote nothing, when it was asked and failed (it is asked again after the next page).
        Problem: string option
        /// The looks of this step (#243): LookWritten and LookRefused, recorded after the arc's events but never a
        /// reason on their own to record a notebook.
        Looks: Event list
        /// Why a look was refused or failed, one line each (asked again at the next step, up to
        /// PlayersView.lookAttempts, then the plain look stays).
        LookProblems: string list
    }

/// How long the looks of one step may take (#243): a few short calls, inside the caller's deadline (Plots.deadline).
let private lookDeadline = TimeSpan.FromSeconds 45.0

/// The plot step after the last of `pages` (#30): the DM's notebook moved on by one page.
/// 1. After a turn page with a notebook in play, two narrow questions about the page (the scene answered, each clue
///    that was on offer found); YES needs both option orders (Notebook.yes), and any failure answers no.
/// 1a. First of all: the player's words went to a place and the log stayed, but the page surely has them there: the log moves too
///    (docs/design/page-place-2.md, PagePlaceStep).
/// 1b. Then somebody whom the page has with the heroes while the log has them elsewhere is moved (#573, BesideStep).
/// 2. Code moves the notebook (Notebook.advance): no model, no dice.
///    Then each earned truth that waits is asked about: did the page tell it (#507)? Told, it goes into the lore.
///    Then the danger on its way to the party moves (#286, DangerStep): at most two questions.
///    Then what the new people here sell is asked (#328, ShopStep).
/// 3. If something is now missing (Notebook.needs: on the opening page, everything), the plotter writes it and code
///    keeps what it asked for (Notebook.merge), but never a scene that asks again a question the story has closed
///    (#201, Notebook.closedQuestions). A plotter that fails costs nothing but its words: the notebook as code moved
///    it is still recorded. So does one that is slow (#191): the plan call has its own `planDeadline`, and when that
///    or `ct` passes during the plan the step gives up on the plan, not the notebook.
/// 4. The looks of what the arc made and a page has named (#243, LookStep), after the plan, with their own deadline;
///    never after a round page. They are recorded with the arc's events but are not themselves a notebook change.
/// After a page outside the plot (Aftermath.outsidePlot: a round page or an aftermath) only step 3 runs, and after an
/// aftermath 4 and the arc's reviser. A call that times out on its own (an HttpClient's timeout) is a failure like
/// any other. `ct` passing during any of the questions (the told question's too, after code has moved the notebook) fails the
/// step, and nothing is recorded.
let plotStepWithin (planDeadline: TimeSpan) (calls: Plotter) (pages: Page list) (ct: CancellationToken) =
    task {
        // Every call of the step is under this span: the DM screen blanks their questions (#238).
        use _plotStep = Telemetry.spoilerSpan "plotstep"

        match List.tryLast pages with
        | None ->
            return
                { Notebook = None
                  Arc = []
                  Problem = None
                  Looks = []
                  LookProblems = [] }
        | Some written ->
            // Every question below reads the words the writers read (#408), not an act nobody did: `last.Input` is those.
            let earlier = List.truncate (pages.Length - 1) pages

            let last =
                { written with
                    Input = Commands.pageSaid (Evolve.ofPages earlier) written }

            let pages = earlier @ [ last ]
            let before = (Evolve.ofPages pages).Notebook
            let outsidePlot = Aftermath.outsidePlot pages

            let ask accepted agent rule question =
                task {
                    try
                        // A model that ignores its token is left behind too: the caller's deadline holds.
                        let! odds = (calls.Odds agent rule question ct).WaitAsync ct
                        return accepted odds
                    with
                    | :? OperationCanceledException when ct.IsCancellationRequested ->
                        return raise (OperationCanceledException ct)
                    | _ -> return false
                }

            // The story arc (#211 §7), before the notebook moves: drafted if missing, binds, judged places, the beat
            // question, the act's end, lost beats, the current act detailed. Its events go on the last page, so the
            // notebook's advance and the plotter see them.
            let withArc (events: Event list) (pages: Page list) =
                match List.rev pages, events with
                | _, [] -> pages
                | last :: earlier, _ ->
                    List.rev (
                        { last with
                            Arced = Some((last.Arced |> Option.defaultValue []) @ events) }
                        :: earlier
                    )
                | [], _ -> pages

            let arcCalls: ArcStep.Calls option =
                calls.Arc
                |> Option.map (fun writer ->
                    { Ask = fun agent rule question -> ask Notebook.yes agent rule question
                      Sure =
                        fun agent rule question -> ask (Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES") agent rule question
                      Writer = writer })

            // A question on the page just written. A fault in it moves nobody.
            let movesOf
                (step: BesideStep.Ask -> Page list -> CancellationToken -> Threading.Tasks.Task<Event list>)
                what
                call
                pages
                =
                match call with
                | Some ask ->
                    task {
                        try
                            let! moves = (step ask pages ct).WaitAsync ct
                            return moves, None
                        with
                        | :? OperationCanceledException when ct.IsCancellationRequested ->
                            return raise (OperationCanceledException ct)
                        | error -> return [], Some $"{what} was not asked: {error.Message}"
                    }
                | None -> Threading.Tasks.Task.FromResult([], None)

            // Where the page has the party, when the player's words went there and the log did not. Before the next question, which asks
            // who is with them.
            let! place, placeProblem = movesOf PagePlaceStep.step "where the party is" calls.Place pages
            let pages = withArc place pages

            // Who the page has with the heroes though the log has them elsewhere (#573): before the arc, whose event may wait
            // for just that person.
            let! beside, besideProblem = movesOf BesideStep.step "who is with the heroes" calls.Beside pages

            let pages = withArc beside pages

            let! arcBefore, arcProblems =
                match arcCalls with
                | Some arcCalls ->
                    // A fault in the arc is recorded and the step goes on: the notebook still moves (#191).
                    task {
                        try
                            return! ArcStep.before arcCalls pages ct
                        with error ->
                            return [], [ $"the arc failed: {error.Message}" ]
                    }
                | None -> Threading.Tasks.Task.FromResult([], [])

            // What a job that is over pays (#334): code's own rule, with no question.
            let pay = JobPayment.after pages
            let arcBefore = arcBefore @ pay @ JobEnd.bereft pages
            let pages = withArc arcBefore pages
            let world = Evolve.ofPages pages

            let! advanced =
                if last.Number = 0 || outsidePlot || Notebook.isEmpty before then
                    Threading.Tasks.Task.FromResult before
                else
                    task {
                        // What the Resolver was shown when it wrote the page: the world before it.
                        let shown = Evolve.ofPages (List.truncate (pages.Length - 1) pages)

                        let! sceneAnswered =
                            match before.Scene with
                            | Some scene ->
                                ask
                                    Notebook.yes
                                    "scenecheck"
                                    NotebookPrompts.sceneRule
                                    (NotebookPrompts.sceneQuestion scene last.Input last.Beat)
                            | None -> Threading.Tasks.Task.FromResult false

                        // A page on which code told a way (#469) gave no other clue.
                        let! found =
                            (if (WayClue.told last.Events).IsSome then [] else Notebook.cluesOnOffer shown last.Number)
                            |> inOrder (fun (place, clue) ->
                                task {
                                    let! got =
                                        ask
                                            Notebook.yes
                                            "cluecheck"
                                            NotebookPrompts.clueRule
                                            (NotebookPrompts.clueQuestion clue last.Input last.Beat last.Narration)

                                    return if got then Some place else None
                                })

                        return
                            Notebook.advance
                                pages
                                { SceneAnswered = sceneAnswered
                                  Found = List.choose id found }
                    }

            // The truths the party has earned that this page told (#507), one earned on this page too: they wait no more, and
            // code writes them into the lore.
            let! toldNow =
                if last.Number = 0 || outsidePlot then
                    Threading.Tasks.Task.FromResult []
                else
                    Notebook.waiting { world with Notebook = advanced }
                    |> inOrder (fun truth ->
                        task {
                            let! told =
                                ask
                                    Notebook.yes
                                    "toldcheck"
                                    NotebookPrompts.toldRule
                                    (NotebookPrompts.toldQuestion
                                        (StoryArc.withPlace world truth)
                                        last.Input
                                        last.Narration)

                            return if told then Some truth else None
                        })
                    |> Task.map (List.choose id)

            let advanced = Notebook.told last.Number toldNow advanced
            let toldLore = toldNow |> List.map (StoryArc.withPlace world >> LoreAdded)
            let pages = withArc toldLore pages

            // After the notebook moved: the aim opened, the notebook fed from the arc (§7), then the revision code calls
            // for (§8), made by the reviser and kept by Core.
            let arcAfter, advanced = if calls.Arc.IsSome then ArcStep.after pages advanced else [], advanced

            let pages = withArc arcAfter pages

            // A turning point given to the page (#469) ended its act in the page's own events.
            let actEnded =
                arcBefore @ last.Events
                |> List.tryPick (fun event ->
                    match event with
                    | ActBegan(number, _) -> Some(number - 1)
                    | _ -> None)

            let! revised, reviseProblem =
                match calls.Arc, List.rev pages with
                // Also outside the plot: it reads no page's words, and a revision that falls due now would be lost.
                | Some writer, last :: earlier ->
                    task {
                        try
                            return!
                                ArcStep.revise
                                    writer
                                    (List.rev ({ last with Plotted = Some advanced } :: earlier))
                                    actEnded
                                    ct
                        with error ->
                            return [], Some $"the reviser failed: {error.Message}"
                    }
                | _ -> Threading.Tasks.Task.FromResult([], None)

            let pages = withArc revised pages

            // The events in the night (#338): written once for each act, and marked ready by what the party has done.
            let! nights, nightProblem =
                match calls.Arc with
                | Some writer when last.Number > 0 && last.Round.IsNone ->
                    task {
                        try
                            return! NightStep.step writer pages ct
                        with error ->
                            return [], Some $"the events in the night failed: {error.Message}"
                    }
                | _ -> Threading.Tasks.Task.FromResult([], None)

            let pages = withArc nights pages

            // What the plan's dangers are, and those who turn on the heroes now that their part is told: before the danger's own
            // question, which may be about one of them. A fault leaves them for the next page.
            let! menaces, menaceProblem =
                match calls.Menaces with
                | Some ask when last.Round.IsNone && not outsidePlot ->
                    task {
                        try
                            let! menaces = (MenaceStep.step (ask ct) pages).WaitAsync ct
                            return menaces, None
                        with error ->
                            return [], Some $"the plan's dangers failed: {error.Message}"
                    }
                | _ -> Threading.Tasks.Task.FromResult([], None)

            let pages = withArc menaces pages

            // The danger on its way to the party (#286), once the notebook and the arc have moved. A fault leaves it as it
            // was, and then it does not strike: nobody judged the page (Dangers.strikes).
            let! danger, dangerEvents, dangerProblem =
                task {
                    try
                        let! danger, events =
                            if outsidePlot then
                                Threading.Tasks.Task.FromResult(advanced.Danger, [])
                            else
                                DangerStep.step ask pages advanced

                        return danger, events, None
                    with error ->
                        return advanced.Danger, [], Some $"the danger failed: {error.Message}"
                }

            let advanced = { advanced with Danger = danger }
            let pages = withArc dangerEvents pages

            // What the people met sell (#328). A fault leaves them unasked, for the next page.
            let! shops, shopProblem =
                match calls.Shops with
                | Some ask when last.Round.IsNone ->
                    task {
                        try
                            let! shops = (ShopStep.step ask pages ct).WaitAsync ct
                            return shops, None
                        with error ->
                            return [], Some $"the shops failed: {error.Message}"
                    }
                | _ -> Threading.Tasks.Task.FromResult([], None)

            // How long the ways are that the page or its arc made (#348). A fault leaves them short walks.
            let! ways, wayProblem =
                match calls.Ways with
                | Some ask when not outsidePlot ->
                    task {
                        try
                            let! ways = (RoadStep.measureNew (ask ct) pages).WaitAsync ct
                            return ways, None
                        with error ->
                            return [], Some $"the ways were not measured: {error.Message}"
                    }
                | _ -> Threading.Tasks.Task.FromResult([], None)

            let pages = withArc (ways @ shops) pages

            let arcEvents =
                place
                @ beside
                @ arcBefore
                @ toldLore
                @ arcAfter
                @ revised
                @ nights
                @ menaces
                @ dangerEvents
                @ ways
                @ shops

            let world = Evolve.ofPages pages
            let wanted = Notebook.needs (World.parked world) advanced

            let! planned, problem =
                if not wanted.Any then
                    Threading.Tasks.Task.FromResult(advanced, None)
                else
                    task {
                        // Every question that the story has closed (#201), the newest first. A draft that repeats one
                        // is dropped (Notebook.merge). While there is no scene the plotter is told the newest: on the
                        // page that closed it, and on later pages if its draft was dropped or the plotter failed.
                        let closed = Notebook.closedQuestions pages advanced
                        let lastScene = if advanced.Scene.IsNone then List.tryHead closed else None

                        let prompt =
                            NotebookPrompts.plotUser
                                (Evolve.fold world [ NotebookUpdated advanced ])
                                pages
                                wanted
                                lastScene

                        let! plan =
                            task {
                                // The plan's own deadline (#191), inside the caller's: a plotter that never answers
                                // (even one that ignores its token) is left behind, and the moved notebook is kept.
                                // The caller's deadline passing here keeps it too: code has already moved it.
                                use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                                limit.CancelAfter planDeadline

                                try
                                    let call =
                                        if wanted.Secret || wanted.Clock then
                                            calls.Plan world prompt limit.Token
                                        else
                                            task {
                                                let! next = calls.Scene prompt limit.Token

                                                return
                                                    next
                                                    |> Result.map (fun (next: Plot.NextScene) ->
                                                        ({ Secrets = []
                                                           Aims = []
                                                           Scene = next.Scene }
                                                        : Plot.Plan))
                                            }

                                    return! call.WaitAsync limit.Token
                                with
                                | :? OperationCanceledException when ct.IsCancellationRequested ->
                                    return Error "the step was cancelled during the plan"
                                | :? OperationCanceledException when limit.IsCancellationRequested ->
                                    return Error $"no plan within {planDeadline.TotalSeconds} s"
                                | error -> return Error $"transport: {error.Message}"
                            }

                        match plan with
                        | Ok plan -> return Notebook.merge world last.Number wanted closed plan advanced, None
                        | Error error -> return advanced, Some error
                    }

            let problems =
                arcProblems
                @ List.choose
                    id
                    [ placeProblem
                      besideProblem
                      reviseProblem
                      nightProblem
                      menaceProblem
                      dangerProblem
                      wayProblem
                      shopProblem
                      problem ]

            // The looks (#243), last: after the plan, so they never take its time, with their own deadline inside the
            // caller's, and never after a round page (a fight's pages name no one new to the arc). Kept apart from the
            // notebook: a step that wrote looks and nothing else records no notebook of its own.
            let! looks =
                match calls.Looks with
                | Some writer when last.Round.IsNone ->
                    task {
                        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                        limit.CancelAfter lookDeadline

                        try
                            return! LookStep.write writer pages limit.Token
                        with error ->
                            return
                                ({ Events = []
                                   Problems = [ $"the looks failed: {error.Message}" ] }
                                : LookStep.Looks)
                    }
                | _ -> Threading.Tasks.Task.FromResult({ Events = []; Problems = [] }: LookStep.Looks)

            return
                { Notebook = (if planned = before && arcEvents.IsEmpty then None else Some planned)
                  Arc = arcEvents
                  Problem = if problems.IsEmpty then None else Some(String.concat "; " problems)
                  Looks = looks.Events
                  LookProblems = looks.Problems }
    }

/// How long the plotter may take to write its plan (#191): well inside the server's own deadline for the whole step
/// (Plots.deadline, 3 minutes), so a slow plotter still leaves time to record the moved notebook. Plot steps take
/// p95 2.6 s (docs/design/dm-notebook.md).
let private planDeadline = TimeSpan.FromMinutes 1.0

/// The plot step with the plotter's usual deadline (`planDeadline`).
let plotStep calls pages ct = plotStepWithin planDeadline calls pages ct

/// The step's calls with no model behind them: every question gets no odds, which is a no, and nothing is written.
let byCodeAlone (calls: Plotter) : Plotter =
    let away () = Threading.Tasks.Task.FromResult(Error "code alone")

    { Odds = fun _ _ _ _ -> Threading.Tasks.Task.FromResult []
      Plan = fun _ _ _ -> away ()
      Scene = fun _ _ -> away ()
      Arc =
        calls.Arc
        |> Option.map (fun writer ->
            { writer with
                Places = fun _ _ -> away ()
                Spine = fun _ _ -> away ()
                Detail = fun _ _ _ -> away ()
                Act = fun _ _ _ _ -> away ()
                Routes = fun _ _ _ _ -> away ()
                Revise = fun _ _ _ -> away ()
                Nights = fun _ _ _ _ -> away ()
                Reword = fun _ _ -> away ()
                Where = fun _ _ _ -> away ()
                Which = fun _ _ _ -> Threading.Tasks.Task.FromResult []
                Odds = fun _ _ _ _ -> Threading.Tasks.Task.FromResult [] })
      Looks = None
      Shops = None
      Ways = None
      Place = None
      Beside = None
      Menaces = None }

/// What code alone may keep of its step on a story whose danger stood at `danger`. Nobody was asked, and that is not a no: what is
/// written down for good after a question or a draft is left out, so the next page's step asks again, and no foe backs off for it. Such a danger does
/// not strike either: nobody judged the page (`Dangers.strikes`).
let withoutGuesses (danger: Danger option) (step: PlotStep) : PlotStep =
    let isGuess =
        function
        | HubJudged(_, false)
        | PlaceJudged(_, false)
        | NightsWritten(_, [])
        | ArcRevised _ -> true
        | _ -> false

    let waits (notebook: DmNotebook) =
        match notebook.Danger with
        | Some { Stage = DangerStage.GivingWay _ } -> { notebook with Danger = danger }
        | _ -> notebook

    { step with
        Arc = step.Arc |> List.filter (isGuess >> not)
        Notebook = step.Notebook |> Option.map waits }

/// The plot step with no model (`byCodeAlone`, `withoutGuesses`).
let stepAlone (calls: Plotter) (pages: Page list) (ct: CancellationToken) =
    task {
        let! step = plotStep (byCodeAlone calls) pages ct
        return withoutGuesses (Evolve.ofPages pages).Notebook.Danger step
    }
