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
        | CreateItem _
        | CreateCharacter _
        | TransferItem _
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

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds

let forAnswers = [ "THING"; "OTHER"; "UNCLEAR" ]
let forOrders = [ forAnswers; List.rev forAnswers ]

/// A thing is bought with it, and none comes: "takes that red bottle and pays his price".
let isForThing (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold forAnswers "THING" odds

/// What the coin is for may be here already: a thing came to the party on one of the last two pages, or the words name one that
/// a hero holds.
let mayHaveIt (world: World) (pages: Page list) (input: string) =
    let isOurs holder =
        match holder with
        | HeldBy who -> List.contains who world.Party
        | _ -> false

    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.filter (fun page -> page.Number > 0)
    |> List.collect Evolve.pageEvents
    |> List.exists (function
        | ItemCreated item -> isOurs item.Holder
        | ItemTransferred(_, holder) -> isOurs holder
        | _ -> false)
    || world.Items.Values
       |> Seq.exists (fun item -> Rulings.isHeldByParty world item && Cues.namesThing input item)

let told (payer: Character) =
    $"The goods that {payer.Name} wants to buy are not handed over, so {payer.Name} keeps the gold."
