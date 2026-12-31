/// The question of Core/Sought.fs, put before the Interpreter reads the words (#502).
module RPGGen.Engine.SoughtStep

open RPGGen.Core
open RPGGen.Engine.Shared

let judge (engine: Engine) (pages: Page list) (world: World) (input: string) ct =
    task {
        let players = Sought.known pages world

        match Sought.find pages players input with
        | None -> return None, []
        | Some name when Sought.isUndiscovered pages world name ->
            return Some(Sought.NotHere name), [ marker "placenowhere" ]
        | Some name ->
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

            let! answers =
                askClosed
                    engine
                    "placecheck"
                    SoughtPrompts.rule
                    Sought.words
                    (Sought.read name >> Option.isSome)
                    (SoughtPrompts.question players page (Sought.toldBefore pages name) input name)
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
