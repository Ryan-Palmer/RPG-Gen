/// A quest whose own goal says what is handed in, to whom and for how much is finished and paid by code (#587): once the thing
/// is in the giver's hands, or the giver has paid their promise whole, the job is done and no question is asked about it; and the
/// reward is the sum that the goal names, once.
module RPGGen.Core.QuestPaid

open System.Text.RegularExpressions

let private inParty (world: World) who = List.contains who world.Party

let names (quest: Quest) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) quest.Goal

/// The things there are: one that is destroyed is kept with a tag, and nobody has it.
let private things (world: World) = world.Items.Values |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed"))

/// The things that the goal means: every word of the thing's name stands in it (a wolf's pelt is not "the wolf"), and the goal
/// names no other thing more fully (the stolen Brass Lantern, not Bram's own Lantern).
let private named (world: World) (quest: Quest) : Item list =
    let goal = Cues.words quest.Goal

    let named =
        things world
        |> Seq.map (fun item -> item, Cues.words item.Name)
        |> Seq.filter (fun (_, own) -> not own.IsEmpty && Set.isSubset own goal)
        |> Seq.toList

    named
    |> List.filter (fun (_, own) -> not (named |> List.exists (fun (_, other) -> Set.isProperSubset own other)))
    |> List.map fst

let private isHeld (world: World) (item: Item) =
    Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (inParty world)

/// Those of them that the party holds.
let goods (world: World) (quest: Quest) : Item list = named world quest |> List.filter (isHeld world)

/// The party's things that have to do with the quest, its goods or proof of the deed (the wolf's pelt).
let proofs (world: World) (quest: Quest) : Item list =
    things world
    |> Seq.filter (fun item -> isHeld world item && Cues.namesThing $"{quest.Title} {quest.Goal}" item)
    |> Seq.toList

/// The one whom the answer hands everything that the goal means, if the goal names them.
let private taker (world: World) (quest: Quest) (ops: Op list) =
    let handed = ops |> List.choose (Rewards.handedIn world)

    match named world quest with
    | [] -> None
    | things ->
        World.present world
        |> List.tryFind (fun person ->
            names quest person && things |> List.forall (fun item -> List.contains (item.Id, person.Id) handed))

/// The answer pays whole the one promise of somebody whom the goal names, and the party holds proof of the deed.
let private isPaid (world: World) (quest: Quest) (ops: Op list) =
    let paid (promise: Promise) =
        ops
        |> List.sumBy (function
            | PayPromise(id, _, gold, _) when id = promise.Id -> int64 gold
            | _ -> 0L)

    not (proofs world quest).IsEmpty
    && Promises.opened world
       |> List.groupBy _.From
       |> List.exists (function
           | from, [ promise ] ->
               promise.Amount > 0
               && paid promise >= int64 promise.Amount
               && world.Characters.TryFind from |> Option.exists (names quest)
           | _ -> false)

/// Everything goes to the one person whom the goal names, and the party is paid in the same answer. A goal that names two people,
/// or a thing given with no pay, may ask for more: then the quest question is asked.
let private isBought (world: World) (quest: Quest) (ops: Op list) =
    let named =
        world.Characters.Values
        |> Seq.filter (fun person -> not (inParty world person.Id) && names quest person)
        |> Seq.length

    let isPaidFor =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> inParty world who && gold > 0
            | PayPromise _ -> true
            | _ -> false)

    named = 1 && isPaidFor && (taker world quest ops).IsSome

/// Code knows that this quest ends in the answer, whatever the beat says of it. A payment ahead of the goods is no end:
/// then the party still holds what the goal names, or has nothing to show.
let isDone (world: World) (ops: Op list) (quest: Quest) =
    not (World.isJob world quest.Id)
    && (isBought world quest ops || (isPaid world quest ops && (named world quest).IsEmpty))

