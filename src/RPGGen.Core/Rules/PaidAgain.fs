/// A reward that was paid is not paid again on a later page (#430, docs/design/paid-twice.md). The promise is closed then, but
/// new coin needs none behind it. Code finds the answer: somebody here has paid the party since it last moved or slept, nobody here owes
/// them anything more, and the answer brings the heroes coin. Coin that is taken back is `TakenBack`'s. A closed question on the player's words
/// then says whether they only speak of that payment. A job is not asked about: once it is over it pays nothing more (`JobClosed`).
module RPGGen.Core.PaidAgain

/// The quests may hold more of this giver's coin than they have paid: another job of theirs, or a goal that names another
/// sum than this one, for all of the heroes if it says "each": those who live, or every member.
let private isMoreToCome (world: World) (person: Character) gold =
    let goals =
        world.Quests.Values
        |> Seq.map _.Goal
        |> Seq.filter (Cues.namesSomeone person.Name (Id.character person.Id))
        |> Seq.toList

    match goals with
    | [] -> false
    | [ goal ] ->
        let counts =
            if (Cues.words goal).Contains "each" then
                [ (Harm.livingHeroes world).Length; world.Party.Length ]
            else
                [ 1 ]

        let sums = Text.sums goal

        not sums.IsEmpty
        && not (sums |> Set.exists (fun sum -> counts |> List.exists (fun count -> sum * count = gold)))
    | _ -> true

/// The rewards in coin that the people here have paid since the party last moved, that day; one of them may have joined it since. `gold`: all of each.
let paid (world: World) : (Promise * Character * int) list =
    let jobs = JobClosed.settledWith world (World.present world) |> List.map _.Asker

    world.Promises
    |> List.choose (fun promise ->
        match world.PaidHere.TryFind promise.Id with
        | Some gold when gold > 0 && not promise.Open && not (List.contains promise.From jobs) ->
            World.present world
            |> List.tryFind (fun person -> person.Id = promise.From && Sheet.canAct person)
            |> Option.map (fun person -> promise, person, gold)
        | _ -> None)

/// Half of what somebody paid, or more, comes to the heroes: a tip or a small sale is less.
let private isAsMuch (paid: (Promise * Character * int) list) (change: int64) =
    paid |> List.exists (fun (_, _, gold) -> change * 2L >= int64 gold)

/// A thing goes from a hero to somebody else, or comes to a hero: a sale, a purchase or a find. Not the pelt that goes along with
/// the reward (a quest names it), and not what a hero is "given" by himself or another hero.
let private isTrade (world: World) (op: Op) =
    let isHeros target =
        Denials.holderOf world Set.empty target |> Option.map (fun who -> List.contains who world.Party)

    match op with
    | TransferItem(item, Destination target) ->
        let isOurs = isHeros (Id.item item) |> Option.defaultValue false

        isHeros target |> Option.exists (fun isTheirs -> isTheirs <> isOurs)
        && not (
            world.Items.TryFind item
            |> Option.exists (fun item ->
                world.Quests.Values |> Seq.exists (fun quest -> Cues.namesThing $"{quest.Title} {quest.Goal}" item))
        )
    | CreateItem item ->
        let (Destination target) = item.Destination
        isHeros target = Some true
    | _ -> false

/// The rewards that an answer may pay again: those of `paid`, when the heroes come out of it with about as much
/// coin as was paid, and no trade and no other giver, quest or promise is in it. A share between them comes to nothing.
let asked (world: World) (ops: Op list) =
    let paid = paid world
    let isPayer who = paid |> List.exists (fun (_, person, _) -> person.Id = who)

    let isOnlyPaid op =
        match op with
        | ChangeGold(who, _) -> List.contains who world.Party || isPayer who
        | StartQuest _
        | PromiseReward _ -> false
        | TransferItem _
        | CreateItem _ -> not (isTrade world op)
        // What is over already brings nothing of its own.
        | CompleteQuest(quest, _) ->
            world.Quests.TryFind quest |> Option.exists (fun quest -> quest.Status <> QuestStatus.Active)
        | PayPromise(id, _, _, _)
        | KeepPromise(id, _, _) -> world.Promises |> List.exists (fun promise -> promise.Id = id && not promise.Open)
        | _ -> true

    // A hero who has not that much gives nothing: the rules refuse it, and the other side of it would be new gold.
    let change =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when List.contains who world.Party ->
                match world.Characters.TryFind who with
                | Some hero when hero.Purse + gold >= 0 -> int64 gold
                | _ -> 0L
            | _ -> 0L)

    let isOwed =
        Promises.opened world
        |> List.exists (fun promise -> World.present world |> List.exists (fun person -> person.Id = promise.From))

    if
        isAsMuch paid change
        && List.forall isOnlyPaid ops
        && not isOwed
        && not (paid |> List.exists (fun (_, person, gold) -> isMoreToCome world person gold))
    then
        paid
    else
        []

/// The words must be in Engine/AnswerWords.fs (#417).
let answers = [ "NEW"; "ENDED" ]

/// A false ENDED takes an honest gain away, which costs more than a reward paid twice.
let isEnded (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 answers "ENDED" odds

/// Why the coin is refused, for the repair. `payers`: each with what they paid.
let reason (payers: (string * int) list) =
    let by = payers |> List.map (fun (name, gold) -> $"{gold} gold by {name}") |> String.concat " and "

    $"the heroes have already been paid this reward on an earlier page ({by}), and the player's words only speak of that payment: nobody gives them coin or treasure for it again. Leave this out, and write the Beat, the Reply and the Summary anew, so that they are answered in words only and no new coin comes in. Only if the words share it between the heroes, write both sides: a minus for the hero who gives, a plus for the hero who gets"

/// What the page is told when the answer pays again all the same.
let told =
    "The heroes speak of their reward. It was paid before and they have it already: nobody hands over any coin now."

/// Does this op leave the page with nothing but words to tell? Then `told` is all of it.
let isOnlyWords (op: Op) =
    match op with
    | SetTag _
    | SetFact _
    | UpdateDescription _
    | UpdateQuest _
    | SetAttitude _ -> true
    | _ -> false

/// The coin of an answer whose page only speaks of a payment that is done (`Denials.Finished`), by position, each with its
/// reason: the payer's side too, or it would be gone. Treasure is refused as well: a repair may bring the coin back as a full
/// purse, and the first answer's ENDED holds for it. `accepted`: as `Promises.duplicates` takes them.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) : (int * string) list =
    match denials.Finished with
    | Some why ->
        let gains = Rewards.gains accepted

        // What the heroes give in the same answer: a share between them comes to nothing, and stands.
        let given =
            accepted
            |> List.sumBy (function
                | _, ChangeGold(who, gold), world when gold < 0 && List.contains who world.Party -> int64 gold
                | _ -> 0L)

        let change = (gains |> List.sumBy _.Gold) + given

        let isPaidAgain =
            accepted |> List.tryHead |> Option.exists (fun (_, _, world) -> isAsMuch (paid world) change)

        let gains = gains |> List.map _.At

        accepted
        |> List.choose (fun (index, op, _) ->
            if isPaidAgain && (op.IsChangeGold || List.contains index gains) then Some(index, why) else None)
    | None -> []
