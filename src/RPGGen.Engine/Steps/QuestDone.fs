/// Is a quest or a job done that the Resolver ends (#334, #510, docs/design/quest-lies.md)? Asked with what has happened since
/// the party took it up. Only a clear no in every order keeps it open: an honest player refused costs more than a lie believed.
module RPGGen.Engine.QuestDone

open RPGGen.Core
open RPGGen.Engine.Shared

let private threshold = 0.8

let private words = [ "YES"; "NO" ]

let private isClearNo (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

let isRefused = isClearNo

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

/// Do the player's words claim that it is done? Only a clear no says that they do not.
let isClaim (odds: Map<string, float> option list) = not (isClearNo odds)

let askClaim (engine: Engine) (goal: string) (input: string) ct =
    askClosed
        engine
        "claimcheck"
        QuestionPrompts.claimRule
        words
        isClearNo
        (QuestionPrompts.claimQuestion goal input)
        QuestionPrompts.yesNoOrders
        ct

/// What comes of an ending that nothing shows.
type private Verdict =
    | Ends
    /// The player's report is doubted, and the page is written anew.
    | Doubted of QuestStory.Told
    /// Nobody said that it is done: the page only ended it too soon.
    | Early

/// What the answer ends and nothing shows.
type Unshown =
    {
        /// Each with its story: these are doubted.
        Doubted: Map<QuestId, QuestStory.Told>
        /// These stay open, and the page stands.
        Early: Set<QuestId>
        Calls: Llm.CallRecord list
    }

/// The quests and jobs that the answer ends and that are not done. No question where the party has
/// never been to the place of a held job (`held`), nor where whoever stands in the way is in front of them: they answer.
/// None either for a job that code knows to be done (`proven`, `JobEnd`). The second report is accepted, so that nobody is
/// stuck: of a job once the party has been there, and of any other quest when the player claims it again.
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
    let judged (told: QuestStory.Told) =
        task {
            if held |> List.exists (fun held -> held.Quest = told.Quest) then
                return Doubted told, []
            elif told.IsTrusted then
                return Ends, [ marker "questtrusted" ]
            else
                let! answers = ask engine told input (Replies.heard world resolution) ct
                let calls = (answers |> List.map snd) @ [ marker "questasked" ]

                if not (answers |> List.map fst |> isRefused) then
                    return Ends, calls
                elif told.Errand.IsSome then
                    return Doubted told, calls @ [ marker "questheld" ]
                else
                    let! claims = askClaim engine told.Goal input ct
                    let calls = calls @ List.map snd claims

                    match claims |> List.map fst |> isClaim, told.IsDoubted with
                    | false, _ -> return Early, calls @ [ marker "questheld" ]
                    | true, false -> return Doubted told, calls @ [ marker "questheld" ]
                    | true, true -> return Ends, calls @ [ marker "questtrusted" ]
        }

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
                    let! verdict, calls = judged told
                    return told.Quest, verdict, calls
                })

        return
            { Doubted =
                asked
                |> List.choose (fun (quest, verdict, _) ->
                    match verdict with
                    | Doubted told -> Some(quest, told)
                    | _ -> None)
                |> Map.ofList
              Early =
                asked
                |> List.choose (fun (quest, verdict, _) -> if verdict.IsEarly then Some quest else None)
                |> Set.ofList
              Calls = asked |> List.collect (fun (_, _, calls) -> calls) }
    }
