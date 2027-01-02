/// One page: Interpret (model) -> the person asked answers (model, #263) -> Mechanics (code) -> Resolve (model, one repair pass) -> Decide (code)
/// -> commit -> Narrate (model, streamed). Stage events go to `emit` as they happen (the server relays them
/// over SSE). The caller stores the returned page.
module RPGGen.Engine.Pipeline

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.SideQuestions
open RPGGen.Engine.Interpret
open RPGGen.Engine.Resolve
open RPGGen.Engine.TableCalls


let private narrate (engine: Engine) (prompt: string) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    task {
        use span = Telemetry.span "narrate"
        // With thinking off Gemma sometimes opens with a lone "thought" (Holly); drop it.
        let clean started (delta: string) =
            if started then
                delta
            else
                let trimmed = delta.TrimStart()

                if trimmed = "" then ""
                elif trimmed = "thought" || trimmed.StartsWith "thought\n" then trimmed.Substring(7).TrimStart()
                else trimmed

        // Text so far (newest first), the first token's time, whether the cap stopped it, and the total once the
        // stream finishes.
        let! parts, firstAt, capped, total =
            Llm.stream engine.Narrator prompt ct
            |> TaskSeq.fold
                (fun (parts: string list, firstAt: float option, capped: bool, total: float option) item ->
                    match item with
                    | Llm.Delta(text, at) ->
                        let firstAt = firstAt |> Option.orElse (Some at)

                        match clean (not parts.IsEmpty) text with
                        | "" -> parts, firstAt, capped, total
                        | delta ->
                            emit (NarrationDelta delta)
                            delta :: parts, firstAt, capped, total
                    | Llm.Capped _ -> parts, firstAt, true, total
                    | Llm.Finished seconds -> parts, firstAt, capped, Some seconds)
                ([], None, false, None)

        let record = total |> Option.map (Llm.streamRecord engine.Narrator.Name firstAt)
        let narration = String.Concat(List.rev parts).Trim()
        span.Tag("rpggen.narration", narration)
        firstAt |> Option.iter (fun first -> span.Tag("rpggen.first_text_seconds", first))

        // Neither is a page: a narration at the cap is a repetition loop, and an empty one tells nothing.
        if capped then
            let error =
                $"the storyteller ran past {Llm.maxProseDeltas} tokens without finishing (a repetition loop)"

            span.Fail error
            return Error error
        elif narration = "" then
            let error = "the storyteller wrote nothing"
            span.Fail error
            return Error error
        else
            return Ok(narration, record)
    }



let private seconds (stopwatch: Stopwatch) = Math.Round(stopwatch.Elapsed.TotalSeconds, 2)

/// What a sequel's opening page has that a first book's has not (#223, docs/design/sequel-books.md §9).
type private Following =
    {
        Picks: Sequel.Picks
        /// The words code writes above the storyteller's.
        Recall: string
        /// Added to page 0 after it is written: what was picked, and the earlier books' tale.
        Told: Event list
    }

/// The opening page: the setup's events, then the story arc drafted by `writer` (#211 §6: before the opening,
/// which is written from the arc's opening; its people are made where the story starts), then the storyteller sets
/// the scene. A spine that fails twice leaves the story with no arc: it is asked for after the next turn page.
/// A sequel (`following`) has no such second chance, for that request would tell of the first book: its opening fails, and
/// the player may begin it again.
let private openingFrom
    (writer: ArcStep.ArcWriter option)
    (engine: Engine)
    (setup: Event list)
    (following: Following option)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let total = Stopwatch.StartNew()
        use span = Telemetry.span "opening"
        let setupWorld = Evolve.fold Evolve.empty setup
        span.Tag("rpggen.title", setupWorld.Bible.Title)
        let start = setupWorld.Locations[setupWorld.PartyLocation].Name
        let party = setupWorld.Party |> List.map (fun id -> setupWorld.Characters[id].Name)
        let arcClock = Stopwatch.StartNew()

        let! arcEvents =
            task {
                match writer with
                | None -> return Ok []
                | Some writer ->
                    emit (Stage "planning")

                    let about = following |> Option.map (fun sequel -> ArcPrompts.sequelAbout sequel.Picks setupWorld)

                    // A failed arc leaves a first book without one; it never fails its opening page.
                    let! drafted =
                        task {
                            try
                                return! ArcStep.draftWith about writer setupWorld [] setupWorld.PartyLocation 0 ct
                            with
                            | :? OperationCanceledException when ct.IsCancellationRequested ->
                                return raise (OperationCanceledException ct)
                            | error -> return Error $"the arc writer failed: {error.Message}"
                        }

                    match drafted with
                    | Ok(events, problem) ->
                        problem |> Option.iter (fun problem -> span.Tag("rpggen.arc_problem", problem))
                        return Ok events
                    | Error problem ->
                        span.Tag("rpggen.arc_problem", problem)

                        return
                            if following.IsSome then
                                Error "the new story could not be planned; begin it again"
                            else
                                Ok []
            }

        let arcSeconds = seconds arcClock
        let arcWorld = Evolve.fold setupWorld arcEvents
        let people = ArcStep.openingPeople arcWorld
        let events = setup @ arcEvents @ people
        let world = Evolve.fold arcWorld people
        emit (Stage "narrating")

        let draft =
            { Number = 0
              Input = ""
              Actions = []
              Rolls = []
              Round = None
              Defaulted = None
              Requested = []
              Rejected = []
              Repaired = false
              Asides = None
              Counter = None
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Arced = None
              Interpreted = None
              Cast = None
              Setting = None
              FirstOps = None
              FirstRejected = None
              Events = events
              Beat = ""
              Summary = $"""The story began at {start} with {String.Join(" and ", party)}."""
              Narration = ""
              Shot = None
              ImagePrompt = None
              Image = None
              Audio = None
              Timings = Map.empty }

        // The storyteller sees the opening as the players will (#239): the opening's people are here and shown (named
        // as the words that will name them), never their arc role; nothing else the arc made.
        let shownPeople =
            [ for event in people do
                  match event with
                  | CharacterCreated character -> character.Name
                  | _ -> ()
              // Those of a sequel's opening who were in the world already (#223).
              match world.Arc with
              | Some arc ->
                  for key in arc.Opening.Present do
                      match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf with
                      | Some(EntityRef.Character id) -> world.Characters[id].Name
                      | _ -> ()
              | None -> () ]

        // A sequel's storyteller sees nothing of the earlier books but what comes back (#223).
        let scene =
            following |> Option.map (fun sequel -> Sequel.scene sequel.Picks world) |> Option.defaultValue world

        let seen = PlayersView.seen [ draft ] (String.concat "\n" shownPeople) scene

        let brief = if following.IsSome then ArcPrompts.sequelOpening else ""

        let above = following |> Option.map (fun sequel -> sequel.Recall + "\n\n") |> Option.defaultValue ""

        if above <> "" then
            emit (NarrationDelta above)

        let! narration, call =
            narrate
                engine
                (Prompts.openingUser (Slice.narratorsState false seen []) + ArcPrompts.openingBrief world + brief)
                emit
                ct

        // The shot of an opening page is code's (Illustrate.shotOf).
        let! setting = askSetting (settingOdds engine) world (Illustrate.shotOf draft world).Shot ct

        let page =
            { draft with
                Setting = setting
                Events = events @ (following |> Option.map _.Told |> Option.defaultValue [])
                Narration = above + narration
                Timings =
                    Map
                        [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                          "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                          if writer.IsSome then
                              "arc", arcSeconds
                          "total", seconds total ] }

        let page =
            { page with
                Summary = ArcPrompts.openingRecord world page }

        emit (PageReady page)
        return page
    }

/// The opening page of a new world and party.
let openingWith
    (writer: ArcStep.ArcWriter option)
    (engine: Engine)
    (spec: Setup.OpeningSpec)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let! setup = NextLand.begun spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        return! openingFrom writer engine setup None emit ct
    }

/// The opening page of a new story in a world where the stories `told` were (#482): one of another kind of trouble, picked
/// by `seed`. A quest from the builder says itself what the story is about.
let openingAfterWith
    (writer: ArcStep.ArcWriter)
    (engine: Engine)
    (seed: uint64)
    (told: Sequel.Told)
    (spec: Setup.OpeningSpec)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let! setup = NextLand.begun spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        emit (Stage "planning")

        let! picked =
            task {
                if spec.Brief.IsSome then
                    return Ok None
                else
                    let! picked = ArcStep.pickTrouble writer seed told ct
                    return Ok picked
            }

        return! openingFrom (Some writer) engine (setup @ Option.toList picked) None emit ct
    }

/// The opening page of a closed book's sequel (#223): the carried world, the party at a new place in it, and a new arc
/// written from what code picks for it by `seed`, not from the first book.
let sequelWith
    (writer: ArcStep.ArcWriter)
    (engine: Engine)
    (seed: uint64)
    (sequel: Sequel.Sequel)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    task {
        emit (Stage "planning")
        let! picks, sequel = ArcStep.beginSequel writer seed sequel ct

        let recall = Sequel.recall sequel

        let following =
            { Picks = picks
              Recall = recall
              Told = Sequel.began picks recall sequel }

        let held = ArcStep.holding picks sequel writer
        return! openingFrom (Some held) engine sequel.Setup (Some following) emit ct
    }

/// The arc writer of every new story, unless the notebook is off.
let private arcWriter (engine: Engine) = if engine.Notebook then Some(ArcStep.writer engine) else None

/// The opening page with the story arc drafted by the model first (#211): every new story's. The arc moves in the
/// DM's plot step, so with the notebook off (`RPGGen.Eval run --no-notebook`) there is none.
let opening (engine: Engine) (spec: Setup.OpeningSpec) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    openingWith (arcWriter engine) engine spec emit ct

/// The opening page of a new story as the server begins it (`openingAfterWith`), its arc drafted by the model.
let openingAfter
    (engine: Engine)
    (seed: uint64)
    (told: Sequel.Told)
    (spec: Setup.OpeningSpec)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    openingAfterWith (ArcStep.writer engine) engine seed told spec emit ct

/// The opening page of a campaign (#515): `events` hold its start and its whole plan (Campaign.opening), so nothing is
/// planned.
let campaign (engine: Engine) (events: Event list) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    openingFrom None engine events None emit ct

/// A sequel's opening page (`sequelWith`), its arc drafted by the model.
let sequel (engine: Engine) (seed: uint64) (sequel: Sequel.Sequel) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    sequelWith (ArcStep.writer engine) engine seed sequel emit ct


/// The Interpreter's place in a command turn's timings: no call, no seconds.
let private commandCall = marker "command"

/// Why a turn writes no page: the DM asks the player first (#224, whom the words may invite to join; #297, what the
/// heroes do; #525, words that would write on the sheets), or it failed.
type private Unwritten =
    | Asks of question: string * invites: CharacterId option
    | Broke of error: string
    /// They take the party over a road of days (#365), and that is a page of its own. `kept`: who was tied up or let go first.
    | SetsOut of journey: Road.Journey * kept: Event list

/// What the player's words come to about the gold that robbers ask for (#531).
type private Payment =
    | NotPaid
    | Pays of Ransom.Payer
    /// The words pay, and a hero strikes in them too: nothing is paid.
    | Struck

