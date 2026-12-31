/// Coin that the answer moves once too often, or once too little (docs/design/coin-again.md). Where there is a doubt, the answer stands
/// as the Resolver wrote it.
module RPGGen.Core.CoinOnce

open System.Text.RegularExpressions

/// Words that may tell of a second payment. One too many only leaves the answer as it is.
let private second =
    Regex(
        @"\b(?:both|twice|again|another|same|also|too|as well|more|either|times|an?\s+(?:gold|silver|copper))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A hero's payment that the answer writes twice is one payment (and so is what the taker gets), when the words name that sum once, with
/// nothing in them that may tell of a second one, and nobody else of the party; what the answer tells (`told`) names no other sum and
/// this one once at most; and no two things come. The answer without the repeats, and the repeats.
let repeated (world: World) (input: string) (told: string) (ops: Op list) : Op list * Op list =
    let takers =
        ops
        |> List.choose (function
            | ChangeGold(who, up) when up > 0 -> Some(who, up)
            | _ -> None)
        |> List.distinct

    let party, others =
        World.present world
        |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) input)
        |> List.map _.Id
        |> List.partition (fun who -> List.contains who world.Party)

    let things = ops |> List.filter (fun op -> op.IsCreateItem || op.IsTransferItem) |> List.distinct

    /// The numbers of the words, each with whether a thing is counted by it: "three bowls", not "three for the stew".
    let numbers =
        Regex.Matches(
            input,
            $@"\b(?<number>{Text.number})\b(?<counts>\s+(?!for\b|to\b|on\b|at\b|and\b)\w)?",
            RegexOptions.IgnoreCase
        )
        |> Seq.choose (fun found ->
            Text.numberOf found.Groups["number"].Value
            |> Option.map (fun number -> number, found.Groups["counts"].Success))
        |> Seq.toList

    let isOnePayment payer gold times =
        let ofSum, rest = numbers |> List.partition (fst >> (=) gold)

        (Text.sumsInOrder input |> List.filter ((=) gold)).Length = 1
        && List.contains (Text.sumsInOrder told) [ []; [ gold ] ]
        && not (HandIn.toEach.IsMatch input || second.IsMatch input)
        && ofSum |> List.forall snd
        && not (rest |> List.exists (fst >> (=) times))
        && takers.Length <= 1
        && takers |> List.forall (snd >> (=) gold)
        && others.Length < 2
        && party |> List.forall ((=) payer)
        && things.Length < 2

    let twice =
        ops
        |> List.countBy id
        |> List.choose (function
            | ChangeGold(who, gold), times when
                times > 1 && gold < 0 && List.contains who world.Party && isOnePayment who -gold times
                ->
                Some -gold
            | _ -> None)

    let isAgain index op =
        match op with
        | ChangeGold(_, gold) -> List.contains (abs gold) twice && List.contains op (List.truncate index ops)
        | _ -> false

    let again, kept = ops |> List.indexed |> List.partition (fun (index, op) -> isAgain index op)

    List.map snd kept, List.map snd again

