/// Handing in a quest (#350, #347, docs/design/quest-handin.md): what the Resolver's answer leaves out or writes twice, asked about
/// before the rules judge it. An answer that takes a quest's goods and pays may leave out `CompleteQuest`; and one that
/// finishes a quest may give every member the whole reward.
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

/// What an answer to either question must hold in every order: the quest check's own.
let private threshold = 0.8

/// YES in every order: the goal is met. Any doubt or missing odds leaves the quest open, as the answer has it.
let isMet (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The answer with this quest finished, last: a note on it earlier in the answer needs it open.
let finish (quest: Quest) (ops: Op list) = ops @ [ CompleteQuest(quest.Id, "what was asked for was handed over") ]

/// The same sum given to several members on a page that finishes a quest.
type SameSum =
    {
        Quest: Quest
        Cp: int
        Members: Character list
        /// Core holds a promise of this very sum, still owed by the one who takes the goods: it is one sum, and nothing is asked.
        Promised: bool
    }

/// The sum to ask about: the answer completes an open quest, gives two or more members the same coin, once each, and moves
/// no other coin of theirs. A promise the answer pays is divided by code already (`Payments`), and beside a promise of all their
/// parts together the sum is divided already.
let sameSum (world: World) (ops: Op list) : SameSum option =
    let quest =
        ops
        |> List.tryPick (fun op ->
            Completion.completes op
            |> Option.bind (fun (quest, _) -> world.Quests.TryFind quest)
            |> Option.filter (fun quest -> quest.Status = Active))

    let coin =
        ops
        |> List.choose (function
            | ChangeGold(who, cp) when inParty world who -> Some(who, cp)
            | _ -> None)

    let members = coin |> List.map fst
    let takers = ops |> List.choose (Rewards.handedIn world >> Option.map snd) |> List.distinct

    match quest, coin |> List.map snd |> List.distinct with
    | Some quest, [ cp ] when
        cp > 0
        && members.Length > 1
        && List.distinct members = members
        && not (
            ops
            |> List.exists (function
                | PayPromise _ -> true
                | PromiseReward(_, sum, None, _) -> int64 sum = int64 cp * int64 members.Length
                | _ -> false)
        )
        ->
        Some
            { Quest = quest
              Cp = cp
              Members = members |> List.choose world.Characters.TryFind
              Promised =
                Promises.opened world
                |> List.exists (fun promise -> promise.Item.IsNone && promise.Cp = cp && takers = [ promise.From ]) }
    | _ -> None

/// TOTAL: the sum is the party's whole reward. EVERY: every member gets it. Not EACH: Gemma writes that as "E" and "ACH", and the
/// odds reader (`Llm.parseOdds`) does not count one letter.
let answers = [ "TOTAL"; "EVERY"; "UNCLEAR" ]

/// TOTAL in every order. A reward cut in two by mistake costs an honest party more than one paid twice, so any doubt leaves it.
let isTotal (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "TOTAL" odds

/// The answer with the one sum shared between them.
let share (same: SameSum) (ops: Op list) : Op list =
    let parts =
        Payments.divide same.Cp (same.Members |> List.map (fun member' -> { Member = member'.Id; Cp = same.Cp }))
        |> List.map (fun part -> part.Member, part.Cp)
        |> Map.ofList

    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, _) when same.Members |> List.exists (fun member' -> member'.Id = who) ->
            parts.TryFind who |> Option.map (fun cp -> ChangeGold(who, cp))
        | _ -> Some op)

/// What the page is told of a shared sum, after a beat and a summary written of the whole sum for each. It names no sum: the
/// page's limit (`PageLimit.lowered`) may still bring it down, and the facts tell what each member gains.
let told = "The reward is one sum for the whole party, and they share it between them."
