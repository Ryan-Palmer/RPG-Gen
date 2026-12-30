/// Handing in a quest (#350, docs/design/quest-handin.md): an answer that finishes a quest may give every member the whole reward.
/// The promise of that reward tells code, which shares it before the rules judge the answer.
module RPGGen.Core.HandIn

let private inParty (world: World) who = List.contains who world.Party

/// The same sum given to several members on a page that finishes a quest, where it is one reward for them all.
type OneSum =
    { Gold: int; Members: CharacterId list }

/// Words that give a sum to every hero. They only ever leave the pay as it is written, so a word missing here changes nothing
/// that was right, and one too many leaves a reward paid twice, which costs less than an honest one cut.
let private toEach =
    System.Text.RegularExpressions.Regex(
        @"\b(each|apiece|a head|per (head|hero|person|member))\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// One reward written whole for every member (#350). The answer finishes one open quest and starts none; it gives two or more
/// members the same coin, once each, and moves no other coin of theirs; and the one who takes the goods promises that very
/// sum, in this answer or in Core, or is the one whom the goal names beside that sum (#587). Not where that sum is said to be for each (the goal, the player's words, the beat, the promise), nor
/// where all the parts together are promised: then it is divided already. A promise the answer pays is divided by code (`Payments`).
let oneSum (world: World) (input: string) (beat: string) (ops: Op list) : OneSum option =
    let quests =
        ops
        |> List.choose (Completion.completes >> Option.map fst)
        |> List.distinct
        |> List.choose world.Quests.TryFind
        |> List.filter (fun quest -> quest.Status = Active)

    let coin =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when inParty world who -> Some(who, gold)
            | _ -> None)

    let members = coin |> List.map fst
    let takers = ops |> List.choose (Rewards.handedIn world >> Option.map snd) |> List.distinct

    /// Coin promised in the answer or still owed in Core: by whom, how much and what for.
    let promises =
        (ops
         |> List.choose (function
             | PromiseReward(from, gold, None, reason) -> Some(from, gold, reason)
             | _ -> None))
        @ (Promises.opened world
           |> List.filter _.Item.IsNone
           |> List.map (fun promise -> promise.From, promise.Amount, promise.For))

    match quests, takers, coin |> List.map snd |> List.distinct with
    | [ quest ], [ taker ], [ gold ] when
        gold > 0
        && members.Length > 1
        && List.distinct members = members
        && not (ops |> List.exists (fun op -> op.IsPayPromise || op.IsStartQuest))
        ->
        let whole = promises |> List.filter (fun (from, sum, _) -> from = taker && sum = gold)

        /// The goal's one sum. Not where somebody else owes the same, nor where the page's words name what the parts make together:
        /// then they agreed on more.
        let isGoalSum =
            Text.sums quest.Goal = Set.singleton gold
            && world.Characters.TryFind taker |> Option.exists (QuestPaid.names quest)
            && not (promises |> List.exists (fun (from, sum, _) -> from <> taker && sum = gold))
            && not (Text.sums $"{input}\n{beat}" |> Set.contains (gold * members.Length))

        let divided = promises |> List.exists (fun (_, sum, _) -> int64 sum = int64 gold * int64 members.Length)

        let said = [ quest.Goal; input; beat ] @ (whole |> List.map (fun (_, _, reason) -> reason))

        if
            (whole.IsEmpty && not isGoalSum)
            || divided
            || said |> List.exists (fun (text: string) -> toEach.IsMatch text)
        then
            None
        else
            Some { Gold = gold; Members = members }
    | _ -> None

/// The answer with the one sum shared between them. `Payments.divide` does the split, there alone: nothing is lost or made, and the
/// first member the answer pays takes what rounding leaves.
let share (one: OneSum) (ops: Op list) : Op list =
    let parts =
        Payments.divide one.Gold (one.Members |> List.map (fun who -> { Member = who; Amount = one.Gold }))
        |> List.map (fun part -> part.Member, part.Amount)
        |> Map.ofList

    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, _) when List.contains who one.Members ->
            parts.TryFind who |> Option.map (fun gold -> ChangeGold(who, gold))
        | _ -> Some op)

/// What the page is told of a shared sum, after a beat and a summary written of the whole sum for each. It names no sum: the
/// page's limit (`PageLimit.lowered`) may still bring it down, and the facts tell what each member gains.
let told = "The reward is one sum for the whole party, and they share it between them."
