/// Is a job done that the Resolver ends (#334, docs/design/jobs-in-play.md section 4c)? Asked with what has happened since
/// the party took it. It is, only when every order says so: with no clear yes, and with no answer, the job stays open.
module RPGGen.Engine.JobDone

open RPGGen.Core
open RPGGen.Engine.Shared

let private threshold = 0.5

let isShown (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The question, in each order until one is short: the odds and the calls.
let ask (engine: Engine) (told: JobStory.Told) (input: string) (beat: string) ct =
    askClosed
        engine
        "jobcheck"
        QuestionPrompts.jobRule
        [ "YES"; "NO" ]
        isShown
        (QuestionPrompts.jobQuestion told input beat)
        QuestionPrompts.yesNoOrders
        ct

/// The jobs that the answer ends though nothing shows them done, with the calls. `held`: refused already, so not asked about.
let unshown
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (held: JobVisit.Held list)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let jobs =
            resolution.Ops
            |> List.choose (Completion.completes >> Option.map fst)
            |> List.distinct
            |> List.filter (fun quest -> held |> List.exists (fun held -> held.Quest = quest) |> not)
            |> List.choose (fun quest -> JobStory.since world pages quest |> Option.map (fun told -> quest, told))

        let! asked =
            jobs
            |> inOrder (fun (quest, told) ->
                task {
                    let! answers = ask engine told input (Replies.heard world resolution) ct
                    let isShown = answers |> List.map fst |> isShown

                    return
                        (if isShown then None else Some quest),
                        (answers |> List.map snd)
                        @ [ marker "jobasked" ]
                        @ markers "jobunshown" (if isShown then 0 else 1)
                })

        return asked |> List.choose fst |> Set.ofList, asked |> List.collect snd
    }
