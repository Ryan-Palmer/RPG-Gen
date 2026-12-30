/// A thing goes from one hero to another only when somebody said so (#457, docs/design/between-heroes.md): asked for bread the
/// story does not hold, or told to share a reward, the Resolver sometimes hands over another hero's sword. Code leaves
/// that op out, by the same test as a thing that leaves the party (`LetGo.tells`, #284).
module RPGGen.Core.BetweenHeroes

open System.Text.RegularExpressions

/// The player may mean the thing without naming it ("toss it over", "here, yours"): a lost gift costs more than a
/// missed stray, so the op stays.
let private unnamed =
    Regex(
        @"\b(?:it|them|this|that|these|those|mine|yours|things?|stuff)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let mayMeanIt (input: string) = unnamed.IsMatch input

/// The living hero who holds the thing, the thing, and the other hero it goes to. Never treasure: a purse is often told as "half".
let private handedOver (world: World) (op: Op) =
    let hero who = if List.contains who world.Party then world.Characters.TryFind who else None

    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, hero (CharacterId target) with
        | Some item, Some taker when not item.Kind.IsTreasure ->
            match item.Holder with
            | HeldBy who when who <> taker.Id ->
                hero who
                |> Option.filter (fun giver -> giver.Life <> Dead)
                |> Option.map (fun giver -> giver, item, taker)
            | _ -> None
        | _ -> None
    | _ -> None

/// The ops that hand one hero's thing to another with nobody saying so, each with its reason, and the others. `texts`: the acts
/// and the plan of the page, never its prose; `input`: the player's words. A thing the taker pays the giver for is a
/// trade, and stays.
let dropUntold (world: World) (input: string) (texts: string list) (ops: Op list) : Op list * Rejection list =
    let coin (who: CharacterId) (moves: int -> bool) =
        ops
        |> List.exists (function
            | ChangeGold(payer, gold) -> payer = who && moves gold
            | _ -> false)

    let untold op =
        match handedOver world op with
        | Some(giver, item, taker) when
            not (LetGo.tells (input :: texts) item)
            && not (coin giver.Id (fun gold -> gold > 0) && coin taker.Id (fun gold -> gold < 0))
            ->
            Some
                { Op = op
                  Errors =
                    [ $"nothing on this page says that {giver.Name} gave {item.Name} to {taker.Name}; it stays with {giver.Name}" ] }
        | _ -> None

    if mayMeanIt input then
        ops, []
    else
        ops |> List.filter (untold >> Option.isNone), ops |> List.choose untold
