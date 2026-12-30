/// A quest's own thing and its reward, where the player's words may not do what the answer takes from them (#587,
/// docs/design/rewards-rest-time.md). The log says when to ask: who holds the thing that the goal names, and who here is to have
/// it. One closed question says what the words do, and only a clear answer changes anything.
module RPGGen.Core.QuestTerms

let private inParty (world: World) who = List.contains who world.Party

type Held =
    {
        Quest: Quest
        Holder: Character
        Item: Item
        Giver: Character
        /// Coin that they still owe the party.
        Promise: Promise option
    }

let private owedBy (world: World) (person: Character) =
    Promises.opened world
    |> List.tryFind (fun promise -> promise.From = person.Id && promise.Item.IsNone)

let private holderOf (world: World) (item: Item) =
    Denials.holderOf world Set.empty (Id.item item.Id)
    |> Option.filter (inParty world)
    |> Option.bind world.Characters.TryFind

let private openQuests (world: World) =
    world.Quests.Values
    |> Seq.filter (fun quest -> quest.Status = Active && not (World.isJob world quest.Id))
    |> List.ofSeq

let private others (world: World) = World.present world |> List.filter (_.Id >> inParty world >> not)

/// Each thing of an open quest that a member holds, with each one here whom the goal names.
let private held (world: World) : Held list =
    [ for quest in openQuests world do
          for item in QuestPaid.goods world quest do
              for giver in others world do
                  match holderOf world item with
                  | Some holder when QuestPaid.names quest giver ->
                      { Quest = quest
                        Holder = holder
                        Item = item
                        Giver = giver
                        Promise = owedBy world giver }
                  | _ -> () ]

let private ends (held: Held) op =
    match op with
    | CompleteQuest(id, _) -> id = held.Quest.Id
    | _ -> false

let private hands (held: Held) op =
    match op with
    | TransferItem(id, Destination target) -> id = held.Item.Id && target = Id.character held.Giver.Id
    | _ -> false

let private pays (world: World) (held: Held) op =
    match op with
    | ChangeGold(who, gold) -> (inParty world who && gold > 0) || (who = held.Giver.Id && gold < 0)
    | PayPromise(id, _, _, _)
    | KeepPromise(id, _, _) -> held.Promise |> Option.exists (fun promise -> promise.Id = id)
    | TransferItem(id, _) -> Promises.holds world held.Giver.Id id
    | _ -> false

/// The coin that the answer brings the party for the quest.
let private gained (world: World) (held: Held) (ops: Op list) =
    ops
    |> List.sumBy (function
        | ChangeGold(who, gold) when inParty world who && gold > 0 -> gold
        | PayPromise(_, _, gold, _) as op when pays world held op -> gold
        | KeepPromise(_, true, _) as op when pays world held op ->
            held.Promise |> Option.map _.Amount |> Option.defaultValue 0
        | _ -> 0)

let private owed (held: Held) = held.Promise |> Option.map _.Amount |> Option.filter (fun gold -> gold > 0)

/// The goal's sum, once or for each hero.
let private isGoalSum (world: World) (held: Held) gold =
    let heroes = (World.heroes world).Length

    Text.sums held.Quest.Goal |> Set.exists (fun sum -> sum > 0 && (gold = sum || gold = sum * heroes))

/// That coin is the whole reward: what they owe, or the goal's sum.
let private isWhole (world: World) (held: Held) (ops: Op list) =
    let gold = gained world held ops

    gold > 0 && (owed held |> Option.exists (fun owed -> gold >= owed) || isGoalSum world held gold)

/// The answer hands a quest's thing to its giver for just the reward, and makes nothing besides: a plain exchange, which nobody need
/// be asked about, whoever the words made act.
let exchanged (world: World) (ops: Op list) : Held option =
    let isFor held =
        let gold = gained world held ops
        gold > 0 && (owed held = Some gold || isGoalSum world held gold)

    if ops |> List.exists _.IsCreateItem then
        None
    else
        held world |> List.tryFind (fun held -> ops |> List.exists (hands held) && isFor held)

/// An exchange in an answer that ends no quest gets the end of its own. The quest question then judges it: a goal may ask for more.
let ended (world: World) (ops: Op list) : Op list =
    match exchanged world ops with
    | Some held when not (ops |> List.exists (fun op -> op.IsCompleteQuest || op.IsFailQuest)) ->
        let isNote op =
            match op with
            | UpdateQuest(id, _) -> id = held.Quest.Id
            | _ -> false

        let note =
            ops
            |> List.tryPick (function
                | UpdateQuest(id, note) when id = held.Quest.Id -> Some note
                | _ -> None)
            |> Option.defaultValue $"{held.Giver.Name} has the {held.Item.Name} and has paid."

        (ops |> List.filter (isNote >> not)) @ [ CompleteQuest(held.Quest.Id, note) ]
    | _ -> ops