/// The player turns the reward down, or asks for a part of it.
let private otherTerms =
    Regex(
        @"\b(won['’]t|will not|do(es)? not|don['’]t|doesn['’]t|refuses?|declines?|keep (your|his|her|their|the) (gold|coin|money|purse|reward)|no (gold|coin|reward|payment|money)|for free|nothing in return|half|instead|rest|remaining|remainder|balance)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The goal says that its sum is paid to the party: only then is coin that goes the other way the answer's slip, and not a debt that
/// they bring.
let private isPay =
    Regex(
        @"\b(for|pays?|reward of|earns?)\s+(\w+\s+)?\d+\s*(gold|gp)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The giver puts the pay off: what they promise is then a debt.
let private later =
    Regex(
        @"\b(tomorrow|later|tonight|in the morning|as soon as|come back|return for)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The answer with the goal's reward paid once, and the line that tells the page of it. None where nothing has to change or
/// code cannot tell: another quest, a promise that Core holds, a thing of worth given for it, other terms, or coin of any
/// other sum, or to anybody else. The coin that the answer moves only shows that the giver pays: the Resolver gives the whole to
/// each hero, or takes it from them. What is only promised stays a debt.
let reward (world: World) (input: string) (beat: string) (ops: Op list) : (Op list * string) option =
    let quests =
        ops
        |> List.choose (Completion.completes >> Option.map fst)
        |> List.distinct
        |> List.choose world.Quests.TryFind
        |> List.filter (fun quest -> quest.Status = Active && not (World.isJob world quest.Id))

    match quests with
    | [ quest ] when not (ops |> List.exists (fun op -> op.IsStartQuest || op.IsKeepPromise || op.IsPayPromise)) ->
        match taker world quest ops, Text.sums quest.Goal |> Set.toList, World.heroes world |> List.map _.Id with
        | Some giver, [ sum ], heroes when sum > 0 && not heroes.IsEmpty ->
            let toEach = HandIn.isToEach quest.Goal
            let whole = if toEach then sum * heroes.Length else sum

            let isCoin op =
                match op with
                | ChangeGold(who, _) -> who = giver.Id || inParty world who
                | _ -> false

            let coins =
                ops
                |> List.choose (function
                    | ChangeGold(who, gold) when who = giver.Id || inParty world who -> Some(who, gold)
                    | _ -> None)

            let isPromise op =
                match op with
                | PromiseReward(from, gold, None, _) -> from = giver.Id && (gold = sum || gold = whole)
                | _ -> false

            /// The sum, all of it, or a hero's share of it.
            let isOfReward (_, gold: int) =
                let share = whole / heroes.Length
                gold <> 0 && List.contains (abs gold) [ sum; whole; share; share + 1 ]

            let gained = coins |> List.filter (fst >> inParty world) |> List.map snd

            let isRight = gained |> List.forall (fun gold -> gold > 0) && List.sum gained = whole

            let givesWorth =
                ops
                |> List.exists (function
                    | CreateItem { Category = ItemCategory.Treasure } -> true
                    | TransferItem(item, _) -> Promises.holds world giver.Id item
                    | _ -> false)

            let owes = Promises.opened world |> List.exists (fun promise -> promise.From = giver.Id)

            /// Coin to somebody else, or both to and from the party: more than the reward moves.
            let isMore =
                ops
                |> List.exists (function
                    | ChangeGold(who, gold) -> gold > 0 && who <> giver.Id && not (inParty world who)
                    | _ -> false)
                || (gained |> List.exists (fun gold -> gold > 0) && gained |> List.exists (fun gold -> gold < 0))

            let isOtherwise =
                isRight
                || givesWorth
                || owes
                || otherTerms.IsMatch input
                || not (coins |> List.forall isOfReward)
                || (not toEach && (HandIn.isToEach input || HandIn.isToEach beat))
                || coins.IsEmpty
                || isMore
                || later.IsMatch beat
                || (not (isPay.IsMatch quest.Goal)
                    && coins |> List.exists (fun (who, gold) -> (who = giver.Id) = (gold > 0)))
                || (List.sum gained < whole && ops |> List.exists _.IsPromiseReward)

            if isOtherwise then
                None
            else
                let shares =
                    heroes
                    |> List.map (fun who -> { Member = who; Amount = 0 })
                    |> Payments.divide whole
                    |> List.map (fun share -> ChangeGold(share.Member, share.Amount))

                let kept = ops |> List.filter (fun op -> not (isCoin op || isPromise op))

                Some(
                    kept @ shares,
                    if toEach then
                        $"{giver.Name} pays {sum} gold to each of them, here and now."
                    else
                        $"{giver.Name} pays the {whole} gold here and now: one sum for the whole party, and they share it between them."
                )
        | _ -> None
    | _ -> None