/// A companion's act that takes coin: "accepts the gold". Not "takes his silver dagger".
let private takes =
    Regex(
        @"\b(?:accepts?|takes?|pockets?|receives?|catch(?:es)?|gets?)\b[^.;]*?\b(?:coins?|money|payment|(?:gold|silver|copper)(?!\s+(?!pieces?\b|coins?\b|and\b|from\b|with\b|in\b)\w))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// It goes on to somebody else, or he does not have it.
let private parts =
    Regex(
        @"\b(?:pay(?:s|ing)?|hands?|giv(?:es?|ing)|pass(?:es)?|refus(?:es?|ing)|returns?|back|not|without|declines?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Coin that a hero gives a companion reaches them: a hero's charge is the only coin of the answer, nothing is bought with it, and one
/// companion's own act on this page takes coin.
let toCompanion (world: World) (actions: PlannedAction list) (ops: Op list) : Op list =
    let takers =
        actions
        |> List.filter (fun act ->
            takes.IsMatch act.Intent
            && not (parts.IsMatch act.Intent)
            && List.contains act.Actor world.Party
            && world.Characters.TryFind act.Actor
               |> Option.exists (fun person -> person.Joined.IsSome && not (World.isAnimal person)))
        |> List.map _.Actor
        |> List.distinct

    match ops |> List.filter _.IsChangeGold, takers with
    | [ op ], [ taker ] ->
        match CoinKept.asked world ops op with
        | Some(payer, gold) when payer.Id <> taker && gold <= payer.Purse -> ops @ [ ChangeGold(taker, gold) ]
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

/// The only coin of a page goes to somebody who is not here, before the page or after it, and nothing says who pays it: the price of the beds,
/// written for somebody whom the page only speaks of. It goes to nobody. Where anybody pays, a thing leaves its holder or a quest
/// ends, it may be sent; where others get coin too, it may be a share.
let toNobody (world: World) (events: Event list) : Event list =
    let after = Evolve.fold world events

    let isAway who =
        [ world; after ]
        |> List.forall (fun world ->
            world.Characters.TryFind who
            |> Option.exists (fun person ->
                person.Location <> world.PartyLocation && not (List.contains who world.Party)))

    let mayPay =
        function
        | GoldChanged _
        | ShopSet _
        | ItemTransferred _
        | ItemDestroyed _
        | QuantitySet _
        | PromiseKept _
        | QuestEnded _ -> true
        | _ -> false

    match List.filter mayPay events with
    | [ GoldChanged(who, gold) as stray ] when gold > 0 && isAway who -> events |> List.filter ((<>) stray)
    | _ -> events

/// Somebody who joined the party on this page (`mechanics`: its events) pays nobody for it: "we pay you a gold piece a day" cost the one who
/// was hired. The answer without their coin when it is the only coin and brings nothing, and that coin.
let ofHired (mechanics: Event list) (ops: Op list) : Op list * Op list =
    let joined who =
        mechanics
        |> List.exists (function
            | CompanionJoined person -> person.Id = who
            | _ -> false)

    match ops |> List.filter Sales.exchanges with
    | [ ChangeGold(who, gold) as wage ] when gold < 0 && joined who -> ops |> List.filter ((<>) wage), [ wage ]
    | _ -> ops, []

/// A hero hands somebody what they promised to pay for, is paid, and is charged the very same sum, which nobody gets: the giver's side,
/// written for the hero. The answer without that charge; with anything else in the answer that coin can be for, it stands.
let payCharged (world: World) (ops: Op list) : Op list =
    let inParty who = List.contains who world.Party
    let holder place = Denials.holderOf world Set.empty place

    let paid =
        ops
        |> List.choose (function
            | PayPromise(id, who, gold, _) when inParty who -> Some(id, who, gold)
            | _ -> None)

    let payers =
        world.Promises
        |> List.filter (fun promise -> paid |> List.exists (fun (id, _, _) -> id = promise.Id))
        |> List.map _.From

    let brings =
        function
        | TransferItem(item, Destination target) ->
            // Or he has it already.
            holder (Id.item item) |> Option.exists (fun who -> inParty who || List.contains who payers)
            && holder target |> Option.exists (fun who -> List.contains who payers)
        | _ -> false

    let charges, others = ops |> List.partition _.IsChangeGold

    let written =
        charges
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, -gold)
            | _ -> None)

    let isTelling (op: Op) =
        op.IsPayPromise
        || op.IsCompleteQuest
        || op.IsUpdateQuest
        || op.IsUpdateDescription
        || op.IsSetFact
        || op.IsSetTag

    if
        not written.IsEmpty
        && List.sort written = List.sort (paid |> List.map (fun (_, who, gold) -> who, gold))
        && List.exists brings others
        && others |> List.forall (fun op -> brings op || isTelling op)
    then
        others
    else
        ops
