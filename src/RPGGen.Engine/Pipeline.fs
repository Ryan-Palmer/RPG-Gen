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

type TurnEvent =
    | Stage of name: string
    | Interpreted of actions: PlannedAction list
    | Rolled of text: string
    | Resolved of beat: string * summary: string * rejected: int
    | NarrationDelta of text: string
    | PageReady of Page
    | Failed of error: string

/// The object copier's reply: for each actor, the object words copied from the player's text ("" for none).
type CopiedObject = { Actor: CharacterId; Words: string }

type CopiedObjects = { Objects: CopiedObject list }

type Engine =
    { Interpreter: Llm.Agent
      ObjectCopier: Llm.Agent
      Resolver: Llm.Agent
      Narrator: Llm.Agent
      /// For direct calls that need what the Agent Framework does not surface (logprobs: the roll check).
      Http: HttpClient
      Settings: Llm.Settings
      Calls: Collections.Concurrent.ConcurrentQueue<Llm.CallRecord>
      /// Holly's worn-phrase note for the narrator (switchable for eval arms).
      WornNote: bool }

let create (http: HttpClient) (settings: Llm.Settings) =
    let client = Llm.chatClient http settings

    { Interpreter = Llm.agent client "interpreter" Prompts.interpreter 0.2f
      ObjectCopier = Llm.agent client "objects" Prompts.objectCopier 0.0f
      Resolver = Llm.agent client "resolver" Prompts.resolver 0.4f
      Narrator = Llm.agent client "narrator" Prompts.narrator 0.9f
      Http = http
      Settings = settings
      Calls = Collections.Concurrent.ConcurrentQueue()
      WornNote = true }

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

        // Text so far (newest first), the first token's time, and the total once the stream finishes.
        let! parts, firstAt, total =
            Llm.stream engine.Narrator prompt ct
            |> TaskSeq.fold
                (fun (parts: string list, firstAt: float option, total: float option) item ->
                    match item with
                    | Llm.Delta(text, at) ->
                        let firstAt = firstAt |> Option.orElse (Some at)

                        match clean (not parts.IsEmpty) text with
                        | "" -> parts, firstAt, total
                        | delta ->
                            emit (NarrationDelta delta)
                            delta :: parts, firstAt, total
                    | Llm.Finished seconds -> parts, firstAt, Some seconds)
                ([], None, None)

        let record = total |> Option.map (Llm.streamRecord engine.Narrator.Name firstAt)
        record |> Option.iter engine.Calls.Enqueue
        let narration = String.Concat(List.rev parts).Trim()
        span.Tag("rpggen.narration", narration)
        firstAt |> Option.iter (fun first -> span.Tag("rpggen.first_text_seconds", first))
        return narration, record
    }

/// A step's result with its extra values carried inside the Ok, for `let!` in taskResult.
let private withExtras (result, firstExtra, secondExtra) =
    result |> Result.map (fun value -> value, firstExtra, secondExtra)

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
              Requested = []
              Rejected = []
              Repaired = false
              FirstOps = None
              FirstRejected = None
              Events = events
              Beat = ""
              Summary = $"""The story began at {spec.StartName} with {String.Join(" and ", spec.Party |> List.map _.Name)}."""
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

