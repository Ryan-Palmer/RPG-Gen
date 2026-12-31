/// The coin of a purse that the heroes have is shared out (docs/design/split-purse.md): the player's words say so, and the Resolver
/// writes nothing for it. Here: when to ask what the words mean, and the coin paid out in the answer's events once the rules have judged it.
module RPGGen.Core.SplitPurse

/// EVERY: all the heroes share its coin now. ONE: one of them has it all. OTHER: somebody who is no hero gets a part. NO: anything else.
/// Only the first two pay.
let answers = [ "EVERY"; "ONE"; "OTHER"; "NO" ]

let pays answer = List.contains answer [ "EVERY"; "ONE" ]

let orders = [ answers; List.rev answers ]

/// The share of the odds an answer needs, in each order.
let private least = 0.9

let verdict (odds: Map<string, float> option list) = Odds.verdict least answers odds

type Payout =
    { Purse: ItemId
      Shares: (CharacterId * int) list }

/// The heroes who share: the living ones of the party, without those who only go along.
let sharers (world: World) = World.heroes world |> List.filter (fun hero -> hero.Joined.IsNone && hero.Life <> Dead)

/// An enemy, or a prisoner of the heroes: what was theirs is loot.
let private isBeaten (person: Character) = person.Attitude = Hostile || person.Conditions.ContainsKey Restrained

/// Somebody else's, so that the heroes cannot share it: promised, brought by a companion, asked for by a quest, or named after somebody living who is
/// no enemy and no prisoner.
let private isClaimed (world: World) (item: Item) =
    world.Promises |> List.exists (fun promise -> promise.Open && promise.Item = Some item.Id)
    || world.Characters.Values
       |> Seq.exists (fun person ->
           person.Brought |> Option.exists (Set.contains item.Id)
           || (person.Life <> Dead
               && not (isBeaten person)
               && not (List.exists (fun (hero: Character) -> hero.Id = person.Id) (sharers world))
               && Cues.namesSomeone person.Name (Id.character person.Id) item.Name))
    || world.Quests.Values
       |> Seq.exists (fun quest -> quest.Status = Active && Cues.namesThing quest.Goal item)

/// A hero has it; or it lies here or on a dead body, and nobody is here who could say that it is theirs.
let private isTheirs (world: World) (item: Item) =
    let isAlone =
        World.present world
        |> List.forall (fun person ->
            List.contains person.Id world.Party
            || person.Life = Dead
            || World.isAnimal person
            || isBeaten person
            || not (Sheet.canAct person))

    match World.keeperOf world item with
    | Some who ->
        sharers world |> List.exists (fun hero -> hero.Id = who)
        || (isAlone && world.Characters[who].Life = Dead && world.Characters[who].Location = world.PartyLocation)
    | None -> isAlone && Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation

let private isPurse (world: World) (item: Item) =
    not (item.Tags.Contains "destroyed")
    // A worth of 1 gold is a keepsake or a clue, as in `FoundCoin`.
    && Worth.treasure item > 1
    && FoundCoin.isOfCoin item
    && isTheirs world item
    && not (isClaimed world item)
    && world.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer item.Id)

/// The one purse that the words may share out (no word list here: the question reads them), when the answer pays nobody and gives it to nobody outside the party. Two such purses: the one
/// that the words name, else none.
let asked (world: World) (input: string) (ops: Op list) : Item option =
    let isHero who = List.contains who world.Party

    let paysOrGives op =
        match op with
        | ChangeGold _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | CompleteQuest _
        | TendWound _ -> true
        | CreateItem spec -> spec.Category = ItemCategory.Treasure
        | _ -> false

    let isGivenAway (item: Item) =
        ops
        |> List.exists (function
            | TransferItem(id, Destination toward) when id = item.Id ->
                Denials.holderOf world Set.empty toward |> Option.exists (isHero >> not)
            | _ -> false)

    if world.Combat.IsSome || ops |> List.exists paysOrGives || (sharers world).IsEmpty then
        None
    else
        let purses = world.Items.Values |> Seq.filter (isPurse world) |> Seq.toList
        let named = purses |> List.filter (Cues.namesThing input)

        match named, purses with
        | [ purse ], _ -> Some purse
        | [], [ purse ] -> Some purse
        | _ -> None
        |> Option.filter (isGivenAway >> not)

/// Who gets what, by the question's answer: equal shares with what is over to the first, or all of it to the one hero whom the words name.
let payout (world: World) (input: string) (purse: Item) (answer: string option) : Payout option =
    let heroes = sharers world
    let worth = Worth.treasure purse

    let shares =
        match answer, heroes with
        | Some "EVERY", first :: others ->
            let share = worth / heroes.Length

            (first.Id, worth - share * others.Length) :: (others |> List.map (fun hero -> hero.Id, share))
        | Some "ONE", _ ->
            match heroes |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) input) with
            | [ hero ] -> [ hero.Id, worth ]
            | _ -> []
        | _ -> []

    match shares |> List.filter (fun (_, gold) -> gold > 0) with
    | [] -> None
    | shares -> Some { Purse = purse.Id; Shares = shares }

/// What the page is told, after its beat.
let told (world: World) (payout: Payout) =
    let gets =
        payout.Shares
        |> List.map (fun (who, gold) -> $"{World.characterName world who} gets {gold} gold")
        |> String.concat ", "

    $"The coin is taken out of {world.Items[payout.Purse].Name}: {gets}. Nothing is left in it."

/// The answer's events with the coin paid out and the purse gone. `start`: the world before them. As they are when coin moves in them
/// after all, or when the purse is no longer the heroes'.
let settle (start: World) (payout: Payout option) (events: Event list) : Event list =
    match payout with
    | Some payout when not (events |> List.exists _.IsGoldChanged) ->
        let rest =
            events
            |> List.filter (function
                | ItemTransferred(id, _)
                | ItemDestroyed(id, _) -> id <> payout.Purse
                | _ -> true)

        let isStill =
            (Evolve.fold start rest).Items.TryFind payout.Purse
            |> Option.exists (fun item -> not (item.Tags.Contains "destroyed"))

        if isStill then
            rest
            @ [ yield! payout.Shares |> List.map GoldChanged; ItemDestroyed(payout.Purse, FoundCoin.takenOut) ]
        else
            events
    | _ -> events
