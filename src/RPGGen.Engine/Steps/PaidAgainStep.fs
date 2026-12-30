/// The question of Core/Rules/PaidAgain.fs, as asked (#430, docs/design/paid-twice.md).
module RPGGen.Engine.PaidAgainStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Do the player's words only speak of these payments, which are done? `payments`: who paid, how much and what for. The odds
/// in each order, and the calls. Public for the script that asks it by itself.
let ask (engine: Engine) (payments: (string * int * string) list) (input: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "paidcheck"
                QuestionPrompts.paidRule
                PaidAgain.answers
                PaidAgain.isEnded
                (QuestionPrompts.paidQuestion payments input)
                QuestionPrompts.paidOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// Why the answer may bring the heroes no coin: somebody here has paid them, and the player's words only speak of that. None
/// when they do not, or when the answer brings none, and then nothing is asked.
let finished (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    task {
        match PaidAgain.asked world ops with
        | [] -> return None, []
        | paid ->
            let payments = paid |> List.map (fun (promise, person, gold) -> person.Name, gold, promise.For)

            let! odds, calls = ask engine payments input ct
            let isEnded = PaidAgain.isEnded odds
            let payers = payments |> List.map (fun (name, gold, _) -> name, gold)

            return
                (if isEnded then Some(PaidAgain.reason payers) else None),
                calls @ [ marker "paidasked" ] @ markers "paidended" (if isEnded then 1 else 0)
    }
