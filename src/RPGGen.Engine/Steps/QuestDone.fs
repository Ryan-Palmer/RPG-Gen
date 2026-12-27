/// Is a quest or a job done that the Resolver ends (#334, #510, docs/design/quest-lies.md)? Asked with what has happened since
/// the party took it up. Only a clear no in every order keeps it open: an honest player refused costs more than a lie believed.
module RPGGen.Engine.QuestDone

open RPGGen.Core
open RPGGen.Engine.Shared

let private threshold = 0.8

let private words = [ "YES"; "NO" ]

let isRefused (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

/// The question, in each order until one is short: the odds and the calls.
let ask (engine: Engine) (told: QuestStory.Told) (input: string) (beat: string) ct =
    askClosed
        engine
        "questcheck"
        QuestionPrompts.doneRule
        words
        isRefused
        (QuestionPrompts.doneQuestion told input beat)
        QuestionPrompts.yesNoOrders
        ct

/// The quests and jobs that the answer ends and that are not done. No question where the party has
/// never been to the place of a held job (`held`), nor where whoever stands in the way is in front of them: they answer.
/// None either for a job that code knows to be done (`proven`, `JobEnd`), nor for what was doubted before (`IsTrusted`).
let unshown
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (held: JobVisit.Held list)
    (proven: Set<QuestId>)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let inFront = JobVisit.inFront world held |> List.map _.Quest

        let! asked =
            resolution.Ops
            |> List.choose (Completion.completes >> Option.map fst)
            |> List.distinct
            |> List.filter (fun quest -> not (List.contains quest inFront || proven.Contains quest))
            |> List.choose (QuestStory.since world pages)
            |> inOrder (fun told ->
                task {
                    if held |> List.exists (fun held -> held.Quest = told.Quest) then
                        return Some(told.Quest, told), []
                    elif told.IsTrusted then
                        return None, [ marker "questtrusted" ]
                    else
                        let! answers = ask engine told input (Replies.heard world resolution) ct
                        let isRefused = answers |> List.map fst |> isRefused

                        return
                            (if isRefused then Some(told.Quest, told) else None),
                            (answers |> List.map snd)
                            @ [ marker "questasked" ]
                            @ markers "questheld" (if isRefused then 1 else 0)
                })

        return asked |> List.choose fst |> Map.ofList, asked |> List.collect snd
    }
