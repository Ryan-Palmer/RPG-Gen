/// Coin that does not leave a hero (#586, docs/design/typed-deal.md): "counts five gold out, thinks better of it and sweeps it
/// back". The Resolver charges them. A side question asks where the coin is at the end of the player's words, only when nothing
/// else on the page says what it went for, and a clear KEEP drops the charge.
module RPGGen.Core.CoinKept

let answers = [ "GONE"; "KEEP"; "UNCLEAR" ]
let orders = [ answers; List.rev answers ]

/// The hero who alone pays, and the sum, when the answer has nobody get it and nothing come for it.
let asked (world: World) (ops: Op list) (op: Op) : (Character * int) option =
    let buys other =
        match other with
        | ChangeGold _ -> other <> op
        // Theirs already: nobody gets anything.
        | TransferItem(id, Destination target) ->
            world.Items.TryFind id |> Option.map _.Holder
            <> (Denials.holderOf world Set.empty target |> Option.map HeldBy)
        | CreateItem _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TendWound _
        | CompleteQuest _
        | StartQuest _ -> true
        | _ -> false

    match op with
    | ChangeGold(who, gold) when
        gold < 0
        && List.contains who world.Party
        && not (ops |> List.exists buys)
        && (ops |> List.filter ((=) op)).Length = 1
        ->
        world.Characters.TryFind who |> Option.map (fun payer -> payer, -gold)
    | _ -> None

/// Whom the answer charges exactly what the heroes have gained on one of the last two pages, and the sums, when nobody gets it and
/// nothing comes for it: the reward, taken back ("sends the mule home"). All four such saved pages were wrong.
let backTo (world: World) (pages: Page list) (ops: Op list) : (Character * int) list =
    let isMember who = List.contains who world.Party

    let charges =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when gold < 0 && isMember who -> Some(who, -gold)
            | _ -> None)

    let comes op =
        match op with
        | ChangeGold(_, gold) -> gold > 0
        | TransferItem(id, _) ->
            match world.Items.TryFind id with
            | Some { Holder = HeldBy who } -> not (isMember who)
            | _ -> true
        | CreateItem _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TendWound _
        | CompleteQuest _
        | StartQuest _ -> true
        | _ -> false

    let isGainOf page =
        let gains =
            Evolve.pageEvents page
            |> List.choose (function
                | GoldChanged(who, gold) when gold > 0 && isMember who -> Some(who, gold)
                | _ -> None)

        not gains.IsEmpty
        && (List.sumBy snd charges = List.sumBy snd gains
            || charges |> List.forall (fun charge -> List.contains charge gains))

    let lately = pages |> List.skip (max 0 (pages.Length - 2))

    if charges.IsEmpty || List.exists comes ops || not (List.exists isGainOf lately) then
        []
    else
        charges
        |> List.choose (fun (who, gold) -> world.Characters.TryFind who |> Option.map (fun payer -> payer, gold))

/// It stays unless the words part with it: the log speaks against the charge. No answer leaves it as written.
let isBackKept (odds: Map<string, float> option list) =
    List.forall Option.isSome odds && not (Odds.allAtLeast 0.5 answers "GONE" odds)

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds
