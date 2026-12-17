/// One page: Interpret (model) -> Mechanics (code) -> Resolve (model, one repair pass) -> Decide (code)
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

/// The opening page: setup events from the spec, then the storyteller sets the scene.
let opening (engine: Engine) (spec: Setup.OpeningSpec) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    taskResult {
        let total = Stopwatch.StartNew()
        use span = Telemetry.span "opening"
        span.Tag("rpggen.title", spec.Bible.Title)
        let! events = Setup.opening spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        let world = Evolve.fold Evolve.empty events
        emit (Stage "narrating")
        let! narration, call = narrate engine (Prompts.openingUser (Prompts.stateSlice world [])) emit ct

        let page =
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
              Cast = None
              FirstOps = None
              FirstRejected = None
              Events = events
              Beat = ""
              Summary =
                $"""The story began at {spec.StartName} with {String.Join(" and ", spec.Party |> List.map _.Name)}."""
              Narration = narration
              Shot = None
              ImagePrompt = None
              Image = None
              Audio = None
              Timings =
                Map
                    [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                      "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                      "total", seconds total ] }

        emit (PageReady page)
        return page
    }


/// The Interpreter's place in a command turn's timings: no call, no seconds.
let private commandCall = marker "command"

/// Stage 1, Interpret; a slash command (Core/Commands.fs, #89) is parsed by code instead, with no model call, and a
/// command that does not fit the world fails the turn with its reason. The Resolver and Narrator read a
/// command as its actions' intents; the page keeps what was typed. While a fight runs (#99), the player's
/// words are this round's orders (the combat Interpreter); a command line is parsed as a fight line.
/// The Interpreter's DCs then take the story's bias (#154, `Mechanics.biasDc`); a command's fixed Medium is kept.
/// Returns the actions, the Interpreter's call, the extra calls and the words the page keeps.
let private interpretStage
    (engine: Engine)
    (header: StoryHeader)
    (world0: World)
    (slice0: string)
    (input: string)
    (span: Telemetry.Span)
    (emit: TurnEvent -> unit)
    ct
    =
    let biased = List.map (Mechanics.biasDc header.Difficulty world0)

    match Commands.ofInput world0 input, world0.Combat with
    | None, None ->
        task {
            emit (Stage "interpreting")
            let! interpreted = interpret engine world0 slice0 input ct

            return
                interpreted
                |> withExtras
                |> Result.map (fun (actions, call, extra) -> biased actions, call, extra, input)
        }
    | None, Some fight ->
        task {
            emit (Stage "interpreting")
            let! result, call, extra = interpretOrders engine world0 fight slice0 input ct

            return
                result
                |> Result.map (fun actions -> biased actions, call |> Option.defaultValue commandCall, extra, input)
        }
    | Some parsed, _ ->
        span.Tag("rpggen.command", parsed |> Result.either Json.serialize id)

        parsed
        |> Result.map (fun actions -> actions, commandCall, [], Commands.said actions)
        |> Threading.Tasks.Task.FromResult

/// The rulings' focused questions (#181), on the model's actions only: a command's are code's own words.
let private rulingsStage (engine: Engine) (world0: World) (input: string) (actions: PlannedAction list) ct =
    task {
        if (Commands.ofInput world0 input).IsSome then
            return RulingAnswers.none, []
        else
            return! askRulings engine world0 actions ct
    }

/// A round page (#99): the fight runs, or a party attack that passes every guard starts one (round 1).
let private playStage
    (header: StoryHeader)
    (number: int)
    (world0: World)
    (pages: Page list)
    (answers: RulingAnswers)
    (actions: PlannedAction list)
    =
    let lastRound =
        match world0.Combat, List.tryLast pages with
        | Some _, Some last when last.Round.IsSome -> last.Actions
        | _ -> []

    let foes =
        if world0.Combat.IsSome then
            []
        else
            Combat.partyAttacks header.Seed number world0 actions |> Combat.startingFoes world0

    Combat.playRoundAnswered answers header.Difficulty header.Seed number world0 foes lastRound actions

/// Stage 2, Mechanics: the page's actions in order, or on a round page every combatant's turn in initiative order
/// (each from its own dice stream).
let private mechanicsStage
    (header: StoryHeader)
    (answers: RulingAnswers)
    (rng: Rng)
    (world0: World)
    (actions: PlannedAction list)
    (play: RoundPlay option)
    =
    use mechanicsSpan = Telemetry.span "mechanics"

    let mechanics: Mechanics.Outcome =
        match play with
        | None -> Mechanics.runAnswered header.Difficulty answers rng world0 actions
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
              Rested = false }

    let rollText = Prompts.rolls mechanics.World mechanics.Rolls
    mechanicsSpan.Tag("rpggen.rolls", rollText)
    mechanicsSpan.Tag("rpggen.events", Json.serialize mechanics.Events)
    mechanics, rollText

