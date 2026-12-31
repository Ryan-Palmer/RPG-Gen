/// Questions about what the player's words do (#587, docs/design/rewards-rest-time.md): do they hand a quest's thing over, does anything
/// heal the hero, and does a foe stand in the way of a rest. The log says when to ask, and only a
/// clear answer changes anything.
module RPGGen.Engine.TermsStep

open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine.Shared

let private lastOf (pages: Page list) = List.tryLast pages |> Option.map _.Narration |> Option.defaultValue ""

/// Do the words hand this thing over?
let private goodsAsked (engine: Engine) (pages: Page list) (input: string) held ct =
    task {
        let! odds, _, calls =
            Settle.put
                engine
                "goodscheck"
                QuestionPrompts.goodsRule
                QuestTerms.answers
                QuestTerms.isKept
                (QuestionPrompts.goodsQuestion held (lastOf pages) input)
                QuestionPrompts.goodsOrders
                "goodsasked"
                "goodskept"
                1
                ct

        return odds, calls
    }

let private stays (isSure: bool) (held: QuestTerms.Held) : QuestTerms.Stay option =
    Some { Held = held; IsSure = isSure }

let private handedLine (held: QuestTerms.Held) =
    $"{held.Holder.Name} hands {QuestTerms.the held.Item} to {held.Giver.Name}."

/// The hand-over in the beat, for the quest question and the page read it there. Not where the beat names the thing: it tells it its own way.
let private toldHanded (held: QuestTerms.Held) (answer: Resolution) =
    if Cues.namesThing answer.Beat held.Item then answer else Settle.telling (handedLine held) answer

/// The quest's own thing: a clear KEEP leaves it though the answer hands it over, and a clear HAND moves it though the answer ends or
/// pays the quest without that (#602). Where somebody else has it, a goal that clearly wants it brought is not met. The thing if it
/// stays, and the thing if code moved it.
let private goods
    (engine: Engine)
    (pages: Page list)
    (world: World)
    (isCalm: bool)
    (input: string)
    (answer: Resolution)
    ct
    =
    task {
        match
            QuestTerms.asked world answer.Ops, QuestTerms.unmoved world answer.Ops, QuestTerms.astray world answer.Ops
        with
        | Some held, _, _ ->
            let! odds, calls = goodsAsked engine pages input held ct

            if QuestTerms.isKept odds then
                let ops, line = QuestTerms.kept held answer.Ops
                return Settle.telling line { answer with Ops = ops }, stays true held, None, calls
            elif QuestTerms.isHanded odds then
                return toldHanded held answer, None, None, calls
            else
                return answer, None, None, calls
        | None, Some held, _ ->
            let! odds, calls = goodsAsked engine pages input held ct

            if QuestTerms.isHanded odds then
                return
                    toldHanded
                        held
                        { answer with
                            Ops = QuestTerms.handed held answer.Ops },
                    None,
                    Some held,
                    calls @ [ marker "goodshanded" ]
            elif QuestTerms.isKept odds then
                // Where the quest stays open, nothing is paid for it (`unpaid`).
                let ops, line = QuestTerms.kept held answer.Ops
                return Settle.telling line { answer with Ops = ops }, stays true held, None, calls
            else
                return answer, stays false held, None, calls
        | None, None, Some astray when QuestTerms.isUndelivered pages astray ->
            let! _, isWanted, calls =
                Settle.put
                    engine
                    "wantedcheck"
                    QuestionPrompts.wantedRule
                    [ "YES"; "NO" ]
                    QuestTerms.isWanted
                    (QuestionPrompts.wantedQuestion astray)
                    QuestionPrompts.yesNoOrders
                    "wantedasked"
                    "wantedheld"
                    1
                    ct

            if isWanted then
                let ops, line = QuestTerms.withheld world astray answer.Ops
                return Settle.telling line { answer with Ops = ops }, None, None, calls
            else
                return answer, None, None, calls
        | None, None, _ ->
            // The quest is over, or it is a job: a clear HAND moves the thing, and any other answer changes nothing.
            match (if isCalm then QuestTerms.leftOver world input answer.Ops else None) with
            | None -> return answer, None, None, []
            | Some held ->
                let! odds, calls = goodsAsked engine pages input held ct

                if QuestTerms.isHanded odds then
                    return
                        toldHanded
                            held
                            { answer with
                                Ops = QuestTerms.handed held answer.Ops },
                        None,
                        None,
                        calls @ [ marker "goodshanded" ]
                else
                    return answer, None, None, calls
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
        // Paid before it was handed over: not paid again now (#602).
        let answer, onceCalls =
            match QuestTerms.paidOnce pages world answer.Ops with
            | Some(ops, line) -> Settle.telling line { answer with Ops = ops }, [ marker "paidonce" ]
            | None -> answer, []

        let! answer, kept, moved, goodsCalls = goods engine pages world isCalm input answer ct

        let! answer, healCalls =
            if isCalm then
                heals engine world events input answer ct
            else
                System.Threading.Tasks.Task.FromResult(answer, [])

        let answer =
            if kept |> Option.exists (fun (stay: QuestTerms.Stay) -> stay.IsSure) then
                answer
            else
                { answer with
                    Ops = QuestTerms.ended world answer.Ops }

        return answer, kept, moved, onceCalls @ goodsCalls @ healCalls
    }

