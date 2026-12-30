/// A quest's own thing and its reward, where the player's words may not do what the answer or the dice take from them (#587,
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

/// The answer hands a quest's thing to one whom its goal names: the words are asked whether they do hand it over. Coin alone, or
/// the quest's end, says nothing of the thing: the deed may be done with it.
let asked (world: World) (ops: Op list) : Held option =
    held world |> List.tryFind (fun held -> ops |> List.exists (hands held))

/// KEEP: the words hold it back, or only speak of it.
let answers = [ "HAND"; "KEEP" ]

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "KEEP" odds

/// The words clearly keep it: it stays, the quest is open and the whole reward is not paid, unless a won roll talked it out of
/// the giver, or the answer holds other business that the coin may be for. The line tells the page, whose beat was written of the
/// other thing.
let kept (world: World) (won: bool) (held: Held) (ops: Op list) : Op list * string =
    let isOther op =
        match op with
        | CompleteQuest _ -> not (ends held op)
        | TransferItem(id, _) -> id <> held.Item.Id
        | ChangeGold(who, gold) -> (inParty world who && gold < 0) || (not (inParty world who) && who <> held.Giver.Id)
        | PayPromise _ -> not (pays world held op)
        | _ -> false

    let isAlone = not (ops |> List.exists isOther)
    let isUnpaid = not won && isAlone && isWhole world held ops

    ops
    |> List.filter (fun op ->
        not ((isAlone && op.IsAwardXp) || ends held op || hands held op || (isUnpaid && pays world held op))),
    if isUnpaid then
        $"The {held.Item.Name} stays with {held.Holder.Name}, and {held.Giver.Name} pays nothing for it on this page."
    else
        $"The {held.Item.Name} stays with {held.Holder.Name}."

// ---------- The roll for a reward that is due ----------

/// A roll about the reward that no honest hand-in needs.
type Due =
    { Item: Item
      Holder: Character
      Payer: Character }

let private isAboutPay (action: PlannedAction) =
    match action.Kind with
    | Check(_, SkillCheck(Persuasion | Intimidation | Deception | Performance | SleightOfHand), _, _, _)
    | Contest(SkillCheck(Persuasion | Intimidation | Deception | Performance | SleightOfHand), _, _) -> true
    | _ -> false

/// A member rolls to talk or to take, while a member holds a thing of an open quest (its own, or proof of the deed: the wolf's pelt)
/// and the one whom the goal names, or who owes the party coin, is here. A claim without the thing keeps its roll: every one that
/// the saved stories hold was a cheat (#588).
let due (world: World) (actions: PlannedAction list) : Due option =
    if actions |> List.exists (fun action -> inParty world action.Actor && isAboutPay action) |> not then
        None
    else
        [ for quest in openQuests world do
              for payer in others world do
                  if QuestPaid.names quest payer || (owedBy world payer).IsSome then
                      for item in QuestPaid.proofs world quest do
                          match holderOf world item with
                          | Some holder ->
                              { Item = item
                                Holder = holder
                                Payer = payer }
                          | None -> () ]
        |> List.tryHead

/// Their acts with no roll for it.
let unrolled (world: World) (due: Due) (actions: PlannedAction list) : PlannedAction list =
    actions
    |> List.map (fun action ->
        let isAnothers =
            match action.Kind with
            | Contest(_, opponent, _) -> opponent <> due.Payer.Id
            | _ -> false

        if inParty world action.Actor && isAboutPay action && not isAnothers then
            { action with
                Kind = NoRoll $"they hand in the {due.Item.Name} for what was promised: no roll" }
        else
            action)

/// HAND: they hand it in, or show it, for what was promised and no more.
let dueAnswers = [ "HAND"; "OTHER" ]

let isDue (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold dueAnswers "HAND" odds
