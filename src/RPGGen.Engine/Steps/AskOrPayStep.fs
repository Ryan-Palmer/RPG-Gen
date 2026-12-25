/// The two questions of Core/AskOrPay.fs, as asked (docs/design/ask-or-pay.md).
module RPGGen.Engine.AskOrPayStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Do the player's words only ask (#490)? With the calls and counts.
let judgePay (engine: Engine) (input: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "paycheck"
                QuestionPrompts.payRule
                AskOrPay.payWords
                AskOrPay.onlyAsks
                (QuestionPrompts.payQuestion input)
                QuestionPrompts.payOrders
                ct

        let asks = answers |> List.map fst |> AskOrPay.onlyAsks

        return asks, (answers |> List.map snd) @ [ marker "payasked" ] @ markers "onlyasked" (if asks then 1 else 0)
    }

/// Is it the promiser, by `name`, who does what the coin is for (#287)? With the calls and counts.
let judgeWho (engine: Engine) (name: string) (input: string) (beat: string) (reason: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "whocheck"
                QuestionPrompts.whoRule
                AskOrPay.whoWords
                AskOrPay.isTheirs
                (QuestionPrompts.whoQuestion name input beat reason)
                QuestionPrompts.yesNoOrders
                ct

        let theirs = answers |> List.map fst |> AskOrPay.isTheirs

        return
            theirs, (answers |> List.map snd) @ [ marker "whoasked" ] @ markers "whodropped" (if theirs then 1 else 0)
    }

/// The answer without its promises of coin for what the promiser does. One the person agreed to when asked (`Asked.grants`)
/// stands unasked.
let judgePromises
    (engine: Engine)
    (world: World)
    (answer: Asked.Answer option)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let beat = Replies.heard world resolution

        let! judged =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match AskOrPay.promise op with
                    | Some(who, reason) when not (Asked.grants answer op) ->
                        let name =
                            world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

                        let! theirs, calls = judgeWho engine name input beat reason ct
                        return (if theirs then None else Some op), calls
                    | _ -> return Some op, []
                })

        return
            { resolution with
                Ops = judged |> List.choose fst },
            judged |> List.collect snd
    }