/// The player's words, read.
type private Heard =
    {
        Actions: PlannedAction list
        Call: Llm.CallRecord
        Extra: Llm.CallRecord list
        Said: string // the words the page is told from
        Trace: InterpreterTrace option
        Payment: Payment
        /// The words only say yes to the price named on the page before (#621): the act is code's.
        IsYesToPrice: bool
    }

/// Stage 1, Interpret; a slash command (Core/Commands.fs, #89) is parsed by code instead, with no model call, and a
/// command that does not fit the world fails the turn with its reason. The Resolver and Narrator read a
/// command as its actions' intents; the page keeps what was typed. While a fight runs (#99), the player's
/// words are this round's orders (the combat Interpreter); a command line is parsed as a fight line. Words that give
/// nobody anything to do stop the turn with the DM's question (#297), and so does a command that leaves a hero out, whose
/// line can hold an order for each (`/attack wolf; bram: /dodge`). Once asked, the words are played: code's defaults act
/// for those left out (`CombatOrders.withDefaults`), as they do for a hero whom other words leave out.
/// The Interpreter's DCs then take the story's bias (#154, `Mechanics.biasDc`); a command's fixed Medium is kept.
/// While robbers ask for gold (#531), whether the words pay it is asked first: they need give nobody another act.
/// The trace is the Interpreter's raw answer with its checks' verdicts (#259; None for a command).
let private interpretStage
    (engine: Engine)
    (header: StoryHeader)
    (before: World)
    (players: World)
    (pages: Page list)
    (view: Interpret.View)
    ({ Input = input; Answering = answering }: PlayerTurn)
    (span: Telemetry.Span)
    (emit: TurnEvent -> unit)
    ct
    =
    let biased = List.map (Mechanics.biasDc header.Difficulty before)

    // Words that would write on the sheets get the DM's reply and no page (#525), however often they are sent.
    let unlessForSheets read =
        task {
            emit (Stage "interpreting")

            match! Interpret.writesOnSheets engine input ct with
            | true, _ ->
                let able = World.heroes before |> List.filter Sheet.canAct |> List.map _.Name
                return Error(Asks(SheetTalk.reply able, None))
            | false, asked ->
                let! result = read ()

                return
                    result
                    |> Result.map (fun (heard: Heard) ->
                        { heard with
                            Extra = List.map snd asked @ heard.Extra })
        }

    /// Words that pay (#531): the orders are code's, unless a hero strikes in the words too. `asked`: the question's calls.
    let payingWords (fight: Combat) (asked: Llm.CallRecord list) =
        task {
            let! read, call, extra = interpretOrders engine before fight view input ct

            return
                read
                |> Result.mapError Broke
                |> Result.map (fun (orders, trace) ->
                    let actions, payment =
                        let payer = Ransom.payer before input orders

                        match Ransom.paying before payer orders with
                        | Some paying -> paying, Pays payer
                        | None -> orders, Struck

                    { Actions = biased actions
                      Call = call |> Option.defaultValue commandCall
                      Extra = asked @ extra
                      Said = input
                      Trace = trace
                      Payment = payment
                      IsYesToPrice = false })
        }

    let fightWords fight (asked: Llm.CallRecord list) =
        task {
            let! read = readFightWords engine before fight view input ct

            return
                read
                |> Result.mapError Broke
                |> Result.bind (fun words ->
                    if answering || words.AskAbout.IsEmpty then
                        Ok
                            { Actions = biased words.Orders
                              Call = words.Call |> Option.defaultValue commandCall
                              Extra = asked @ words.Extra
                              Said = input
                              Trace = words.Trace
                              Payment = NotPaid
                              IsYesToPrice = false }
                    else
                        Error(Asks(CombatOrders.question before words.AskAbout + RansomPrompts.reminder players, None)))
        }

    // A command names only what the players can see (`players`: `Strangers.hide`), as the quill offers and checks. The
    // storyteller and the log get the names.
    let command =
        Commands.ofInputAfter (Commands.lastDoer pages) players input
        |> Option.map (Result.map (Strangers.named players before))

    match command, before.Combat with
    | None, None ->
        unlessForSheets
        <| fun () ->
            task {
                match! OnlyAsksStep.agreed engine players pages input ct with
                | Some act, asked ->
                    return
                        Ok
                            { Actions = [ act ]
                              Call = commandCall
                              Extra = asked
                              Said = input
                              Trace = None
                              Payment = NotPaid
                              IsYesToPrice = true }
                | _, asked ->
                    let! interpreted = interpret engine before view input ct

                    return
                        interpreted
                        |> withExtras
                        |> Result.map (fun ((actions, trace), call, extra) ->
                            { Actions = biased (Writings.settle before pages input actions)
                              Call = call
                              Extra = asked @ extra
                              Said = input
                              Trace = Some trace
                              Payment = NotPaid
                              IsYesToPrice = false })
                        |> Result.mapError Broke
            }
    | None, Some fight ->
        match Ransom.stands before with
        | None -> unlessForSheets (fun () -> fightWords fight [])
        | Some ransom ->
            task {
                emit (Stage "interpreting")

                match! Interpret.paysRansom engine before ransom input ct with
                | true, asked -> return! payingWords fight (List.map snd asked)
                | false, asked -> return! unlessForSheets (fun () -> fightWords fight (List.map snd asked))
            }
    | Some parsed, _ ->
        span.Tag("rpggen.command", parsed |> Result.either Json.serialize id)

        parsed
        |> Result.mapError Broke
        |> Result.bind (fun actions ->
            let leftOut =
                match before.Combat with
                | Some fight when not answering -> CombatOrders.leftOutByCommand before fight actions
                | _ -> []

            if leftOut.IsEmpty then
                Ok
                    { Actions = actions
                      Call = commandCall
                      Extra = []
                      Said = Commands.said actions
                      Trace = None
                      Payment = if Commands.pays input then Pays Ransom.anybody else NotPaid
                      IsYesToPrice = false }
            else
                Error(Asks(CombatOrders.question before leftOut, None)))
        |> Threading.Tasks.Task.FromResult

/// The foes a party attack brings into a new fight on this page (round 1); none when a fight runs or nothing starts one.
let private startingFoes (header: StoryHeader) (number: int) (before: World) (actions: PlannedAction list) =
    if before.Combat.IsSome then
        []
    else
        Combat.partyAttacks header.Seed number before actions |> Combat.startingFoes before

/// The rulings' focused questions (#181), on the model's actions only: a command's are code's own words. On a round page, what
/// each clever act gives (#398), a typed `/check` too. `arriving`: the foes of a fight that starts on this page.
let private rulingsStage
    (engine: Engine)
    (arriving: (CharacterId * Zone) list)
    (before: World)
    (players: World)
    (input: string)
    (actions: PlannedAction list)
    ct
    =
    task {
        let isTyped = (Commands.ofInput players input).IsSome

        let! answers, calls =
            if isTyped then
                Threading.Tasks.Task.FromResult(RulingAnswers.none, [])
            else
                askRulings engine before actions ct

        let foes =
            match before.Combat with
            | Some fight -> Edges.foes before fight
            | None -> arriving |> List.sortBy (fun (_, zone) -> if zone = Close then 0 else 1) |> List.map fst

        // A typed check says no more than its skill: one of the eyes or the mind does nothing to a foe.
        let isOfTheMind (action: PlannedAction) =
            match action.Kind with
            | Check(_, SkillCheck skill, _, _, _) ->
                List.contains skill [ Perception; Insight; Investigation; History; Arcana; Nature; Religion; Survival ]
            | _ -> false

        let acts = if isTyped then actions |> List.filter (isOfTheMind >> not) else actions
        let! answers, edgeCalls = askEdges engine before foes answers acts ct
        return answers, calls @ edgeCalls
    }

/// What the foes want (#399), chosen on the first round page of a fight that has no aims yet: every foe with its kind's aim,
/// and the calls. `arriving`: the foes of a fight that starts on this page.
let private aimsStage (engine: Engine) (arriving: (CharacterId * Zone) list) (before: World) (pages: Page list) ct =
    task {
        let foes =
            match before.Combat with
            | Some fight -> Edges.foes before fight
            | None -> arriving |> List.map fst

        let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

        let! asked =
            Aims.kinds before foes
            |> inOrder (fun kind ->
                task {
                    let! aim, _, calls = askAim engine before kind (AskPerson.aim before kind.Head.Id) page ct
                    return kind |> List.map (fun foe -> foe.Id, aim), calls
                })

        return List.collect fst asked, List.collect snd asked
    }

/// The pages of the fight that still runs, the newest first.
let private fightPages (pages: Page list) =
    let rounds = pages |> List.rev |> List.takeWhile _.Round.IsSome

    match rounds |> List.tryFindIndex (fun page -> page.Round = Some 1) with
    | Some first -> List.truncate (first + 1) rounds
    | None -> rounds

/// The lines that foes have said in the fight that runs (#399), from its pages: each told line is counted in their timings.
let private linesSaid (pages: Page list) =
    fightPages pages
    |> List.filter (fun page -> page.Timings.TryFind "replied" |> Option.exists (fun told -> told > 0.0))
    |> List.length

/// The round with the foe who speaks on its page (#399).
let private withSpeaker (before: World) (pages: Page list) (mechanics: Mechanics.Outcome) (play: RoundPlay) =
    // The round's start, the fight begun and the aims given.
    let aimed =
        play.Outcome.Events
        |> List.filter (fun event -> event.IsFightBegan || event.IsFoeAimed)
        |> Evolve.fold before

    let lines = if before.Combat.IsSome then linesSaid pages else 0

    { play with
        Speaks =
            Aims.speaker aimed mechanics.World play.Fight play.Orders mechanics.Events lines
            |> Option.map (fun foe -> foe.Id, aimed.FoeAims[foe.Id]) }

/// A round page (#99): the fight runs, or a party attack that passes every guard starts one (round 1).
let private playStage
    walked
    (pays: Ransom.Payer option)
    (header: StoryHeader)
    (number: int)
    (before: World)
    (pages: Page list)
    (answers: RulingAnswers)
    (wants: (CharacterId * FoeAim) list)
    (arriving: (CharacterId * Zone) list)
    (actions: PlannedAction list)
    =
    let lastRound =
        match before.Combat, List.tryLast pages with
        | Some fight, Some last when last.Round.IsSome ->
            let rounds =
                pages
                |> List.filter (fun page -> page.Round.IsSome && page.Number >= fight.StartedOnPage)
                |> List.map _.Actions

            CombatOrders.toRepeat (Evolve.fold before (Throws.returned before)) rounds actions
        | _ -> []

    // A walk that this page began with has left the hiding place behind.
    let hidden = if walked then [] else Combat.hidBefore pages before

    Combat.playRoundFrom
        hidden
        pays
        wants
        answers
        header.Difficulty
        header.Seed
        number
        before
        arriving
        lastRound
        actions

/// What a round's play did, as a page's mechanics. Public for the Resolver's labelled set.
let roundMechanics (play: RoundPlay) : Mechanics.Outcome =
    { World = play.Outcome.World
      Rolls = play.Outcome.Rolls
      Events = play.Outcome.Events
      Attacked =
        play.Outcome.Rolls
        |> List.choose (function
            | Attacked(_, target, _, _, _, _, _, _) -> Some target
            | _ -> None)
        |> Set.ofList
      Rested = false
      Played = [] }

