/// Questions about what the player's words do (#587, docs/design/rewards-rest-time.md): do they hand a quest's thing over, does anything
/// heal the hero, is a roll only the handing in, and does a foe stand in the way of a rest. The log says when to ask, and only a
/// clear answer changes anything.
module RPGGen.Engine.TermsStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The quest's own thing: a clear HAND moves it where the answer forgot to, a clear KEEP leaves it, the quest and the reward.
let private goods (engine: Engine) (world: World) (won: bool) (input: string) (answer: Resolution) ct =
    task {
        match QuestTerms.asked world answer.Ops with
        | None -> return answer, []
        | Some held ->
            let handover: PayerGear.Handover =
                { Item = held.Item
                  Giver = held.Holder
                  Taker = held.Giver }

            let holds = World.itemsHeldBy held.Holder.Id world |> List.map _.Name

            let! answers =
                askClosed
                    engine
                    "goodscheck"
                    QuestionPrompts.gearRule
                    PayerGear.answers
                    (fun odds -> PayerGear.isKept odds || PayerGear.isHanded odds)
                    (QuestionPrompts.gearQuestion handover holds input)
                    QuestionPrompts.gearOrders
                    ct

            let odds = answers |> List.map fst
            let calls = (answers |> List.map snd) @ [ marker "goodsasked" ]

            if PayerGear.isKept odds then
                let ops, line = QuestTerms.kept world won held answer.Ops
                return Settle.telling line { answer with Ops = ops }, calls @ [ marker "goodskept" ]
            elif PayerGear.isHanded odds then
                return
                    { answer with
                        Ops = QuestTerms.given held answer.Ops },
                    calls
            else
                return answer, calls
    }

/// Each heal of a hero that nothing in the log explains; a clear NONE drops it.
let private heals (engine: Engine) (world: World) (input: string) (answer: Resolution) ct =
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

                        return (if isNothing then None, Some hero.Name, calls else Some op, None, calls)
                })

        let unhealed = judged |> List.choose (fun (_, name, _) -> name) |> List.distinct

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

let settle (engine: Engine) (world: World) (isCalm: bool) (won: bool) (input: string) (answer: Resolution) ct =
    task {
        let! answer, goodsCalls = goods engine world won input answer ct

        let! answer, healCalls =
            if isCalm then
                heals engine world input answer ct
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

        match RestBeside.asked pages world input actions with
        | None -> return actions, dueCalls
        | Some(foe, last) ->
            let! _, isThreat, calls =
                Settle.put
                    engine
                    "restfoecheck"
                    NotebookPrompts.threatRule
                    [ "YES"; "NO" ]
                    Dangers.threatened
                    (NotebookPrompts.threatQuestion foe.Name foe.Concept last.Narration)
                    QuestionPrompts.yesNoOrders
                    "restfoeasked"
                    "restrefused"
                    1
                    ct

            return (if isThreat then RestBeside.refuse foe actions else actions), dueCalls @ calls
    }