/// Sequential, in list order (one model, parallel 1): the call order is part of the cassette.
let private inOrder (step: 'a -> Threading.Tasks.Task<'b>) (items: 'a list) =
    TaskSeq.ofList items |> TaskSeq.mapAsync step |> TaskSeq.toListAsync

/// A side question read from odds (Llm.firstWordOdds), recorded with the engine's calls.
let private askOdds (engine: Engine) agent rule question answers (ct: CancellationToken) =
    task {
        // A direct HTTP call (not through the chat client), so its span is ours: the question and the odds.
        use span = Telemetry.span agent
        span.Tag("rpggen.question", question)
        let! answerOdds, oddsCall = Llm.firstWordOdds engine.Http engine.Settings agent rule question answers ct
        engine.Calls.Enqueue oddsCall

        match answerOdds with
        | Some found -> span.Tag("rpggen.odds", found |> Map.toList |> List.map (fun (answer, odds) -> $"{answer} {odds:F2}") |> String.concat ", ")
        | None -> span.Fail "no odds"

        return answerOdds, oddsCall
    }

let interpret (engine: Engine) (world: World) (slice: string) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema = Schema.forType<Interpretation> (Schema.Ids.ofWorld world)
        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema (Prompts.interpretUser slice input) ct
        engine.Calls.Enqueue call

        // Only party members act on the player's word (foes act in Phase 5 combat rounds).
        let partyOnly (action: PlannedAction) =
            if not (world.Party |> List.contains action.Actor) then
                { action with Kind = Impossible "only the party acts on the player's word" }
            else
                action

        match
            result
            |> Result.map (fun interpretation ->
                interpretation.Actions
                |> Mechanics.dropUnasked world input
                |> List.map (partyOnly >> Mechanics.settleTrivial))
        with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok actions ->
            span.Tag("rpggen.actions.interpreted", Json.serialize actions)
            // The object check (Core/Objects.fs): the player gave the actor something nobody has. The words are
            // copied by their own call; inside the Interpreter the extra field shifted roll choices (DECISIONS 8 Dec).
            let open' = actions |> List.filter (fun action -> not action.Kind.IsImpossible)

            let! copied, objectsCall =
                if open'.IsEmpty || not (Objects.mayCue input) then
                    Threading.Tasks.Task.FromResult(Map.empty, None)
                else
                    task {
                        use copySpan = Telemetry.span "objects"
                        let schema = Schema.forType<CopiedObjects> (Schema.Ids.ofWorld world)

                        let! copyResult, _, copyCall =
                            Llm.runJson<CopiedObjects> engine.ObjectCopier "CopiedObjects" schema (Prompts.objectsUser world input open') ct

                        engine.Calls.Enqueue copyCall

                        // A failed copy never refuses anything.
                        let words =
                            match copyResult with
                            | Ok reply -> reply.Objects |> List.rev |> List.map (fun copy -> copy.Actor, copy.Words) |> Map.ofList
                            | Error _ -> Map.empty

                        copySpan.Tag("rpggen.objects", words |> Map.toList |> List.map (fun (actor, said) -> $"{Id.character actor}: {said}") |> String.concat "; ")
                        return words, Some copyCall
                    }

            let odds agent rule question answers = askOdds engine agent rule question answers ct

            // The owner question (8 Dec): when another character is named before the his/her/their/its in front of
            // the copied object, ask whose it is; someone else's thing ("borrow his oilskin coat") is not checked.
            // Every other copy is checked as before. Any failure keeps the check.
            let! owners =
                copied
                |> Map.toList
                |> List.filter (fun (actor, words) -> Objects.otherOwnerNamed world actor input words)
                |> inOrder (fun (actor, words) ->
                    task {
                        let! answers =
                            Prompts.ownerOrders
                            |> inOrder (fun order ->
                                odds
                                    "ownercheck"
                                    Prompts.ownerRule
                                    (Prompts.ownerQuestion world.Characters[actor].Name (Objects.bare words) input order)
                                    [ "OWN"; "OTHER" ])

                        return actor, answers
                    })

            let othersThings =
                owners
                |> List.filter (fun (_, answers) -> Objects.someoneElses (answers |> List.map fst))
                |> List.map fst
                |> Set.ofList

            let ownerCalls = owners |> List.collect (snd >> List.map snd)
            let copied = copied |> Map.filter (fun actor _ -> not (othersThings.Contains actor))

            let checkedActions =
                actions
                |> List.map (fun action ->
                    if action.Kind.IsImpossible then
                        action
                    else
                        match Objects.checkAction world world.Characters[action.Actor] input action (copied.TryFind action.Actor) with
                        | Some reason -> { action with Kind = Impossible reason }
                        | None -> action)

            // The roll check (Mechanics.settleByOdds): Easy checks that may need no roll at all. The question sees
            // the player's words for a single action, otherwise the action's intent (as in the spike).
            let! rolled =
                checkedActions
                |> inOrder (fun action ->
                    task {
                        if Mechanics.rollCheckCandidate action then
                            let text = if checkedActions.Length = 1 then input else action.Intent

                            let! answers =
                                [ true; false ]
                                |> inOrder (fun rollFirst ->
                                    odds "rollcheck" Prompts.rollRule (Prompts.rollQuestion text rollFirst) [ "ROLL"; "NO" ])

                            let pairs = answers |> List.map (fst >> Option.map (fun answerOdds -> answerOdds["ROLL"], answerOdds["NO"]))
                            return Mechanics.settleByOdds action pairs |> Option.defaultValue action, answers |> List.map snd
                        else
                            return action, []
                    })

            let settled = rolled |> List.map fst
            let rollCalls = rolled |> List.collect snd

            // The rest check (Mechanics.settleRest): when the words could mean a rest, a side question sets the
            // kind, or adds the one rest the Interpreter missed. Never removes a rest; any failure changes nothing.
            let! final, restCalls =
                if not (Mechanics.mayRest input) then
                    Threading.Tasks.Task.FromResult(settled, [])
                else
                    task {
                        let! answers =
                            Prompts.restOrders
                            |> inOrder (fun order ->
                                odds "restcheck" Prompts.restRule (Prompts.restQuestion input order) [ "LONG"; "SHORT"; "NO" ])

                        let actions, added = Mechanics.settleRest world (Mechanics.restVerdict (answers |> List.map fst)) settled

                        // Recorded in the page timings as "restadded" (a marker, like "resampled").
                        let marker: Llm.CallRecord =
                            { Agent = "restadded"
                              Seconds = 0.0
                              FirstTokenSeconds = None
                              InputTokens = None
                              OutputTokens = None
                              Resampled = false }

                        return actions, (answers |> List.map snd) @ (if added then [ marker ] else [])
                    }

            span.Tag("rpggen.actions", Json.serialize final)
            return Ok final, call, (Option.toList objectsCall @ ownerCalls @ rollCalls @ restCalls)
    }

let private resolve (engine: Engine) (world: World) (prompt: string) ct =
    task {
        let schema = Schema.forType<Resolution> (Schema.Ids.ofWorld world)
        let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
        engine.Calls.Enqueue call
        return result, raw, call
    }

/// The hostile check (Core/Hostility.fs): on a calm page, each character the Resolver creates Hostile is asked
/// about from the beat; a confident NOT makes them Indifferent. Any failure keeps them Hostile.
let private settleHostile (engine: Engine) (actions: PlannedAction list) (resolution: Resolution) ct =
    task {
        if not (Hostility.calm actions) then
            return resolution, []
        else
            let! settled =
                resolution.Ops
                |> inOrder (fun op ->
                    task {
                        match Hostility.createdHostile op with
                        | None -> return op, []
                        | Some created ->
                            let! answers =
                                Prompts.hostileOrders
                                |> inOrder (fun order ->
                                    askOdds
                                        engine
                                        "hostilecheck"
                                        Prompts.hostileRule
                                        (Prompts.hostileQuestion created.Name created.Concept resolution.Beat order)
                                        [ "ENEMY"; "NOT" ]
                                        ct)

                            let calls = answers |> List.map snd
                            return (if Hostility.notEnemy (answers |> List.map fst) then Hostility.calmDown op else op), calls
                    })

            return { resolution with Ops = settled |> List.map fst }, settled |> List.collect snd
    }

/// The quest check (Core/Completion.fs): before each CompleteQuest, ask whether the goal is met from the goal, the
/// player's words and the beat; a confident NO keeps the quest open (the outcome becomes a progress note). Any failure,
/// or a quest the world does not hold, lets the completion stand (Decide judges it as before).
let private settleQuests (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match Completion.completes op |> Option.bind (fun (quest, _) -> World.tryQuest quest world) with
                    | None -> return op, []
                    | Some quest ->
                        let! answers =
                            Prompts.questOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "questcheck"
                                    Prompts.questRule
                                    (Prompts.questQuestion quest.Goal input resolution.Beat order)
                                    [ "YES"; "NO" ]
                                    ct)

                        let calls = answers |> List.map snd
                        return (if Completion.notMet (answers |> List.map fst) then Completion.keepOpen op else op), calls
                })

        return { resolution with Ops = settled |> List.map fst }, settled |> List.collect snd
    }

