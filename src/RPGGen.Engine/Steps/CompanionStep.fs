/// Parting (#224, docs/design/companions.md section 6): after a page's answer is kept, each companion who may leave and
/// whom the page names (or the answer moved or turned) is asked about from the beat. Code writes the ops and Core judges
/// them; a refusal is on the page like any other. Any failure, missing odds or a split changes nothing. Also what an ask to
/// join needs of the model (JoinStep): how willing they are, and the class they take up.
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

let private answered (answers: Threading.Tasks.Task<(Map<string, float> option * Llm.CallRecord) list>) =
    task {
        let! answers = answers

        return
            { Odds = List.map fst answers
              Calls = List.map snd answers }
    }

/// `party`: the party beside them when the page starts (CompanionCheck.partyBeside), in both questions.
let askParted (engine: Engine) (party: string list) (name: string) (beat: string) ct =
    askClosed
        engine
        "companioncheck"
        CompanionPrompts.rule
        CompanionCheck.yesNo
        CompanionCheck.isYes
        (CompanionPrompts.parted party name beat)
        QuestionPrompts.yesNoOrders
        ct
    |> answered

let askTerms (engine: Engine) (party: string list) (name: string) (beat: string) ct =
    askClosed
        engine
        "companioncheck"
        CompanionPrompts.rule
        CompanionCheck.terms
        (CompanionCheck.partingTerms >> Option.isSome)
        (CompanionPrompts.terms party name beat)
        [ CompanionCheck.terms; List.rev CompanionCheck.terms ]
        ct
    |> answered

/// How willing someone asked to join is; unclear in one order is the middle tier. Their aims and an arc person's role are
/// in the question: the DM's secrets.
let askWilling (engine: Engine) (known: AskedPrompts.Known) ct =
    Recruit.orders
    |> untilShort (Recruit.tier >> (<>) Recruit.Persuadable) (fun order ->
        askSecretOdds
            engine
            "joincheck"
            CompanionPrompts.willingRule
            (CompanionPrompts.willing known order)
            Recruit.words
            ct)
    |> answered

/// The class for someone who has none yet (`request`: CompanionPrompts.callingUser); None when the call fails.
let calling (engine: Engine) (request: string) ct =
    task {
        try
            let! result, _, call =
                Llm.runJson<CompanionCheck.Choice> engine.Resolver "companionclass" Schema.companionClass request ct

            return
                result |> Result.toOption |> Option.map (_.Class >> CompanionCheck.classKey),
                [ { call with Agent = "joinclass" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

/// What one companion's answers change: the ops, each applied on its own, and the calls.
let private parting (engine: Engine) (before: World) (held: Op list) (beat: string) ct (person: Character) =
    task {
        let party = CompanionCheck.partyBeside before person.Id
        let! answer = askParted engine party person.Name beat ct

        if not (CompanionCheck.isYes answer.Odds) then
            return [], answer.Calls
        else
            let! terms = askTerms engine party person.Name beat ct

            return
                CompanionCheck.leaveOps held (CompanionCheck.partingAttitude terms.Odds) person,
                answer.Calls @ terms.Calls
    }

/// The rules' context for the ops code writes.
let context (rng: Rng) : Decide.Context =
    { Rng = rng
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked
      Denials = None }

/// The answer with one more op, last, carried out or refused with the reasons.
let private applied (rng: Rng) (resolved: Resolved) (op: Op) =
    let outcome = Decide.applyInOrder (context rng) resolved.World [ op ]

    { resolved with
        World = outcome.World
        Events = resolved.Events @ outcome.Events
        Rejected = resolved.Rejected @ outcome.Rejected
        Resolution =
            { resolved.Resolution with
                Ops = resolved.Resolution.Ops @ [ op ] } }

/// The page's partings, on a page that is not a round page. `before`: the world the Resolver answered. `joined`: who
/// joined on this page, and is not asked about.
let settleCompanions
    (engine: Engine)
    (before: World)
    (joined: CharacterId option)
    (input: string)
    (rng: Rng)
    (resolved: Resolved)
    ct
    =
    task {
        let beat = resolved.Resolution.Beat

        // One who joined on this page goes where the party goes: the answer's own move of them says nothing.
        let held =
            Nets.droppedAs "companionheld" resolved.Dropped
            |> List.filter (function
                | MoveCharacter(who, _)
                | SetAttitude(who, _) -> Some who <> joined
                | _ -> true)

        let asked =
            CompanionCheck.asked resolved.World resolved.Resolution.Ops held $"{input}\n{beat}"
            |> List.filter (fun member' -> Some member'.Id <> joined)

        let! answers = asked |> inOrder (parting engine before held beat ct)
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