/// Stage 2, Mechanics: the page's actions in order, or on a round page every combatant's turn in initiative order
/// (each from its own dice stream). An aftermath's (#389) are the events code made.
let private mechanicsStage
    (header: StoryHeader)
    (answers: RulingAnswers)
    (rng: Rng)
    (before: World)
    (pages: Page list, input: string)
    (actions: PlannedAction list)
    (play: RoundPlay option)
    (fallen: Aftermath.Aftermath option)
    =
    use mechanicsSpan = Telemetry.span "mechanics"

    let mechanics: Mechanics.Outcome =
        match fallen, play with
        | Some fallen, _ ->
            { World = Evolve.fold before fallen.Events
              Rolls = fallen.Rolls
              Events = fallen.Events
              Attacked = Set.empty
              Rested = true
              Played = [] }
        | None, None ->
            Mechanics.runRaided
                (Raid.raiders header.Difficulty pages input)
                header.Difficulty
                answers
                rng
                before
                actions
        | None, Some play -> roundMechanics play

    let rollText = Slice.rolls mechanics.World mechanics.Rolls
    mechanicsSpan.Tag("rpggen.rolls", rollText)
    mechanicsSpan.Tag("rpggen.events", Json.serialize mechanics.Events)
    mechanics, rollText

/// Code's own lines for the round's tries (#400): what the dice gave or did not give, and for a won try that they gave
/// nothing, the answer of one closed question. With no clear answer the line says only that the hero manages it. A
/// weapon taken in hand is ready from now on.
let private triesStage
    (engine: Engine)
    (before: World)
    (answers: RulingAnswers)
    (play: RoundPlay option)
    (mechanics: Mechanics.Outcome)
    ct
    =
    task {
        match play with
        | None -> return None, mechanics, []
        | Some play ->
            let shown = Mechanics.hideFallen before play.Orders [] |> fst
            let round = RoundTurns.ofRound before mechanics.World shown play.Outcome
            let! told, calls = tellTries engine answers round play.Outcome ct
            let events = told |> List.collect (fun (_, _, events) -> events)

            let lines = told |> List.map (fun (turn, line, _) -> turn, line) |> Map.ofList

            return
                Some { play with Lines = lines },
                { mechanics with
                    World = Evolve.fold mechanics.World events
                    Events = mechanics.Events @ events },
                calls
    }

/// The events that close the page, and the rolls they made. The round closes after the Resolver's ops: the fight's
/// end (with code's fight XP) or the next round. Off a round page, an accepted StartFight begins a fight with
/// initiative rolled now, and so does a danger that strikes; round 1 is the next page. The foes of a danger that ends
/// here give way (#570): code's sentence for it comes last.
let private closeStage
    (header: StoryHeader)
    (number: int)
    (pages: Page list)
    (before: World)
    (resolved: World)
    (resolverStep: Resolved)
    (mechanics: Mechanics.Outcome)
    (played: PlannedAction list)
    (play: RoundPlay option)
    =
    let resolution, rejected = resolverStep.Resolution, resolverStep.Rejected

    let closing, ambushRolls =
        match play with
        | Some _ -> Combat.close resolved, []
        | None ->
            let accepted =
                resolution.Ops |> List.filter (fun op -> not (rejected |> List.exists (fun no -> no.Op = op)))

            // A danger the party was warned of and did not answer attacks now (#286), as the Resolver was told.
            let struck =
                if Dangers.strikes pages mechanics.World played mechanics.Rolls then
                    Dangers.attack resolved (mechanics.Events @ resolverStep.Events)
                else
                    []

            Combat.ambushGathered
                header.Difficulty
                header.Seed
                number
                pages
                resolution.Beat
                resolved
                (accepted @ struck)

    // Off a round page, every party member dying since the page began makes one death save (#26, #110), each
    // from its own stream; nobody else's dice move, and a page with nobody dying rolls nothing.
    // At Gentle (#154) nobody makes death saves: anyone dying at the page's end, round page or not, is made Stable.
    let closing, ambushRolls =
        match play with
        | _ when not (StoryDifficulty.rollsDeathSaves header.Difficulty) ->
            closing @ Harm.stabiliseDying (Evolve.fold resolved closing), ambushRolls
        | Some _ -> closing, ambushRolls
        | None ->
            let saveRolls, saves = Harm.pageDeathSaves header.Seed number before (Evolve.fold resolved closing)

            closing @ saves, ambushRolls @ saveRolls

    let givesWay =
        if play.IsSome then None else Dangers.givesWay pages mechanics.World played mechanics.Rolls

    let yielding =
        givesWay
        |> Option.map (Dangers.yielding pages (Evolve.fold resolved closing) played)
        |> Option.defaultValue []

    let gaveWay =
        givesWay
        |> Option.map (fun reason -> DangerPrompts.told resolved pages.Length reason yielding)
        |> Option.filter ((<>) "")

    let closing =
        match givesWay with
        | Some reason -> closing @ Rulings.sentOff (Evolve.fold resolved closing) reason yielding mechanics.Rolls
        | None -> closing

    // Sticky DCs (#135): whatever the page changed forgets the DCs set on it (the guard is alerted, the door is
    // barred). Nothing on a page that changes nothing with a DC.
    let events = mechanics.Events @ resolverStep.Events @ closing
    closing @ Obstacles.forgotten (Evolve.fold resolved closing) events, ambushRolls, gaveWay

/// The Resolver's words that a page is told from: what they name, the players may know.
let private writing (resolution: Resolution) =
    String.concat "\n" [ resolution.Beat; resolution.Summary; resolution.Illustration.Shot ]

/// The Narrator's request for the page. It sees the page as the players will (#239, `PlayersView.seen`): what the
/// page's beat, summary or shot names is shown, and nothing hidden, unknown or arc-secret beyond it. `said`: the words it
/// reads; `given`: whom the player gave an act.
/// `hidden`: places that the request may not hold, though the players know of them (a journey's page, #348).
/// `factsOf`: the words of its facts (`Slice.playersFacts`, or `Slice.settledFacts` on an ordinary page).
let private narrationRequest
    factsOf
    (hidden: Set<LocationId>)
    (before: World)
    (after: World)
    (pages: Page list)
    (said: string)
    (given: CharacterId list)
    (resolution: Resolution)
    (allEvents: Event list)
    (play: RoundPlay option)
    =
    let beat = resolution.Beat

    let seen =
        let seen = PlayersView.seenOn pages allEvents (writing resolution) after

        { seen with
            Unknown = Set.union seen.Unknown hidden }

    // The next round's start is the next page's business, not a fact of this one.
    let facts = factsOf seen before after (allEvents |> List.filter (fun event -> not event.IsRoundBegan))

    let narratorSlice = Slice.narratorsState play.IsSome seen pages
    let worn = Prompts.wornPhrases (pages |> List.map _.Narration)

    let roundNote =
        play
        |> Option.map (fun play ->
            let shown = Mechanics.hideFallen before play.Orders [] |> fst

            let told =
                RoundTurns.ofRound before play.Outcome.World shown play.Outcome |> RoundTurns.withLines play.Lines

            Prompts.roundNote play.Round (Prompts.roundDice after told) (Prompts.downNote before after play.Fight))
        |> Option.defaultWith (fun () -> Prompts.unableNote before after given)

    Prompts.narrateUser narratorSlice said beat facts worn + roundNote

/// The turn page's timings, round pages' counts included (docs/evals.md § 2b), 0 included; other pages never carry them.
let private timingsStage
    (interpretCall: Llm.CallRecord)
    (extraCalls: Llm.CallRecord list)
    (resolverStep: Resolved)
    (narrateCall: Llm.CallRecord option)
    (totalSeconds: float)
    (castSeconds: float)
    (play: RoundPlay option)
    =
    let timings =
        pageTimings interpretCall extraCalls resolverStep narrateCall totalSeconds
        |> Map.add "cast" castSeconds

    let dropped name = float (Nets.droppedAs name resolverStep.Dropped).Length

    match play with
    | None -> timings
    | Some play ->
        timings
        |> Map.add "foefallbacks" (float play.FoeFallbacks)
        |> Map.add Nets.harmDropped (dropped Nets.harmDropped)
        |> Map.add Nets.xpDropped (dropped Nets.xpDropped)
        |> Map.add Nets.proneDropped (dropped Nets.proneDropped)
        |> Map.add "turnmissing" (float resolverStep.TurnGaps.Missing)
        |> Map.add "turnextra" (float resolverStep.TurnGaps.Dropped)
        |> Map.add "turndoubled" (float resolverStep.TurnGaps.Doubled)
        // The act question (#297): its seconds, and whether the words gave nobody an act.
        |> Map.add "actcheck" (extraCalls |> List.filter (fun call -> call.Agent = "actcheck") |> List.sumBy _.Seconds)
        |> Map.add "actnone" (extraCalls |> List.filter (fun call -> call.Agent = "actnone") |> List.length |> float)

/// Shows words of code's own on the page, if there are any.
let private show (emit: TurnEvent -> unit) (words: string) =
    if words <> "" then
        emit (NarrationDelta words)

/// The page's text with code's words below it, shown as they are added.
let private addBelow (emit: TurnEvent -> unit) (narration: string) (words: string) =
    show emit words
    narration + words

/// What every stage of a turn works from.
type private Turn =
    {
        Engine: Engine
        Header: StoryHeader
        Pages: Page list
        Sent: PlayerTurn
        Emit: TurnEvent -> unit
        Rng: Rng
        /// The world that the page is played from.
        Before: World
        /// The same as the player's words were read: weapons thrown in a fight in hand again, and nobody drawn in.
        Ready: World
        /// What the players see of `Ready`.
        Players: World
        /// `Players` with its strangers by their look (`Strangers.hide`): what the player types is read against it.
        Shown: World
        /// The events that made `Before` of the last page's world.
        Opened: Event list
        /// Where the party walked from and to as the page began, by the player's words (`PartyMove.walkFor`).
        Walked: PartyMove.Press option
        /// The place that those words go to after something else (`PartyMove.endsAt`).
        EndsAt: LocationId option
        /// The place that the words name and nobody has told of (#502).
        Sought: Sought.Sought option
        /// The whole party has fallen (#389): code says what became of them, and nobody can act on the words.
        Fallen: Aftermath.Aftermath option
        /// The player's words as read, their acts put right by code.
        Heard: Heard
    }

    member turn.Number = turn.Pages.Length
    member turn.Input = turn.Sent.Input

/// Neither a round page nor the page after the whole party's fall.
let private isOrdinary (turn: Turn) (play: RoundPlay option) = play.IsNone && turn.Fallen.IsNone

/// The world before the page, and the player's words as acts in it.
let private beginStage
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (sent: PlayerTurn)
    (walkingTo: LocationId option)
    (endsAt: LocationId option)
    (stays: Event list * Llm.CallRecord list)
    (asked: Sought.Sought option * Llm.CallRecord list)
    (span: Telemetry.Span)
    (emit: TurnEvent -> unit)
    ct
    =
    taskResult {
        let number = pages.Length
        let rng = Rng.forPageMixed header.Seed number
        let before = Evolve.ofPages pages
        // What was thrown on the page before is in hand again before anybody plans. In a fight the round's own events say so
        // (#535), else the page's first ones (#554).
        let returning = if before.Combat.IsSome then [] else Throws.returned before @ Xp.overdue before

        // Whom the words tell to wait here does not go along, whatever kind of page this is (#604).
        let returning = returning @ Escorted.waiting pages before sent.Input (fst stays)
        let before = Evolve.fold before returning
        // Whoever waits a few steps away comes when they are called (#582).
        let called = Road.calledBack pages before sent.Input
        let returning = returning @ called
        let before = Evolve.fold before called
        // Then the walk that the player's words begin with (#574): whatever else they do is judged where they come to.
        let setOut = before

        let walk, walked =
            match walkingTo with
            | Some toward ->
                let events, press = PartyMove.walk pages before sent.Input toward
                events, Some press
            | None -> [], None

        let before = Evolve.fold before walk
        // The Interpreter reads the players' view (#247), as the Narrator does (#239).
        let ready = Evolve.fold before (Throws.returned before)
        let view = Interpret.view ready pages

        let view =
            match walked with
            | Some(PartyMove.Came(from, toward, _)) ->
                { view with
                    Slice = view.Slice + Prompts.cameNote before from toward }
            | Some(PartyMove.Stopped(from, stop, goal, why, _)) ->
                { view with
                    Slice = view.Slice + Prompts.stoppedNote before from stop goal why }
            | _ -> view

        // What a command names, the player knows; whom no page has named, by their look (#582).
        let shown = Strangers.hide (Strangers.ofStory pages ready) view.Seen.World

        let fallen =
            Aftermath.after (PlayersView.showsExit view.Seen before.PartyLocation) header.Seed number before

        let sought = if fallen.IsSome then None else fst asked

        let view =
            { view with
                Slice = view.Slice + SoughtPrompts.planNote sought }

        let! heard =
            match fallen with
            | Some _ ->
                TaskResult.ok
                    { Actions = []
                      Call = marker "aftermath"
                      Extra = []
                      Said = sent.Input
                      Trace = None
                      Payment = NotPaid
                      IsYesToPrice = false }
            | None -> interpretStage engine header ready shown pages view sent span emit ct

        let heard =
            { heard with
                Extra = snd stays @ heard.Extra }

        let actions =
            match sent.Toward, walkingTo with
            | Some toward, _ -> PartyMove.withoutRolls pages before toward heard.Actions
            | None, None -> PartyMove.withoutWalksRolls pages before sent.Input heard.Actions
            | None, Some toward -> PartyMove.afterWalk setOut sent.Input toward heard.Actions

        // A blow at a creature that only the encounter budget made Indifferent is one at an enemy (#529).
        let struck = Combat.atCalmed header.Seed number pages before actions
        let calmed = List.zip actions struck |> List.filter (fun (was, now) -> was <> now)

        // A foe that a page made next door, and that a hero strikes at, is here (#541): from now on the page is played so.
        let drawnIn = Combat.drawnIn header.Seed number pages before struck
        let here = Evolve.fold before drawnIn

        // A blow that still finds nobody may be at a foe whom the page shows and the log has elsewhere, or nowhere.
        let! whom =
            match heard.Trace with
            | Some trace when walked.IsNone ->
                WhomStep.settle
                    engine
                    header.Seed
                    (Encounter.tierFor header.Difficulty)
                    pages
                    here
                    sent.Input
                    trace.Answer
                    struck
                    ct
            // A command names its target, and a party that has walked on has left the page's enemy behind.
            | _ -> Tasks.Task.FromResult(WhomStep.unasked struck)

        let here = Evolve.fold here whom.Events

        // A band that is struck at is several (docs/design/gangs.md), also one that has only now been made.
        let gathered =
            if fallen.IsSome then
                []
            else
                Combat.gathering header.Difficulty header.Seed number pages (not whom.Events.IsEmpty) here whom.Actions

        let comers = whom.Events @ gathered

        return
            { Engine = engine
              Header = header
              Pages = pages
              Sent = sent
              Emit = emit
              Rng = rng
              Before = Evolve.fold here gathered
              Ready = Evolve.fold ready comers
              Players = Evolve.fold view.Seen.World comers
              Shown = Evolve.fold shown comers
              Opened = returning @ walk @ drawnIn @ comers
              Walked = walked
              EndsAt = endsAt
              Sought = sought
              Fallen = fallen
              Heard =
                { heard with
                    Actions =
                        whom.Actions |> Bands.spread here sent.Input gathered |> List.map (Combat.atGathered gathered)
                    Extra =
                        snd asked
                        @ heard.Extra
                        @ markers "calmedstruck" calmed.Length
                        @ markers "nextdoor" drawnIn.Length
                        @ whom.Calls
                        @ markers "band" (Bands.joining gathered).Length
                        @ markers "walkedfirst" (if walked.IsSome then 1 else 0) } }
    }

/// The rulings on the acts, and the round if this is a round page.
type private Ruled =
    {
        Answers: RulingAnswers
        /// What each foe wants, on the page where it is chosen (#399).
        Wants: (CharacterId * FoeAim) list
        Play: RoundPlay option
        Calls: Llm.CallRecord list
    }

/// The questions about the acts, and a fight's round played.
let private ruleStage (turn: Turn) (span: Telemetry.Span) ct =
    task {
        let actions = turn.Heard.Actions
        let arriving = startingFoes turn.Header turn.Number turn.Before actions

        let! answers, rulingCalls =
            rulingsStage turn.Engine arriving turn.Ready turn.Players turn.Input actions ct

        // A typed `/spare` is an answer already (#546).
        let answers =
            if (Commands.ofInput turn.Players turn.Input).IsSome then
                Spare.withTyped actions answers
            else
                answers

        span.Tag("rpggen.rulings", Json.serialize (Map.toList answers))

        let! wants, aimCalls =
            if turn.Fallen.IsSome then
                Threading.Tasks.Task.FromResult([], [])
            else
                aimsStage turn.Engine arriving turn.Before turn.Pages ct

        let pays =
            match turn.Heard.Payment with
            | Pays payer -> Some payer
            | NotPaid
            | Struck -> None

        let playWith answers =
            playStage
                turn.Walked.IsSome
                pays
                turn.Header
                turn.Number
                turn.Before
                turn.Pages
                answers
                wants
                arriving
                actions

        let play = playWith answers

        // A melee blow that kills a foe whom the player wants alive (#546): the round is played again with the same dice.
        let! spared, spareCalls =
            let felled =
                play
                |> Option.map _.Outcome.Felled
                |> Option.defaultValue []
                |> List.filter (fun (_, foe) -> not (Set.contains foe (Spare.wanted answers)))

            match play with
            | Some played when not felled.IsEmpty ->
                let earlier =
                    if turn.Before.Combat.IsSome then fightPages turn.Pages |> List.rev |> List.map _.Input else []

                askSpared turn.Engine played.Outcome.World earlier turn.Input answers felled ct
            | _ -> Threading.Tasks.Task.FromResult(answers, [])

        return
            { Answers = spared
              Wants = wants
              Play = if spared = answers then play else playWith spared
              Calls = rulingCalls @ aimCalls @ spareCalls }
    }

/// What the people here do about the player's words before any dice, and the acts that are left to play.
type private Talked =
    {
        Actions: PlannedAction list
        /// Who is asked to join the party (#224), or is asked for something else (#263).
        Joining: JoinStep.Outcome
        /// The earned truth that the words ask for (#507).
        Truth: Truths.Asked option
        /// Who will not tell what the words go for until tomorrow (#444).
        Closed: Character option
        /// The job that somebody here tells the party of (#334).
        Telling: JobTelling.Outcome
        /// Of the questions about truths alone: `diceStage` adds the others'.
        Calls: Llm.CallRecord list
    }

/// The person asked answers (#263), before the dice: on the model's reading of the player's words, never a
/// command's or a round's. Someone asked to join the party (#224) is asked by the words or by the command.
let private talkStage (turn: Turn) (play: RoundPlay option) ct =
    taskResult {
        let engine, pages, before = turn.Engine, turn.Pages, turn.Before
        let input, said, emit = turn.Input, turn.Heard.Said, turn.Emit
        let isCommand = Commands.isOrder turn.Players input
        let isOrdinary = isOrdinary turn play

        // Nobody answers those who cannot act (#385).
        let isUnable (actions: PlannedAction list) =
            let cannotAct (action: PlannedAction) =
                before.Characters.TryFind action.Actor |> Option.exists (Sheet.canAct >> not)

            not actions.IsEmpty && actions |> List.forall cannotAct

        let! joining =
            let actions = turn.Heard.Actions

            match Commands.recruit turn.Shown input with
            | _ when not isOrdinary -> Threading.Tasks.Task.FromResult(JoinStep.nothing actions)
            | Some ask -> JoinStep.ofCommand engine before pages ask ct
            // The deal itself is what they want, and the price was the person's yes (#621).
            | None when isCommand || isUnable actions || turn.Heard.IsYesToPrice ->
                Threading.Tasks.Task.FromResult(JoinStep.nothing actions)
            | None -> JoinStep.ofWords engine before pages turn.Sent actions ct

        // Nothing is rolled yet, so the page written once the player has answered has the same dice.
        do!
            match joining.Asking with
            | JoinStep.Offers who -> Error(Asks(CompanionPrompts.offer (Slice.name turn.Shown who), Some who))
            | _ -> Ok()

        let asked = joining.Asked
        let isNobodyJoining = isOrdinary && joining.Asking.IsNobody && not turn.Heard.IsYesToPrice

        // The model's reading of the player's words, never a command's, a round's, or an ask to join.
        let isRead = isNobodyJoining && not isCommand

        // Whoever threatens the party and gets what they asked for has their answer, with no roll (#492): before two heroes'
        // words become one roll and a help.
        let! actions, obeyCalls =
            if isRead && not (isUnable joining.Actions) then
                askObeyed engine pages before said joining.Actions ct
            else
                Threading.Tasks.Task.FromResult(joining.Actions, [])

        // An act two heroes share is rolled once (#440). An ask to join has its own roll, which decides it.
        // Guidance comes before the check it was cast for, whichever the answer has first.
        let actions = if isRead then Helping.joined before actions |> SpellAim.boonsFirst before else actions

        // A truth the party has earned, asked for (#507): it is told, and no roll can hide it.
        let! truth, truthCalls =
            if isRead && not (isUnable actions) then
                TruthStep.ask (askSecretOdds engine) before pages asked.Answer actions said ct
            else
                Threading.Tasks.Task.FromResult(None, [])

        let actions =
            truth
            |> Option.map (fun truth -> Truths.withoutRoll before truth actions)
            |> Option.defaultValue actions

        // What somebody here hides, asked for with no roll planned or left: the dice decide (#444). What the party has earned
        // goes first. After a lost roll today it stays closed until tomorrow: no roll at all.
        let! pressedFor, hidesCalls =
            if isRead && truth.IsNone && turn.Sent.Toward.IsNone && not (isUnable actions) then
                TruthStep.goesFor (askSecretOdds engine) before pages asked.Answer actions said ct
            else
                Threading.Tasks.Task.FromResult(None, [])

        let actions, closed =
            match pressedFor with
            | None -> actions, None
            // The answer that ended a danger is not rolled for after all (#492).
            | Some(TruthStep.Rolls person) when
                Dangers.obeyed actions
                && Dangers.live pages before |> Option.exists (fun danger -> danger.Foe = person.Id)
                ->
                actions, None
            | Some(TruthStep.Closed person) -> Truths.withClosed before person actions, Some person
            | Some(TruthStep.Rolls person) ->
                let planned = turn.Heard.Trace |> Option.map _.Answer |> Option.defaultValue []

                Truths.withRoll before person planned actions
                |> List.map (fun action ->
                    if List.contains action actions then
                        action
                    else
                        Mechanics.biasDc turn.Header.Difficulty before action),
                None

        // Somebody here tells the party of a job (#334): decided before the dice, since asking for work needs none. A truth
        // that the words ask for, or go for (#444), goes first (#507): the player asked something, and the job waits for a later page.
        let! telling =
            if isNobodyJoining && truth.IsNone && pressedFor.IsNone && not (isUnable actions) then
                JobTelling.find engine before pages said actions asked ct
            else
                Threading.Tasks.Task.FromResult JobTelling.nothing

        let actions = if telling.Offer.IsSome then JobOffer.settled input actions else actions

        let! actions, termCalls = TermsStep.actions engine pages before said actions ct

        emit (Interpreted actions)

        return
            { Actions = actions
              Joining = joining
              Truth = truth
              Closed = closed
              Telling = telling
              Calls = obeyCalls @ truthCalls @ hidesCalls @ termCalls }
    }

