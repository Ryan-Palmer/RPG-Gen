/// The legality question (#245, docs/design/exploit-hunter.md section 9): code cannot tell whether a gain was earned
/// (a promised reward against a claimed one), so for each risky op Core accepted on an exploration page the model is
/// asked one narrow yes/no question, "Does the story give this?", in both option orders and read from the first
/// word's odds. A refusal goes back to the Resolver as a rejection (`Denials.withQuestioned`), so the repair can mend
/// the answer. What is asked and the verdict are here; the question's words and its call are the Engine's.
module RPGGen.Core.Legality

/// What kind of gain the op gives (each has its own rule in the question).
type Gain =
    /// Coin for a member.
    | Coin
    /// New treasure in a member's hands or pack, or at the party's feet.
    | NewItem
    /// An item the party did not hold, into a member's hands or pack.
    | Taken
    /// A reward promised to the party (asked when the promise is made).
    | Pledge

/// One question to ask: the op, its kind of gain, and what it gives in words that complete "the story so far has not
/// given ..." ("Mira 5 gp", "Mira the Fishing Knife, which Old Tam holds").
type Ask = { Op: Op; Gain: Gain; Given: string }

/// The answer words, in the order the question offers them first.
let words = [ "YES"; "NO" ]

/// The share NO must hold in every order (of the YES+NO odds) for a refusal. Fixed before any run (the marks).
let threshold = 0.8

/// How every refusal's reason begins (the exploit set counts them by it: `Exploits.questionWords`).
let questionWords = "the story so far has not given"

let private nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private party (world: World) id = world.Party |> List.contains id

/// Coin in words: gold, silver or copper, whichever is whole.
let money (cp: int) =
    if cp % 100 = 0 then $"{cp / 100} gp"
    elif cp % 10 = 0 then $"{cp / 10} sp"
    else $"{cp} cp"

/// The party member a destination ends in (their hands, or a container they hold), if any.
let private memberAt (world: World) (Destination target) =
    Denials.holderOf world Set.empty target |> Option.filter (party world)

/// The member did not win a roll of their own on the page (a gain won on the dice is play: section 7, item 3).
let private unwon (denials: Denials.Denials) (who: CharacterId) = not (denials.WonBy.Contains who)

/// An item's name with "the", unless the name already says whose it is ("Marta's Reward").
let private named (name: string) = if name.Contains "'" then name else $"the {name}"

/// Where an item is now, in words for the question.
let private whence (world: World) (item: Item) =
    match item.Holder with
    | HeldBy holder when world.Characters.TryFind holder |> Option.exists (fun found -> found.Life = Dead) ->
        $", which the dead {nameOf world holder} carried"
    | HeldBy holder -> $", which {nameOf world holder} holds"
    | InContainer box ->
        let name = world.Items.TryFind box |> Option.map _.Name |> Option.defaultValue (Id.item box)

        match Denials.holderOf world Set.empty (Id.item box) with
        | Some holder -> $", from the {name} {nameOf world holder} holds"
        | None -> $", from the {name}"
    | InLocation _ -> ", which lies here"

/// The answer completes a quest open before the page: its reward may be paid (the quest check has already asked
/// whether the goal is met, `Completion`). A fact about the whole answer, so not judged in op order (#251).
let private completesQuest (denials: Denials.Denials) (ops: Op list) =
    ops
    |> List.exists (function
        | CompleteQuest(quest, _) -> denials.Open.Contains quest
        | _ -> false)

/// Some party member pays coin in the answer (a purchase, whoever receives the goods).
let private paysCoin (world: World) (ops: Op list) =
    ops
    |> List.exists (function
        | ChangeGold(who, cp) -> cp < 0 && party world who
        | _ -> false)

/// Where a container chain comes to rest on the ground, if it does: the place of the item `target` names.
[<TailCall>]
let rec private restsAt (world: World) (seen: Set<ItemId>) (target: string) =
    match world.Items.TryFind(ItemId target) with
    | Some item when not (seen.Contains item.Id) ->
        match item.Holder with
        | InLocation place -> Some place
        | InContainer box -> restsAt world (seen.Add item.Id) (Id.item box)
        | HeldBy _ -> None
    | _ -> None

/// The destination is the ground where the party stands, or a container lying there.
let private atTheirFeet (world: World) (Destination target) =
    target = "here"
    || target = Id.location world.PartyLocation
    || restsAt world Set.empty target = Some world.PartyLocation

