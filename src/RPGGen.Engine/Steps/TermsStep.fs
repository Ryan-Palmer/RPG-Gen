/// Questions about what the player's words do (#587, docs/design/rewards-rest-time.md): do they hand a quest's thing over, does anything
/// heal the hero, and does a foe stand in the way of a rest. The log says when to ask, and only a
/// clear answer changes anything.
module RPGGen.Engine.TermsStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The quest's own thing, which the answer hands over: a clear KEEP leaves it. The thing, if it is kept.
let private goods (engine: Engine) (pages: Page list) (world: World) (input: string) (answer: Resolution) ct =
    task {
        match QuestTerms.asked world answer.Ops with
        | None -> return answer, None, []
        | Some held ->
            let last = List.tryLast pages |> Option.map _.Narration |> Option.defaultValue ""

            let! _, isKept, calls =
                Settle.put
                    engine
                    "goodscheck"
                    QuestionPrompts.goodsRule
                    QuestTerms.answers
                    QuestTerms.isKept
                    (QuestionPrompts.goodsQuestion held last input)
                    QuestionPrompts.goodsOrders
                    "goodsasked"
                    "goodskept"
                    1
                    ct

            if isKept then
                let ops, line = QuestTerms.kept held answer.Ops
                return Settle.telling line { answer with Ops = ops }, Some held, calls
            else
                return answer, None, calls
    }

/// Coin that runs from the heroes to the one who owes them the reward (#555) is turned round.
let private turned (engine: Engine) (world: World) (answer: Resolution) ct =
    task {
        match QuestTerms.turned world answer.Ops with
        | None -> return answer, []
        | Some turned ->
            let! isTheirs, calls =
                if turned.IsPromised then
                    System.Threading.Tasks.Task.FromResult(true, markers "payturned" 1)
                else
                    task {
                        let! _, isTheirs, calls =
                            Settle.put
                                engine
                                "paycheck"
                                QuestionPrompts.payRule
                                [ "YES"; "NO" ]
                                QuestTerms.isTheirs
                                (QuestionPrompts.payQuestion turned)
                                QuestionPrompts.yesNoOrders
                                "payasked"
                                "payturned"
                                1
                                ct

                        return isTheirs, calls
                    }

            return
                (if isTheirs then
                     { answer with
                         Ops = QuestTerms.paid world turned answer.Ops }
                 else
                     answer),
                calls
    }

/// Each heal of a hero that nothing in the log explains; a clear NONE drops it.
let private heals (engine: Engine) (world: World) (events: Event list) (input: string) (answer: Resolution) ct =
    task {
        let! judged =
            answer.Ops
            |> inOrder (fun op ->
                task {
                    match FirstAid.asked world input answer.Ops op with
                    | None -> return Some op, None, []
                    | Some(hero, reason) ->
                        let! _, isNothing, calls =
                            Settle.put
                                engine
                                "healcheck"
                                QuestionPrompts.healRule
                                FirstAid.answers
                                FirstAid.isNothing
                                (QuestionPrompts.healQuestion hero.Name reason input)
                                QuestionPrompts.healOrders
                                "healasked"
                                "healdropped"
                                1
                                ct

                        return (if isNothing then None, Some hero, calls else Some op, None, calls)
                })

        let unhealed =
            judged
            |> List.choose (fun (_, hero, _) -> hero)
            |> List.filter (_.Id >> FirstAid.isHealed events >> not)
            |> List.map _.Name
            |> List.distinct

        let answer =
            { answer with
                Ops = judged |> List.choose (fun (op, _, _) -> op) }

        return
            (if unhealed.IsEmpty then
                 answer
             else
                 Settle.telling $"Nothing here heals {Names.joinAnd unhealed}: the wounds are as they were." answer),
            judged |> List.collect (fun (_, _, calls) -> calls)
    }

let settle
    (engine: Engine)
    (pages: Page list)
    (world: World)
    (isCalm: bool)
    (events: Event list)
    (input: string)
    (answer: Resolution)
    ct
    =
    task {
        let! answer, kept, goodsCalls = goods engine pages world input answer ct

        let! answer, turnedCalls = turned engine world answer ct

        let! answer, healCalls =
            if isCalm then
                heals engine world events input answer ct
            else
                System.Threading.Tasks.Task.FromResult(answer, [])

        let answer =
            if kept.IsSome then
                answer
            else
                { answer with
                    Ops = QuestTerms.ended world answer.Ops }

        return answer, kept, goodsCalls @ turnedCalls @ healCalls
    }

/// After the quest question: what was paid for a thing that the words keep. `written`: the answer that the question was asked of.
let unpaid (world: World) (won: bool) (kept: QuestTerms.Held option) (written: Op list) (answer: Resolution) =
    match kept with
    | None -> answer
    | Some held ->
        let ops, line = QuestTerms.unpaid world won held written answer.Ops
        let answer = { answer with Ops = ops }
        line |> Option.fold (fun answer line -> Settle.telling line answer) answer

/// Before the dice: the rest that a foe stands in the way of.
let actions (engine: Engine) (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) ct =
    task {
        match RestBeside.asked pages world actions with
        | None -> return actions, []
        | Some(foe, last) ->
            let! _, isBarred, calls =
                Settle.put
                    engine
                    "restfoecheck"
                    QuestionPrompts.restFoeRule
                    [ "YES"; "NO" ]
                    RestBeside.isBarred
                    (QuestionPrompts.restFoeQuestion foe last.Narration input)
                    QuestionPrompts.yesNoOrders
                    "restfoeasked"
                    "restrefused"
                    1
                    ct

            return (if isBarred then RestBeside.refuse foe actions else actions), calls
    }
