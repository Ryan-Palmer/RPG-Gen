/// A reward that stands ready (#582, docs/design/asked-and-paid.md): the deed is done, the one who owes for it is here, and nobody has claimed it yet.
/// One closed question on the player's words, before the dice: a plain claim needs no roll. Anything else plays as it always did.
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

/// Stricter than most: anything less than sure plays as it always did.
let isClaim (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 words "CLAIM" odds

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