/// The events that close the page, and the rolls they made. The round closes after the Resolver's ops: the fight's
/// end (with code's fight XP) or the next round. Off a round page, an accepted StartFight begins a fight with
/// initiative rolled now; round 1 is the next page.
let private closeStage
    (header: StoryHeader)
    (number: int)
    (world0: World)
    (world2: World)
    (resolved: Resolved)
    (mechanics: Mechanics.Outcome)
    (play: RoundPlay option)
    =
    let resolution, rejected = resolved.Resolution, resolved.Rejected

    let closing, ambushRolls =
        match play with
        | Some _ -> Combat.close world2, []
        | None ->
            let accepted =
                resolution.Ops |> List.filter (fun op -> not (rejected |> List.exists (fun no -> no.Op = op)))

            Combat.ambush header.Seed number world2 accepted

    // Off a round page, every party member dying since the page began makes one death save (#26, #110), each
    // from its own stream; nobody else's dice move, and a page with nobody dying rolls nothing.
    // At Gentle (#154) nobody makes death saves: anyone dying at the page's end, round page or not, is made Stable.
    let closing, ambushRolls =
        match play with
        | _ when not (StoryDifficulty.rollsDeathSaves header.Difficulty) ->
            closing @ Harm.stabiliseDying (Evolve.fold world2 closing), ambushRolls
        | Some _ -> closing, ambushRolls
        | None ->
            let saveRolls, saves = Harm.pageDeathSaves header.Seed number world0 (Evolve.fold world2 closing)

            closing @ saves, ambushRolls @ saveRolls

    // Sticky DCs (#135): whatever the page changed forgets the DCs set on it (the guard is alerted, the door is
    // barred). Nothing on a page that changes nothing with a DC.
    let events = mechanics.Events @ resolved.Events @ closing
    closing @ Obstacles.forgotten (Evolve.fold world2 closing) events, ambushRolls

/// The Narrator's request for the page.
let private narrationRequest
    (world0: World)
    (world3: World)
    (pages: Page list)
    (said: string)
    (beat: string)
    (allEvents: Event list)
    (play: RoundPlay option)
    =
    // The next round's start is the next page's business, not a fact of this one.
    let facts = Prompts.facts world0 world3 (allEvents |> List.filter (fun event -> not event.IsRoundBegan))
    let slice2 = Prompts.stateSlice world3 pages
    let worn = Prompts.wornPhrases (pages |> List.map _.Narration)

    let roundNote =
        play
        |> Option.map (fun play -> Prompts.roundNote play.Round (Prompts.downNote world0 world3 play.Fight))
        |> Option.defaultValue ""

    Prompts.narrateUser slice2 said beat facts worn + roundNote

/// The turn page's timings, round pages' counts included (docs/evals.md § 2b), 0 included; other pages never carry them.
let private timingsStage
    (interpretCall: Llm.CallRecord)
    (extraCalls: Llm.CallRecord list)
    (resolved: Resolved)
    (narrateCall: Llm.CallRecord option)
    (totalSeconds: float)
    (castSeconds: float)
    (play: RoundPlay option)
    =
    let timings =
        pageTimings interpretCall extraCalls resolved narrateCall totalSeconds |> Map.add "cast" castSeconds

    match play with
    | None -> timings
    | Some play ->
        timings
        |> Map.add "foefallbacks" (float play.FoeFallbacks)
        |> Map.add "harmdropped" (float resolved.HarmDropped.Length)
        |> Map.add "xpdropped" (float resolved.XpDropped.Length)
        |> Map.add "pronedropped" (float resolved.ProneDropped.Length)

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
        let world0 = Evolve.ofPages pages
        let slice0 = Prompts.stateSlice world0 pages

        // 1. Interpret
        let! actions, interpretCall, extraCalls, said =
            interpretStage engine header world0 slice0 input span emit ct

        let! answers, rulingCalls = rulingsStage engine world0 input actions ct
        let extraCalls = extraCalls @ rulingCalls
        span.Tag("rpggen.rulings", Json.serialize (Map.toList answers))
        emit (Interpreted actions)
        let play = playStage header number world0 pages answers actions

        // 2. Mechanics
        emit (Stage "rolling")
        let mechanics, rollText = mechanicsStage header answers rng world0 actions play
        emit (Rolled rollText)

        // A round page's actions are every order played, the defaults included, in initiative order.
        let played = play |> Option.map _.Orders |> Option.defaultValue actions

        // On a round page the Resolver and the Narrator read the party's orders as played, defaults included, not the
        // player's words (#115): the orders name only members who can act, so words that give a downed member an act
        // reach neither (all 10 acting pages of evals/labelled/downed.json came from the words).
        let said =
            match play with
            | Some _ -> Commands.roundSaid world0 played
            | None -> said

        // 3. Resolve, with one repair pass
        let! resolved =
            resolveWith
                (play |> Option.map _.Fight)
                (Encounter.tierFor header.Difficulty)
                engine
                world0
                mechanics
                pages
                said
                played
                rng
                emit
                ct

        let resolution, world2, rejected, repaired =
            resolved.Resolution, resolved.World, resolved.Rejected, resolved.Repaired
        // The first answer as applied (rest-dropped ops out of both, as on the final answer's Requested/Rejected).
        let first, rejected1 = resolved.First.Resolution.Ops, resolved.First.Rejected
        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length, Some resolution.Illustration))

        let closing, ambushRolls = closeStage header number world0 world2 resolved mechanics play
        let world3 = Evolve.fold world2 closing

        // 4. Narrate
        emit (Stage "narrating")
        let allEvents = mechanics.Events @ resolved.Events @ closing

        let! narration, narrateCall =
            narrate engine (narrationRequest world0 world3 pages said resolution.Beat allEvents play) emit ct

        // The picture cast (#183): who the picture's shot shows, kept on the page.
        let! chosen, castSeconds = castChoice (castOdds engine) world3 resolution.Illustration.Shot ct

        let timings =
            timingsStage interpretCall extraCalls resolved narrateCall (seconds total) castSeconds play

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
              Cast = chosen
              FirstOps = if repaired then Some first else None
              FirstRejected = if repaired then Some rejected1 else None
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
