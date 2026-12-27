/// The question of Core/AskOrBuy.fs, as asked (docs/design/ask-or-buy.md).
module RPGGen.Engine.AskOrBuyStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Do the player's words only ask (#490)? With the calls and counts.
let private judge (engine: Engine) (input: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "paycheck"
                QuestionPrompts.payRule
                AskOrBuy.words
                AskOrBuy.onlyAsks
                (QuestionPrompts.payQuestion input)
                QuestionPrompts.payOrders
                ct

        let asks = answers |> List.map fst |> AskOrBuy.onlyAsks
        return asks, (answers |> List.map snd) @ [ marker "payasked" ] @ markers "onlyasked" (if asks then 1 else 0)
    }

/// The answer without a sale that the player only asked about: with what the words were read as, the ops that went, and
/// the calls. `known`: what they were read as before on this page, so the question is asked once. `isOpen`: false on a
/// round page, and where code has already moved coin.
let settle (engine: Engine) (world: World) (isOpen: bool) (known: bool option) (input: string) (answer: Resolution) ct =
    task {
        if not (isOpen && AskOrBuy.sells world answer.Ops) then
            return answer, known, [], []
        else
            let! asks, calls =
                match known with
                | Some asks -> System.Threading.Tasks.Task.FromResult(asks, [])
                | None -> judge engine input ct

            let answer, gone =
                if asks then AskOrBuy.withoutSale world (Replies.heard world answer) answer else answer, []

            return answer, Some asks, gone, calls
    }
