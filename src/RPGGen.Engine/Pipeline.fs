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

/// The opening page: the setup's events, then the story arc drafted by `writer` (#211 §6: before the opening,
/// which is written from the arc's opening; its people are made where the story starts), then the storyteller sets
/// the scene. A spine that fails twice leaves the story with no arc: it is asked for after the next turn page.
/// `brief` ends the storyteller's request ("" for none).
let private openingFrom
    (writer: ArcStep.ArcWriter option)
    (engine: Engine)
    (setup: Event list)
    (brief: string)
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
                    // A failed arc leaves the story without one; it never fails the opening page.
                    let! drafted =
                        task {
                            try
                                return! ArcStep.draft writer setupWorld [] setupWorld.PartyLocation 0 ct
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
                        return Ok []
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
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Arced = None
              Interpreted = None
              Cast = None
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

        // The dead of an earlier book (#223) are in their graves, not in the scene.
        let living =
            { world with
                Characters = world.Characters |> Map.filter (fun _ character -> character.Life <> Dead) }

        let seen = PlayersView.seen [ draft ] (String.concat "\n" shownPeople) living

        let! narration, call =
            narrate
                engine
                (Prompts.openingUser (Slice.playersSlice seen []) + ArcPrompts.openingBrief world + brief)
                emit
                ct

        let page =
            { draft with
                Narration = narration
                Timings =
                    Map
                        [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                          "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                          if writer.IsSome then
                              "arc", arcSeconds
                          "total", seconds total ] }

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
        return! openingFrom writer engine setup "" emit ct
    }

/// The opening page of a closed book's sequel (#223): the carried world, and a new arc told what the first book settled.
let sequelWith
    (writer: ArcStep.ArcWriter option)
    (engine: Engine)
    (sequel: Sequel.Sequel)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    let told =
        writer
        |> Option.map (fun writer ->
            { writer with
                Spine = fun prompt ct -> writer.Spine (prompt + ArcPrompts.sequelSpine sequel) ct })

    openingFrom told engine sequel.Setup (ArcPrompts.sequelOpening sequel) emit ct

/// The arc writer of every new story, unless the notebook is off.
let private arcWriter (engine: Engine) = if engine.Notebook then Some(ArcStep.writer engine) else None

/// The opening page with the story arc drafted by the model first (#211): every new story's. The arc moves in the
/// DM's plot step, so with the notebook off (`RPGGen.Eval run --no-notebook`) there is none.
let opening (engine: Engine) (spec: Setup.OpeningSpec) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    openingWith (arcWriter engine) engine spec emit ct

/// A sequel's opening page (`sequelWith`), its arc drafted by the model.
let sequel (engine: Engine) (sequel: Sequel.Sequel) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    sequelWith (arcWriter engine) engine sequel emit ct


/// The Interpreter's place in a command turn's timings: no call, no seconds.
let private commandCall = marker "command"

/// Stage 1, Interpret; a slash command (Core/Commands.fs, #89) is parsed by code instead, with no model call, and a
/// command that does not fit the world fails the turn with its reason. The Resolver and Narrator read a
/// command as its actions' intents; the page keeps what was typed. While a fight runs (#99), the player's
/// words are this round's orders (the combat Interpreter); a command line is parsed as a fight line.
/// The Interpreter's DCs then take the story's bias (#154, `Mechanics.biasDc`); a command's fixed Medium is kept.
/// Returns the actions, the Interpreter's call, the extra calls, the words the page keeps and the Interpreter's raw
/// answer with its checks' verdicts (#259; None for a command).
let private interpretStage
    (engine: Engine)
    (header: StoryHeader)
    (before: World)
    (players: World)
    (view: Interpret.View)
    (input: string)
    (span: Telemetry.Span)
    (emit: TurnEvent -> unit)
    ct
    =
    let biased = List.map (Mechanics.biasDc header.Difficulty before)

    // A command names only what the players can see (`players`: PlayersView.world), as the quill offers and checks.
    match Commands.ofInput players input, before.Combat with
    | None, None ->
        task {
            emit (Stage "interpreting")
            let! interpreted = interpret engine before view input ct

            return
                interpreted
                |> withExtras
                |> Result.map (fun ((actions, trace), call, extra) -> biased actions, call, extra, input, Some trace)
        }
    | None, Some fight ->
        task {
            emit (Stage "interpreting")
            let! result, call, extra = interpretOrders engine before fight view input ct

            return
                result
                |> Result.map (fun (actions, trace) ->
                    biased actions, call |> Option.defaultValue commandCall, extra, input, trace)
        }
    | Some parsed, _ ->
        span.Tag("rpggen.command", parsed |> Result.either Json.serialize id)

        parsed
        |> Result.map (fun actions -> actions, commandCall, [], Commands.said actions, None)
        |> Threading.Tasks.Task.FromResult

/// The rulings' focused questions (#181), on the model's actions only: a command's are code's own words.
let private rulingsStage
    (engine: Engine)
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
            return! askRulings engine before actions ct
    }

/// A round page (#99): the fight runs, or a party attack that passes every guard starts one (round 1).
let private playStage
    (header: StoryHeader)
    (number: int)
    (before: World)
    (pages: Page list)
    (answers: RulingAnswers)
    (actions: PlannedAction list)
    =
    let lastRound =
        match before.Combat, List.tryLast pages with
        | Some _, Some last when last.Round.IsSome -> last.Actions
        | _ -> []

    let foes =
        if before.Combat.IsSome then
            []
        else
            Combat.partyAttacks header.Seed number before actions |> Combat.startingFoes before

    Combat.playRoundAnswered answers header.Difficulty header.Seed number before foes lastRound actions

/// Stage 2, Mechanics: the page's actions in order, or on a round page every combatant's turn in initiative order
/// (each from its own dice stream).
let private mechanicsStage
    (header: StoryHeader)
    (answers: RulingAnswers)
    (rng: Rng)
    (before: World)
    (actions: PlannedAction list)
    (play: RoundPlay option)
    =
    use mechanicsSpan = Telemetry.span "mechanics"

    let mechanics: Mechanics.Outcome =
        match play with
        | None -> Mechanics.runAnswered header.Difficulty answers rng before actions
        | Some play ->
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

    let rollText = Slice.rolls mechanics.World mechanics.Rolls
    mechanicsSpan.Tag("rpggen.rolls", rollText)
    mechanicsSpan.Tag("rpggen.events", Json.serialize mechanics.Events)
    mechanics, rollText

/// The events that close the page, and the rolls they made. The round closes after the Resolver's ops: the fight's
/// end (with code's fight XP) or the next round. Off a round page, an accepted StartFight begins a fight with
/// initiative rolled now; round 1 is the next page.
let private closeStage
    (header: StoryHeader)
    (number: int)
    (before: World)
    (resolved: World)
    (resolverStep: Resolved)
    (mechanics: Mechanics.Outcome)
    (play: RoundPlay option)
    =
    let resolution, rejected = resolverStep.Resolution, resolverStep.Rejected

    let closing, ambushRolls =
        match play with
        | Some _ -> Combat.close resolved, []
        | None ->
            let accepted =
                resolution.Ops |> List.filter (fun op -> not (rejected |> List.exists (fun no -> no.Op = op)))

            Combat.ambush header.Seed number resolved accepted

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

    // Sticky DCs (#135): whatever the page changed forgets the DCs set on it (the guard is alerted, the door is
    // barred). Nothing on a page that changes nothing with a DC.
    let events = mechanics.Events @ resolverStep.Events @ closing
    closing @ Obstacles.forgotten (Evolve.fold resolved closing) events, ambushRolls

/// The page as the players will see it (#239, `PlayersView.seen`), and its facts: what the page's beat, summary or shot
/// names is shown, and nothing hidden, unknown or arc-secret beyond it.
let private shownOf
    (before: World)
    (after: World)
    (pages: Page list)
    (resolution: Resolution)
    (allEvents: Event list)
    (lost: string list)
    =
    let writing = String.concat "\n" [ resolution.Beat; resolution.Summary; resolution.Illustration.Shot ]

    let seen = PlayersView.seenOn pages allEvents writing after

    // The next round's start is the next page's business, not a fact of this one. Where a gain was lost, only code's
    // changes are facts (`LostGains.isChange`).
    let events =
        allEvents
        |> List.filter (fun event -> not event.IsRoundBegan && (lost.IsEmpty || LostGains.isChange event))

    seen, Slice.playersFacts seen before after events

/// The beat, shot and summary made true where the rules refused a gain (#309, `AmendStep`), and what the party did not
/// get, in plain sentences. A round page's beat is its turns' lines, so it stays as it is.
let private amendStage
    (engine: Engine)
    (before: World)
    (after: World)
    (pages: Page list)
    (said: string)
    (resolverStep: Resolved)
    (allEvents: Event list)
    (play: RoundPlay option)
    ct
    =
    task {
        let first = if resolverStep.Repaired then resolverStep.First.Rejected else []
        let resolution = resolverStep.Resolution

        let lost =
            if play.IsSome then
                []
            else
                LostGains.ofPage before after resolution.Ops resolverStep.Rejected first |> LostGains.told after

        let facts = if lost.IsEmpty then [] else snd (shownOf before after pages resolution allEvents lost)

        let! amended, calls = AmendStep.amend engine said lost facts resolution ct
        return amended, lost, calls
    }

/// The Narrator's request for the page, as the players will see it. `lost`: what the party did not get (#309).
let private narrationRequest
    (before: World)
    (after: World)
    (pages: Page list)
    (said: string)
    (resolution: Resolution)
    (allEvents: Event list)
    (lost: string list)
    (play: RoundPlay option)
    =
    let beat = resolution.Beat
    let seen, facts = shownOf before after pages resolution allEvents lost

    let narratorSlice = Slice.playersSlice seen pages
    let worn = Prompts.wornPhrases (pages |> List.map _.Narration)

    let roundNote =
        play
        |> Option.map (fun play ->
            let shown = Mechanics.hideFallen before play.Orders [] |> fst
            let told = RoundTurns.ofRound before play.Outcome.World shown play.Outcome
            Prompts.roundNote play.Round (Prompts.roundDice after told) (Prompts.downNote before after play.Fight))
        |> Option.defaultValue ""

    Prompts.narrateUser narratorSlice said beat facts worn + Prompts.lostNote lost + roundNote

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

    match play with
    | None -> timings
    | Some play ->
        timings
        |> Map.add "foefallbacks" (float play.FoeFallbacks)
        |> Map.add "harmdropped" (float resolverStep.HarmDropped.Length)
        |> Map.add "xpdropped" (float resolverStep.XpDropped.Length)
        |> Map.add "pronedropped" (float resolverStep.ProneDropped.Length)
        |> Map.add "turnmissing" (float (fst resolverStep.TurnGaps))
        |> Map.add "turnextra" (float (snd resolverStep.TurnGaps))

/// Take a turn on a story. Returns the finished page (not yet stored).
let turn
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (input: string)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let total = Stopwatch.StartNew()
        let number = pages.Length
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", number)
        span.Tag("rpggen.input", input)
        let rng = Rng.forPageMixed header.Seed number
        let before = Evolve.ofPages pages
        // The Interpreter reads the players' view (#247), as the Narrator does (#239); `players` is its world.
        let view = Interpret.view before pages
        let players = view.Seen.World

        // 1. Interpret
        let! actions, interpretCall, extraCalls, said, interpreted =
            interpretStage engine header before players view input span emit ct

        let! answers, rulingCalls = rulingsStage engine before players input actions ct
        let extraCalls = extraCalls @ rulingCalls
        span.Tag("rpggen.rulings", Json.serialize (Map.toList answers))
        let play = playStage header number before pages answers actions

        // The person asked answers (#263), before the dice: on the model's reading of the player's words, never a
        // command's or a round's.
        let! asked =
            if play.IsSome || (Commands.ofInput players input).IsSome then
                Threading.Tasks.Task.FromResult AskPerson.nothing
            else
                AskPerson.ask engine before pages input actions ct

        let actions = Asked.settle asked.Answer actions
        let extraCalls = extraCalls @ asked.Calls
        emit (Interpreted actions)

        // 2. Mechanics
        emit (Stage "rolling")
        let mechanics, rollText = mechanicsStage header answers rng before actions play
        emit (Rolled rollText)

        // A round page's actions are every order played, the defaults included, in initiative order.
        let played = play |> Option.map _.Orders |> Option.defaultValue actions

        // On a round page the Resolver and the Narrator read the party's orders as played, defaults included, not the
        // player's words (#115): the orders name only members who can act, so words that give a downed member an act
        // reach neither (all 10 acting pages of evals/labelled/downed.json came from the words).
        let said =
            match play with
            | Some _ -> Commands.roundSaid before played
            | None -> said

        // 3. Resolve, with one repair pass
        let! resolverStep =
            resolveWith
                play
                asked.Answer
                (Encounter.tierFor header.Difficulty)
                engine
                before
                mechanics
                pages
                said
                played
                rng
                emit
                ct

        let resolved, rejected, repaired = resolverStep.World, resolverStep.Rejected, resolverStep.Repaired
        // The first answer as applied (rest-dropped ops out of both, as on the final answer's Requested/Rejected).
        let first, firstRejected = resolverStep.First.Resolution.Ops, resolverStep.First.Rejected

        let closing, ambushRolls = closeStage header number before resolved resolverStep mechanics play
        let after = Evolve.fold resolved closing

        let allEvents = mechanics.Events @ resolverStep.Events @ closing

        let! answered, lost, amendCalls =
            amendStage engine before after pages said resolverStep allEvents play ct

        // A party member's death may come after the Resolver wrote (the page's death save, a fall's damage), so code adds
        // it to the beat and the summary (#290): the Narrator, the plate's caption and every later page read them.
        let died = Deaths.between before after

        let resolution =
            { answered with
                Beat = Deaths.toldAfter died answered.Beat
                Summary = Deaths.toldAfter died answered.Summary }

        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length, Some resolution.Illustration))

        // 4. Narrate
        emit (Stage "narrating")

        let! narration, narrateCall =
            narrate engine (narrationRequest before after pages said resolution allEvents lost play) emit ct

        // The picture cast (#183): who the picture's shot shows, kept on the page.
        // Asked of the people the players can see once this page is read (PlayersView.worldWith, #238): its narration,
        // summary and shot.
        let seen =
            PlayersView.worldWith
                pages
                (String.concat "\n" [ narration; resolution.Summary; resolution.Illustration.Shot ])
                after

        let! chosen, castSeconds, castCounts =
            castChoiceCounted (castOdds engine) seen resolution.Illustration.Shot ct

        let timings =
            timingsStage interpretCall extraCalls resolverStep narrateCall (seconds total) castSeconds play
            // The rewrite of a page whose gain the rules refused (#309): its seconds, asked and failed.
            |> Map.add "amend" (amendCalls |> List.sumBy _.Seconds)
            |> Map.add "amendasked" (if lost.IsEmpty then 0.0 else 1.0)
            |> Map.add
                "amendfailed"
                (amendCalls |> List.filter (fun call -> call.Agent = "amendfailed") |> List.length |> float)
            // The cast rule's counts (#259).
            |> Map.add "castasked" (float castCounts.Asked)
            |> Map.add "tiebreakasked" (float castCounts.Tiebreaks)
            |> Map.add "tiebreakoverturned" (float castCounts.Overturned)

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
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Arced = None
              Interpreted = interpreted
              Cast = chosen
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
