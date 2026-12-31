/// Coin that the answer moves once too often, or once too little (docs/design/coin-again.md). Where there is a doubt, the answer stands
/// as the Resolver wrote it.
module RPGGen.Core.CoinOnce

open System.Text.RegularExpressions

/// A hero's payment that the answer writes twice is one payment (and so is what the taker gets), when the words name that sum once, not for
/// "each", for two people or that number of times, and what the answer tells (`told`) names no other sum and this one once at most. The
/// answer without the repeats, and the repeats.
let repeated (world: World) (input: string) (told: string) (ops: Op list) : Op list * Op list =
    let takers =
        ops
        |> List.choose (function
            | ChangeGold(who, up) when up > 0 -> Some(who, up)
            | _ -> None)
        |> List.distinct

    let named =
        World.present world
        |> List.filter (fun person ->
            not (List.contains person.Id world.Party)
            && Cues.namesSomeone person.Name (Id.character person.Id) input)

    let numbers =
        Regex.Matches(input, $@"\b{Text.number}\b", RegexOptions.IgnoreCase)
        |> Seq.choose (fun found -> Text.numberOf found.Value)
        |> Seq.toList

    let isOnePayment gold times =
        (Text.sumsInOrder input |> List.filter ((=) gold)).Length = 1
        && List.contains (Text.sumsInOrder told) [ []; [ gold ] ]
        && not (HandIn.toEach.IsMatch input)
        && not (List.contains times numbers)
        && takers.Length <= 1
        && takers |> List.forall (snd >> (=) gold)
        && named.Length < 2

    let twice =
        ops
        |> List.countBy id
        |> List.choose (function
            | ChangeGold(who, gold), times when
                times > 1 && gold < 0 && List.contains who world.Party && isOnePayment -gold times
                ->
                Some -gold
            | _ -> None)

    let isAgain index op =
        match op with
        | ChangeGold(_, gold) -> List.contains (abs gold) twice && List.contains op (List.truncate index ops)
        | _ -> false

    let again, kept = ops |> List.indexed |> List.partition (fun (index, op) -> isAgain index op)

    List.map snd kept, List.map snd again

let private coin =
    Regex(@"\b(?:gold|silver|copper|coins?)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Coin that a hero gives a companion reaches them: a hero's charge is the only coin of the answer, nothing is bought with it, and one
/// companion's own act on this page speaks of coin.
let toCompanion (world: World) (actions: PlannedAction list) (ops: Op list) : Op list =
    let takers =
        actions
        |> List.filter (fun act ->
            coin.IsMatch act.Intent
            && List.contains act.Actor world.Party
            && world.Characters.TryFind act.Actor
               |> Option.exists (fun person -> person.Joined.IsSome && not (World.isAnimal person)))
        |> List.map _.Actor
        |> List.distinct

    match ops |> List.filter _.IsChangeGold, takers with
    | [ op ], [ taker ] ->
        match CoinKept.asked world ops op with
        | Some(payer, gold) when payer.Id <> taker -> ops @ [ ChangeGold(taker, gold) ]
        | _ -> ops
    | _ -> ops

/// A promise is kept on this page, its whole sum goes to the heroes, and somebody outside the party gets that sum as well, from nobody: the
/// answer meant the pay.
let strayReward (world: World) (events: Event list) : Event list =
    let inParty who = List.contains who world.Party

    let coin =
        events
        |> List.choose (function
            | GoldChanged(who, gold) -> Some(who, gold)
            | _ -> None)

    let pay = coin |> List.filter (fst >> inParty) |> List.sumBy snd

    let made =
        events
        |> List.choose (function
            | PromiseMade promise -> Some promise
            | _ -> None)

    let isPromised =
        world.Promises @ made
        |> List.exists (fun promise -> promise.Amount = pay && List.contains (PromiseKept promise.Id) events)

    if isPromised && coin |> List.forall (fun (_, gold) -> gold > 0) then
        events
        |> List.filter (function
            | GoldChanged(who, gold) -> inParty who || gold <> pay
            | _ -> true)
    else
        events
