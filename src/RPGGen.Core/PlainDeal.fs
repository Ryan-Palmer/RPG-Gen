/// What already stands between the party and somebody here (#605, docs/design/plain-deal.md): a thing for sale at its price, a promise
/// for a deed that is done, a beaten foe who does not resist. A hero who only takes it cannot fail, so the act needs no roll. A roll
/// would do worse than fail: nobody asks a person whom the dice settle (`Asked.offered`), so the seller could not say yes. Code knows
/// what stands; whether the words only take it is a closed question. Not for a fight.
module RPGGen.Core.PlainDeal

/// What stands, as the question tells it: names and gold.
type Standing =
    /// The things of this person's shop that the player's words name, each with its price.
    | ForSale of seller: string * wares: (string * int) list
    /// This person's promises for what the party has done, or has with them: the gold (0 for a thing), and what for.
    | Due of from: string * promises: (int * string) list
    /// Beaten foes who are here: dead, or hurt and yielded.
    | Yielded of foes: string list

/// The party has done what this promise is for, as far as the log knows: the quest that names the promiser has ended well, or the party
/// holds what an open one asks for.
let private isDone (world: World) (from: Character) =
    world.Quests.Values
    |> Seq.exists (fun quest ->
        QuestPaid.names quest from
        && (quest.Status.IsCompleted
            || quest.Status = Active
               && not (List.append (QuestPaid.goods world quest) (QuestPaid.proofs world quest)).IsEmpty))

let private wares (world: World) (input: string) (seller: CharacterId) =
    match Trade.shopOf world seller with
    | Error _ -> []
    | Ok(_, shop) ->
        [ for name, good in Trade.stock shop do
              if good.Lots > 0 && Cues.namesThing input good.Item then
                  name, good.Asked
          for good in Trade.shelf world seller shop do
              if good.Barred.IsNone && Cues.namesThing input good.Item then
                  good.Item.Name, good.Asked ]

/// Whom the roll is against. When it names nobody, the one person here whom the player's words name.
let private other (world: World) (input: string) (against: CharacterId option) =
    match against with
    | Some who -> world.Characters.TryFind who
    | None ->
        Asked.company world
        |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) input)
        |> function
            | [ person ] -> Some person
            | _ -> None

/// A foe whom the party beat, here, who cannot or does not resist. Not a body that the story only told of: that may hide a clue.
let private isDown (world: World) (foe: Character) =
    Asked.isBeaten world foe.Id
    || foe.Life = Dead
       && world.PaidFoes.Contains foe.Id
       && foe.Location = world.PartyLocation
       && not (List.contains foe.Id world.Party)

let private hides (world: World) (foe: Character) =
    World.itemsHeldBy foe.Id world |> List.exists _.Tags.Contains("hidden")

/// What stands where a hero's roll would settle it; None when nothing does, and then nothing is asked. Persuasion is the roll that a
/// purchase or a claim gets, and a search is a roll of the eyes or the hands. A lie or a threat always rolls.
let standing (world: World) (input: string) (action: PlannedAction) : Standing option =
    let rolled =
        match action.Kind with
        | Check(_, kind, _, _, against) -> Some(kind, against |> Option.map (Id.obstacle >> CharacterId))
        | Contest(kind, opponent, _) -> Some(kind, Some opponent)
        | _ -> None

    match rolled with
    | _ when world.Combat.IsSome || not (List.contains action.Actor world.Party) -> None
    | Some((SkillCheck Persuasion | AbilityCheck Charisma), against) ->
        other world input against
        |> Option.bind (fun person ->
            let promises = Promises.opened world |> List.filter (fun promise -> promise.From = person.Id)

            match wares world input person.Id with
            | _ when not promises.IsEmpty && isDone world person ->
                Some(Due(person.Name, promises |> List.map (fun promise -> promise.Amount, promise.For)))
            | [] -> None
            | wares -> Some(ForSale(person.Name, wares)))
    | Some((SkillCheck(Investigation | Perception | SleightOfHand) | AbilityCheck(Intelligence | Wisdom | Dexterity)),
           against) ->
        world.Characters.Values
        |> Seq.filter (fun foe -> isDown world foe && against |> Option.forall ((=) foe.Id))
        |> Seq.toList
        |> function
            | [] -> None
            // What one of them hides takes a search that can fail.
            | foes when foes |> List.exists (hides world) -> None
            | foes -> Some(Yielded(foes |> List.map _.Name))
    | _ -> None

/// The answer words: the act takes the SAME as what stands, or it would PUSH for something else.
let words = [ "SAME"; "PUSH" ]

/// SAME, clear in every order. Anything less keeps the roll.
let isSame (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 words "SAME" odds

let private searched = "beaten foes do not resist, no roll needed"

/// The act without its roll.
let settle (standing: Standing) (action: PlannedAction) =
    { action with
        Kind =
            NoRoll(
                match standing with
                | Yielded _ -> searched
                | ForSale _
                | Due _ -> "it already stands, no roll needed"
            ) }

/// Does a hero of the page search the beaten with no roll? Then a beaten foe is not asked for it, as with `Mechanics.isDisarmed`.
let isSearched (world: World) (actions: PlannedAction list) (person: CharacterId) =
    Asked.isBeaten world person && actions |> List.exists (fun action -> action.Kind = NoRoll searched)
