/// Coin paid for a thing that never comes (#586, docs/design/typed-deal.md section 7): "takes that red bottle and pays his
/// price", and the Resolver writes the coin alone. `TypedDeal` finds the thing when its look and its price tell it. Else a side
/// question asks what the coin pays for, and for a clear THING it is not spent.
module RPGGen.Core.CoinForThing

open System.Text.RegularExpressions

let answers = [ "THING"; "OTHER"; "UNCLEAR" ]
let orders = [ answers; List.rev answers ]

let private takes =
    Regex(
        @"\b(?:buy|buys|buying|purchas(?:e|es|ing)|pays? (?:\w+ ){0,5}for|takes?|taking|wants?|have|like)\b",
        RegexOptions.IgnoreCase
    )

/// The hero who pays, the sum and who sells here, when the words take something and the answer moves nothing but coin.
let asked (world: World) (input: string) (ops: Op list) : (Character * int * Character) option =
    let isOurs who = List.contains who world.Party

    let moves (op: Op) =
        op.IsCreateItem
        || op.IsTransferItem
        || op.IsPayPromise
        || op.IsKeepPromise
        || op.IsPromiseReward
        || op.IsTendWound
        || op.IsCompleteQuest
        || op.IsStartQuest

    let ours, theirs =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)
        |> List.partition (fst >> isOurs)

    let sells (person: Character) =
        world.Shops.ContainsKey person.Id || World.itemsHeldBy person.Id world |> List.exists Lookup.inSight

    let sellers = Asked.company world |> List.filter sells

    let seller =
        match theirs with
        | [ who, gold ] when gold > 0 -> sellers |> List.tryFind (fun person -> person.Id = who)
        | [] -> List.tryHead sellers
        | _ -> None

    match ours, seller with
    | [ who, gold ], Some seller when
        gold < 0
        && world.Combat.IsNone
        && takes.IsMatch input
        && not (ops |> List.exists moves)
        // Code settles it, or refuses it, itself.
        && (TypedDeal.settle world [] false input ops).IsNone
        ->
        world.Characters.TryFind who |> Option.map (fun payer -> payer, -gold, seller)
    | _ -> None

let isThing (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "THING" odds

/// The answer without its coin.
let unpaid (ops: Op list) = ops |> List.filter (_.IsChangeGold >> not)

let told (payer: Character) (seller: Character) =
    $"{seller.Name} asks which thing {payer.Name} means. Nothing is bought yet: no thing and no gold changes hands."
