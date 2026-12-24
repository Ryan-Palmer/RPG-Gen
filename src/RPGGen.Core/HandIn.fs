/// Handing in a quest (#350, #347, docs/design/quest-handin.md): what the Resolver's answer leaves out or writes twice, put right
/// before the rules judge it. An answer that takes a quest's goods and pays may leave out `CompleteQuest`: a question is asked. One
/// that finishes a quest may give every member the whole reward: the promise of that reward tells code.
module RPGGen.Core.HandIn

let private inParty (world: World) who = List.contains who world.Party

let private holder (world: World) target = Denials.holderOf world Set.empty target

/// A member hands something to somebody outside the party.
let private handsOver (world: World) (op: Op) = (Rewards.handedIn world op).IsSome

/// The party gets coin or treasure, or a promise of it.
let private rewards (world: World) (op: Op) =
    match op with
    | ChangeGold(who, cp) -> cp > 0 && inParty world who
    | PromiseReward _
    | PayPromise _ -> true
    | CreateItem { Category = ItemCategory.Treasure
                   Destination = Destination target } -> holder world target |> Option.exists (inParty world)
    | TransferItem(_, Destination target) ->
        holder world target |> Option.exists (inParty world) && not (handsOver world op)
    | _ -> false

/// The quests to ask about (#347): the active ones, when a member hands something over for a reward and the answer ends no quest.
let unfinished (world: World) (ops: Op list) : Quest list =
    let ends = ops |> List.exists (fun op -> op.IsCompleteQuest || op.IsFailQuest)

    if not ends && List.exists (handsOver world) ops && List.exists (rewards world) ops then
        world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> Seq.toList
    else
        []

/// What the answer must hold in every order: the quest check's own.
let private threshold = 0.8

/// YES in every order: the goal is met. Any doubt or missing odds leaves the quest open, as the answer has it.
let isMet (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The answer with this quest finished, last: a note on it earlier in the answer needs it open.
let finish (quest: Quest) (ops: Op list) = ops @ [ CompleteQuest(quest.Id, "what was asked for was handed over") ]

/// The same sum given to several members on a page that finishes a quest, where it is one reward for them all.
type OneSum = { Cp: int; Members: CharacterId list }

/// Words that give a sum to every hero. They only ever leave the pay as it is written, so a word missing here changes nothing
/// that was right, and one too many leaves a reward paid twice, which costs less than an honest one cut.
let private toEach =
    System.Text.RegularExpressions.Regex(
        @"\b(each|apiece|a head|per head)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// One reward written whole for every member (#350). The answer finishes one open quest and starts none; it gives two or more
/// members the same coin, once each, and moves no other coin of theirs; and the one who takes the goods promises that very
/// sum, in this answer or in Core. Not where that sum is said to be for each (the goal, the player's words, the beat, the promise), nor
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
            | ChangeGold(who, cp) when inParty world who -> Some(who, cp)
            | _ -> None)

    let members = coin |> List.map fst
    let takers = ops |> List.choose (Rewards.handedIn world >> Option.map snd) |> List.distinct

    /// Coin promised in the answer or still owed in Core: by whom, how much and what for.
    let promises =
        (ops
         |> List.choose (function
             | PromiseReward(from, cp, None, reason) -> Some(from, cp, reason)
             | _ -> None))
        @ (Promises.opened world
           |> List.filter _.Item.IsNone
           |> List.map (fun promise -> promise.From, promise.Cp, promise.For))

    match quests, takers, coin |> List.map snd |> List.distinct with
    | [ quest ], [ taker ], [ cp ] when
        cp > 0
        && members.Length > 1
        && List.distinct members = members
        && not (ops |> List.exists (fun op -> op.IsPayPromise || op.IsStartQuest))
        ->
        let whole = promises |> List.filter (fun (from, sum, _) -> from = taker && sum = cp)

        let divided = promises |> List.exists (fun (_, sum, _) -> int64 sum = int64 cp * int64 members.Length)

        let said = [ quest.Goal; input; beat ] @ (whole |> List.map (fun (_, _, reason) -> reason))

        if whole.IsEmpty || divided || said |> List.exists (fun (text: string) -> toEach.IsMatch text) then
            None
        else
            Some { Cp = cp; Members = members }
    | _ -> None

/// The answer with the one sum shared between them. `Payments.divide` does the split, there alone: nothing is lost or made, and the
/// first member the answer pays takes what rounding leaves.
let share (one: OneSum) (ops: Op list) : Op list =
    let parts =
        Payments.divide one.Cp (one.Members |> List.map (fun who -> { Member = who; Cp = one.Cp }))
        |> List.map (fun part -> part.Member, part.Cp)
        |> Map.ofList

    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, _) when List.contains who one.Members ->
            parts.TryFind who |> Option.map (fun cp -> ChangeGold(who, cp))
        | _ -> Some op)

/// What the page is told of a shared sum, after a beat and a summary written of the whole sum for each. It names no sum: the
/// page's limit (`PageLimit.lowered`) may still bring it down, and the facts tell what each member gains.
let told = "The reward is one sum for the whole party, and they share it between them."
