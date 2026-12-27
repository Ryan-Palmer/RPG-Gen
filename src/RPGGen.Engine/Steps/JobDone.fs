/// Is a job done that the Resolver ends (#334, docs/design/jobs-in-play.md section 4e)? Asked with what has happened since
/// the party took it. Only a clear no in every order keeps it open: an honest player refused costs more than a lie believed.
module RPGGen.Engine.JobDone

open RPGGen.Core
open RPGGen.Engine.Shared

let private threshold = 0.8

let isRefused (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

/// The question, in each order until one is short: the odds and the calls.
let ask (engine: Engine) (told: JobStory.Told) (input: string) (beat: string) ct =
    askClosed
        engine
        "jobcheck"
        QuestionPrompts.jobRule
        [ "YES"; "NO" ]
        isRefused
        (QuestionPrompts.jobQuestion told input beat)
        QuestionPrompts.yesNoOrders
        ct

/// The jobs that the answer ends and that are not done, each with its story, and the calls. No question where the party has
/// never been to the place of a held job (`held`), nor where whoever stands in the way is in front of them: they answer.
/// None either for a job that code knows to be done (`proven`, `JobEnd`), or for a second report, once the party has been there: it is accepted, so that nobody is stuck.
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
            |> List.choose (fun quest -> JobStory.since world pages quest |> Option.map (fun told -> quest, told))
            |> inOrder (fun (quest, told) ->
                task {
                    if held |> List.exists (fun held -> held.Quest = quest) then
                        return Some(quest, told), []
                    elif told.IsTrusted then
                        return None, [ marker "jobtrusted" ]
                    else
                        let! answers = ask engine told input (Replies.heard world resolution) ct
                        let isRefused = answers |> List.map fst |> isRefused

                        return
                            (if isRefused then Some(quest, told) else None),
                            (answers |> List.map snd)
                            @ [ marker "jobasked" ]
                            @ markers "jobunshown" (if isRefused then 1 else 0)
                })

        return asked |> List.choose fst |> Map.ofList, asked |> List.collect snd
    }
