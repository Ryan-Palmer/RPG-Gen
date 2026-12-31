/// A reward that stands ready (#582, docs/design/asked-and-paid.md): the deed is done, the one who owes for it is here, and nobody has claimed it yet.
/// One closed question on the player's words, before the dice: a plain claim needs no roll, and words about something else bring no payment.
module RPGGen.Core.OwedReward

type Owed =
    {
        Giver: Character
        Promise: Promise
        Quest: Quest
        /// The party's proof of the deed, and what the goal asks for.
        Shown: Item list
    }

/// The one reward that stands ready. None in a fight, for a job (`JobDone`, `JobPaid`), or when more than one does: then the page plays as it always did.
let standing (world: World) : Owed option =
    let promises = Promises.opened world

    let ready (quest: Quest) (promise: Promise) =
        World.present world
        |> List.tryFind (fun person ->
            person.Id = promise.From && person.Life = Alive && not (List.contains person.Id world.Party))
        |> Option.filter (QuestPaid.names quest)
        |> Option.bind (fun giver ->
            match List.append (QuestPaid.goods world quest) (QuestPaid.proofs world quest) |> List.distinctBy _.Id with
            | [] -> None
            | shown ->
                Some
                    { Giver = giver
                      Promise = promise
                      Quest = quest
                      Shown = shown })

    if world.Combat.IsSome then
        None
    else
        [ for quest in world.Quests.Values do
              if quest.Status = Active && not (World.isJob world quest.Id) then
                  for promise in promises do
                      if
                          promise.Amount > 0
                          && promises |> List.filter (fun other -> other.From = promise.From) |> List.length = 1
                      then
                          yield! ready quest promise |> Option.toList ]
        |> List.tryExactlyOne

/// The words claim the reward, PUSH for more or by a trick, or are about something else.
let words = [ "CLAIM"; "PUSH"; "OTHER" ]

type Verdict =
    | Claimed
    | Unclaimed

/// Stricter than most: anything less than sure plays as it always did.
let verdict (odds: Map<string, float> option list) =
    if Odds.allAtLeast 0.9 words "CLAIM" odds then Some Claimed
    elif Odds.allAtLeast 0.9 words "OTHER" odds then Some Unclaimed
    else None

/// The acts of a plain claim, which cannot fail. Only the one roll that asks for it goes: of several, the one that is against the giver.
/// A lie or a threat always rolls, and so does what takes a hand or an eye.
let withoutRoll (owed: Owed) (actions: PlannedAction list) =
    let asks (action: PlannedAction) =
        match action.Kind with
        | Check(_, (SkillCheck(Persuasion | Performance) | AbilityCheck Charisma), _, _, against) ->
            Some(against |> Option.map (Id.obstacle >> CharacterId))
        | Contest((SkillCheck(Persuasion | Performance) | AbilityCheck Charisma), opponent, _) -> Some(Some opponent)
        | _ -> None

    let rolled = actions |> List.filter (asks >> Option.isSome)

    let claim =
        match rolled with
        | [ one ] -> Some one
        | several -> several |> List.filter (fun action -> asks action = Some(Some owed.Giver.Id)) |> List.tryExactlyOne

    actions
    |> List.map (fun action ->
        if Some action = claim then
            { action with
                Kind = NoRoll "it is owed, no roll needed" }
        else
            action)

/// The answer to words about something else, without the reward: the quest's end, the payment, what is handed over for it, and the XP. And what went.
let withhold (world: World) (owed: Owed) (ops: Op list) : Op list * Op list =
    let inParty who = List.contains who world.Party
    let holder target = Denials.holderOf world Set.empty target

    let gained =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty who && gold > 0 -> gold
            | _ -> 0)

    let isPay =
        function
        | CompleteQuest(id, _) -> id = owed.Quest.Id
        | KeepPromise(id, _, _)
        | PayPromise(id, _, _, _) -> id = owed.Promise.Id
        // The same sum as plain coin; any other is other business.
        | ChangeGold(who, gold) when gained = owed.Promise.Amount ->
            (inParty who && gold > 0) || (who = owed.Giver.Id && gold < 0)
        | TransferItem(id, Destination target) when owed.Shown |> List.exists (fun item -> item.Id = id) ->
            holder target = Some owed.Giver.Id
        // The purse that holds it.
        | TransferItem(id, Destination target) ->
            holder (Id.item id) = Some owed.Giver.Id
            && holder target |> Option.exists inParty
            && world.Items.TryFind id |> Option.exists (fun item -> item.Kind = Treasure owed.Promise.Amount)
        | _ -> false

    if not (ops |> List.exists isPay) then
        ops, []
    else
        ops
        |> List.partition (fun op ->
            match op with
            | AwardXp _ -> false
            | UpdateQuest(id, _) -> id <> owed.Quest.Id
            | op -> not (isPay op))

/// For the storyteller, and for the pages to come.
let stillOwed (owed: Owed) = $"What {owed.Giver.Name} promised the party is still owed."
