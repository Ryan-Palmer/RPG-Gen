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

/// The coin that the answer brings the party is the whole reward: what they owe, or the goal's sum, once or for each hero.
let private isWhole (world: World) (held: Held) (ops: Op list) =
    let gained =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty world who && gold > 0 -> gold
            | PayPromise(_, _, gold, _) as op when pays world held op -> gold
            | _ -> 0)

    let heroes = (World.heroes world).Length

    gained > 0
    && (held.Promise |> Option.exists (fun promise -> gained >= promise.Amount)
        || Text.sums held.Quest.Goal |> Set.exists (fun sum -> gained = sum || gained = sum * heroes))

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

    let heroes = (World.heroes world).Length

    held world
    |> List.tryFind (fun held -> ops |> List.exists (hands held) && not (ops |> List.exists (isOther held)))
    |> Option.bind (fun held ->
        let isPromised = held.Promise |> Option.exists (fun promise -> promise.Amount = charged)

        let isReward =
            Text.sums held.Quest.Goal |> Set.exists (fun sum -> charged = sum || charged = sum * heroes)

        if charged > 0 && (isPromised || isReward) then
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
