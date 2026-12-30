/// The question of Core/Rules/PotionKept.fs, as asked (#585, docs/design/potion-kept.md).
module RPGGen.Engine.PotionStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Does the player want a healing potion used on this hero? The odds in each order, and the calls. `before`: the last page.
/// Public for the script that asks it by itself.
let ask (engine: Engine) (before: string) (input: string) (hurt: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "potioncheck"
                QuestionPrompts.potionRule
                PotionKept.answers
                PotionKept.isUnwanted
                (QuestionPrompts.potionQuestion hurt before input)
                QuestionPrompts.yesNoOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// Why the answer may not use the heroes' own potion: the player's words do not want it. None when they do, when it is not
/// clear, or when the answer uses none, and then nothing is asked. With two heroes healed, one that is wanted lets both be.
let unwanted (engine: Engine) (world: World) (pages: Page list) (input: string) (ops: Op list) ct =
    task {
        match PotionKept.asked world input ops with
        | [] -> return None, []
        | hurt ->
            let before = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
            let! judged = hurt |> inOrder (fun hero -> ask engine before input hero.Name ct)
            let isUnwanted = judged |> List.forall (fst >> PotionKept.isUnwanted)
            let names = hurt |> List.map _.Name |> Names.joinAnd

            return
                (if isUnwanted then Some(PotionKept.reason names) else None),
                List.collect snd judged
                @ [ marker "potionasked" ]
                @ markers "potionkept" (if isUnwanted then 1 else 0)
    }