/// The side questions on a Resolver answer, in order: the hostile check, then the quest check.
let private settle (engine: Engine) (world: World) (actions: PlannedAction list) (input: string) (resolution: Resolution) ct =
    task {
        let! afterHostile, hostileCalls = settleHostile engine actions resolution ct
        let! afterQuests, questCalls = settleQuests engine world input afterHostile ct
        return afterQuests, hostileCalls @ questCalls
    }

type Resolved =
    { Resolution: Resolution
      World: World // after mechanics and the accepted ops
      Events: Event list // from the accepted ops only (mechanics events are in the Mechanics.Outcome)
      Rejected: Rejection list
      Repaired: bool
      FirstOps: Op list
      FirstRejected: Rejection list
      ResolveCall: Llm.CallRecord
      RepairSeconds: float
      /// The side questions' calls (hostile check, quest check), first answer and repair.
      SettleCalls: Llm.CallRecord list }

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops.
/// Public so the Resolver's labelled set can call it on frozen worlds with forced dice.
let resolveStep (engine: Engine) (world0: World) (mechanics: Mechanics.Outcome) (summaries: string list) (input: string)
                (actions: PlannedAction list) (rng: Rng) (emit: TurnEvent -> unit) ct =
    taskResult {
        emit (Stage "resolving")
        use span = Telemetry.span "resolve"
        let slice1 = Prompts.stateSlice mechanics.World summaries
        let rollText = Prompts.rolls mechanics.World mechanics.Rolls
        let mechanicsFacts = Prompts.facts world0 mechanics.World mechanics.Events
        let prompt = Prompts.resolveUser slice1 input actions rollText mechanicsFacts + Prompts.questNote mechanics.World
        let context: Decide.Ctx = { Rng = rng; AttackedThisPage = mechanics.Attacked }
        let! unsettled, _, resolveCall = resolve engine mechanics.World prompt ct |> Task.map withExtras
        let! raw1, settleCalls1 = settle engine mechanics.World actions input unsettled ct
        // The rest already advanced the clock: drop the Resolver's AdvanceTime (Mechanics.restTime). Dropped ops
        // are logged as rejected but do not call for a repair.
        let ops1, restDropped = Mechanics.restTime mechanics.Rested raw1.Ops
        let first = { raw1 with Ops = ops1 }
        let world1, events1, rejected1 = Decide.applyOps context mechanics.World first.Ops
        span.Tag("rpggen.beat", first.Beat)
        span.Tag("rpggen.ops", Json.serialize first.Ops)
        span.Tag("rpggen.rejected", Json.serialize (rejected1 @ restDropped))

        let keepFirst repairSeconds =
            { Resolution = first
              World = world1
              Events = events1
              Rejected = rejected1 @ restDropped
              Repaired = repairSeconds > 0.0
              FirstOps = raw1.Ops
              FirstRejected = rejected1 @ restDropped
              ResolveCall = resolveCall
              RepairSeconds = repairSeconds
              SettleCalls = settleCalls1 }

        if rejected1.IsEmpty then
            return keepFirst 0.0
        else
            emit (Stage "repairing")
            use repairSpan = Telemetry.span "repair"
            let! unsettledRepair, _, repairCall = resolve engine mechanics.World (Prompts.repairUser prompt rejected1) ct

            let! second, settleCalls2 =
                match unsettledRepair with
                | Ok repair ->
                    settle engine mechanics.World actions input repair ct
                    |> Task.map (fun (settled, calls) -> Ok settled, calls)
                | Error error -> Threading.Tasks.Task.FromResult(Error error, [])
            let repairSeconds = max repairCall.Seconds 0.001

            // Keep the repair if the rules accepted at least as many of its ops (an empty repair must not replace a
            // mostly valid answer); on a tie in accepted ops, fewer rejections wins. A repair that fails keeps the first.
            let better (repair: Resolution) =
                let repair = { repair with Ops = fst (Mechanics.restTime mechanics.Rested repair.Ops) }
                let world2, events2, rejected2 = Decide.applyOps context mechanics.World repair.Ops
                let accepted1 = first.Ops.Length - rejected1.Length
                let accepted2 = repair.Ops.Length - rejected2.Length

                if accepted2 > accepted1 || (accepted2 = accepted1 && rejected2.Length <= rejected1.Length) then
                    { keepFirst repairSeconds with
                        Resolution = repair
                        World = world2
                        Events = events2
                        Rejected = rejected2 @ restDropped }
                else
                    keepFirst repairSeconds

            let kept =
                { (second |> Result.map better |> Result.defaultValue (keepFirst repairSeconds)) with
                    SettleCalls = settleCalls1 @ settleCalls2 }
            repairSpan.Tag("rpggen.repair.kept", obj.ReferenceEquals(kept.Resolution, first) |> not)
            repairSpan.Tag("rpggen.rejected", Json.serialize kept.Rejected)
            return kept
    }

/// Take a turn on a story. Returns the finished page (not yet stored).
let turn (engine: Engine) (header: StoryHeader) (pages: Page list) (input: string) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    taskResult {
        let total = Stopwatch.StartNew()
        let number = pages.Length
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", number)
        span.Tag("rpggen.input", input)
        let rng = Rng.forPage header.Seed number
        let world0 = Evolve.ofPages pages
        let summaries = pages |> List.map _.Summary
        let slice0 = Prompts.stateSlice world0 summaries

        // 1. Interpret
        emit (Stage "interpreting")
        let! actions, interpretCall, extraCalls =
            interpret engine world0 slice0 input ct |> Task.map withExtras
        emit (Interpreted actions)

        // 2. Mechanics
        emit (Stage "rolling")
        let mechanics, rollText =
            use mechanicsSpan = Telemetry.span "mechanics"
            let mechanics = Mechanics.run rng world0 actions
            let rollText = Prompts.rolls mechanics.World mechanics.Rolls
            mechanicsSpan.Tag("rpggen.rolls", rollText)
            mechanicsSpan.Tag("rpggen.events", Json.serialize mechanics.Events)
            mechanics, rollText
        emit (Rolled rollText)

        // 3. Resolve, with one repair pass
        let! resolved = resolveStep engine world0 mechanics summaries input actions rng emit ct
        let resolution, world2, events2, rejected, repaired =
            resolved.Resolution, resolved.World, resolved.Events, resolved.Rejected, resolved.Repaired
        let resolveCall, repairSeconds = resolved.ResolveCall, resolved.RepairSeconds
        let first, rejected1 = resolved.FirstOps, resolved.FirstRejected
        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length))

        // 4. Narrate
        emit (Stage "narrating")
        let allEvents = mechanics.Events @ events2
        let facts = Prompts.facts world0 world2 allEvents
        let slice2 = Prompts.stateSlice world2 summaries
        let worn = if engine.WornNote then Prompts.wornPhrases (pages |> List.map _.Narration) else []
        let! narration, narrateCall = narrate engine (Prompts.narrateUser slice2 input resolution.Beat facts worn) emit ct

        let byAgent name = extraCalls |> List.filter (fun call -> call.Agent = name)
        let secondsOf name = byAgent name |> List.sumBy _.Seconds

        let page =
            { Number = number
              Input = input
              Actions = actions
              Rolls = mechanics.Rolls
              Requested = resolution.Ops
              Rejected = rejected
              Repaired = repaired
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
              Timings =
                Map
                    [ "interpret", interpretCall.Seconds
                      "objects", secondsOf "objects"
                      "ownercheck", secondsOf "ownercheck"
                      "rollcheck", secondsOf "rollcheck"
                      "restcheck", secondsOf "restcheck"
                      "restadded", float (byAgent "restadded").Length
                      "resolve", resolveCall.Seconds
                      "hostilecheck", resolved.SettleCalls |> List.filter (fun call -> call.Agent = "hostilecheck") |> List.sumBy _.Seconds
                      "questcheck", resolved.SettleCalls |> List.filter (fun call -> call.Agent = "questcheck") |> List.sumBy _.Seconds
                      "repair", repairSeconds
                      "narrate", narrateCall |> Option.map _.Seconds |> Option.defaultValue 0.0
                      "narrate_first", narrateCall |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                      "resampled", interpretCall :: resolveCall :: extraCalls |> List.filter _.Resampled |> List.length |> float
                      "total", seconds total ] }

        emit (PageReady page)
        return page
    }
