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

/// The only coin of the answer comes to somebody who is no hero, and nobody pays it: "he lays a gold piece on the bar". The hero who alone acts
/// on the page and may have given it, and the answer with their side written. Not when a hero paid that sum on the last two pages (`pages`): the
/// other half may come late. Coin that somebody else pays is not asked about: it may be a wager that the hero wins.
let oneSided (world: World) (pages: Page list) (actions: PlannedAction list) (ops: Op list) =
    let isIn (person: Character) = List.contains person.Id world.Party
    let isHero (person: Character) = isIn person && person.Joined.IsNone && not (World.isAnimal person)

    let isTaker (person: Character) =
        not (isHero person)
        && not (World.isAnimal person)
        && (isIn person || person.Location = world.PartyLocation)

    let actors =
        actions
        |> List.map _.Actor
        |> List.distinct
        |> List.choose world.Characters.TryFind
        |> List.filter isIn

    let hasPaid gold =
        pages
        |> List.skip (max 0 (pages.Length - 2))
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | GoldChanged(who, paid) -> paid = -gold && List.contains who world.Party
            | _ -> false)

    match ops |> List.filter (fun op -> Sales.exchanges op || op.IsKeepPromise || op.IsCompleteQuest), actors with
    | [ ChangeGold(who, gold) ], [ payer ] when
        gold > 0
        && gold <= payer.Purse
        && isHero payer
        && world.Characters.TryFind who |> Option.exists isTaker
        && not (hasPaid gold)
        && world.Combat.IsNone
        && world.Ransom.IsNone
        ->
        Some(payer, gold, ops @ [ ChangeGold(payer.Id, -gold) ])
    | _ -> None

let isGone (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "GONE" odds

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds
