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
        let! setup = Setup.opening spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        return! openingFrom writer engine (setup @ NextLand.first spec setup) None emit ct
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
        let! setup = Setup.opening spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        emit (Stage "planning")

        let! picked =
            task {
                if spec.Brief.IsSome then
                    return Ok None
                else
                    let! picked = ArcStep.pickTrouble writer seed told ct
                    return Ok picked
            }

        return! openingFrom (Some writer) engine (setup @ NextLand.first spec setup @ Option.toList picked) None emit ct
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
              Told = SequelBegan(picks.Threat, picks.Earlier, recall) :: List.map LoreAdded sequel.Tale }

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
    /// They take the party over a road of days (#365), and that is a page of its own.
    | SetsOut of Road.Journey

/// What the player's words come to about the gold that robbers ask for (#531).
type private Payment =
    | NotPaid
    | Pays of Ransom.Payer
    /// The words pay, and a hero strikes in them too: nothing is paid.
    | Struck

/// The player's words, read.
type private Heard =
    { Actions: PlannedAction list
      Call: Llm.CallRecord
      Extra: Llm.CallRecord list
      Said: string // the words the page is told from
      Trace: InterpreterTrace option
      Payment: Payment }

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
                      Payment = payment })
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
                              Payment = NotPaid }
                    else
                        Error(Asks(CombatOrders.question before words.AskAbout + RansomPrompts.reminder before, None)))
        }

    // A command names only what the players can see (`players`: PlayersView.world), as the quill offers and checks.
    match Commands.ofInput players input, before.Combat with
    | None, None ->
        unlessForSheets
        <| fun () ->
            task {
                let! interpreted = interpret engine before view input ct

                return
                    interpreted
                    |> withExtras
                    |> Result.map (fun ((actions, trace), call, extra) ->
                        { Actions = biased actions
                          Call = call
                          Extra = extra
                          Said = input
                          Trace = Some trace
                          Payment = NotPaid })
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
                      Payment = if Commands.pays input then Pays Ransom.anybody else NotPaid }
            else
                Error(Asks(CombatOrders.question before leftOut, None)))
        |> Threading.Tasks.Task.FromResult

/// The foes a party attack brings into a new fight on this page (round 1); none when a fight runs or nothing starts one.
let private startingFoes (header: StoryHeader) (number: int) (before: World) (actions: PlannedAction list) =
    if before.Combat.IsSome then
        []
    else
        Combat.partyAttacks header.Seed number before actions |> Combat.startingFoes before

/// The rulings' focused questions (#181), and on a round page what each clever act gives (#398), on the model's actions
/// only: a command's are code's own words. `arriving`: the foes of a fight that starts on this page.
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
        if (Commands.ofInput players input).IsSome then
            return RulingAnswers.none, []
        else
            let! answers, calls = askRulings engine before actions ct

            let foes =
                match before.Combat with
                | Some fight -> Edges.foes before fight
                | None -> arriving |> List.sortBy (fun (_, zone) -> if zone = Close then 0 else 1) |> List.map fst

            let! answers, edgeCalls = askEdges engine before foes answers actions ct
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

/// The lines that foes have said in the fight that runs (#399), from its pages: each told line is counted in their timings.
let private linesSaid (pages: Page list) =
    let rounds = pages |> List.rev |> List.takeWhile _.Round.IsSome

    let own =
        match rounds |> List.tryFindIndex (fun page -> page.Round = Some 1) with
        | Some first -> List.truncate (first + 1) rounds
        | None -> rounds

    own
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
        | Some _, Some last when last.Round.IsSome -> last.Actions
        | _ -> []

    Combat.playRoundAnswered pays wants answers header.Difficulty header.Seed number before arriving lastRound actions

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
        | None, None -> Mechanics.runAnswered header.Difficulty answers rng before actions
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

            Combat.ambushWith header.Difficulty header.Seed number resolved (accepted @ struck)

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

    let closing = closing @ Dangers.yielded yielding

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
let private narrationRequest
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
    let facts =
        Slice.playersFacts seen before after (allEvents |> List.filter (fun event -> not event.IsRoundBegan))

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

let private writeTurn
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (sent: PlayerTurn)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    : Tasks.Task<Result<Page, Unwritten>> =
    taskResult {
        let input = sent.Input
        let total = Stopwatch.StartNew()
        let number = pages.Length
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", number)
        span.Tag("rpggen.input", input)
        let rng = Rng.forPageMixed header.Seed number
        let before = Evolve.ofPages pages
        // What was thrown on the page before is in hand again before anybody plans. In a fight the round's own events say so
        // (#535), else the page's first ones (#554).
        let returning = if before.Combat.IsSome then [] else Throws.returned before
        let before = Evolve.fold before returning
        // The Interpreter reads the players' view (#247), as the Narrator does (#239); `players` is its world.
        let ready = Evolve.fold before (Throws.returned before)
        let view = Interpret.view ready pages
        let players = view.Seen.World

        // The whole party has fallen (#389): code says what became of them, and nobody can act on the words.
        let fallen =
            Aftermath.after (PlayersView.showsExit view.Seen before.PartyLocation) header.Seed number before

        // 1. Interpret
        let! heard =
            match fallen with
            | Some _ ->
                TaskResult.ok
                    { Actions = []
                      Call = marker "aftermath"
                      Extra = []
                      Said = input
                      Trace = None
                      Payment = NotPaid }
            | None -> interpretStage engine header ready players view sent span emit ct

        let actions, interpretCall, extraCalls = heard.Actions, heard.Call, heard.Extra
        let said, interpreted = heard.Said, heard.Trace

        let actions =
            match sent.Toward with
            | Some toward -> PartyMove.withoutRolls pages before toward actions
            | None -> actions

        // A blow at a creature that only the encounter budget made Indifferent is one at an enemy (#529).
        let struck = Combat.atCalmed header.Seed number pages before actions

        let extraCalls =
            extraCalls
            @ markers
                "calmedstruck"
                (List.zip actions struck |> List.filter (fun (was, now) -> was <> now) |> List.length)

        let actions = struck

        // A foe that a page made next door, and that a hero strikes at, is here (#541): from now on the page is played so.
        let drawnIn = Combat.drawnIn header.Seed number pages before actions
        let before = Evolve.fold before drawnIn
        let extraCalls = extraCalls @ markers "nextdoor" drawnIn.Length

        let arriving = startingFoes header number before actions
        let! answers, rulingCalls = rulingsStage engine arriving ready players input actions ct
        let extraCalls = extraCalls @ rulingCalls
        span.Tag("rpggen.rulings", Json.serialize (Map.toList answers))

        let! wants, aimCalls =
            if fallen.IsSome then
                Threading.Tasks.Task.FromResult([], [])
            else
                aimsStage engine arriving before pages ct

        let extraCalls = extraCalls @ aimCalls

        let pays =
            match heard.Payment with
            | Pays payer -> Some payer
            | NotPaid
            | Struck -> None

        let play = playStage pays header number before pages answers wants arriving actions

        // The person asked answers (#263), before the dice: on the model's reading of the player's words, never a
        // command's or a round's. Someone asked to join the party (#224) is asked by the words or by the command.
        let cannotAct (action: PlannedAction) =
            before.Characters.TryFind action.Actor |> Option.exists (Sheet.canAct >> not)

        let! joining =
            match Commands.recruit players input with
            | _ when play.IsSome || fallen.IsSome -> Threading.Tasks.Task.FromResult(JoinStep.nothing actions)
            | Some ask -> JoinStep.ofCommand engine before pages ask ct
            // Nobody answers an ask by somebody who cannot act (#385).
            | None when not actions.IsEmpty && actions |> List.forall cannotAct ->
                Threading.Tasks.Task.FromResult(JoinStep.nothing actions)
            | None when Commands.isCommand input -> Threading.Tasks.Task.FromResult(JoinStep.nothing actions)
            | None -> JoinStep.ofWords engine before pages sent actions ct

        // Nothing is rolled yet, so the page written once the player has answered has the same dice.
        do!
            match joining.Asking with
            | JoinStep.Offers who -> Error(Asks(CompanionPrompts.offer (Slice.name before who), Some who))
            | _ -> Ok()

        // An act two heroes share is rolled once (#440): on the model's reading of the player's words, never a command's, a
        // round's, or an ask to join, whose own roll decides it.
        let actions =
            match joining.Asking with
            | JoinStep.Nobody when play.IsNone && fallen.IsNone && not (Commands.isCommand input) ->
                Helping.joined before joining.Actions
            | _ -> joining.Actions

        let asked = joining.Asked

        // A truth the party has earned, asked for (#507): it is told, and no roll can hide it.
        let! truth, truthCalls =
            match joining.Asking with
            | JoinStep.Nobody when
                play.IsNone
                && fallen.IsNone
                && not (Commands.isCommand input)
                && not (not actions.IsEmpty && actions |> List.forall cannotAct)
                ->
                TruthStep.ask (askSecretOdds engine) before pages asked.Answer actions said ct
            | _ -> Threading.Tasks.Task.FromResult(None, [])

        let actions =
            truth
            |> Option.map (fun truth -> Truths.withoutRoll before truth actions)
            |> Option.defaultValue actions

        // What somebody here hides, asked for with no roll planned or left: the dice decide (#444). What the party has earned
        // goes first. After a lost roll today it stays closed until tomorrow: no roll at all.
        let! pressedFor, hidesCalls =
            match joining.Asking, truth with
            | JoinStep.Nobody, None when
                play.IsNone
                && fallen.IsNone
                && sent.Toward.IsNone
                && not (Commands.isCommand input)
                && not (not actions.IsEmpty && actions |> List.forall cannotAct)
                ->
                TruthStep.goesFor (askSecretOdds engine) before pages asked.Answer actions said ct
            | _ -> Threading.Tasks.Task.FromResult(None, [])

        let actions, closed =
            match pressedFor with
            | None -> actions, None
            | Some(TruthStep.Closed person) -> Truths.withClosed before person actions, Some person
            | Some(TruthStep.Rolls person) ->
                let planned = interpreted |> Option.map _.Answer |> Option.defaultValue []

                Truths.withRoll before person planned actions
                |> List.map (fun action ->
                    if List.contains action actions then action else Mechanics.biasDc header.Difficulty before action),
                None

        let extraCalls = extraCalls @ truthCalls @ hidesCalls

        // Somebody here tells the party of a job (#334): decided before the dice, since asking for work needs none. A truth
        // that the words ask for, or go for (#444), goes first (#507): the player asked something, and the job waits for a later page.
        let! telling =
            // Nobody tells a job to those who cannot act.
            let isSilent = not actions.IsEmpty && actions |> List.forall cannotAct

            match joining.Asking with
            | JoinStep.Nobody when truth.IsNone && pressedFor.IsNone && play.IsNone && fallen.IsNone && not isSilent ->
                JobTelling.find engine before pages said actions asked.Answer ct
            | _ -> Threading.Tasks.Task.FromResult JobTelling.nothing

        let actions = if telling.Offer.IsSome then JobOffer.settled input actions else actions

        let actions =
            RestBeside.refuse pages before said actions
            |> QuestPaid.taking before said
            |> QuestTerms.handingIn before said

        emit (Interpreted actions)

        // 2. Mechanics
        emit (Stage "rolling")
        let mechanics, rollText = mechanicsStage header answers rng before actions play fallen

        let mechanics =
            { mechanics with
                Events = returning @ drawnIn @ mechanics.Events }

        emit (Rolled rollText)

        // What a hero's try at something other than a blow came to, in code's own lines (#400).
        let! play, mechanics, tryCalls = triesStage engine before answers play mechanics ct
        let play = play |> Option.map (withSpeaker before pages mechanics)
        let extraCalls = extraCalls @ tryCalls
        let! mechanics, joinAnswer, joinCalls = JoinStep.settle engine rng joining.Asking mechanics ct
        let extraCalls = extraCalls @ asked.Calls @ joining.Calls @ telling.Calls @ joinCalls

        // A round page's actions are every order played, the defaults included, in initiative order.
        let played = play |> Option.map _.Orders |> Option.defaultValue actions

        // A won look or question tells the way to an event (#469), by code. What the party has earned (#507), and what a
        // job's place shows, go first.
        let company = Asked.company (PlayersView.world pages before)

        let way =
            if
                play.IsSome
                || fallen.IsSome
                || truth.IsSome
                // Whom the dice won over tells what they hide (#444), and that goes first.
                || not (Truths.wonOver before pages company played mechanics.Rolls).IsEmpty
                || Commands.isCommand input
                || not (JobVisit.told before pages mechanics.World mechanics.Rolls).IsEmpty
            then
                None
            else
                WayClue.tell
                    mechanics.World
                    pages
                    mechanics.Rolls
                    // Only who was pressed and whose own rolls were won says it; else it is seen.
                    (Truths.pressed before company actions
                     |> List.tryFind (Truths.wonFrom before actions mechanics.Rolls))

        let mechanics =
            match way with
            | Some(events, _) ->
                { mechanics with
                    Events = mechanics.Events @ events
                    World = Evolve.fold mechanics.World events }
            | None -> mechanics

        // On a round page the Resolver and the Narrator read the party's orders as played, defaults included, not the
        // player's words (#115): the orders name only members who can act, so words that give a downed member an act
        // reach neither (all 10 acting pages of evals/labelled/downed.json came from the words).
        let said =
            match play with
            | Some _ -> Commands.roundSaid before played
            // Nor after the whole party's fall (#389): a writer who reads what they meant to do tells them trying it.
            | None when fallen.IsSome -> Prompts.nobodyActed
            | None -> said

        let aftermathNote = Prompts.aftermathNote mechanics.World fallen

        let press =
            if play.IsSome then
                None
            else
                sent.Toward |> Option.bind (PartyMove.press pages mechanics.World played mechanics.Rolls)

        // 3. Resolve, with one repair pass
        let! resolverStep =
            match fallen with
            | Some _ -> aftermath engine before mechanics pages said aftermathNote emit ct
            | None ->
                resolveWith
                    play
                    (JobTelling.answerBeside telling.Offer asked.Answer)
                    asked.Told
                    joinAnswer
                    truth
                    closed
                    (AskPerson.dealing before asked)
                    telling.Offer
                    press
                    header.Difficulty
                    engine
                    before
                    mechanics
                    pages
                    said
                    played
                    rng
                    emit
                    ct
            |> TaskResult.mapError Broke

        do!
            match PartyMove.overRoad pages mechanics.World mechanics.Events resolverStep.Resolution.Ops with
            | Some(PartyMove.SetsOut journey) when fallen.IsNone && play.IsNone -> Error(SetsOut journey)
            | _ -> Ok()

        // Who joins the party or leaves it on this page (#224); never during a fight.
        let! resolverStep =
            match play with
            | _ when fallen.IsSome -> Threading.Tasks.Task.FromResult resolverStep
            | Some _ -> Threading.Tasks.Task.FromResult resolverStep
            | None ->
                let joined =
                    joinAnswer |> Option.filter (fun answer -> answer.Reply = Recruit.Joins) |> Option.map _.Who

                CompanionStep.settleCompanions engine mechanics.World joined said rng resolverStep ct

        let resolved, rejected, repaired = resolverStep.World, resolverStep.Rejected, resolverStep.Repaired

        let answered =
            if play.IsSome || fallen.IsSome then
                resolverStep.Resolution
            else
                ShutWays.turnedBack resolved rejected resolverStep.Resolution

        // The first answer as applied (rest-dropped ops out of both, as on the final answer's Requested/Rejected).
        let first, firstRejected = resolverStep.First.Resolution.Ops, resolverStep.First.Rejected

        // Nothing strikes and nobody rolls to live on an aftermath: it is all in its events.
        let closing, ambushRolls, gaveWay =
            if fallen.IsSome then
                [], [], None
            else
                closeStage header number pages before resolved resolverStep mechanics played play

        // The first page to walk a way as a journey gives it its length (#348).
        let closing =
            if play.IsSome || fallen.IsSome then
                closing
            else
                closing @ Road.measured before answered.Time (mechanics.Events @ resolverStep.Events)

        // Whoever stopped the party from meeting a job's goal (#334) does so once.
        let closing = closing @ (resolverStep.Stopped |> List.map GoalRefused)

        // A job that is not done though the page would have ended it (#334): the page says what is missing. A report is
        // doubted once.
        let doubts =
            let isOpen (told: JobStory.Told) =
                resolved.Hooks |> List.exists (fun hook -> hook.Key = told.Job && World.isOpenJob resolved hook)

            resolverStep.Doubts |> List.filter isOpen

        // The page may have brought the party to the asker.
        let isReport (told: JobStory.Told) =
            told.IsReport
            || told.HasBeen && World.present resolved |> List.exists (fun person -> person.Name = told.Asker)

        let closing = closing @ (doubts |> List.filter isReport |> List.map (_.Job >> JobDoubted))

        // The job this page tells, unless whoever stands in the way had the page. Code adds what the page leaves out.
        let offer = telling.Offer |> Option.filter (fun _ -> resolverStep.InTheWay.IsNone)
        let closing = closing @ (offer |> Option.map (_.Job >> JobTold) |> Option.toList)

        let after = Evolve.fold resolved closing

        // What the heroes find open where the page ends (#567).
        let opened = ShutWays.opened after
        let closing = closing @ opened
        let after = Evolve.fold after opened

        // Robbers who gave up or fell to the Resolver's own words on the page where they asked: they ask for nothing (#531).
        let isTakenBack = mechanics.Events |> List.exists _.IsRansomAsked && (Ransom.stands after).IsNone

        let mechanics, after =
            if isTakenBack then
                { mechanics with
                    Events = mechanics.Events |> List.filter (_.IsRansomAsked >> not) },
                { after with Ransom = None }
            else
                mechanics, after

        // A party member's death may come after the Resolver wrote (the page's death save, a fall's damage), so code adds
        // it to the beat and the summary (#290): the Narrator, the plate's caption and every later page read them.
        let died = Deaths.between before after

        let allEvents = mechanics.Events @ resolverStep.Events @ closing

        // The gold that robbers ask for (#531): what became of it on this page.
        let ransom =
            if play.IsSome then RansomPrompts.course before after heard.Payment.IsStruck allEvents else None

        // The words of the person spoken to (#379), checked against what the page tells without them.
        let reply =
            // What a job's asker tells of it is no secret, though no page has named its place yet.
            // Nor is the place that code's way names on this page (#469).
            let told =
                String.concat
                    " "
                    (writing answered :: (offer |> Option.map JobOffer.words |> Option.toList)
                     @ (way |> Option.map snd |> Option.toList))

            let won =
                if play.IsSome then
                    []
                else
                    Truths.wonOver before pages (Asked.company players) played mechanics.Rolls

            Replies.check after (PlayersView.seenOn pages allEvents told after) won told answered.Reply
            |> Option.map (
                Result.bind (fun line ->
                    match ransom with
                    | _ when resolverStep.SumChanged || isTakenBack -> Error Replies.SumChanged
                    | Some(RansomPrompts.Asked { Sum = gold })
                    | Some(RansomPrompts.Open({ Sum = gold }, _))
                    | Some(RansomPrompts.Paid { Gold = gold }) when Ransom.asksOther gold line.Says ->
                        Error Replies.SumChanged
                    | _ -> Ok line)
            )

        let line = reply |> Option.bind Result.toOption

        // What code tells at a job's place (#334): what gives the trouble away, and who stood in the way if the page has no
        // words of theirs.
        let sights =
            if play.IsSome || fallen.IsSome then [] else JobVisit.told before pages after mechanics.Rolls

        // Whom the party finds at the place, so that they can answer on the next page.
        let met text =
            if play.IsSome || fallen.IsSome then
                []
            else
                JobVisit.unmet pages after text |> List.map JobVisit.meets

        let undone =
            doubts
            |> List.map (fun told ->
                let isHere = World.present after |> List.exists (fun person -> person.Name = told.Asker)
                JobStory.missing isHere told)

        let wayPlace =
            way
            |> Option.bind (fun (events, _) ->
                events
                |> List.tryPick (function
                    | WayFound(key, _, _) ->
                        before.Arc
                        |> Option.bind (fun arc ->
                            StoryArc.tryBeat key arc |> Option.bind (fun beat -> StoryArc.placeNeed arc.Cast beat))
                    | _ -> None))

        // Code's sentence for the way (#469), unless the person who says it has named the place in their reply: once is
        // enough.
        let wayWords =
            way
            |> Option.map snd
            |> Option.filter (fun words ->
                match line, wayPlace with
                | Some line, Some place when words.Contains(line.Speaker.Name, StringComparison.OrdinalIgnoreCase) ->
                    not (StoryArc.namesPlace place line.Says)
                | _ -> true)

        // What is seen at a shut way (#567), and that nobody got through it if the answer still has them go.
        let shutWays =
            if play.IsSome || fallen.IsSome then
                []
            else
                ShutWays.told pages allEvents after @ ShutWays.notThrough after rejected

        let atJob =
            [ yield! Option.toList wayWords
              yield! shutWays

              match resolverStep.InTheWay |> Option.bind (fun who -> World.tryCharacter who after) with
              | Some person when line |> Option.forall (fun line -> line.Speaker.Id <> person.Id) ->
                  $"{person.Name} stands in the party's way, and will not have it."
              | _ -> ()
              yield! met (writing answered)
              yield! sights |> List.map _.Says
              yield! undone ]

        // What the page still leaves out of the job it tells.
        let untold text = offer |> Option.bind (fun offer -> JobOffer.missing offer text)

        let withJob text =
            let text = String.concat " " (text :: atJob)
            String.concat " " (text :: Option.toList (untold text))

        // Whoever fell, died, gave up or ran in the round, one sentence each (#400).
        let lost =
            play
            |> Option.map (fun play -> TryLines.losses before after play.Fight allEvents)
            |> Option.defaultValue []

        // What the foes still standing want, in code's own sentence, on the page where it is chosen (#399).
        let wanting =
            (if play.IsSome then wants else [])
            |> List.filter (fun (foe, _) ->
                mechanics.World.Characters.TryFind foe
                |> Option.exists (fun foe ->
                    foe.Life = Alive && foe.Attitude = Hostile && foe.Location = before.PartyLocation))
            |> AimPrompts.told before

        /// Code's sentence for the gold that robbers ask for or have: in the beat when it is news, and in the summary always.
        let ransomTold = ransom |> Option.map (RansomPrompts.told after)

        // The Resolver may have copied it from its note.
        let gaveWay = gaveWay |> Option.filter (answered.Beat.Contains >> not)

        let ransomNews = if ransom |> Option.exists _.IsOpen then None else ransomTold

        match reply with
        | Some(Error why) -> Nets.replyDropped (string why) answered.Reply
        | _ -> ()

        let resolution =
            { answered with
                Beat =
                    (if wanting = "" then answered.Beat else $"{wanting} {answered.Beat}")
                    |> Replies.toldAfter line
                    |> withJob
                    |> fun beat -> String.concat " " (beat :: lost @ Option.toList ransomNews @ Option.toList gaveWay)
                    |> Deaths.toldAfter died
                Summary =
                    String.concat
                        " "
                        [ yield answered.Summary
                          yield! atJob
                          yield! Option.toList ransomTold
                          yield! Option.toList gaveWay
                          match offer with
                          | Some offer -> yield $"{offer.Asker.Name} told the party of a job: {offer.Goal}"
                          | None -> () ]
                    |> Deaths.toldAfter died }

        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length, Some resolution.Illustration))

        // 4. Narrate
        emit (Stage "narrating")

        // On a turn page the words go only when they gave an act to somebody who could not act (#385), as `resolveWith`
        // has it for the Resolver.
        let told =
            match play with
            | Some _ -> said
            | None -> Commands.turnSaid before mechanics actions said

        // A look that found nothing (#382), in the same words as the Resolver read. An aftermath has its own note.
        let outcomeNote =
            if play.IsSome || fallen.IsSome then
                ""
            else
                OutcomePrompts.note before after mechanics pages
                + ArrivalPrompts.landTold before answered.Beat resolverStep.Events

        // Code's own words on what the player wrote (#389), above the storyteller's.
        let above = if fallen.IsSome then Prompts.undone + "\n\n" else ""

        if above <> "" then
            emit (NarrationDelta above)

        let! narration, narrateCall =
            narrate
                engine
                (narrationRequest
                    Set.empty
                    before
                    after
                    pages
                    told
                    (played |> List.map _.Actor)
                    resolution
                    allEvents
                    play
                 + outcomeNote
                 + CompanionPrompts.joinNote after joinAnswer
                 + aftermathNote
                 + Prompts.lineNote line
                 + ArrivalPrompts.orderNote line allEvents
                 + (if line.IsNone then AimPrompts.shownNote wanting else "")
                 + (if play.IsNone && fallen.IsNone && StoryArc.mayClose before after then Prompts.lastPageNote else ""))
                emit
                ct
            |> TaskResult.map (fun (narration, call) -> above + narration, call)
            |> TaskResult.mapError Broke

        // A line the storyteller left out follows the page's text.
        let missing = line |> Option.filter (Replies.isOnPage narration >> not) |> Option.map Replies.paragraph

        missing |> Option.iter (NarrationDelta >> emit)
        let narration = narration + Option.defaultValue "" missing
        let narrated = narration

        // So does what gives a job's trouble away (#334): later pages take it as told.
        // What a job still wants is there word for word: a page that repeats the party's claim has most of its words.
        let unseen =
            met narration
            @ JobVisit.leftOut narration sights
            @ ShutWays.leftOut narration shutWays
            @ (undone |> List.filter (narration.Contains >> not))
            @ Option.toList (untold narration)
            |> List.map ((+) "\n\n")
            |> String.concat ""

        if unseen <> "" then
            emit (NarrationDelta unseen)

        let narration = narration + unseen

        // The way that code found (#469) follows the page's text when the storyteller did not name the place.
        let untoldWay =
            match wayWords, wayPlace with
            | Some words, Some place when not (StoryArc.namesPlace place narration) -> "\n\n" + words
            | _ -> ""

        if untoldWay <> "" then
            emit (NarrationDelta untoldWay)

        let narration = narration + untoldWay

        // The storyteller tells a death as an image ("the light left her eyes"): code says it plainly under the page when
        // the page has not (#296), and the voice reads it with the rest.
        let below =
            Deaths.lastWord header.Seed pages died narration
            |> Option.map (fun sentence -> "\n\n" + sentence)
            |> Option.defaultValue ""

        if below <> "" then
            emit (NarrationDelta below)

        let narration = narration + below

        // The robbers' sum, when the page does not name it, and that an unpaid demand is still open (#531).
        let belowRansom =
            ransom
            |> Option.bind (fun course -> RansomPrompts.below after course narration)
            |> Option.map ((+) "\n\n")
            |> Option.defaultValue ""

        if belowRansom <> "" then
            emit (NarrationDelta belowRansom)

        let narration = narration + belowRansom

        // The picture cast (#183): who the picture's shot shows, kept on the page.
        // Asked of the people the players can see once this page is read (PlayersView.worldWith, #238): its narration,
        // summary and shot.
        let seen =
            PlayersView.worldWith
                pages
                allEvents
                (String.concat "\n" [ narration; resolution.Summary; resolution.Illustration.Shot ])
                after

        let! chosen, castSeconds, castCounts =
            castChoiceCounted (castOdds engine) seen resolution.Illustration.Shot ct

        // Where the picture is set (#373, #374), for its weather and its walls.
        let settingClock = Diagnostics.Stopwatch.StartNew()
        let! setting = askSetting (settingOdds engine) seen resolution.Illustration.Shot ct

        let timings =
            timingsStage interpretCall extraCalls resolverStep narrateCall (seconds total) castSeconds play
            |> Map.add "setting" (seconds settingClock)
            // The cast rule's counts (#259).
            |> Map.add "castasked" (float castCounts.Asked)
            |> Map.add "tiebreakasked" (float castCounts.Tiebreaks)
            |> Map.add "tiebreakoverturned" (float castCounts.Overturned)
            // The reply (#379): told, dropped by code's check, and added by code.
            |> Map.add "replied" (if line.IsSome then 1.0 else 0.0)
            |> Map.add "replydropped" (if reply |> Option.exists _.IsError then 1.0 else 0.0)
            |> Map.add "replyadded" (if missing.IsSome then 1.0 else 0.0)
            // A job told, and what code had to add of it (#334).
            |> Map.add "jobtold" (if offer.IsSome then 1.0 else 0.0)
            |> Map.add "jobadded" (if (untold narrated).IsSome then 1.0 else 0.0)
            |> fun timings ->
                if ransom.IsNone then
                    timings
                else
                    // The gold robbers ask for (#531): orders for it that code dropped, and its sentence under the page.
                    timings
                    |> Map.add
                        Nets.ransomDropped
                        (float (Nets.droppedAs Nets.ransomDropped resolverStep.Dropped).Length)
                    |> Map.add "ransomadded" (if belowRansom <> "" then 1.0 else 0.0)

        let page =
            { Number = number
              Input = input
              Actions = played
              Rolls = mechanics.Rolls @ ambushRolls
              Round = play |> Option.map _.Round
              Defaulted = play |> Option.map _.Defaulted
              Requested = resolution.Ops
              Rejected = rejected
              Repaired = repaired
              Asides = None
              Counter = None
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Arced = None
              Interpreted = interpreted
              Cast = chosen
              Setting = setting
              FirstOps = if repaired then Some first else None
              FirstRejected = if repaired then Some firstRejected else None
              Events = allEvents
              Beat = resolution.Beat
              Summary = resolution.Summary
              Narration = narration
              Shot = Some resolution.Illustration
              ImagePrompt = None
              Image = None
              Audio = None
              Timings = timings }

        emit (PageReady page)
        return page
    }

/// A page that is only a journey (#348): code makes it, the Narrator tells it.
let private journeyPage
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (input: string)
    (journey: Road.Journey)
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
        let page, note = JourneyStep.draft header pages input journey
        let before = Evolve.ofPages pages
        let arrived = Evolve.fold before page.Events
        // A shut way where the journey ends (#567): what is seen there closes the page.
        let page =
            { page with
                Events = page.Events @ ShutWays.opened arrived }

        let after = Evolve.fold before page.Events
        let shutWays = ShutWays.told pages page.Events after

        let page =
            { page with
                Summary = String.concat " " (page.Summary :: shutWays) }

        emit (Resolved(page.Beat, page.Summary, 0, page.Shot))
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
                    narrationRequest hidden before after pages input [] resolution (JourneyStep.told page.Events) None

                // What code says of those who come along or stay (#483) is not the Narrator's to tell.
                let above = JourneyStep.above page

                if above <> "" then
                    emit (NarrationDelta above)

                narrate engine (request + note) emit ct
                |> TaskResult.map (fun (narration, call) -> above + narration, call)

        let below = ShutWays.leftOut narration shutWays |> List.map ((+) "\n\n") |> String.concat ""

        if below <> "" then
            emit (NarrationDelta below)

        let narration = narration + below
        let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
        let settingClock = Stopwatch.StartNew()

        let seen =
            PlayersView.worldWith pages page.Events (String.concat "\n" [ narration; page.Summary; shot ]) after

        let! setting = askSetting (settingOdds engine) seen shot ct

        let page =
            { page with
                Narration = narration
                Setting = setting
                Timings =
                    Map
                        [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                          "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                          "setting", seconds settingClock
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
        let visited = pages |> Seq.collect _.Events |> Evolve.visited

        match Travel.maySetOut seen visited toward with
        | Ok() -> Ok(Road.alone pages world toward)
        | Error _ -> Error "the party cannot set out for there now"

/// Take a turn on a story: the finished page (not yet stored), or the DM's question to the player, with nothing rolled
/// (#224: whether they mean to ask someone into the party; #297: what the heroes do in a fight).
let turnOrAsk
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

        // A typed going to a place a way was told to is the button too, where the button would take them (#288).
        let going =
            match sent.Toward, named with
            | None, None ->
                PartyMove.goingFor pages world sent.Input
                |> Option.filter (fun toward -> journeyOf pages { sent with Toward = Some toward } |> Result.isOk)
            | _ -> None

        let sent =
            { sent with
                Toward = sent.Toward |> Option.orElse named |> Option.orElse going }

        // The map offers only the next places; a land's name may be further off.
        let journey =
            match named with
            | Some toward -> Ok(Road.alone pages world toward)
            | None -> journeyOf pages sent

        match journey with
        | Error reason -> return Error reason
        | Ok(Some journey) ->
            return! journeyPage engine header pages sent.Input journey emit ct |> TaskResult.map Written
        | Ok None ->
            match! writeTurn engine header pages sent emit ct with
            | Ok page -> return Ok(Written page)
            | Error(Asks(question, invites)) -> return Ok(DmAsks(question, invites))
            | Error(Broke error) -> return Error error
            | Error(SetsOut journey) ->
                return! journeyPage engine header pages sent.Input journey emit ct |> TaskResult.map Written
    }

/// A turn by a player who means what they type (the evals and tests): always a page, or an error.
let turn (engine: Engine) (header: StoryHeader) (pages: Page list) (input: string) (emit: TurnEvent -> unit) ct =
    task {
        let send sent = turnOrAsk engine header pages sent emit ct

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
        | Error error -> return Error error
    }
