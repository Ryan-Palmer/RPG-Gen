/// A quest whose own goal says what is handed in, to whom and for how much is finished and paid by code (#587): once the thing
/// is in the giver's hands, or the giver has paid their promise whole, the job is done and no question is asked about it; and the
/// reward is the sum that the goal names, once.
module RPGGen.Core.QuestPaid

open System.Text.RegularExpressions

let private inParty (world: World) who = List.contains who world.Party

let names (quest: Quest) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) quest.Goal

/// The party's things that the goal means: every word of the thing's name stands in it (a wolf's pelt is not "the wolf"), and
/// of two such things the one that it names more fully (the stolen Brass Lantern, not Bram's own Lantern).
let goods (world: World) (quest: Quest) : Item list =
    let goal = Cues.words quest.Goal

    let named =
        world.Items.Values
        |> Seq.map (fun item -> item, Cues.words item.Name)
        |> Seq.filter (fun (item, own) ->
            not own.IsEmpty
            && Set.isSubset own goal
            && (Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (inParty world)))
        |> Seq.toList

    let fullest = named |> List.map (fun (_, own) -> own.Count) |> List.fold max 0

    named |> List.filter (fun (_, own) -> own.Count = fullest) |> List.map fst

/// The one whom the answer hands the quest's own thing, if the goal names them.
let private taker (world: World) (quest: Quest) (ops: Op list) =
    let goods = goods world quest |> List.map _.Id

    ops
    |> List.choose (Rewards.handedIn world)
    |> List.tryPick (fun (item, who) ->
        world.Characters.TryFind who
        |> Option.filter (fun person -> List.contains item goods && names quest person))

/// The answer pays a promise whole, of somebody whom the goal names.
let private isPaid (world: World) (quest: Quest) (ops: Op list) =
    Promises.opened world
    |> List.exists (fun promise ->
        let paid =
            ops
            |> List.sumBy (function
                | PayPromise(id, _, gold, _) when id = promise.Id -> int64 gold
                | _ -> 0L)

        promise.Amount > 0
        && paid >= int64 promise.Amount
        && world.Characters.TryFind promise.From |> Option.exists (names quest))

/// Code knows that this quest ends in the answer, whatever the beat says of it. A payment ahead of the goods is no end:
/// then the party still holds what the goal names.
let isDone (world: World) (ops: Op list) (quest: Quest) =
    not (World.isJob world quest.Id)
    && ((taker world quest ops).IsSome || (isPaid world quest ops && (goods world quest).IsEmpty))

/// The player turns the reward down, or asks for a part of it.
let private otherTerms =
    Regex(
        @"\b(won['’]t|will not|do(es)? not|don['’]t|doesn['’]t|refuses?|declines?|keep (your|his|her|their|the) (gold|coin|money|purse|reward)|no (gold|coin|reward|payment|money)|for free|nothing in return|half|instead)\b",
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
/// other sum. The coin that the answer moves, or a promise in place of it, only shows that the giver pays: the Resolver
/// gives the whole to each hero, or takes it from them, or only promises it.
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
            let isGiven = not coins.IsEmpty

            let isOtherwise =
                isRight
                || givesWorth
                || owes
                || otherTerms.IsMatch input
                || not (coins |> List.forall isOfReward)
                || (not toEach && (HandIn.isToEach input || HandIn.isToEach beat))
                || (not isGiven && (not (ops |> List.exists isPromise) || later.IsMatch beat))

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

/// The player's words claim what was promised, and hold no word of a trick.
let private claims =
    Regex(
        @"\b(promis\w*|owe[sd]?|agreed|our (reward|pay|payment|due|share)|their (reward|pay|payment|due))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private trick =
    Regex(
        @"\b(steal\w*|snatch\w*|swip\w+|palm\w*|pickpocket\w*|pick\w* (his|her|their|the) pocket|lift\w*|filch\w*|pinch\w*|sneak\w*|slip\w*|secret\w*|quietly|unseen|unnoticed|before (he|she|they) (can|notices?|sees?)|while (he|she|they))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Taking what somebody here promised the party is no theft (#587): no dice, and the answer says whether they give it. Only a
/// contest of skilled hands against the very one who owes coin, where the words claim it and tell of no trick.
let taking (world: World) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let owes who = Promises.opened world |> List.exists (fun promise -> promise.From = who)

    if claims.IsMatch input && not (trick.IsMatch input) then
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Contest(SkillCheck SleightOfHand, who, _) when inParty world action.Actor && owes who ->
                { Actor = action.Actor
                  Intent = $"asks for what {world.Characters[who].Name} promised them and holds out a hand for it"
                  Kind = NoRoll "it was promised to them: no theft" }
            | _ -> action)
    else
        actions