/// After the quest question, for a thing that only code moved, where the quest is still open and its giver gives nothing. After a lie about it
/// that failed, its holder has it still: the words were no hand-over. Else the page is told that it goes: the goal may ask for more
/// than that. The answer, and the thing if it stays.
let untaken
    (world: World)
    (played: (PlannedAction * RollResult list) list)
    (moved: QuestTerms.Held option)
    (answer: Resolution)
    =
    match moved |> Option.filter (fun held -> QuestTerms.isForNothing world held answer.Ops) with
    | None -> answer, None
    | Some held ->
        let line = handedLine held

        if QuestTerms.isCaughtLyingAbout world held played then
            let ops, keeps = QuestTerms.kept held answer.Ops
            let without (text: string) = text.Replace($" {line}", "")

            Settle.telling
                keeps
                { answer with
                    Ops = ops
                    Beat = without answer.Beat
                    Summary = without answer.Summary },
            stays true held
        elif answer.Beat.Contains line then
            answer, None
        else
            Settle.telling line answer, None

/// Does a sentence tell that the giver pays the heroes, or that the thing is handed over? Speech is the giver's to say.
let private tellsPay (held: QuestTerms.Held) (sentence: string) =
    let coin = @"(?:gold|coins?|silver|payment|pay|rewards?|purse|sum)"

    let giver = held.Giver.Name.Split ' ' |> Array.map Regex.Escape |> String.concat "|"

    not (sentence.IndexOfAny [| '"'; '“'; '”' |] >= 0)
    && Regex.IsMatch(
        sentence,
        $@"\b(?:{giver})\b[^,;]*\b(?:pays?|paid|paying|(?:gives?|gave|hands?|handed|counts?|counted|fulfil\w*)\b.*\b{coin})\b"
        + $@"|\b(?:receiv|collect|earn|recover|gain)\w*\b.*\b{coin}\b"
        + @"|\b(?:deliver(?:s|ed|ing)|complet(?:es|ed|ing|ion))\b",
        RegexOptions.IgnoreCase
    )

/// The answer without a pay that code took out: the page's writer knows it by the beat, and the later pages by the summary. A summary that
/// told of nothing else has the beat's first sentence.
let private withoutPay (held: QuestTerms.Held) (answer: Resolution) =
    let left (text: string) =
        Regex.Split(text.Trim(), @"(?<=[.!?])\s+")
        |> List.ofArray
        |> List.filter (fun sentence -> sentence <> "" && not (tellsPay held sentence))

    let beat = left answer.Beat
    let summary = left answer.Summary

    let isCut = summary.Length < (Regex.Split(answer.Summary.Trim(), @"(?<=[.!?])\s+")).Length

    let instead = if isCut then List.truncate 1 beat else []

    { answer with
        Beat = String.concat " " beat
        Summary = String.concat " " (instead @ summary) }

/// After the quest question: what was paid for a thing that no words hand over. `written`: the answer that the question was asked of.
let unpaid
    (world: World)
    (said: string)
    (denials: Denials.Denials)
    (stay: QuestTerms.Stay option)
    (written: Op list)
    (answer: Resolution)
    =
    match stay with
    | None -> answer
    | Some stay ->
        let isWon = QuestTerms.isWonFrom denials stay.Held

        match QuestTerms.unpaid world said isWon stay written answer.Ops with
        | ops, Some line -> { answer with Ops = ops } |> withoutPay stay.Held |> Settle.telling line
        | ops, None -> { answer with Ops = ops }

/// Where charges only take back what the heroes were just given (#538, #603): do the words clearly part with no gold? The answer as it
/// goes to the rules, which judge the charges again.
let unspent (engine: Engine) (pages: Page list) (world: World) (denials: Denials.Denials option) (ops: Op list) ct =
    task {
        let charges =
            denials
            |> Option.map (fun denials ->
                TakenBack.suspected denials (ops |> List.mapi (fun index op -> index, op, world)))
            |> Option.defaultValue []
            |> List.choose (fun index ->
                match ops[index] with
                | ChangeGold(who, gold) -> Some $"{world.Characters[who].Name} {-gold} gold"
                | _ -> None)

        match denials with
        | Some denials when not charges.IsEmpty ->
            let! _, isUnspent, calls =
                Settle.put
                    engine
                    "spentcheck"
                    QuestionPrompts.spentRule
                    [ "YES"; "NO" ]
                    TakenBack.isUnspent
                    (QuestionPrompts.spentQuestion (String.concat ", " charges) (lastOf pages) denials.Said)
                    QuestionPrompts.yesNoOrders
                    "spentasked"
                    "spentnone"
                    1
                    ct

            return isUnspent, calls
        | _ -> return false, []
    }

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