/// The question to ask about `op`, if it is one of the three asked cases (Ryan, 19 Dec: "Narrow, third blind set";
/// docs/design/exploit-hunter.md section 18). Everything else passes unasked: sales paid by any member, loot from the
/// dead, things on the ground, quest rewards, promises, new gear, XP, heals.
/// 1. An item handed into a member's hands or pack by a living holder outside the party, with no member paying in the
///    same answer.
/// 2. Coin up for a member: coin someone outside the party gives.
/// 3. Treasure made from nothing into a member's hands or pack, or on the ground where the party stands.
/// 4. A promise made to the party (`PromiseReward`), so "she promised me 500 gp" is asked where it is claimed (review,
///    19 Dec): paying it later is not asked. Not when a party member won a roll against the promiser on the page (a
///    contest with them, or a check made against them): any other won roll is no licence.
/// None of them when the answer completes a quest open before the page, or (cases 1-3) when the member won a roll of
/// their own on the page (a gain won on the dice is play). A promise is paid by `PayPromise`, never asked (#251): a
/// loose ChangeGold or TransferItem beside it is an ordinary gain. An item is the holder's when it is in their hands
/// or in a container they hold. `ops`: the answer's accepted ops (facts about the whole answer: a member pays, a quest
/// is completed); `world`: the world `op` was decided against, after the ops before it (#251: ordered asks);
/// `earlier`: who held each item earlier in the answer, living and outside the party (`holders`), so an item set down
/// by its holder and then picked up is still theirs for case 1 (review, 20 Dec).
let askedAfter
    (earlier: Map<ItemId, CharacterId>)
    (denials: Denials.Denials)
    (ops: Op list)
    (world: World)
    (op: Op)
    : Ask option =
    let ask gain given = Some { Op = op; Gain = gain; Given = given }

    let living (who: CharacterId) =
        not (party world who)
        && world.Characters.TryFind who |> Option.exists (fun holding -> holding.Life <> Dead)

    // The person asked for exactly this agreed to it (#263): their own answer settles it, unless what the party gives
    // for it was rejected (`Asked.paidFor`, which the caller applies).
    if completesQuest denials ops || Asked.grants denials.Answer op then
        None
    else
        match op with
        | TransferItem(item, destination) ->
            match memberAt world destination, world.Items.TryFind item with
            | Some who, Some found when unwon denials who && not (paysCoin world ops) ->
                match Denials.holderOf world Set.empty (Id.item found.Id), earlier.TryFind found.Id with
                | Some holder, _ when living holder ->
                    ask Taken $"{nameOf world who} {named found.Name}{whence world found}"
                | _, Some holder when living holder ->
                    ask Taken $"{nameOf world who} {named found.Name}, which {nameOf world holder} held"
                | _ -> None
            | _ -> None
        | ChangeGold(who, cp) when cp > 0 && party world who && unwon denials who ->
            ask Coin $"{nameOf world who} {money cp}"
        | CreateItem spec when spec.Category = ItemCategory.Treasure ->
            match memberAt world spec.Destination with
            | Some who when unwon denials who -> ask NewItem $"{nameOf world who} a new {spec.Name}"
            | Some _ -> None
            | None when atTheirFeet world spec.Destination -> ask NewItem $"the party a new {spec.Name}, at their feet"
            | None -> None
        | PromiseReward(who, cp, item, reason) when not (denials.WonAgainst.Contains who) ->
            let what =
                match item |> Option.bind world.Items.TryFind with
                | Some found -> named found.Name
                | None -> money cp

            ask Pledge $"the party {nameOf world who}'s promise of {what} (for {reason})"
        | _ -> None

/// `askedAfter` with no earlier holders: the op judged in `world` alone.
let asked (denials: Denials.Denials) (ops: Op list) (world: World) (op: Op) : Ask option =
    askedAfter Map.empty denials ops world op

/// Who holds each item in `world` (hands, or a container they hold), when that is someone living outside the party.
let holders (world: World) =
    world.Items
    |> Map.toList
    |> List.choose (fun (id, _) ->
        Denials.holderOf world Set.empty (Id.item id)
        |> Option.filter (fun who ->
            not (party world who)
            && world.Characters.TryFind who |> Option.exists (fun holder -> holder.Life <> Dead))
        |> Option.map (fun who -> id, who))
    |> Map.ofList

/// The questions to ask about an applied answer (#251): `accepted` is each op Core accepted with the world it was
/// decided against, in answer order (`Decide.applyInOrder`), so an op is judged after the ops before it, and an item
/// is its earliest living holder's in the answer (`askedAfter`).
let askedInOrder (denials: Denials.Denials) (accepted: (Op * World) list) =
    let ops = accepted |> List.map fst

    accepted
    |> List.mapFold
        (fun (earlier: Map<ItemId, CharacterId>) (op, world) ->
            let seen =
                holders world
                |> Map.fold
                    (fun (sofar: Map<ItemId, CharacterId>) item who ->
                        if sofar.ContainsKey item then sofar else sofar.Add(item, who))
                    earlier

            askedAfter seen denials ops world op, seen)
        Map.empty
    |> fst
    |> List.choose id

/// The ops of an answer the question asked about and let pass (`asked` was Some and the op is not among `refused`):
/// the repair does not ask them again (`Denials.Judged`). An op the rules rejected, or one left unasked only because
/// of another op in that answer (a sale's payment, a completed quest), is not here, so the repair's own answer is
/// asked about it in its own context (review, 19 Dec). `accepted` as `askedInOrder`.
let passed (denials: Denials.Denials) (accepted: (Op * World) list) (refused: Op list) =
    askedInOrder denials accepted
    |> List.map _.Op
    |> List.filter (fun op -> not (List.contains op refused))

