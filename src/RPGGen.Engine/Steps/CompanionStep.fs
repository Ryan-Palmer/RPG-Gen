/// Parting (#224, docs/design/companions.md section 6): after a page's answer is kept, each companion who may leave and
/// whom the page names (or the answer moved or turned) is asked about from the beat. Code writes the ops and Core judges
/// them; a refusal is on the page like any other. Any failure, missing odds or a split changes nothing. Also what an ask to
/// join needs of the model (JoinStep): how willing they are, and the class they take up.
module RPGGen.Engine.CompanionStep

open System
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

/// Do the player's words send this companion away (#604)?
let askSent (engine: Engine) (world: World) (input: string) (person: Character) ct =
    askClosed
        engine
        "sendcheck"
        CompanionPrompts.foodRule
        CompanionCheck.yesNo
        CompanionCheck.isYes
        (CompanionPrompts.sent (CompanionCheck.partyBeside world person.Id) (CompanionCheck.calledFully person) input)
        QuestionPrompts.yesNoOrders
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

/// The second order is asked only when the first is clearly `word`.
let private askClear
    (ask: string list -> Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    words
    clear
    =
    task {
        let! first, call = ask words

        if not (clear [ first ]) then
            return { Odds = [ first ]; Calls = [ call ] }
        else
            let! second, again = ask (List.rev words)

            return
                { Odds = [ first; second ]
                  Calls = [ call; again ] }
    }

/// Is someone made without a stat block of their own an animal (#319)? The note may hold the DM's secrets.
let askNature (engine: Engine) (person: Character) ct =
    askClear
        (fun order ->
            askSecretOdds
                engine
                "joincheck"
                CompanionPrompts.natureRule
                (CompanionPrompts.nature person order)
                CompanionCheck.natures
                ct)
        CompanionCheck.natures
        CompanionCheck.isAnimal

/// Do the player's words offer the animal food (#319)?
let askFood (engine: Engine) (name: string) (input: string) ct =
    askClear
        (fun order ->
            askOdds
                engine
                "joincheck"
                CompanionPrompts.foodRule
                (CompanionPrompts.food name input order)
                CompanionCheck.yesNo
                ct)
        CompanionCheck.yesNo
        CompanionCheck.isYes

/// One small JSON choice about someone who joins; None when the call fails.
let private pick<'Choice> (engine: Engine) (schemaName: string) schema (request: string) ct =
    task {
        try
            let! result, _, call = Llm.runJson<'Choice> engine.Resolver schemaName schema request ct
            return Result.toOption result, [ { call with Agent = "joinclass" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

/// The class for someone who has none yet (`request`: CompanionPrompts.callingUser); None when the call fails.
let calling (engine: Engine) (request: string) ct =
    task {
        let! choice, calls = pick<CompanionCheck.Choice> engine "companionclass" Schema.companionClass request ct
        return choice |> Option.map (_.Class >> CompanionCheck.classKey), calls
    }

/// The stat block for a stray (#319); None when the call fails.
let likeness (engine: Engine) (animal: Character) ct =
    task {
        let request = CompanionPrompts.likenessUser animal

        let! choice, calls =
            pick<CompanionCheck.Likeness> engine "companionanimal" Schema.companionAnimal request ct

        return choice |> Option.map (_.Animal >> CompanionCheck.blockKey), calls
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

/// The answer with one more op, last, carried out or refused with the reasons.
let private applied (rng: Rng) (resolved: Resolved) (op: Op) =
    let outcome = Decide.applyInOrder (Decide.unchecked rng) resolved.World [ op ]

    { resolved with
        World = outcome.World
        Events = resolved.Events @ outcome.Events
        Rejected = resolved.Rejected @ outcome.Rejected
        Resolution =
            { resolved.Resolution with
                Ops = resolved.Resolution.Ops @ [ op ] } }

/// The companions whom the player's words send away (#604). `before`: the world before the page, so that nobody who joins on
/// it is asked about. Anything unsure is left to the page's beat.
let sentAway (engine: Engine) (before: World) (input: string) ct =
    task {
        let! answers =
            CompanionCheck.maySend before input
            |> inOrder (fun person ->
                task {
                    let! answer = askSent engine before input person ct
                    return person.Id, answer
                })

        let sent = answers |> List.filter (snd >> _.Odds >> CompanionCheck.isYes) |> List.map fst

        return
            sent,
            (answers |> List.collect (snd >> _.Calls))
            @ markers "sendasked" answers.Length
            @ markers "sentaway" sent.Length
    }

/// The page's partings, on a page that is not a round page. `before`: the world the Resolver answered. `joined`: who
/// joined on this page, and is not asked about. `leaving`: whom the player's words send away (`sentAway`): friends still, and
/// they part last, so that the rest of the answer finds them in the party. `stood`: where the party was before the page. When
/// it has walked on, those sent away are left there, unless the answer says where they go or the words take them along ("we walk Hilde home").
let settleCompanions
    (engine: Engine)
    (stood: LocationId)
    (before: World)
    (joined: CharacterId option)
    (leaving: CharacterId list)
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

        let resolved =
            leaving
            |> List.collect (fun who ->
                let person = before.Characters[who]

                match CompanionCheck.leaveOps held Friendly person with
                | [ parts ] when resolved.World.PartyLocation <> stood && not (Escorted.partsThere person input) ->
                    [ parts; MoveCharacter(who, Place(Id.location stood)) ]
                | ops -> ops)
            |> List.fold (applied rng) resolved

        let asked =
            CompanionCheck.asked resolved.World resolved.Resolution.Ops held $"{input}\n{beat}"
            |> List.filter (fun member' -> Some member'.Id <> joined && not (List.contains member'.Id leaving))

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