/// A repair mends what the rules refused. It does not end a quest that the first answer left open while the heroes still have its thing
/// before its giver, and neither the thing nor coin changes hands: the player would lose the reward for nothing (quest-12).
let unended (world: World) (first: Op list) (repair: Op list) : Op list =
    let isNothingFor held =
        not (first |> List.exists (ends held))
        && not (repair |> List.exists (hands held))
        && gained world held repair = 0

    let kept = held world |> List.filter isNothingFor

    repair
    |> List.map (fun op -> if kept |> List.exists (fun held -> ends held op) then Completion.keepOpen op else op)

/// Coin that runs the wrong way (#555): a hero hands the giver the quest's thing, and the answer charges the heroes just the reward for
/// it. Nothing else is bought or tended, so the charge has no other meaning than the reward, or a debt that the goal says they bring.
type Turned =
    {
        Held: Held
        Gold: int
        /// Core holds the giver's promise of this sum: the giver pays, and nobody need be asked.
        IsPromised: bool
    }

let turned (world: World) (ops: Op list) : Turned option =
    let charged =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty world who && gold < 0 -> -gold
            | _ -> 0)

    let isOther (held: Held) op =
        match op with
        | CreateItem _
        | TendWound _
        | StartQuest _ -> true
        | TransferItem _ -> not (hands held op)
        | ChangeGold(who, _) -> not (inParty world who) && who <> held.Giver.Id
        | _ -> false

    held world
    |> List.tryFind (fun held -> ops |> List.exists (hands held) && not (ops |> List.exists (isOther held)))
    |> Option.bind (fun held ->
        let isPromised = held.Promise |> Option.exists (fun promise -> promise.Amount = charged)

        if charged > 0 && (isPromised || isGoalSum world held charged) then
            Some
                { Held = held
                  Gold = charged
                  IsPromised = isPromised }
        else
            None)

/// YES: by the goal, the gold is the heroes' reward.
let isTheirs (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

/// The coin the right way round: where the answer also pays the heroes, only the charge goes; else the charge is the pay.
let paid (world: World) (turned: Turned) (ops: Op list) : Op list =
    let isWrong op =
        match op with
        | ChangeGold(who, gold) -> (inParty world who && gold < 0) || (who = turned.Held.Giver.Id && gold > 0)
        | _ -> false

    if ops |> List.exists (pays world turned.Held) then
        ops |> List.filter (isWrong >> not)
    else
        ops
        |> List.map (fun op ->
            match op with
            | ChangeGold(who, gold) when isWrong op -> ChangeGold(who, -gold)
            | _ -> op)

/// The answer hands a quest's thing to one whom its goal names: the words are asked whether they do hand it over. Coin alone, or
/// the quest's end, says nothing of the thing: the deed may be done with it.
let asked (world: World) (ops: Op list) : Held option =
    held world |> List.tryFind (fun held -> ops |> List.exists (hands held))

/// KEEP: the words hold it back, or only speak of it.
let answers = [ "HAND"; "KEEP" ]

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "KEEP" odds

/// The words clearly keep it: it stays with its holder. The quest question then judges the quest's end from a beat that says so: a deed
/// that was done with the thing still ends it.
let kept (held: Held) (ops: Op list) : Op list * string =
    ops |> List.filter (hands held >> not), $"The {held.Item.Name} stays with {held.Holder.Name}."

/// Once the quest question is answered: where the quest stays open, the whole reward was paid for the thing, and goes with the note that
/// the quest is done. Not where a won roll talked it out of the giver, or where the answer holds other business that the coin
/// may be for. `written`: the answer before that question. The line tells the page.
let unpaid (world: World) (won: bool) (held: Held) (written: Op list) (ops: Op list) : (Op list * string option) =
    if ops |> List.exists (ends held) then
        ops, None
    else
        let isOther op =
            match op with
            | CompleteQuest _ -> true
            | TransferItem _ -> true
            | ChangeGold(who, gold) ->
                (inParty world who && gold < 0) || (not (inParty world who) && who <> held.Giver.Id)
            | PayPromise _ -> not (pays world held op)
            | _ -> false

        let isEndNote op =
            match op with
            | UpdateQuest(id, note) -> List.contains (CompleteQuest(id, note)) written && id = held.Quest.Id
            | _ -> false

        let ops = ops |> List.filter (isEndNote >> not)

        if not won && not (ops |> List.exists isOther) && isWhole world held ops then
            ops |> List.filter (pays world held >> not), Some $"{held.Giver.Name} pays nothing on this page."
        else
            ops, None
