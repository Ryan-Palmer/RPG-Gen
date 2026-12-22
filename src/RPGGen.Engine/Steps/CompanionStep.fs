/// Joining and parting (#224, docs/design/companions.md section 6): after a page's answer is kept, each person the
/// page names who may join, and each companion who may leave and whom it names (or the answer moved or turned), is asked
/// about from the beat. Code writes the ops and Core judges them; a refusal is on the page like any other. Any failure,
/// missing odds or a split changes nothing.
module RPGGen.Engine.CompanionStep

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.Resolve

/// One question's odds in each order, and the calls.
type Answer =
    { Odds: Map<string, float> option list
      Calls: Llm.CallRecord list }

let private askEach
    (engine: Engine)
    (orders: string list list)
    (words: string list)
    (question: string list -> string)
    ct
    =
    task {
        let! answers =
            orders
            |> inOrder (fun order -> askOdds engine "companioncheck" CompanionPrompts.rule (question order) words ct)

        return
            { Odds = List.map fst answers
              Calls = List.map snd answers }
    }

/// A YES must be clear in every order, so the second order is asked only when the first is a clear YES.
let private askYes (engine: Engine) (question: string list -> string) ct =
    task {
        let first, others = QuestionPrompts.yesNoOrders |> List.splitAt 1
        let! opened = askEach engine first CompanionCheck.yesNo question ct

        if not (CompanionCheck.isYes opened.Odds) then
            return opened
        else
            let! confirmed = askEach engine others CompanionCheck.yesNo question ct

            return
                { Odds = opened.Odds @ confirmed.Odds
                  Calls = opened.Calls @ confirmed.Calls }
    }

let askJoined (engine: Engine) (name: string) (beat: string) ct = askYes engine (CompanionPrompts.joined name beat) ct

let askParted (engine: Engine) (name: string) (beat: string) ct = askYes engine (CompanionPrompts.parted name beat) ct

let askTerms (engine: Engine) (name: string) (beat: string) ct =
    askEach
        engine
        [ CompanionCheck.terms; List.rev CompanionCheck.terms ]
        CompanionCheck.terms
        (CompanionPrompts.terms name beat)
        ct

/// The class for someone who has none yet (`request`: CompanionPrompts.callingUser); None when the call fails.
let calling (engine: Engine) (request: string) ct =
    task {
        try
            let! result, _, call =
                Llm.runJson<CompanionCheck.Choice> engine.Resolver "companionclass" Schema.companionClass request ct

            return
                result |> Result.toOption |> Option.map (_.Class >> CompanionCheck.classKey),
                [ { call with Agent = "companioncheck" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

/// What one person's answers change: ops in groups, each kept whole or not at all, and the calls.
let private joining (engine: Engine) (after: World) (beat: string) ct (person: Character) =
    task {
        let! answer = askJoined engine person.Name beat ct

        if not (CompanionCheck.isYes answer.Odds) then
            return [], answer.Calls
        else
            let! classKey, calls =
                match person.Class with
                | Some known -> Tasks.Task.FromResult(Some known, [])
                | None ->
                    calling
                        engine
                        (CompanionPrompts.callingUser person.Name person.Concept person.Visual person.Description beat)
                        ct

            return
                classKey
                // In together: nobody is moved by a joining that Core refuses.
                |> Option.map (fun key -> CompanionCheck.joinOps after key person)
                |> Option.toList,
                answer.Calls @ calls
    }

let private parting (engine: Engine) (held: Op list) (beat: string) ct (person: Character) =
    task {
        let! answer = askParted engine person.Name beat ct

        if not (CompanionCheck.isYes answer.Odds) then
            return [], answer.Calls
        else
            let! terms = askTerms engine person.Name beat ct

            return
                CompanionCheck.leaveOps held (CompanionCheck.partingAttitude terms.Odds) person
                |> List.map List.singleton,
                answer.Calls @ terms.Calls
    }

/// The answer with one group of ops, last. A refused op undoes its whole group, and the page records every op of it as
/// rejected, with the reasons.
let private applied (rng: Rng) (resolved: Resolved) (group: Op list) =
    let context: Decide.Context =
        { Rng = rng
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked
          Denials = None }

    let outcome = Decide.applyInOrder context resolved.World group

    let requested =
        { resolved with
            Resolution =
                { resolved.Resolution with
                    Ops = resolved.Resolution.Ops @ group } }

    if outcome.Rejected.IsEmpty then
        { requested with
            World = outcome.World
            Events = resolved.Events @ outcome.Events }
    else
        let undone =
            outcome.Accepted
            |> List.map (fun (op, _) ->
                { Op = op
                  Errors = [ "undone with the refused op beside it" ] })

        { requested with
            Rejected = resolved.Rejected @ undone @ outcome.Rejected }

/// The page's joinings and partings, on a page that is not a round page. `before`: the world the Resolver answered.
let settleCompanions (engine: Engine) (before: World) (input: string) (rng: Rng) (resolved: Resolved) ct =
    task {
        let beat = resolved.Resolution.Beat

        let held = resolved.CompanionHeld

        let asked = CompanionCheck.asked before resolved.World resolved.Resolution.Ops held $"{input}\n{beat}"

        if asked.Joining.IsEmpty && asked.Parting.IsEmpty then
            return resolved
        else
            let! partings = asked.Parting |> inOrder (parting engine held beat ct)
            let! joinings = asked.Joining |> inOrder (joining engine resolved.World beat ct)
            let answers = partings @ joinings
            let settled = answers |> List.collect fst |> List.fold (applied rng) resolved
            let had = resolved.Events.Length

            let count (isIt: Event -> bool) = settled.Events |> List.skip had |> List.filter isIt |> List.length

            return
                { settled with
                    SettleCalls =
                        settled.SettleCalls
                        @ List.collect snd answers
                        @ markers "companionasked" answers.Length
                        @ markers "companionjoined" (count _.IsCompanionJoined)
                        @ markers "companionparted" (count _.IsCompanionLeft) }
    }
