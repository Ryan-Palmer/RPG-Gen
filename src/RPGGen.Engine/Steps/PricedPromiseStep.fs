/// The question of Core/PricedPromise.fs, as asked (docs/design/ask-or-pay.md).
module RPGGen.Engine.PricedPromiseStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Is this promise of coin a price that the heroes would pay to `name` (#287)? With the calls and counts.
let private judgeWho (engine: Engine) (name: string) (input: string) (beat: string) (reason: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "whocheck"
                QuestionPrompts.whoRule
                PricedPromise.whoWords
                PricedPromise.isTheirs
                (QuestionPrompts.whoQuestion name input beat reason)
                QuestionPrompts.yesNoOrders
                ct

        let theirs = answers |> List.map fst |> PricedPromise.isTheirs

        return
            theirs, (answers |> List.map snd) @ [ marker "whoasked" ] @ markers "whodropped" (if theirs then 1 else 0)
    }

/// The answer without its promises of coin that are prices. One the person agreed to when asked (`Asked`) is asked about too:
/// "what does the ride cost?" is read as asking for a reward.
let judgePromises (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let beat = Replies.heard world resolution

        let! judged =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match PricedPromise.promise op with
                    | Some(who, reason) ->
                        let name =
                            world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

                        let! theirs, calls = judgeWho engine name input beat reason ct
                        return (if theirs then None else Some op), calls
                    | None -> return Some op, []
                })

        return
            { resolution with
                Ops = judged |> List.choose fst },
            judged |> List.collect snd
    }
