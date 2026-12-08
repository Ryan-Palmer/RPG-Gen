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
        // With thinking off Gemma sometimes opens with a lone "thought" (Holly); drop it.
        let clean started (delta: string) =
            if started then
                delta
            else
                let t = delta.TrimStart()
                if t = "" then "" elif t = "thought" || t.StartsWith "thought\n" then t.Substring(7).TrimStart() else t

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
        return String.Concat(List.rev parts).Trim(), record
    }

let private seconds (sw: Stopwatch) = Math.Round(sw.Elapsed.TotalSeconds, 2)

/// The opening page: setup events from the spec, then the storyteller sets the scene.
let opening (engine: Engine) (spec: Setup.OpeningSpec) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    taskResult {
        let total = Stopwatch.StartNew()
        let! events = Setup.opening spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        let w = Evolve.fold Evolve.empty events
        emit (Stage "narrating")
        let! narration, call = narrate engine (Prompts.openingUser (Prompts.stateSlice w [])) emit ct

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

let interpret (engine: Engine) (w: World) (slice: string) (input: string) ct =
    task {
        let schema = Schema.forType<Interpretation> (Schema.Ids.ofWorld w)
        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema (Prompts.interpretUser slice input) ct
        engine.Calls.Enqueue call

        // Only party members act on the player's word (foes act in Phase 5 combat rounds).
        let partyOnly (a: PlannedAction) =
            if not (w.Party |> List.contains a.Actor) then
                { a with Kind = Impossible "only the party acts on the player's word" }
            else
                a

        match
            result
            |> Result.map (fun i -> i.Actions |> Mechanics.dropUnasked w input |> List.map (partyOnly >> Mechanics.settleTrivial))
        with
        | Error e -> return Error e, call, []
        | Ok actions ->
            // The object check (Core/Objects.fs): the player gave the actor something nobody has. The words are
            // copied by their own call; inside the Interpreter the extra field shifted roll choices (DECISIONS 8 Dec).
            let open' = actions |> List.filter (fun a -> not a.Kind.IsImpossible)

            let! copied, objectsCall =
                if open'.IsEmpty || not (Objects.mayCue input) then
                    Threading.Tasks.Task.FromResult(Map.empty, None)
                else
                    task {
                        let schema = Schema.forType<CopiedObjects> (Schema.Ids.ofWorld w)

                        let! r, _, c =
                            Llm.runJson<CopiedObjects> engine.ObjectCopier "CopiedObjects" schema (Prompts.objectsUser w input open') ct

                        engine.Calls.Enqueue c

                        // A failed copy never refuses anything.
                        let words =
                            match r with
                            | Ok o -> o.Objects |> List.rev |> List.map (fun x -> x.Actor, x.Words) |> Map.ofList
                            | Error _ -> Map.empty

                        return words, Some c
                    }

            // A side question read from odds (Llm.firstWordOdds), recorded with the engine's calls.
            let odds agent rule question answers =
                task {
                    let! o, c = Llm.firstWordOdds engine.Http engine.Settings agent rule question answers ct
                    engine.Calls.Enqueue c
                    return o, c
                }

            // Sequential, in list order (one model, parallel 1): the call order is part of the cassette.
            let inOrder (f: 'a -> Threading.Tasks.Task<'b>) (xs: 'a list) =
                TaskSeq.ofList xs |> TaskSeq.mapAsync f |> TaskSeq.toListAsync

            // The owner question (8 Dec): when another character is named before the his/her/their/its in front of
            // the copied object, ask whose it is; someone else's thing ("borrow his oilskin coat") is not checked.
            // Every other copy is checked as before. Any failure keeps the check.
            let! owners =
                copied
                |> Map.toList
                |> List.filter (fun (actor, words) -> Objects.otherOwnerNamed w actor input words)
                |> inOrder (fun (actor, words) ->
                    task {
                        let! answers =
                            Prompts.ownerOrders
                            |> inOrder (fun order ->
                                odds
                                    "ownercheck"
                                    Prompts.ownerRule
                                    (Prompts.ownerQuestion w.Characters[actor].Name (Objects.bare words) input order)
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
                |> List.map (fun a ->
                    if a.Kind.IsImpossible then
                        a
                    else
                        match Objects.checkAction w w.Characters[a.Actor] input a (copied.TryFind a.Actor) with
                        | Some reason -> { a with Kind = Impossible reason }
                        | None -> a)

            // The roll check (Mechanics.settleByOdds): Easy checks that may need no roll at all. The question sees
            // the player's words for a single action, otherwise the action's intent (as in the spike).
            let! rolled =
                checkedActions
                |> inOrder (fun a ->
                    task {
                        if Mechanics.rollCheckCandidate a then
                            let text = if checkedActions.Length = 1 then input else a.Intent

                            let! answers =
                                [ true; false ]
                                |> inOrder (fun rollFirst ->
                                    odds "rollcheck" Prompts.rollRule (Prompts.rollQuestion text rollFirst) [ "ROLL"; "NO" ])

                            let pairs = answers |> List.map (fst >> Option.map (fun m -> m["ROLL"], m["NO"]))
                            return Mechanics.settleByOdds a pairs |> Option.defaultValue a, answers |> List.map snd
                        else
                            return a, []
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

                        let actions, added = Mechanics.settleRest w (Mechanics.restVerdict (answers |> List.map fst)) settled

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

            return Ok final, call, (Option.toList objectsCall @ ownerCalls @ rollCalls @ restCalls)
    }

let private resolve (engine: Engine) (w: World) (prompt: string) ct =
    task {
        let schema = Schema.forType<Resolution> (Schema.Ids.ofWorld w)
        let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
        engine.Calls.Enqueue call
        return result, raw, call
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
      RepairSeconds: float }

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops.
/// Public so the Resolver's labelled set can call it on frozen worlds with forced dice.
let resolveStep (engine: Engine) (w0: World) (mech: Mechanics.Outcome) (summaries: string list) (input: string)
                (actions: PlannedAction list) (rng: Rng) (emit: TurnEvent -> unit) ct =
    taskResult {
        emit (Stage "resolving")
        let slice1 = Prompts.stateSlice mech.World summaries
        let rollText = Prompts.rolls mech.World mech.Rolls
        let mechFacts = Prompts.facts w0 mech.World mech.Events
        let prompt = Prompts.resolveUser slice1 input actions rollText mechFacts
        let ctx: Decide.Ctx = { Rng = rng; AttackedThisPage = mech.Attacked }
        let! raw1, _, resolveCall = resolve engine mech.World prompt ct |> Task.map (fun (r, raw, c) -> r |> Result.map (fun x -> x, raw, c))
        // The rest already advanced the clock: drop the Resolver's AdvanceTime (Mechanics.restTime). Dropped ops
        // are logged as rejected but do not call for a repair.
        let ops1, restDropped = Mechanics.restTime mech.Rested raw1.Ops
        let first = { raw1 with Ops = ops1 }
        let w1, events1, rejected1 = Decide.applyOps ctx mech.World first.Ops

        let keepFirst repairSeconds =
            { Resolution = first
              World = w1
              Events = events1
              Rejected = rejected1 @ restDropped
              Repaired = repairSeconds > 0.0
              FirstOps = raw1.Ops
              FirstRejected = rejected1 @ restDropped
              ResolveCall = resolveCall
              RepairSeconds = repairSeconds }

        if rejected1.IsEmpty then
            return keepFirst 0.0
        else
            emit (Stage "repairing")
            let! second, _, repairCall = resolve engine mech.World (Prompts.repairUser prompt rejected1) ct
            let repairSeconds = max repairCall.Seconds 0.001

            match second with
            | Ok r ->
                let ops2, _ = Mechanics.restTime mech.Rested r.Ops
                let r = { r with Ops = ops2 }
                let w2, events2, rej2 = Decide.applyOps ctx mech.World r.Ops
                // Keep the repair if the rules accepted at least as many of its ops (an empty repair must
                // not replace a mostly valid answer); on a tie in accepted ops, fewer rejections wins.
                let accepted1 = first.Ops.Length - rejected1.Length
                let accepted2 = r.Ops.Length - rej2.Length

                if accepted2 > accepted1 || (accepted2 = accepted1 && rej2.Length <= rejected1.Length) then
                    return
                        { keepFirst repairSeconds with
                            Resolution = r
                            World = w2
                            Events = events2
                            Rejected = rej2 @ restDropped }
                else
                    return keepFirst repairSeconds
            | Error _ -> return keepFirst repairSeconds
    }

/// Take a turn on a story. Returns the finished page (not yet stored).
let turn (engine: Engine) (header: StoryHeader) (pages: Page list) (input: string) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    taskResult {
        let total = Stopwatch.StartNew()
        let number = pages.Length
        let rng = Rng.forPage header.Seed number
        let w0 = Evolve.ofPages pages
        let summaries = pages |> List.map _.Summary
        let slice0 = Prompts.stateSlice w0 summaries

        // 1. Interpret
        emit (Stage "interpreting")
        let! actions, interpretCall, extraCalls =
            interpret engine w0 slice0 input ct |> Task.map (fun (r, c, o) -> r |> Result.map (fun a -> a, c, o))
        emit (Interpreted actions)

        // 2. Mechanics
        emit (Stage "rolling")
        let mech = Mechanics.run rng w0 actions
        let rollText = Prompts.rolls mech.World mech.Rolls
        emit (Rolled rollText)

        // 3. Resolve, with one repair pass
        let! r = resolveStep engine w0 mech summaries input actions rng emit ct
        let resolution, w2, events2, rejected, repaired = r.Resolution, r.World, r.Events, r.Rejected, r.Repaired
        let resolveCall, repairSeconds = r.ResolveCall, r.RepairSeconds
        let first, rejected1 = r.FirstOps, r.FirstRejected
        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length))

        // 4. Narrate
        emit (Stage "narrating")
        let allEvents = mech.Events @ events2
        let facts = Prompts.facts w0 w2 allEvents
        let slice2 = Prompts.stateSlice w2 summaries
        let worn = if engine.WornNote then Prompts.wornPhrases (pages |> List.map _.Narration) else []
        let! narration, narrateCall = narrate engine (Prompts.narrateUser slice2 input resolution.Beat facts worn) emit ct

        let page =
            { Number = number
              Input = input
              Actions = actions
              Rolls = mech.Rolls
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
                      "objects", extraCalls |> List.filter (fun c -> c.Agent = "objects") |> List.sumBy _.Seconds
                      "ownercheck", extraCalls |> List.filter (fun c -> c.Agent = "ownercheck") |> List.sumBy _.Seconds
                      "rollcheck", extraCalls |> List.filter (fun c -> c.Agent = "rollcheck") |> List.sumBy _.Seconds
                      "restcheck", extraCalls |> List.filter (fun c -> c.Agent = "restcheck") |> List.sumBy _.Seconds
                      "restadded", extraCalls |> List.filter (fun c -> c.Agent = "restadded") |> List.length |> float
                      "resolve", resolveCall.Seconds
                      "repair", repairSeconds
                      "narrate", narrateCall |> Option.map _.Seconds |> Option.defaultValue 0.0
                      "narrate_first", narrateCall |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                      "resampled", float (List.length (List.filter (fun (c: Llm.CallRecord) -> c.Resampled) [ yield interpretCall; yield! extraCalls; yield resolveCall ]))
                      "total", seconds total ] }

        emit (PageReady page)
        return page
    }
