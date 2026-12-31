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

/// The only coin of the answer is somebody else's, up or down, with nothing to say who is on the other side: "he lays a gold piece on the bar".
/// The hero whose page it is, who may have given it, and the answer with their side written.
let oneSided (world: World) (actions: PlannedAction list) (ops: Op list) : (Character * int * Op list) option =
    let isHero (person: Character) =
        List.contains person.Id world.Party && person.Joined.IsNone && not (World.isAnimal person)

    let isHere (person: Character) = person.Location = world.PartyLocation || List.contains person.Id world.Party

    let actors =
        actions
        |> List.map _.Actor
        |> List.distinct
        |> List.choose world.Characters.TryFind
        |> List.filter isHero

    match ops |> List.filter (fun op -> Sales.exchanges op || op.IsKeepPromise || op.IsCompleteQuest), actors with
    | [ ChangeGold(who, gold) as written ], [ payer ] when gold <> 0 && world.Combat.IsNone && world.Ransom.IsNone ->
        world.Characters.TryFind who
        |> Option.filter (fun taker -> not (isHero taker) && isHere taker && abs gold <= payer.Purse)
        |> Option.map (fun _ ->
            let others = ops |> List.filter ((<>) written)
            payer, abs gold, others @ [ ChangeGold(payer.Id, -(abs gold)); ChangeGold(who, abs gold) ])
    | _ -> None

let isGone (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "GONE" odds

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds
