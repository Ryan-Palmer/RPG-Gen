/// Joining and parting (#224, docs/design/companions.md section 6): after a page's answer is kept, each person the
/// page names who may join, and each companion it names who may leave, is asked about from the beat. Code writes the ops and
/// Core judges them. Any failure, missing odds or a split changes nothing.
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

let askJoined (engine: Engine) (name: string) (beat: string) ct =
    askEach engine QuestionPrompts.yesNoOrders CompanionCheck.yesNo (CompanionPrompts.joined name beat) ct

let askParted (engine: Engine) (name: string) (beat: string) ct =
    askEach engine QuestionPrompts.yesNoOrders CompanionCheck.yesNo (CompanionPrompts.parted name beat) ct

let askTerms (engine: Engine) (name: string) (beat: string) ct =
    askEach
        engine
        [ CompanionCheck.terms; List.rev CompanionCheck.terms ]
        CompanionCheck.terms
        (CompanionPrompts.terms name beat)
        ct

/// The class for someone who has none yet; None when the call fails.
let private calling (engine: Engine) (person: Character) (beat: string) ct =
    task {
        try
            let! result, _, call =
                Llm.runJson<CompanionCheck.Choice>
                    engine.Resolver
                    "companionclass"
                    Schema.companionClass
                    (CompanionPrompts.callingUser person beat)
                    ct

            return
                result |> Result.toOption |> Option.map (_.Class >> CompanionCheck.classKey),
                [ { call with Agent = "companioncheck" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

let private joining (engine: Engine) (after: World) (beat: string) ct (person: Character) =
    task {
        let! answer = askJoined engine person.Name beat ct

        if not (CompanionCheck.isYes answer.Odds) then
            return [], answer.Calls
        else
            let! classKey, calls =
                match person.Class with
                | Some known -> Tasks.Task.FromResult(Some known, [])
                | None -> calling engine person beat ct

            return
                classKey
                |> Option.map (fun key -> CompanionCheck.joinOps after key person)
                |> Option.defaultValue [],
                answer.Calls @ calls
    }

let private parting (engine: Engine) (before: World) (after: World) (beat: string) ct (person: Character) =
    task {
        let! answer = askParted engine person.Name beat ct

        if not (CompanionCheck.isYes answer.Odds) then
            return [], answer.Calls
        else
            let! terms = askTerms engine person.Name beat ct

            return
                CompanionCheck.leaveOps before after (CompanionCheck.partingAttitude terms.Odds) person,
                answer.Calls @ terms.Calls
    }

/// The answer with the ops Core accepted, last, as the Resolver's own accepted ops are.
let private applied (rng: Rng) (resolved: Resolved) (ops: Op list) =
    let context: Decide.Context =
        { Rng = rng
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked
          Denials = None }

    let outcome = Decide.applyInOrder context resolved.World ops

    { resolved with
        World = outcome.World
        Events = resolved.Events @ outcome.Events
        Resolution =
            { resolved.Resolution with
                Ops = resolved.Resolution.Ops @ List.map fst outcome.Accepted } }

/// The page's joinings and partings, on a page that is not a round page. `before`: the world the Resolver answered.
let settleCompanions (engine: Engine) (before: World) (input: string) (rng: Rng) (resolved: Resolved) ct =
    task {
        let beat = resolved.Resolution.Beat

        let asked = CompanionCheck.asked before resolved.World resolved.Resolution.Ops $"{input}\n{beat}"

        if asked.Joining.IsEmpty && asked.Parting.IsEmpty then
            return resolved
        else
            let! partings = asked.Parting |> inOrder (parting engine before resolved.World beat ct)
            let! joinings = asked.Joining |> inOrder (joining engine resolved.World beat ct)
            let answers = partings @ joinings
            let settled = applied rng resolved (List.collect fst answers)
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
