/// The question of Core/Sought.fs, put before the Interpreter reads the words (#502).
module RPGGen.Engine.SoughtStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// `players`: the world as the players know it.
let judge (engine: Engine) (pages: Page list) (players: World) (input: string) ct =
    task {
        match Sought.find pages players input with
        | None -> return None, []
        | Some name ->
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

            let! answers =
                askClosed
                    engine
                    "placecheck"
                    SoughtPrompts.rule
                    Sought.words
                    (Sought.read name >> Option.isSome)
                    (SoughtPrompts.question players page input name)
                    SoughtPrompts.orders
                    ct

            let sought = answers |> List.map fst |> Sought.read name

            return
                sought,
                [ yield! answers |> List.map snd
                  yield marker "placeasked"
                  match sought with
                  | Some(Sought.MayBeNear _) -> yield marker "placenew"
                  | Some(Sought.NotHere _) -> yield marker "placenowhere"
                  | None -> () ]
    }
