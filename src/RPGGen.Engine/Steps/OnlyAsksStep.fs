/// The question of Core/OnlyAsks.fs, put after the reader (#263) and before the person is asked (docs/design/ask-first.md).
module RPGGen.Engine.OnlyAsksStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The act when the player's words only say yes to the price that somebody here named on the page before (#621), with the calls. None: no such
/// price, or any doubt. `players`: the players' view of the world, before the page.
let agreed (engine: Engine) (players: World) (pages: Page list) (input: string) ct =
    task {
        // Words of a rest are the reader's: a bed for the night is paid for and slept in.
        let offer = if Mechanics.mayRest input then None else PriceNamed.standing players pages

        match offer, offer |> Option.bind (fun offer -> PriceNamed.dealer players pages offer input) with
        | Some offer, Some dealer ->
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

            let! answers =
                askClosed
                    engine
                    "yescheck"
                    AskedPrompts.yesRule
                    [ "YES"; "NO" ]
                    PriceNamed.isYes
                    (AskedPrompts.yesQuestion page offer input)
                    QuestionPrompts.yesNoOrders
                    ct

            let isYes = answers |> List.map fst |> PriceNamed.isYes

            return
                (if isYes then Some(PriceNamed.act players offer dealer) else None),
                [ yield! answers |> List.map snd
                  yield marker "yesasked"
                  if isYes then
                      yield marker "yestold" ]
        | _ -> return None, []
    }

/// What the reader found, without a wish for the person to answer when the words only ask about a price: a yes to it is told to the Resolver as a
/// thing given or a reward promised. `world`: before the page.
let judge
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (read: AskPerson.Outcome)
    ct
    =
    task {
        let players = PlayersView.world pages world

        // Whom the reader found, also when their yes or no was not to be asked.
        let person =
            read.Reading
            |> Option.filter (_.Want >> (<>) Asked.Want.Nothing)
            |> Option.map (fun reading -> CharacterId reading.Person)
            |> Option.filter (fun who -> Asked.company players |> List.exists (fun other -> other.Id = who))

        let mayAsk =
            OnlyAsks.mayAsk players (read.Reading |> Option.map _.Want) person actions
            || OnlyAsks.mayAskNobody players person actions input

        if not mayAsk then
            return read
        else
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

            let! answers =
                askClosed
                    engine
                    "pricecheck"
                    AskedPrompts.priceRule
                    OnlyAsks.words
                    OnlyAsks.isSure
                    (AskedPrompts.priceQuestion page input)
                    AskedPrompts.priceOrders
                    ct

            let onlyAsks = answers |> List.map fst |> OnlyAsks.isSure

            let read =
                if onlyAsks then
                    { read with
                        Ask = None
                        Told = None
                        Price = Some { Of = OnlyAsks.whom players person actions } }
                else
                    read

            return
                { read with
                    Calls =
                        [ yield! read.Calls
                          yield! answers |> List.map snd
                          yield marker "priceasked"
                          if onlyAsks then
                              yield marker "priceonly" ] }
    }
