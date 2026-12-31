/// The questions of Core/Sought.fs, put before the page begins (#502, #589).
module RPGGen.Engine.SoughtStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// Which of the known places the name means; None in any doubt.
let private which engine page (players: World) input name ct =
    task {
        match Sought.places players with
        | [] -> return None, []
        | places ->
            let words = (places |> List.map fst) @ [ Sought.none ]

            let! answers =
                askClosed
                    engine
                    "whichplace"
                    SoughtPrompts.rule
                    words
                    (Sought.which name places >> Option.isSome)
                    (SoughtPrompts.which players page input name places)
                    [ words; List.rev words ]
                    ct

            return answers |> List.map fst |> Sought.which name places, answers |> List.map snd
    }

/// `world`: as it is; the questions hold only what the players know of it.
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

            let! sought, more =
                match answers |> List.map fst |> Sought.read name with
                | Some sought -> System.Threading.Tasks.Task.FromResult(Some sought, [])
                // To be walked to, the going must be the first thing; so it is not asked for (one question for a page).
                | None when PartyMove.isLater input name -> System.Threading.Tasks.Task.FromResult(None, [])
                | None -> which engine page players input name ct

            return
                sought,
                [ yield! answers |> List.map snd
                  yield! more
                  yield marker "placeasked"
                  match sought with
                  | Some(Sought.MayBeNear _) -> yield marker "placenew"
                  | Some(Sought.NotHere _) -> yield marker "placenowhere"
                  | Some(Sought.KnownAs _) -> yield marker "placeknown"
                  | None -> () ]
    }
