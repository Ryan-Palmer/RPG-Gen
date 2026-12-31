/// Found coin leaves where it lay (docs/design/found-coin.md). The Resolver gives the heroes the coin and leaves the stash on the floor, or
/// the dead man's purse as full as it was. Read from the log once the rules have judged the answer, so coin that they refused empties nothing.
/// `TreasureCoin` judges a treasure that the answer puts in a hero's hands.
module RPGGen.Core.FoundCoin

open System.Text.RegularExpressions

/// Why a purse is gone when its coin was taken out. Nobody is told of it: the page tells of the coin.
let takenOut = "its coin was taken out"

let private isLive (item: Item) = not (item.Tags.Contains "destroyed")

/// What a thing of coin is called: a purse, a stash, "Silver Coins", "Cob's Gold". Not a silver locket.
let private coinName =
    Regex(
        @"\b(?:purses?|pouch(?:es)?|coins?|stash|hoard)\b|\b(?:golds?|silvers?|coppers?)(?:\s+pieces?)?$",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private isCoin (item: Item) = coinName.IsMatch item.Name

/// It holds coin, by its name or its description.
let isOfCoin (item: Item) = isCoin item || coinName.IsMatch item.Description

/// The coin that heroes got, when nothing in the answer pays for it and none of it was refused: no payer, no reward, no sale.
let private unpaid (start: World) (refused: Op list) (events: Event list) : (CharacterId * int) list =
    let party who = List.contains who start.Party

    let isFromElsewhere =
        events
        |> List.exists (function
            | GoldChanged(who, gold) -> gold < 0 || not (party who)
            | ItemTransferred(id, HeldBy taker) ->
                not (party taker)
                && start.Items.TryFind id |> Option.bind (World.keeperOf start) |> Option.exists party
            | ItemDestroyed(id, _) -> start.Items.TryFind id |> Option.exists isCoin
            | ShopSet _
            | PromiseMade _
            | PromisePaid _
            | PromiseKept _
            | QuestEnded _ -> true
            | _ -> false)

    let coin =
        events
        |> List.choose (function
            | GoldChanged(who, gold) -> Some(who, gold)
            | _ -> None)

    if
        isFromElsewhere
        || refused |> List.exists _.IsChangeGold
        || (List.distinctBy fst coin).Length < coin.Length
    then
        []
    else
        coin

/// The coin is the treasure's worth: one sum, shares that add up to it, or an equal share each with less over than one more share.
let private isAllOf (worth: int) (coin: (CharacterId * int) list) =
    coin |> List.sumBy (snd >> int64) = int64 worth
    || coin.Length > 1 && coin |> List.forall (fun (_, gold) -> gold = worth / coin.Length)

/// Those here who are not of the party and could have given it, also one who comes on this page.
let private givers (start: World) (after: World) =
    World.present start @ World.present after
    |> List.filter (fun person -> not (List.contains person.Id start.Party) && Sheet.canAct person)

let private isGiverNamed (start: World) (after: World) (input: string) =
    givers start after
    |> List.exists (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) input)

let private isBodyHere (world: World) (person: Character) = person.Life = Dead && person.Location = world.PartyLocation

/// The purses and heaps that the coin can be from: made by the answer and left with nobody, or here before it and named by the words.
/// One that a hero has only when nobody is here to give the coin, and it is shared. A worth of 1 gold is no sign, as in `TreasureCoin`.
let private sources (start: World) (after: World) (input: string) (coin: (CharacterId * int) list) =
    let isWithNobody (item: Item) =
        match World.keeperOf after item with
        | None -> Denials.restsAt after Set.empty (Id.item item.Id) = Some start.PartyLocation
        | Some who -> isBodyHere start after.Characters[who]

    let isShared (item: Item) =
        coin.Length > 1
        && (givers start after).IsEmpty
        && World.keeperOf after item |> Option.exists (fun who -> List.contains who start.Party)

    after.Items.Values
    |> Seq.filter (fun item ->
        let isLeft =
            match start.Items.TryFind item.Id with
            | None -> isWithNobody item && isOfCoin item
            | Some was ->
                was.Holder = item.Holder
                && isCoin item
                && Cues.namesThing input item
                && (isWithNobody item || isShared item)
                && not (isGiverNamed start after input)

        isLeft
        && isLive item
        && Worth.treasure item > 1
        && isAllOf (Worth.treasure item) coin
        && after.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer item.Id))
    |> Seq.toList

/// The bodies here that the words name, with that much coin.
let private bodies (start: World) (input: string) (coin: (CharacterId * int) list) =
    let total = coin |> List.sumBy (snd >> int64)

    start.Characters.Values
    |> Seq.filter (fun person ->
        isBodyHere start person
        && int64 person.Purse >= total
        && not (coin |> List.exists (fst >> (=) person.Id))
        && Cues.namesSomeone person.Name (Id.character person.Id) input)
    |> Seq.toList

/// The answer's events with the coin gone from where it was, and what is over with the first of those who share. `start`: the world before them;
/// `refused`: the answer's ops that did not stand. Not for a round page.
let settle (start: World) (input: string) (refused: Op list) (events: Event list) : Event list =
    let coin = unpaid start refused events
    let total = coin |> List.sumBy (snd >> int64)

    let isOwed = Promises.opened start |> List.exists (fun promise -> int64 promise.Amount >= total)

    if coin.IsEmpty || isOwed then
        events
    else
        let after = Evolve.fold start events

        match sources start after input coin with
        | [ source ] ->
            let front = start.Party |> List.find (fun who -> coin |> List.exists (fst >> (=) who))
            let rest = Worth.treasure source - int total

            let isMade event =
                match event with
                | ItemCreated item -> item.Id = source.Id
                | _ -> false

            let given =
                events
                |> List.filter (isMade >> not)
                |> List.map (function
                    | GoldChanged(who, gold) when who = front -> GoldChanged(who, gold + rest)
                    | event -> event)

            if given.Length < events.Length then given else given @ [ ItemDestroyed(source.Id, takenOut) ]
        | [] when not (isGiverNamed start after input) ->
            match bodies start input coin with
            | [ body ] -> events @ [ GoldChanged(body.Id, -(int total)) ]
            | _ -> events
        | _ -> events
