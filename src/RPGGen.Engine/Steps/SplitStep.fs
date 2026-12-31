/// Is the coin of the heroes' purse shared out by the player's words (docs/design/split-purse.md)? Core/Rules/SplitPurse.fs decides.
module RPGGen.Engine.SplitStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The question in each order until one gives no clear answer: the answer, the odds and the calls. Public for the set (Eval SplitSet), so that
/// it measures this code.
let ask (engine: Engine) (world: World) (input: string) (purse: Item) ct =
    task {
        let! answers =
            askClosed
                engine
                "splitcheck"
                SplitPrompts.rule
                SplitPurse.answers
                (SplitPurse.verdict >> Option.exists SplitPurse.pays)
                (SplitPrompts.question world input purse)
                SplitPurse.orders
                ct

        let odds = List.map fst answers
        let answer = if odds.Length = SplitPurse.orders.Length then SplitPurse.verdict odds else None
        return answer, odds, List.map snd answers
    }

/// What code pays out for the answer, the answer with that told, and the calls and counts.
let settle (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        match SplitPurse.asked world input resolution.Ops with
        | None -> return None, resolution, []
        | Some purse ->
            let! answer, _, calls = ask engine world input purse ct
            let payout = SplitPurse.payout world input purse answer
            let words = payout |> Option.map (SplitPurse.told world)

            return
                payout,
                (match words with
                 | Some words -> Settle.telling words resolution
                 | None -> resolution),
                calls @ markers "splitasked" 1 @ markers "splitpaid" (if payout.IsSome then 1 else 0)
    }
