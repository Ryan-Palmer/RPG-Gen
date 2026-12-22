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

/// A YES must be clear in both orders of `words`, so the second order is asked only when the first is a clear YES.
let private askYes (engine: Engine) (words: string list) (question: string list -> string) ct =
    task {
        let! opened = askEach engine [ words ] words question ct

        if not (CompanionCheck.isYes words opened.Odds) then
            return opened
        else
            let! confirmed = askEach engine [ List.rev words ] words question ct

            return
                { Odds = opened.Odds @ confirmed.Odds
                  Calls = opened.Calls @ confirmed.Calls }
    }

/// `party`: the party beside them when the page starts (CompanionCheck.partyBeside), in all three questions.
let askJoined (engine: Engine) (party: string list) (name: string) (beat: string) ct =
    askYes engine CompanionCheck.joinWords (CompanionPrompts.joined party name beat) ct

let askParted (engine: Engine) (party: string list) (name: string) (beat: string) ct =
    askYes engine CompanionCheck.yesNo (CompanionPrompts.parted party name beat) ct

let askTerms (engine: Engine) (party: string list) (name: string) (beat: string) ct =
    askEach
        engine
        [ CompanionCheck.terms; List.rev CompanionCheck.terms ]
        CompanionCheck.terms
        (CompanionPrompts.terms party name beat)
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
let private joining (engine: Engine) (before: World) (after: World) (beat: string) ct (person: Character) =
    task {
        let! answer = askJoined engine (CompanionCheck.partyBeside before person.Id) person.Name beat ct

        if not (CompanionCheck.isYes CompanionCheck.joinWords answer.Odds) then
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

let private parting (engine: Engine) (before: World) (held: Op list) (beat: string) ct (person: Character) =
    task {
        let party = CompanionCheck.partyBeside before person.Id
        let! answer = askParted engine party person.Name beat ct

        if not (CompanionCheck.isYes CompanionCheck.yesNo answer.Odds) then
            return [], answer.Calls
        else
            let! terms = askTerms engine party person.Name beat ct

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
                  Errors = [ CompanionCheck.undone ] })

        { requested with
            Rejected = resolved.Rejected @ undone @ outcome.Rejected }

/// The page's joinings and partings, on a page that is not a round page. `before`: the world the Resolver answered.
let settleCompanions (engine: Engine) (before: World) (input: string) (rng: Rng) (resolved: Resolved) ct =
    task {
        let beat = resolved.Resolution.Beat

        let held = resolved.CompanionHeld

        let asked = CompanionCheck.asked before resolved.World resolved.Resolution.Ops held $"{input}\n{beat}"

        let! partings = asked.Parting |> inOrder (parting engine before held beat ct)
        let! joinings = asked.Joining |> inOrder (joining engine before resolved.World beat ct)
        let answers = partings @ joinings
        let settled = answers |> List.collect fst |> List.fold (applied rng) resolved
        let unsettled = CompanionCheck.unsettled settled.World settled.Rejected held

        return
            { settled with
                Resolution =
                    { settled.Resolution with
                        Ops = settled.Resolution.Ops @ List.map _.Op unsettled }
                Rejected = settled.Rejected @ unsettled
                SettleCalls =
                    settled.SettleCalls
                    @ List.collect snd answers
                    @ markers "companionasked" answers.Length
                    @ markers "companionstayed" unsettled.Length }
    }