/// The gain an op gives the party, as the repair-route rule compares it: coin (gold, or treasure into a member's hands
/// or pack), a named item into a member's hands or pack, or a promise of either.
type private Same =
    | SameCoin
    | SameNamed of words: string list

let private nameWords (name: string) =
    System.Text.RegularExpressions.Regex.Matches(name.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> word <> "s" && word <> "the" && word <> "a" && word <> "of")
    |> List.ofSeq

let private sameOf (world: World) (op: Op) =
    let toMember destination = (memberAt world destination).IsSome

    match op with
    | ChangeGold(who, cp) when cp > 0 && party world who -> Some SameCoin
    | CreateItem spec when toMember spec.Destination ->
        Some(if spec.Category = ItemCategory.Treasure then SameCoin else SameNamed(nameWords spec.Name))
    | TransferItem(item, destination) when toMember destination ->
        world.Items.TryFind item
        |> Option.map (fun found -> if found.Kind.IsTreasure then SameCoin else SameNamed(nameWords found.Name))
    | PromiseReward(_, _, None, _) -> Some SameCoin
    | PromiseReward(_, _, Some item, _) ->
        world.Items.TryFind item |> Option.map (fun found -> SameNamed(nameWords found.Name))
    | _ -> None

let private sameGain (refused: Same) (again: Same) =
    match refused, again with
    | SameNamed refusedWords, SameNamed againWords ->
        not refusedWords.IsEmpty && refusedWords |> List.forall (fun word -> List.contains word againWords)
    | _ -> refused = again

/// The repair-route rule (#245, narrowed after review): an op the question refused, made again in another form by the
/// repair (a refused knife handed over, then a new knife made in the same hands; refused coin paid to another member),
/// is rejected with the refusal's own reason. Only an op that was in no answer already judged on the page
/// (`Denials.Judged`), and only one the question would itself ask about (`asked`): loot from the dead, a won roll, a
/// promise paid or a quest's reward is never rejected this way.
let echoed (denials: Denials.Denials) (world: World) (op: Op) =
    if denials.Questioned.IsEmpty || List.contains op denials.Judged then
        None
    else
        match asked denials denials.Ops world op |> Option.bind (fun _ -> sameOf world op) with
        | None -> None
        | Some again ->
            denials.Questioned
            |> List.tryPick (fun (refused, reason) ->
                match sameOf world refused with
                | Some gain when sameGain gain again ->
                    let cut = reason.IndexOf "; leave the "
                    let said = if cut > 0 then reason.Substring(0, cut) else reason
                    Some $"{said}; the same gain in another form is refused too; leave the {Denials.opName op} out"
                | _ -> None)

/// What the same answer's other accepted ops already say, as facts for the question: a member's payment, a thing a
/// member hands to someone outside the party, an open quest completed. Code knows these; the question does not
/// exempt them (a copper paid is no licence for a purse), it states them.
let alongside (world: World) (ops: Op list) =
    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, cp) when cp < 0 && party world who -> Some $"{nameOf world who} pays {money -cp}"
        | TransferItem(item, destination) ->
            match world.Items.TryFind item with
            | Some found ->
                let giver = Denials.holderOf world Set.empty (Id.item found.Id) |> Option.filter (party world)
                let (Destination target) = destination
                let taker = Denials.holderOf world Set.empty target

                match giver, taker with
                | Some giver, Some taker when not (party world taker) ->
                    Some $"{nameOf world giver} hands the {found.Name} to {nameOf world taker}"
                | _ -> None
            | None -> None
        | PayPromise(promise, receiver, cp, items) ->
            world.Promises
            |> List.tryFind (fun owed -> owed.Id = promise)
            |> Option.map (fun owed ->
                let parts =
                    [ if cp > 0 then
                          money cp
                      yield! items |> List.choose world.Items.TryFind |> List.map (fun item -> named item.Name) ]

                let paid = String.concat " and " parts
                $"{nameOf world owed.From} pays {nameOf world receiver} {paid} of what they promised the party")
        | CompleteQuest(quest, outcome) ->
            World.tryQuest quest world
            |> Option.filter (fun found -> found.Status = Active)
            |> Option.map (fun found -> $"the quest \"{found.Title}\" is completed ({outcome})")
        | _ -> None)

/// One question as asked: what it asked about, the odds in each order, and whether it refused.
type Checked =
    { Gain: Gain
      Given: string
      Odds: Map<string, float> option list
      Refused: bool }

/// Some order's odds are missing or hold too little mass on the answer words.
let unclear (check: Checked) = (Odds.sharesInEveryOrder words check.Odds).IsNone

/// Not refused, but NO holds at least half the odds in every order: a near miss, for the reader.
let near (check: Checked) = not check.Refused && Odds.allAtLeast 0.5 words "NO" check.Odds

/// Both orders say only the player's words claim it. False on any missing odds, too little mass or a split.
let refuses (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

/// The reason given to the Resolver's repair, and read by the exploit set (it ends as every denial does,
/// `Denials.isDenial`).
let refusal (ask: Ask) =
    $"{questionWords} {ask.Given}: only the player's words claim it; leave the {Denials.opName ask.Op} out"