/// The page once the dice have fallen.
type private Diced =
    {
        Mechanics: Mechanics.Outcome
        Play: RoundPlay option
        /// A round page's are every order played, the defaults included, in initiative order.
        Played: PlannedAction list
        /// The words that the Resolver and the Narrator read.
        Said: string
        JoinAnswer: Recruit.Answer option
        /// Whom the player's words send away (#604).
        Leaving: CharacterId list
        /// The way to an event that a won look or question tells (#469), with code's sentence for it.
        Way: (Event list * string) option
        Calls: Llm.CallRecord list
    }

/// The way to an event (#469), by code. What the party has earned (#507), and what a job's place shows, go first.
let private wayTold (turn: Turn) (talked: Talked) (play: RoundPlay option) (mechanics: Mechanics.Outcome) =
    let pages, before = turn.Pages, turn.Before
    let company = Asked.company (PlayersView.world pages before)

    if
        not (isOrdinary turn play)
        || talked.Truth.IsSome
        // Whom the dice won over tells what they hide (#444), and that goes first.
        || not (Truths.wonOver before pages company talked.Actions mechanics.Rolls).IsEmpty
        || Commands.isOrder turn.Players turn.Input
        || not (JobVisit.told before pages mechanics.World mechanics.Rolls).IsEmpty
    then
        None
    else
        WayClue.tell
            mechanics.World
            pages
            mechanics.Rolls
            // Only who was pressed and whose own rolls were won says it; else it is seen.
            (Truths.pressed before company talked.Actions
             |> List.tryFind (Truths.wonFrom before talked.Actions mechanics.Rolls))

/// The dice, and what code makes of them.
let private diceStage (turn: Turn) (ruled: Ruled) (talked: Talked) ct =
    task {
        let engine, before = turn.Engine, turn.Before
        turn.Emit(Stage "rolling")

        let mechanics, rollText =
            let answers = CampByDay.answers before turn.Input talked.Actions ruled.Answers

            mechanicsStage
                turn.Header
                answers
                turn.Rng
                before
                (turn.Pages, turn.Input)
                talked.Actions
                ruled.Play
                turn.Fallen

        let freed = Spellcasting.letGo before mechanics.World turn.Input

        let mechanics =
            { mechanics with
                World = Evolve.fold mechanics.World freed
                Events = turn.Opened @ mechanics.Events @ freed }

        // For the reader, while the page is written: without the Interpreter's reasons, which the Resolver reads.
        let played = ruled.Play |> Option.map _.Orders |> Option.defaultValue talked.Actions
        turn.Emit(Rolled(Slice.rollsShown mechanics.World (Refusals.told before turn.Input played mechanics.Rolls)))

        // What a hero's try at something other than a blow came to, in code's own lines (#400).
        let! play, mechanics, tryCalls = triesStage engine before ruled.Answers ruled.Play mechanics ct
        let play = play |> Option.map (withSpeaker before turn.Pages mechanics)
        let joining = talked.Joining

        let! mechanics, joinAnswer, joinCalls =
            JoinStep.settle engine turn.Rng turn.Pages joining.Asking mechanics ct

        // Whom the player's words send away (#604): the Resolver is told, and they go when its answer has been applied.
        let! leaving, sentCalls =
            if isOrdinary turn play && not (Commands.isOrder turn.Players turn.Input) then
                CompanionStep.sentAway engine before turn.Input ct
            else
                Threading.Tasks.Task.FromResult([], [])

        let way = wayTold turn talked play mechanics

        let mechanics =
            match way with
            | Some(events, _) ->
                { mechanics with
                    Events = mechanics.Events @ events
                    World = Evolve.fold mechanics.World events }
            | None -> mechanics

        let played = play |> Option.map _.Orders |> Option.defaultValue talked.Actions

        // What the acts use up of a hero's pack (docs/design/pack-counts.md).
        let mechanics =
            if turn.Fallen.IsSome then
                mechanics
            else
                let spent = Packs.usedUp before turn.Heard.Said played mechanics.Rolls

                { mechanics with
                    Events = mechanics.Events @ spent
                    World = Evolve.fold mechanics.World spent }

        // What a writing says that a hero reads (docs/design/paper-read.md): settled before either writer tells of it.
        let! writings, writingCalls =
            if isOrdinary turn play then
                WritingStep.read engine turn.Pages turn.Heard.Said mechanics before ct
            else
                Threading.Tasks.Task.FromResult([], [])

        let mechanics =
            { mechanics with
                Events = mechanics.Events @ writings
                World = Evolve.fold mechanics.World writings }

        return
            { Mechanics = mechanics
              Play = play
              Played = played
              // On a round page the Resolver and the Narrator read the party's orders as played, defaults included, not the
              // player's words (#115): the orders name only members who can act, so words that give a downed member an act
              // reach neither (all 10 acting pages of evals/labelled/downed.json came from the words).
              Said =
                match play with
                | Some _ -> Commands.roundSaid before played
                // Nor after the whole party's fall (#389): a writer who reads what they meant to do tells them trying it.
                | None when turn.Fallen.IsSome -> Prompts.nobodyActed
                | None -> turn.Heard.Said
              JoinAnswer = joinAnswer
              Leaving = leaving
              Way = way
              Calls =
                tryCalls
                @ joining.Asked.Calls
                @ joining.Calls
                @ talked.Telling.Calls
                @ joinCalls
                @ sentCalls
                @ writingCalls }
    }

/// The Resolver's answer, with one repair pass, and who joins the party or leaves it (#224).
let private answerStage (turn: Turn) (talked: Talked) (diced: Diced) ct =
    taskResult {
        let engine, pages, before, emit = turn.Engine, turn.Pages, turn.Before, turn.Emit
        let mechanics, asked = diced.Mechanics, talked.Joining.Asked

        let! resolverStep =
            match turn.Fallen with
            | Some _ ->
                aftermath
                    engine
                    before
                    mechanics
                    pages
                    diced.Said
                    (Prompts.aftermathNote mechanics.World turn.Fallen)
                    emit
                    ct
            | None ->
                let press =
                    if diced.Play.IsSome then
                        None
                    else
                        turn.Sent.Toward
                        |> Option.orElse turn.EndsAt
                        |> Option.bind (PartyMove.press pages mechanics.World diced.Played mechanics.Rolls)
                        |> Option.orElse turn.Walked

                resolveWith
                    diced.Play
                    (JobTelling.answerBeside talked.Telling.Offer asked.Answer)
                    asked.Told
                    diced.JoinAnswer
                    diced.Leaving
                    talked.Truth
                    talked.Closed
                    (turn.Heard.IsYesToPrice || AskPerson.dealing before asked)
                    asked.Price
                    talked.Telling.Offer
                    press
                    (if diced.Play.IsSome then None else turn.Sought)
                    turn.Header.Difficulty
                    engine
                    before
                    mechanics
                    pages
                    diced.Said
                    diced.Played
                    turn.Rng
                    emit
                    ct
            |> TaskResult.mapError Broke

        do!
            match
                PartyMove.overRoad
                    pages
                    mechanics.World
                    diced.Said
                    diced.Played
                    mechanics.Rolls
                    (mechanics.Events @ CompanionCheck.leaving diced.Leaving)
                    resolverStep.Resolution.Reply
                    resolverStep.Resolution.Ops
            with
            | Some(PartyMove.SetsOut journey) when isOrdinary turn diced.Play ->
                Error(SetsOut(journey, Prisoners.beforeRoad resolverStep.World resolverStep.Events))
            | _ -> Ok()

        // Never during a fight.
        if isOrdinary turn diced.Play then
            let joined =
                diced.JoinAnswer |> Option.filter (fun answer -> answer.Reply = Recruit.Joins) |> Option.map _.Who

            return!
                CompanionStep.settleCompanions
                    engine
                    // Where the page plays: past the walk that it may have opened with (#574).
                    turn.Before.PartyLocation
                    mechanics.World
                    joined
                    diced.Leaving
                    diced.Said
                    turn.Rng
                    resolverStep
                    ct
                |> Task.map Ok
        else
            return resolverStep
    }

/// The page's events, all of them, and what they come to.
type private Ended =
    {
        /// The Resolver's answer, with nobody through a shut way (#567).
        Answered: Resolution
        Mechanics: Mechanics.Outcome
        /// The mechanics', the answer's and those that close the page.
        Events: Event list
        After: World
        AmbushRolls: RollResult list
        /// Code's sentence for foes that give way (#570), unless the answer has it.
        GaveWay: string option
        /// The jobs the page would have ended though they are not done (#334).
        Doubts: JobStory.Told list
        /// The job this page tells, unless whoever stands in the way had the page.
        Offer: JobOffer.Offer option
        /// Who died on the page (#290).
        Died: Character list
        /// The gold that robbers ask for (#531): what became of it on this page.
        Ransom: RansomPrompts.Course option
        /// Robbers who gave up or fell on the page where they asked: they ask for nothing.
        IsTakenBack: bool
    }

/// The events that close the page, and the world after it.
let private endStage (turn: Turn) (talked: Talked) (diced: Diced) (resolverStep: Resolved) =
    let before, mechanics, play = turn.Before, diced.Mechanics, diced.Play
    let resolved = resolverStep.World
    let isOrdinary = isOrdinary turn play

    let answered =
        if isOrdinary then
            ShutWays.turnedBack resolved resolverStep.Rejected resolverStep.Resolution
        else
            resolverStep.Resolution

    // Nothing strikes and nobody rolls to live on an aftermath: it is all in its events.
    let closed, ambushRolls, gaveWay =
        if turn.Fallen.IsSome then
            [], [], None
        else
            closeStage turn.Header turn.Number turn.Pages before resolved resolverStep mechanics diced.Played play

    let doubts =
        let isOpen (told: JobStory.Told) =
            resolved.Hooks |> List.exists (fun hook -> hook.Key = told.Job && World.isOpenJob resolved hook)

        resolverStep.Doubts |> List.filter isOpen

    // The page may have brought the party to the asker.
    let isReport (told: JobStory.Told) =
        told.IsReport
        || told.HasBeen && World.present resolved |> List.exists (fun person -> person.Name = told.Asker)

    let offer = talked.Telling.Offer |> Option.filter (fun _ -> resolverStep.InTheWay.IsNone)

    let closing =
        [ yield! closed
          // The first page to walk a way as a journey gives it its length (#348).
          if isOrdinary then
              yield! Road.measured turn.Pages answered.Time (mechanics.Events @ resolverStep.Events)
          // Whoever stopped the party from meeting a job's goal (#334) does so once.
          yield! resolverStep.Stopped |> List.map GoalRefused
          // A report is doubted once.
          yield! doubts |> List.filter isReport |> List.map (_.Job >> JobDoubted)
          yield! offer |> Option.map (_.Job >> JobTold) |> Option.toList ]

    let after = Evolve.fold resolved closing
    // What the heroes find open where the page ends (#567).
    let opened = ShutWays.opened after
    let after = Evolve.fold after opened

    let isTakenBack = mechanics.Events |> List.exists _.IsRansomAsked && (Ransom.stands after).IsNone

    let mechanics, after =
        if isTakenBack then
            { mechanics with
                Events = mechanics.Events |> List.filter (_.IsRansomAsked >> not) },
            { after with Ransom = None }
        else
            mechanics, after

    let events = mechanics.Events @ resolverStep.Events @ closing @ opened

    { Answered = answered
      Mechanics = mechanics
      Events = events
      After = after
      AmbushRolls = ambushRolls
      // The Resolver may have copied it from its note.
      GaveWay = gaveWay |> Option.filter (answered.Beat.Contains >> not)
      Doubts = doubts
      Offer = offer
      Died = Deaths.between before after
      Ransom = if play.IsSome then RansomPrompts.course before after turn.Heard.Payment.IsStruck events else None
      IsTakenBack = isTakenBack }

/// The words of the person spoken to (#379), checked against what the page tells without them.
let private replyChecked (turn: Turn) (diced: Diced) (resolverStep: Resolved) (ended: Ended) =
    let pages, before, after = turn.Pages, turn.Before, ended.After

    // What a job's asker tells of it is no secret, though no page has named its place yet.
    // Nor is the place that code's way names on this page (#469).
    let told =
        String.concat
            " "
            (writing ended.Answered :: (ended.Offer |> Option.map JobOffer.words |> Option.toList)
             @ (diced.Way |> Option.map snd |> Option.toList))

    let won =
        if diced.Play.IsSome then
            []
        else
            Truths.wonOver before pages (Asked.company turn.Players) diced.Played diced.Mechanics.Rolls

    Replies.check after (PlayersView.seenOn pages ended.Events told after) won told ended.Answered.Reply
    |> Option.map (
        Result.bind (fun line ->
            match ended.Ransom with
            | _ when resolverStep.SumChanged || ended.IsTakenBack -> Error Replies.SumChanged
            | Some(RansomPrompts.Asked { Sum = gold })
            | Some(RansomPrompts.Open({ Sum = gold }, _))
            | Some(RansomPrompts.Paid { Gold = gold }) when Ransom.asksOther gold line.Says -> Error Replies.SumChanged
            | _ -> Ok line)
    )

/// What code says for itself on the page: in the beat, and under the page where the storyteller leaves it out.
type private CodeWords =
    {
        /// The way to an event (#469), unless the person who says it has named the place in their reply: once is enough.
        Way: string option
        WayPlace: CastEntry option
        /// What is seen at a shut way (#567), and that nobody got through it if the answer still has them go; and which
        /// prisoners are gone from where the party left them.
        ShutWays: string list
        /// The arms still on the bodies that the player searches.
        Bodies: string list
        /// What gives the trouble away at a job's place (#334), and who stood in the way if the page has no words of theirs.
        Sights: JobVisit.Told list
        /// What a job that is not done still wants.
        Undone: string list
        /// Companions whom the words call into the fight from where they wait (#582).
        NotComing: string list
        /// What the foes still standing want, on the page where it is chosen (#399).
        Wanting: string
    }

let private codeWords (turn: Turn) (ruled: Ruled) (diced: Diced) (resolverStep: Resolved) (ended: Ended) line =
    let pages, before, after = turn.Pages, turn.Before, ended.After
    let isOrdinary = isOrdinary turn diced.Play

    let wayPlace =
        diced.Way
        |> Option.bind (fun (events, _) ->
            events
            |> List.tryPick (function
                | WayFound(key, _, _) ->
                    before.Arc
                    |> Option.bind (fun arc ->
                        StoryArc.tryBeat key arc |> Option.bind (fun beat -> StoryArc.placeNeed arc.Cast beat))
                | _ -> None))

    { Way =
        diced.Way
        |> Option.map snd
        |> Option.filter (fun words ->
            match line, wayPlace with
            | Some(line: Replies.Line), Some place when
                words.Contains(line.Speaker.Name, StringComparison.OrdinalIgnoreCase)
                ->
                not (StoryArc.namesPlace place line.Says)
            | _ -> true)
      WayPlace = wayPlace
      ShutWays =
        if isOrdinary then
            ShutWays.told pages ended.Events after
            @ ShutWays.notThrough after resolverStep.Rejected
            @ Prisoners.goneTold before ended.Events
        else
            []
      Bodies = if isOrdinary then Fallen.left turn.Players after diced.Said (writing ended.Answered) else []
      Sights = if isOrdinary then JobVisit.told before pages after diced.Mechanics.Rolls else []
      Undone =
        ended.Doubts
        |> List.map (fun told ->
            let isHere = World.present after |> List.exists (fun person -> person.Name = told.Asker)
            JobStory.missing isHere told)
      NotComing = Escorted.calledToFight before turn.Input
      Wanting =
        (if diced.Play.IsSome then ruled.Wants else [])
        |> List.filter (fun (foe, _) ->
            diced.Mechanics.World.Characters.TryFind foe
            |> Option.exists (fun foe ->
                foe.Life = Alive && foe.Attitude = Hostile && foe.Location = before.PartyLocation))
        |> AimPrompts.told before }

/// Whom the party finds at a job's place and `text` leaves out, so that they can answer on the next page.
let private met (turn: Turn) (diced: Diced) (ended: Ended) (text: string) =
    if isOrdinary turn diced.Play then
        JobVisit.unmet turn.Pages ended.After text |> List.map JobVisit.meets
    else
        []

/// What `text` still leaves out of the job that the page tells.
let private untold (ended: Ended) (text: string) = ended.Offer |> Option.bind (fun offer -> JobOffer.missing offer text)

/// The answer with code's words in its beat and summary: the Narrator, the picture's caption and every later page read them.
let private withCodeWords (turn: Turn) (diced: Diced) (resolverStep: Resolved) (ended: Ended) line (words: CodeWords) =
    let answered, after = ended.Answered, ended.After

    let atJob =
        [ yield! Option.toList words.Way
          yield! words.ShutWays

          match resolverStep.InTheWay |> Option.bind (fun who -> World.tryCharacter who after) with
          | Some person when
              not resolverStep.GaveWay
              && line |> Option.forall (fun (line: Replies.Line) -> line.Speaker.Id <> person.Id)
              ->
              $"{person.Name} stands in the party's way, and will not have it."
          | _ -> ()
          yield! met turn diced ended (writing answered)

          if Rest.isNightRefused ended.Mechanics.Rolls then
              "But nobody gets a night's sleep: it is too soon after the last one."

          yield! words.Sights |> List.map _.Says
          yield! words.Undone
          yield! JobTelling.told turn.Before ended.Events after
          yield! words.NotComing ]

    let withJob text =
        let text = String.concat " " (text :: atJob)
        String.concat " " (text :: Option.toList (untold ended text))

    // Whoever fell, died, gave up or ran in the round, one sentence each (#400).
    let lost =
        diced.Play
        |> Option.map (fun play -> TryLines.losses turn.Before after play.Fight ended.Events)
        |> Option.defaultValue []

    // The gold that robbers ask for or have: in the beat when it is news, and in the summary always.
    let ransomTold = ended.Ransom |> Option.map (RansomPrompts.told after)
    let ransomNews = if ended.Ransom |> Option.exists _.IsOpen then None else ransomTold

    { answered with
        Beat =
            [ if words.Wanting <> "" then
                  words.Wanting
              // They lay down for the night before another long rest may begin.
              if ended.Mechanics.Events |> List.exists _.IsLongRestEnded then
                  yield!
                      CampByDay.sitsUp turn.Before after (ended.Mechanics.Played |> List.map fst)
                      |> Option.orElse (Rest.sitsUp turn.Before)
                      |> Option.toList
              answered.Beat ]
            |> String.concat " "
            |> Replies.toldAfter line
            |> withJob
            // Not in the summary: it is stale once they are taken, and the Resolver reads what a body carries.
            |> fun beat ->
                // Who stands there (docs/design/gangs.md) comes before the blows at them, and after a page that ends in the attack.
                let ofRound = Bands.told after turn.Opened

                let atEnd = if ofRound.IsEmpty then Bands.told after ended.Events else []

                let roused = if diced.Play.IsSome then Bands.toldRoused turn.Before after ended.Events else []

                String.concat
                    " "
                    (ofRound
                     @ beat :: words.Bodies
                     @ atEnd
                     @ lost
                     @ roused
                     @ Option.toList ransomNews
                     @ Option.toList ended.GaveWay)
            |> Deaths.toldAfter ended.Died
        Summary =
            String.concat
                " "
                [ yield answered.Summary
                  yield! atJob
                  yield! Option.toList ransomTold
                  yield! Option.toList ended.GaveWay
                  match ended.Offer with
                  | Some offer -> yield $"{offer.Asker.Name} told the party of a job: {offer.Goal}"
                  | None -> () ]
            |> Deaths.toldAfter ended.Died }

/// The page's text, and which of code's words had to follow the storyteller's.
type private Narrated =
    { Text: string
      Call: Llm.CallRecord option
      IsReplyAdded: bool
      IsJobAdded: bool
      IsRansomAdded: bool }

/// The storyteller's page, with what they left out below it.
let private tellStage (turn: Turn) (diced: Diced) (resolverStep: Resolved) (ended: Ended) line words resolution ct =
    taskResult {
        let pages, before, after, emit = turn.Pages, turn.Before, ended.After, turn.Emit
        let play, mechanics = diced.Play, ended.Mechanics
        let isOrdinary = isOrdinary turn play

        // On a turn page the words go only when they gave an act to somebody who could not act (#385), as `resolveWith`
        // has it for the Resolver.
        let said =
            match play with
            | Some _ -> diced.Said
            | None -> Commands.turnSaid before mechanics diced.Played diced.Said

        // A look that found nothing (#382), in the same words as the Resolver read. An aftermath has its own note.
        let outcomeNote =
            if isOrdinary then
                OutcomePrompts.note before after mechanics pages diced.Said
                + OutcomePrompts.notHere false after mechanics pages diced.Said
                + WritingPrompts.note before after mechanics pages diced.Said
                + ArrivalPrompts.landTold before ended.Answered.Beat resolverStep.Events
            else
                ""
            + OutcomePrompts.noneLeft before diced.Played diced.Said

        // Code's own words on what the player wrote (#389), above the storyteller's.
        let above =
            if turn.Fallen.IsSome then Some Prompts.undone else Prompts.stoppedLine before turn.Walked
            |> Option.map (fun line -> line + "\n\n")
            |> Option.defaultValue ""

        show emit above

        // What the beat does not know, or has wrong: code settled it after the beat was written (#582).
        let settledNote =
            if isOrdinary then
                SettledPrompts.note
                    (PlayersView.seenOn pages ended.Events (writing resolution) after)
                    before
                    after
                    ended.Events
                    resolverStep.Rejected
                    mechanics.Played
                    (diced.Said + "\n" + resolution.Beat)
            else
                ""

        // Whoever lies fallen says nothing.
        let spoken =
            if turn.Fallen.IsSome then
                []
            else
                let others =
                    after.Characters
                    |> Map.toList
                    |> List.filter (fun (id, _) -> not (List.contains id after.Party))
                    |> List.map (fun (_, person) -> person.Name)

                Replies.playersLines others turn.Input

        let request =
            narrationRequest
                (if isOrdinary then Slice.settledFacts else Slice.playersFacts)
                Set.empty
                before
                after
                pages
                said
                (diced.Played |> List.map _.Actor)
                resolution
                ended.Events
                play
            // What is seen of each spell cast on this page (#670); the orders and dice are those the page keeps.
            + Prompts.looksNote diced.Played (ended.Mechanics.Rolls @ ended.AmbushRolls)
            + settledNote
            + outcomeNote
            + CompanionPrompts.joinNote after diced.JoinAnswer
            + Prompts.aftermathNote mechanics.World turn.Fallen
            + Prompts.spokenNote after spoken
            + Prompts.lineNote (not spoken.IsEmpty) line
            + ArrivalPrompts.orderNote line ended.Events
            + (if line.IsNone then AimPrompts.shownNote words.Wanting else "")
            + (if isOrdinary && StoryArc.mayClose before after then Prompts.lastPageNote else "")

        let! narration, call = narrate turn.Engine request emit ct |> TaskResult.mapError Broke

        let reply =
            line |> Option.filter (Replies.isOnPage (above + narration) >> not) |> Option.map Replies.paragraph

        let withReply = addBelow emit (above + narration) (Option.defaultValue "" reply)

        // What gives a job's trouble away (#334): later pages take it as told.
        // What a job still wants is there word for word: a page that repeats the party's claim has most of its words.
        let withJob =
            // They set out for a place that is not there (#502): the page may tell only what else they did.
            Sought.leftOut withReply turn.Sought
            @ met turn diced ended withReply
            @ JobVisit.leftOut withReply words.Sights
            @ ShutWays.leftOut withReply words.ShutWays
            @ (words.Undone @ words.NotComing |> List.filter (withReply.Contains >> not))
            @ Option.toList (untold ended withReply)
            |> List.map ((+) "\n\n")
            |> String.concat ""
            |> addBelow emit withReply

        // The way that code found (#469), when the storyteller did not name the place.
        let withWay =
            match words.Way, words.WayPlace with
            | Some way, Some place when not (StoryArc.namesPlace place withJob) -> addBelow emit withJob ("\n\n" + way)
            | _ -> withJob

        // The storyteller tells a death as an image ("the light left her eyes"): code says it plainly under the page when
        // the page has not (#296), and the voice reads it with the rest.
        let withDeath =
            Deaths.lastWord turn.Header.Seed pages ended.Died withWay
            |> Option.map (fun sentence -> addBelow emit withWay ("\n\n" + sentence))
            |> Option.defaultValue withWay

        // The robbers' sum, when the page does not name it, and that an unpaid demand is still open (#531).
        let ransom =
            ended.Ransom
            |> Option.bind (fun course -> RansomPrompts.below after course withDeath)
            |> Option.map ((+) "\n\n")

        return
            { Text = addBelow emit withDeath (Option.defaultValue "" ransom)
              Call = call
              IsReplyAdded = reply.IsSome
              IsJobAdded = (untold ended withReply).IsSome
              IsRansomAdded = ransom.IsSome }
    }

/// A turn page from the player's words to the finished page, a stage at a time. What a stage finds out is in its record, and
/// no later stage changes it.
let private writeTurn
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (sent: PlayerTurn)
    (walkingTo: LocationId option)
    (endsAt: LocationId option)
    (stays: Event list * Llm.CallRecord list)
    (asked: Sought.Sought option * Llm.CallRecord list)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    : Tasks.Task<Result<Page, Unwritten>> =
    taskResult {
        let total = Stopwatch.StartNew()
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", pages.Length)
        span.Tag("rpggen.input", sent.Input)

        let! turn = beginStage engine header pages sent walkingTo endsAt stays asked span emit ct

        // Found in play: a hero reached for the last of something in a fight, and the foe had the round for nothing.
        do!
            match CombatOrders.withNoneLeft turn.Before turn.Heard.Actions with
            | _ :: _ as without when turn.Before.Combat.IsSome && not sent.Answering ->
                Error(Asks(CombatOrders.noneLeftQuestion turn.Before without, None))
            | _ -> Ok()

        let! ruled = ruleStage turn span ct
        let! talked = talkStage turn ruled.Play ct
        let! diced = diceStage turn ruled talked ct
        let! resolverStep = answerStage turn talked diced ct
        let ended = endStage turn talked diced resolverStep

        let reply = replyChecked turn diced resolverStep ended
        let line = reply |> Option.bind Result.toOption

        match reply with
        | Some(Error why) -> Nets.replyDropped (string why) ended.Answered.Reply
        | _ -> ()

        let words = codeWords turn ruled diced resolverStep ended line
        let resolution = withCodeWords turn diced resolverStep ended line words
        let rejected, repaired = resolverStep.Rejected, resolverStep.Repaired
        // The page has yet to tell who is on it.
        let strangers = Strangers.whileWriting pages turn.Input ended.Events
        let veil = Strangers.veilPage strangers turn.Number

        let shot =
            { resolution.Illustration with
                Shot = veil resolution.Illustration.Shot }

        emit (Resolved(resolution.Beat, veil resolution.Summary, rejected.Length, Some shot))

        emit (Stage "narrating")
        let! narrated = tellStage turn diced resolverStep ended line words resolution ct

        // The picture cast (#183): who the picture's shot shows, kept on the page.
        // Asked of the people the players can see once this page is read (PlayersView.worldWith, #238): its narration,
        // summary and shot.
        let seen =
            PlayersView.worldWith
                pages
                ended.Events
                (String.concat "\n" [ narrated.Text; resolution.Summary; resolution.Illustration.Shot ])
                ended.After

        let! chosen, castSeconds, castCounts =
            castChoiceCounted (castOdds engine) seen resolution.Illustration.Shot ct

        // Where the picture is set (#373, #374), for its weather and its walls.
        let settingClock = Stopwatch.StartNew()
        let! setting = askSetting (settingOdds engine) seen resolution.Illustration.Shot ct

        let count isSo = if isSo then 1.0 else 0.0

        let timings =
            timingsStage
                turn.Heard.Call
                (turn.Heard.Extra @ ruled.Calls @ talked.Calls @ diced.Calls)
                resolverStep
                narrated.Call
                (seconds total)
                castSeconds
                diced.Play
            |> Map.add "setting" (seconds settingClock)
            // The cast rule's counts (#259).
            |> Map.add "castasked" (float castCounts.Asked)
            |> Map.add "tiebreakasked" (float castCounts.Tiebreaks)
            |> Map.add "tiebreakoverturned" (float castCounts.Overturned)
            // The reply (#379): told, dropped by code's check, and added by code.
            |> Map.add "replied" (count line.IsSome)
            |> Map.add "replydropped" (count (reply |> Option.exists _.IsError))
            |> Map.add "replyadded" (count narrated.IsReplyAdded)
            // A job told, and what code had to add of it (#334).
            |> Map.add "jobtold" (count ended.Offer.IsSome)
            |> Map.add "jobadded" (count narrated.IsJobAdded)
            |> fun timings ->
                if ended.Ransom.IsNone then
                    timings
                else
                    // The gold robbers ask for (#531): orders for it that code dropped, and its sentence under the page.
                    timings
                    |> Map.add
                        Nets.ransomDropped
                        (float (Nets.droppedAs Nets.ransomDropped resolverStep.Dropped).Length)
                    |> Map.add "ransomadded" (count narrated.IsRansomAdded)

        let page =
            { Number = pages.Length
              Input = sent.Input
              Actions = diced.Played
              Rolls = ended.Mechanics.Rolls @ ended.AmbushRolls
              Round = diced.Play |> Option.map _.Round
              Defaulted = diced.Play |> Option.map _.Defaulted
              Requested = resolution.Ops
              Rejected = rejected
              Repaired = repaired
              Asides = None
              Counter = None
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Arced = None
              Interpreted = turn.Heard.Trace
              Cast = chosen
              Setting = setting
              // The first answer as applied (rest-dropped ops out of both, as on the final answer's Requested/Rejected).
              FirstOps = if repaired then Some resolverStep.First.Resolution.Ops else None
              FirstRejected = if repaired then Some resolverStep.First.Rejected else None
              Events = ended.Events
              Beat = resolution.Beat
              Summary = resolution.Summary
              Narration = narrated.Text
              Shot = Some resolution.Illustration
              ImagePrompt = None
              Image = None
              Audio = None
              Timings = timings }

        emit (PageReady page)
        return page
    }

/// A page that is only a journey (#348): code makes it, the Narrator tells it. `kept`: what comes first (`Prisoners.beforeRoad`).
let private journeyPage
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (input: string)
    (kept: Event list)
    (journey: Road.Journey)
    (stays: Event list * Llm.CallRecord list)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let total = Stopwatch.StartNew()
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", pages.Length)
        span.Tag("rpggen.input", input)
        emit (Stage "rolling")
        // The journey is made as if the page before had ended with them.
        let pages =
            match List.tryLast pages with
            | Some last when not kept.IsEmpty ->
                List.truncate (pages.Length - 1) pages
                @ [ { last with
                        Events = last.Events @ kept } ]
            | _ -> pages

        let page, note = JourneyStep.draftWith (fst stays) header pages input journey
        let before = Evolve.ofPages pages
        let arrived = Evolve.fold before page.Events
        // A shut way where the journey ends (#567): what is seen there closes the page.
        let page =
            { page with
                Events = page.Events @ ShutWays.opened arrived }

        let after = Evolve.fold before page.Events

        let shutWays = ShutWays.told pages page.Events after @ Prisoners.goneTold before page.Events

        let page =
            { page with
                Summary = String.concat " " (page.Summary :: shutWays) }

        let veil = Strangers.veilPage (Strangers.whileWriting pages input page.Events) page.Number
        let shot = page.Shot |> Option.map (fun shot -> { shot with Shot = veil shot.Shot })
        emit (Resolved(page.Beat, veil page.Summary, 0, shot))
        emit (Stage "narrating")

        let! narration, call =
            match note with
            | None ->
                emit (NarrationDelta page.Narration)
                TaskResult.ok (page.Narration, None)
            | Some note ->
                let resolution =
                    { Beat = page.Beat
                      Reply = None
                      Time = Moments 1
                      Ops = []
                      Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
                      Summary = page.Summary }

                // The Narrator is given no place that the journey is not about.
                let hidden =
                    let about =
                        page.Events
                        |> List.collect (function
                            | RoadTaken(through, _) -> through
                            | _ -> [])

                    Set.difference
                        (Set.ofSeq after.Locations.Keys)
                        (Set.ofList ([ before.PartyLocation; after.PartyLocation; journey.Goal ] @ about))

                let request =
                    narrationRequest
                        Slice.playersFacts
                        hidden
                        before
                        after
                        pages
                        input
                        []
                        resolution
                        (JourneyStep.told page.Events)
                        None

                // What code says of those who come along or stay (#483) is not the Narrator's to tell.
                let above = JourneyStep.above page

                show emit above

                narrate engine (request + note) emit ct
                |> TaskResult.map (fun (narration, call) -> above + narration, call)

        let narration =
            ShutWays.leftOut narration shutWays
            |> List.map ((+) "\n\n")
            |> String.concat ""
            |> addBelow emit narration

        let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
        let settingClock = Stopwatch.StartNew()

        let seen =
            PlayersView.worldWith pages page.Events (String.concat "\n" [ narration; page.Summary; shot ]) after

        let! setting = askSetting (settingOdds engine) seen shot ct

        let page =
            { page with
                Events = kept @ page.Events
                Narration = narration
                Setting = setting
                Timings =
                    Map
                        [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                          "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                          "setting", seconds settingClock
                          "stayscheck", snd stays |> List.sumBy _.Seconds
                          "total", seconds total ] }

        emit (PageReady page)
        return page
    }

/// The journey that this turn is by itself (#348): the map's button was pressed for a place that the party may set out
/// for, and a road leads there. Error: it may not. None: words like any others; to a
/// place a few steps away `PartyMove.press` takes them (#435).
let journeyOf (pages: Page list) (sent: PlayerTurn) : Result<Road.Journey option, string> =
    match sent.Toward with
    | None -> Ok None
    | Some toward ->
        let world = Evolve.ofPages pages
        // As the map has it (`Chart.ofPages`), so that nothing it offers is refused.
        let seen = PlayersView.seenOnMap pages world
        let visited = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited

        match Travel.maySetOut seen visited toward with
        | Ok() -> Ok(Road.alone pages world toward)
        | Error _ -> Error "the party cannot set out for there now"

/// `playOrAsk` with a command to go made the button.
let private playSent
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (sent: PlayerTurn)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        // Words that plainly set out on the long road, or on from a stop there, are the map's button (#365).
        let world = Evolve.ofPages pages

        let named =
            match sent.Toward with
            | Some _ -> None
            | None ->
                PartyMove.setOutFor world sent.Input
                |> Option.filter ((Road.known pages world).Unknown.Contains >> not)
                // "... and make camp when night comes": the journey camps by itself.
                |> Option.orElseWith (fun () -> PartyMove.travelsTo pages world sent.Input)

        // The map's button goes only to the next places. Typed words go to any place that the players know, on foot (docs/design/walk-through.md).
        let mayGo, mayWalk =
            let seen = PlayersView.seenOnMap pages world
            let visited = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited
            let known = Road.known pages world

            let mayGo toward = (Travel.maySetOut seen visited toward).IsOk

            mayGo,
            fun toward ->
                match Travel.maySetOut seen visited toward with
                | Ok() -> true
                | Error Travel.NotNextToHere -> not (known.Unknown.Contains toward)
                | Error _ -> false

        let isTyped = sent.Toward.IsNone && named.IsNone

        // A typed going to a known place near by, which nothing stands against: the page begins there (#574), when the words have
        // more to do there. Words that are only the going are the button too, and so is a going to a place that a way was told to
        // (#288), where the button would take them.
        let near words =
            match PartyMove.walkFor pages world words |> Option.filter mayWalk with
            | Some toward when
                PartyMove.isOnlyGoing world words toward && (mayGo toward || (Road.alone pages world toward).IsSome)
                ->
                None, Some toward
            | walkingTo -> walkingTo, None

        let byName =
            let found =
                match near sent.Input with
                | None, None ->
                    PartyMove.byStairs world sent.Input |> Option.map near |> Option.defaultValue (None, None)
                | found -> found

            match found with
            | _ when not isTyped -> None, None
            | None, None -> None, PartyMove.goingFor pages world sent.Input |> Option.filter mayGo
            | found -> found

        // A place in words that nobody has used for it is asked about (#502); a known one is walked to like a named one (#589).
        let! asked =
            if isTyped && byName = (None, None) then
                SoughtStep.judge engine pages world sent.Input ct
            else
                Threading.Tasks.Task.FromResult(None, [])

        let walkingTo, going =
            match fst asked with
            | Some(Sought.KnownAs(name, place)) -> near (Sought.inItsName world sent.Input name place)
            | _ -> byName

        let sent =
            { sent with
                Toward = sent.Toward |> Option.orElse named |> Option.orElse going }

        // What the words do last, when they do something else first.
        let endsAt =
            if isTyped && walkingTo.IsNone && going.IsNone then
                PartyMove.endsAt pages world sent.Input |> Option.filter mayWalk
            else
                None

        // The map offers only the next places; words may go further.
        let journey =
            match named |> Option.orElse going with
            | Some toward -> Ok(Road.alone pages world toward)
            | None -> journeyOf pages sent

        let! stays, staysCalls =
            if Result.isOk journey then
                staysHere engine pages world sent.Input ct
            else
                Threading.Tasks.Task.FromResult([], [])

        // Whom the words send away for good does not wait here (#604), whoever read them so: they part on this page.
        let isWait =
            function
            | WaitSet(who, Some _) -> List.contains who world.Party
            | _ -> false

        let! parting, partingCalls =
            if
                Result.isOk journey
                && not (Commands.isCommand sent.Input)
                && (stays @ Escorted.toldToWait world sent.Input |> List.exists isWait
                    // Who waits here already, and is told goodbye now.
                    || CompanionCheck.maySend world sent.Input |> List.exists (Escorted.isWaiting world))
            then
                CompanionStep.sentAway engine world sent.Input ct
            else
                Threading.Tasks.Task.FromResult([], [])

        let stays =
            (stays
             |> List.filter (function
                 | WaitSet(who, _) -> not (List.contains who parting)
                 | _ -> true))
            @ (parting |> List.map (fun who -> WaitSet(who, None)))

        // Under the name of the question that led to it: the page counts its own partings.
        let staysCalls =
            List.map snd staysCalls
            @ (partingCalls
               |> List.filter (fun call -> call.Seconds > 0.0)
               |> List.map (fun call -> { call with Agent = "stayscheck" }))

        match journey with
        | Error reason -> return Error reason
        | Ok(Some journey) ->
            return!
                journeyPage engine header pages sent.Input [] journey (stays, staysCalls) emit ct
                |> TaskResult.map Written
        | Ok None ->
            match! writeTurn engine header pages sent walkingTo endsAt (stays, staysCalls) asked emit ct with
            | Ok page -> return Ok(Written page)
            | Error(Asks(question, invites)) -> return Ok(DmAsks(question, invites))
            | Error(Broke error) -> return Error error
            | Error(SetsOut(journey, kept)) ->
                return!
                    journeyPage engine header pages sent.Input kept journey (stays, staysCalls) emit ct
                    |> TaskResult.map Written
    }

/// A turn played with `/go <exit>` as the map's button, in the button's own words; the page is kept with the words as typed.
let withGo
    (pages: Page list)
    (sent: PlayerTurn)
    (emit: TurnEvent -> unit)
    (play: PlayerTurn -> (TurnEvent -> unit) -> Threading.Tasks.Task<Result<Turned, string>>)
    =
    let world = Evolve.ofPages pages

    match Commands.goesTo (PlayersView.world pages world) sent.Input with
    | Some(toward, name) when sent.Toward.IsNone ->
        let asTyped (page: Page) = { page with Input = sent.Input }

        let emit =
            function
            | PageReady page -> emit (PageReady(asTyped page))
            | event -> emit event

        play
            { sent with
                Input = $"We go to {name}."
                Toward = Some toward }
            emit
        |> TaskResult.map (function
            | Written page -> Written(asTyped page)
            | other -> other)
    | _ -> play sent emit

/// A turn whose words say first that the party is already at a place, as the page has it and the log has not (#589): it is played from
/// there, and the move stands first on its page.
let private withPlace
    (pages: Page list)
    (sent: PlayerTurn)
    (emit: TurnEvent -> unit)
    (play: Page list -> (TurnEvent -> unit) -> Threading.Tasks.Task<Result<Turned, string>>)
    =
    let said =
        if sent.Toward.IsSome then None else AlreadyThere.begins pages (Evolve.ofPages pages) sent.Input

    match said, List.rev pages with
    | Some said, last :: earlier ->
        // As if the DM had been told before the turn.
        let there =
            List.rev (
                { last with
                    Asides = Some((last.Asides |> Option.defaultValue []) @ [ said ]) }
                :: earlier
            )

        let withMove (page: Page) =
            { page with
                Events = said.Events @ page.Events }

        let emit =
            function
            | PageReady page -> emit (PageReady(withMove page))
            | event -> emit event

        play there emit
        |> TaskResult.map (function
            | Written page -> Written(withMove page)
            | other -> other)
    | _ -> play pages emit

/// `turnOrAsk` for words that are to be played.
let private playOrAsk engine header pages sent emit ct =
    withGo pages sent emit (fun sent emit ->
        withPlace pages sent emit (fun pages emit -> playSent engine header pages sent emit ct))

/// Take a turn on a story: the finished page (not yet stored), or with nothing rolled the DM's question to the player (#224:
/// whether they mean to ask someone into the party; #297: what the heroes do in a fight) or the player's to the DM.
let turnOrAsk
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (sent: PlayerTurn)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        let world = Evolve.ofPages pages
        let here = SheetTalk.namesHere world

        // Before anything reads them: a question about a place is no setting out for it.
        let! put =
            let isToDm = SheetTalk.speaksToDm here sent.Input

            if sent.Toward.IsSome then
                Threading.Tasks.Task.FromResult None
            else
                match AlreadyThere.put pages world isToDm sent.Input with
                // Code answers these (#589), so nothing is asked of the model.
                | Some put -> Threading.Tasks.Task.FromResult(Some put)
                | None when isToDm ->
                    emit (Stage "interpreting")
                    Interpret.putToDm engine here sent.Input ct
                | None -> Threading.Tasks.Task.FromResult None

        match put with
        | Some put -> return Ok(AsksDm put)
        | None -> return! playOrAsk engine header pages sent emit ct
    }

/// A turn by a player who means what they type (the evals and tests): always a page, or an error. Words to the DM are played
/// as well.
let turn (engine: Engine) (header: StoryHeader) (pages: Page list) (input: string) (emit: TurnEvent -> unit) ct =
    task {
        let send sent = playOrAsk engine header pages sent emit ct

        let! first = send (PlayerTurn.first input)

        let! turned =
            match first with
            | Ok(DmAsks(_, invites)) ->
                send
                    { Input = input
                      Answering = true
                      Invites = invites
                      Toward = None }
            | written -> Threading.Tasks.Task.FromResult written

        match turned with
        | Ok(Written page) -> return Ok page
        | Ok(DmAsks(question, _)) -> return Error $"the DM asked again: {question}"
        | Ok(AsksDm put) -> return Error $"the words are for the DM: {put.Question}"
        | Error error -> return Error error
    }
