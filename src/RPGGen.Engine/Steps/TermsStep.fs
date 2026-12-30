/// Questions about what the player's words do (#587, docs/design/rewards-rest-time.md): do they hand a quest's thing over, does anything
/// heal the hero, is a roll only the handing in, and does a foe stand in the way of a rest. The log says when to ask, and only a
/// clear answer changes anything.
module RPGGen.Engine.TermsStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The quest's own thing, which the answer hands over: a clear KEEP leaves it, the quest and the reward.
let private goods
    (engine: Engine)
    (pages: Page list)
    (world: World)
    (won: bool)
    (input: string)
    (answer: Resolution)
    ct
    =
    task {
        match QuestTerms.asked world answer.Ops with
        | None -> return answer, []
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
                let ops, line = QuestTerms.kept world won held answer.Ops
                return Settle.telling line { answer with Ops = ops }, calls
            else
                return answer, calls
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
    (won: bool)
    (input: string)
    (answer: Resolution)
    ct
    =
    task {
        let! answer, goodsCalls = goods engine pages world won input answer ct

        let! answer, healCalls =
            if isCalm then
                heals engine world events input answer ct
            else
                System.Threading.Tasks.Task.FromResult(answer, [])

        return answer, goodsCalls @ healCalls
    }

/// Before the dice: the roll that an honest hand-in does not need, and the rest that a foe stands in the way of.
let actions (engine: Engine) (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) ct =
    task {
        let! actions, dueCalls =
            match QuestTerms.due world actions with
            | None -> System.Threading.Tasks.Task.FromResult(actions, [])
            | Some due ->
                task {
                    let! _, isDue, calls =
                        Settle.put
                            engine
                            "duecheck"
                            QuestionPrompts.dueRule
                            QuestTerms.dueAnswers
                            QuestTerms.isDue
                            (QuestionPrompts.dueQuestion due input)
                            QuestionPrompts.dueOrders
                            "dueasked"
                            "dueunrolled"
                            1
                            ct

                    return (if isDue then QuestTerms.unrolled world due actions else actions), calls
                }

        match RestBeside.asked pages world actions with
        | None -> return actions, dueCalls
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

            return (if isBarred then RestBeside.refuse foe actions else actions), dueCalls @ calls
    }
