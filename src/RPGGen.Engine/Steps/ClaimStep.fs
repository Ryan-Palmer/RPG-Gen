/// The question of Core/OwedReward.fs, put before the person is asked and before the dice (docs/design/asked-and-paid.md).
module RPGGen.Engine.ClaimStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The odds in each order asked, and the calls.
let ask (engine: Engine) (page: string) (input: string) (owed: OwedReward.Owed) ct =
    askClosed
        engine
        "claimcheck"
        AskedPrompts.claimRule
        OwedReward.words
        (OwedReward.verdict >> Option.isSome)
        (AskedPrompts.claimQuestion page input owed)
        AskedPrompts.claimOrders
        ct

/// The acts, a plain claim without its roll; the reward, when the words are about something else; and the calls. `world`: before the page.
let judge (engine: Engine) (world: World) (pages: Page list) (input: string) (actions: PlannedAction list) ct =
    task {
        match OwedReward.standing (PlayersView.world pages world) with
        | None -> return actions, None, []
        | Some owed ->
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
            let! answers = ask engine page input owed ct
            let verdict = answers |> List.map fst |> OwedReward.verdict

            let settled, unclaimed =
                match verdict with
                | Some OwedReward.Claimed -> OwedReward.withoutRoll owed actions, None
                | Some OwedReward.Unclaimed -> actions, Some owed
                | None -> actions, None

            return
                settled,
                unclaimed,
                [ yield! answers |> List.map snd
                  marker "claimasked"
                  if settled <> actions then
                      marker "claimplain"
                  if unclaimed.IsSome then
                      marker "claimother" ]
    }
