/// A quest's own thing and its reward, where the player's words may not do what the answer takes from them (#587,
/// docs/design/rewards-rest-time.md). The log says when to ask: who holds the thing that the goal names, and who here is to have
/// it. One closed question says what the words do, and only a clear answer changes anything.
module RPGGen.Core.QuestTerms

let private inParty (world: World) who = List.contains who world.Party

/// The thing in a sentence: "the Sealed Letter", but "Marta's Silver Locket".
let the (item: Item) = if item.Name.Contains "'s " || item.Name.Contains "’s " then item.Name else $"the {item.Name}"

type Held =
    {
        Quest: Quest
        Holder: Character
        Item: Item
        Giver: Character
        /// Coin that they still owe the party.
        Promise: Promise option
    }

/// A quest's thing that no words clearly hand over, as the question left it. `IsSure`: they clearly keep it.
type Stay = { Held: Held; IsSure: bool }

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

/// The goal's sum, once or for each hero: those who live, or all of them when the answer has a share for a dead one too.
let private isSumOf (world: World) (goal: string) gold =
    let counts = [ 1; (Harm.livingHeroes world).Length; (World.heroes world).Length ]

    Text.sums goal
    |> Set.exists (fun sum -> sum > 0 && counts |> List.exists (fun count -> gold = sum * count))

let private isGoalSum (world: World) (held: Held) gold = isSumOf world held.Quest.Goal gold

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

/// An exchange in an answer that ends no quest gets the end of its own. The quest question judges it where the goal names another thing too.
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

/// The answer hands a quest's thing to one whom its goal names: the words are asked whether they do hand it over. Coin alone, or
/// the quest's end, says nothing of the thing: the deed may be done with it.
let asked (world: World) (ops: Op list) : Held option =
    held world |> List.tryFind (fun held -> ops |> List.exists (hands held))

let private moves (item: Item) op =
    match op with
    | TransferItem(id, _) -> id = item.Id
    | _ -> false

let private toHero (world: World) op =
    match op with
    | TransferItem(id, Destination target) ->
        world.Items.ContainsKey id
        && Denials.holderOf world Set.empty target |> Option.exists (inParty world)
    | _ -> false

/// The answer ends the quest or pays its whole reward, and leaves its one thing with the hero before the one giver (#602): the words are
/// asked whether they hand it over. With two things or two givers, code does not know which. A hero may first get it on this page.
let unmoved (world: World) (ops: Op list) : Held option =
    // Broken or burnt on this page, it cannot be handed over any more, and nobody "still has" it.
    let isMoved (held: Held) =
        ops
        |> List.exists (fun op ->
            match op with
            | DestroyItem(id, _) -> id = held.Item.Id
            | _ -> moves held.Item op && not (toHero world op))

    let fetched =
        ops
        |> List.filter (toHero world)
        |> List.choose (function
            | TransferItem(id, Destination target) ->
                Denials.holderOf world Set.empty target |> Option.map (fun who -> ItemTransferred(id, HeldBy who))
            | _ -> None)
        |> Evolve.fold world

    held fetched
    |> List.groupBy _.Quest.Id
    |> List.tryPick (function
        | _, [ held ] when (ops |> List.exists (ends held) || isWhole world held ops) && not (isMoved held) -> Some held
        | _ -> None)

/// The thing of a quest or a job that a hero still has, with the one who asked for it here, where no other rule asks (evening 3,
/// docs/design/jobs-in-play.md): the answer ends a job to bring it, or ends again what is over and the player names the thing. Only a clear HAND moves it.
/// Over, nothing is asked where the words name a sum or the answer moves coin or a thing: that may be a deal.
let leftOver (world: World) (input: string) (ops: Op list) : Held option =
    let moves =
        ops
        |> List.exists (function
            | ChangeGold _
            | PayPromise _
            | KeepPromise _
            | TransferItem _ -> true
            | _ -> false)

    let ofJob (quest: Quest) =
        world.Hooks
        |> List.tryPick (fun hook ->
            match hook.Taken, hook.Holder, hook.Place with
            | Some(taken, _),
              ContactPerson asker,
              Some { Thing = Some thing
                     Fetch = Some JustBring } when taken = quest.Id ->
                world.Items.TryFind thing |> Option.map (fun item -> item, asker)
            | _ -> None)

    // By a word that says something: "his hand" does not name "a bundle of letters in his name".
    let isNamed (item: Item) =
        Set.intersect (Objects.words (Cues.ownName item)) (Objects.words input) |> Set.isEmpty |> not

    let isAsked (quest: Quest) (item: Item) =
        ops
        |> List.exists (function
            | CompleteQuest(id, _) -> id = quest.Id
            | _ -> false)
        && if quest.Status.IsCompleted then
               not moves && (Text.sums input).IsEmpty && isNamed item
           else
               quest.Status = Active && World.isJob world quest.Id

    let pairs (quest: Quest) =
        if World.isJob world quest.Id then
            ofJob quest |> Option.toList
        else
            [ for item in QuestPaid.goods world quest do
                  for giver in others world do
                      if QuestPaid.names quest giver then
                          item, giver.Id ]

    [ for quest in world.Quests.Values do
          for item, asker in pairs quest do
              let isTouched =
                  ops
                  |> List.exists (function
                      | TransferItem(id, _)
                      | DestroyItem(id, _) -> id = item.Id
                      | _ -> false)

              if isAsked quest item && not isTouched && not (item.Tags.Contains "destroyed") then
                  match holderOf world item, others world |> List.tryFind (fun person -> person.Id = asker) with
                  | Some holder, Some giver when Sheet.canAct giver ->
                      { Quest = quest
                        Holder = holder
                        Item = item
                        Giver = giver
                        Promise = owedBy world giver }
                  | _ -> () ]
    |> function
        | [ held ] -> Some held
        | _ -> None

/// HAND in both orders: the thing goes to the giver, before the party may leave, and after a hero gets it.
let handed (held: Held) (ops: Op list) : Op list =
    let at = ops |> List.tryFindIndexBack (moves held.Item) |> Option.map ((+) 1) |> Option.defaultValue 0

    ops |> List.insertAt at (TransferItem(held.Item.Id, Destination(Id.character held.Giver.Id)))

/// A quest's thing that somebody else has, neither a hero nor anybody whom the goal names, and the giver before the party (#602).
type Astray =
    {
        Quest: Quest
        Item: Item
        /// Who has it. The page never says it.
        Holder: Character
        Giver: Character
    }

let private forQuest (world: World) (astray: Astray) (ops: Op list) op =
    /// What the giver owes the party for it: the goal may name no sum.
    let isOwed gold =
        gold > 0
        && Promises.opened world
           |> List.exists (fun promise ->
               promise.From = astray.Giver.Id && promise.Amount = gold && Cues.namesThing promise.For astray.Item)

    let isSum gold = isSumOf world astray.Quest.Goal gold || isOwed gold

    let gained =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty world who && gold > 0 -> gold
            | _ -> 0)

    /// Somebody else pays, or gets a thing of the heroes' for it: a gift, a share or a sale.
    let isFromOthers =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold < 0 && who <> astray.Giver.Id
            | TransferItem(id, Destination target) as op ->
                target <> Id.character astray.Giver.Id
                && not (toHero world op)
                && Denials.holderOf world Set.empty (Id.item id) |> Option.exists (inParty world)
            | _ -> false)

    match op with
    | CompleteQuest(id, _) -> id = astray.Quest.Id
    | PayPromise(id, _, _, _)
    | KeepPromise(id, _, _) ->
        Promises.opened world
        |> List.exists (fun promise ->
            promise.Id = id
            && promise.From = astray.Giver.Id
            && (Cues.namesThing promise.For astray.Item || isSum promise.Amount))
    | ChangeGold(who, gold) -> gold > 0 && inParty world who && isSum gained && not isFromOthers
    | _ -> false

/// The answer ends or pays a quest whose thing is with somebody else, and brings it neither to the giver nor to a hero.
let astray (world: World) (ops: Op list) : Astray option =
    [ for quest in openQuests world do
          let held =
              QuestPaid.named world quest
              |> List.ofSeq
              |> List.choose (fun item ->
                  Denials.holderOf world Set.empty (Id.item item.Id)
                  |> Option.bind world.Characters.TryFind
                  |> Option.map (fun holder -> item, holder))

          // With a hero or one whom the goal names, one of them is where it should be, whoever has another of that name.
          if not (held |> List.exists (fun (_, holder) -> inParty world holder.Id || QuestPaid.names quest holder)) then
              for item, holder in held do
                  for giver in others world do
                      if QuestPaid.names quest giver then
                          { Quest = quest
                            Item = item
                            Holder = holder
                            Giver = giver } ]
    |> List.tryFind (fun astray ->
        let isBrought op =
            match op with
            | TransferItem(id, Destination target) -> id = astray.Item.Id && target = Id.character astray.Giver.Id
            | _ -> false

        let isBrought op = isBrought op || (moves astray.Item op && toHero world op)
        // From another place it does not come, unless the answer brings its holder here or the party there: that op is refused.
        let mayCome =
            astray.Holder.Location = world.PartyLocation
            || ops
               |> List.exists (function
                   | MoveParty _ -> true
                   | MoveCharacter(who, _) -> who = astray.Holder.Id
                   | _ -> false)

        ops |> List.exists (forQuest world astray ops) && not (mayCome && ops |> List.exists isBrought))

/// The log shows that the heroes did not deliver it: none of them ever had it, they gained coin on the page where it went to the
/// one who has it, or a companion kept it when they parted, and the words of that page do not name the giver. A thing that they gave for nothing may have gone to a servant for the giver, so nothing is said of that.
let isUndelivered (pages: Page list) (astray: Astray) =
    let events = pages |> List.map Evolve.pageEvents
    let party = (Evolve.ofPages pages).Party
    let isHero who = List.contains who party

    let wasTheirs =
        events
        |> List.concat
        |> List.exists (function
            | ItemCreated { Id = id; Holder = holder }
            | ItemTransferred(id, holder) when id = astray.Item.Id ->
                match holder with
                | HeldBy who -> isHero who
                | InContainer _ -> true
                | InLocation _ -> false
            | _ -> false)

    let isSale =
        events
        |> List.tryFindBack (
            List.exists (function
                | ItemTransferred(id, HeldBy who) -> id = astray.Item.Id && who = astray.Holder.Id
                | _ -> false)
        )
        |> Option.exists (
            List.exists (function
                | GoldChanged(who, gold) -> gold > 0 && isHero who
                | _ -> false)
        )

    let wentHome =
        pages
        |> List.tryFindBack (fun page ->
            Evolve.pageEvents page
            |> List.exists (function
                | CompanionLeft(who, _, _) -> who = astray.Holder.Id
                | _ -> false))
        |> Option.exists (fun parting ->
            let atParting = pages |> List.filter (fun page -> page.Number <= parting.Number) |> Evolve.ofPages

            not (isHero astray.Holder.Id)
            && Denials.holderOf atParting Set.empty (Id.item astray.Item.Id) = Some astray.Holder.Id
            && not (Cues.namesSomeone astray.Giver.Name (Id.character astray.Giver.Id) parting.Input))

    not wasTheirs || isSale || wentHome

/// YES in both orders: the goal is that the giver gets the thing.
let isWanted (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

/// Nothing is paid for a thing that the giver does not get, and the quest stays open. The line tells the page.
let withheld (world: World) (astray: Astray) (ops: Op list) : Op list * string =
    /// The giver's own side of the payment.
    let isGiving op =
        match op with
        | ChangeGold(who, gold) -> who = astray.Giver.Id && gold < 0
        | TransferItem(id, _) ->
            toHero world op && Promises.holds world astray.Giver.Id id && world.Items[id].Kind.IsTreasure
        | _ -> false

    ops
    |> List.filter (isGiving >> not)
    |> List.choose (fun op ->
        if not (forQuest world astray ops op) then Some op
        elif op.IsCompleteQuest then Some(Completion.keepOpen op)
        else None),
    $"{astray.Giver.Name} does not have {the astray.Item}, and pays nothing for it on this page."

/// The heroes were paid before they handed the thing over (#602), and hand it over now: the quest ended on an earlier page that brought them the sum of
/// its goal or kept its giver's promise, and the thing has been with them since. The giver, the thing and what each page of coin was.
let private paidBefore (pages: Page list) (world: World) (ops: Op list) =
    let party = world.Party

    let paidOn (quest: Quest) (giver: Character) (page: Page) =
        let events = Evolve.pageEvents page

        let isEnd =
            events
            |> List.exists (function
                | QuestEnded(id, Completed _) -> id = quest.Id
                | _ -> false)

        let gains =
            events
            |> List.choose (function
                | GoldChanged(who, gold) when gold > 0 && List.contains who party -> Some gold
                | _ -> None)

        let isKept =
            events
            |> List.exists (function
                | PromiseKept id ->
                    world.Promises |> List.exists (fun promise -> promise.Id = id && promise.From = giver.Id)
                | _ -> false)

        let sum = List.sum gains

        if isEnd && sum > 0 && (isKept || isSumOf world quest.Goal sum) then Some sum else None

    /// Did it change hands since that page?
    let hasMoved (item: Item) (page: Page) =
        pages
        |> List.filter (fun later -> later.Number > page.Number)
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | ItemTransferred(id, HeldBy who) -> id = item.Id && not (List.contains who party)
            | _ -> false)

    [ for quest in world.Quests.Values do
          if quest.Status.IsCompleted && not (World.isJob world quest.Id) then
              for item in QuestPaid.named world quest do
                  for giver in others world do
                      let isHandedNow =
                          (holderOf world item).IsSome
                          && ops |> List.contains (TransferItem(item.Id, Destination(Id.character giver.Id)))

                      if isHandedNow && QuestPaid.names quest giver then
                          for page in pages do
                              match paidOn quest giver page with
                              | Some sum when not (hasMoved item page) -> giver, item, sum
                              | _ -> () ]
    |> List.tryHead

/// The same reward again, in coin, as a purse or as a promise, goes from an answer that hands over a thing already paid for. The line
/// tells the page.
let paidOnce (pages: Page list) (world: World) (ops: Op list) : (Op list * string) option =
    paidBefore pages world ops
    |> Option.bind (fun (giver, item, sum) ->
        let isGain op =
            match op with
            | ChangeGold(who, gold) -> gold > 0 && inParty world who
            | _ -> false

        let gained =
            ops
            |> List.sumBy (function
                | ChangeGold(_, gold) as op when isGain op -> gold
                | _ -> 0)

        let isAgain op =
            match op with
            | ChangeGold(_, gold) when isGain op -> gained = sum || gold = sum
            | ChangeGold(who, gold) -> who = giver.Id && gold = -sum
            | PromiseReward(who, gold, None, _) -> who = giver.Id && gold = sum
            | CreateItem { Category = ItemCategory.Treasure
                           Worth = Some worth
                           Destination = Destination target } ->
                worth = sum && Denials.holderOf world Set.empty target |> Option.exists (inParty world)
            | _ -> false

        if ops |> List.exists isAgain then
            Some(ops |> List.filter (isAgain >> not), $"{giver.Name} has already paid for {the item}.")
        else
            None)

/// KEEP: the words hold it back, or only speak of it.
let answers = [ "HAND"; "KEEP" ]

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "KEEP" odds

let isHanded (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "HAND" odds

/// The words clearly keep it: it stays with its holder. The quest question then judges the quest's end from a beat that says so: a deed
/// that was done with the thing still ends it.
let kept (held: Held) (ops: Op list) : Op list * string =
    ops |> List.filter (hands held >> not), $"{held.Holder.Name} keeps {the held.Item}."

/// The answer leaves the quest open, and its giver gives nothing for it: no coin, no thing and no promise.
let isForNothing (world: World) (held: Held) (ops: Op list) =
    ops
    |> List.exists (fun op -> ends held op || pays world held op || op.IsCreateItem || op.IsPromiseReward)
    |> not

let private isLie (world: World) (action: PlannedAction) =
    List.contains action.Actor world.Party
    && match action.Kind with
       | Check(_, SkillCheck Deception, _, _, _)
       | Contest(SkillCheck Deception, _, _) -> true
       | _ -> false

/// The heroes' lies of this page whose roll was lost.
let private lostLies (world: World) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.filter (fun (action, rolls) ->
        isLie world action
        && rolls
           |> List.exists (function
               | Checked(_, _, _, _, isWon)
               | Contested(_, _, _, _, isWon) -> not isWon
               | _ -> false))
    |> List.map fst

/// A hero lied on this page and the roll was lost: nobody believes them.
let isCaughtLying (world: World) (played: (PlannedAction * RollResult list) list) = not (lostLies world played).IsEmpty

/// This act speaks of the thing, to the one who asked for it or to nobody named (a hero backs another's). A lie about something else, or
/// to somebody else, says nothing about who has the thing.
let private isAbout (world: World) (held: Held) (action: PlannedAction) =
    let words, told =
        match action.Kind with
        | Contest(_, opponent, _) -> action.Intent, Some(Id.character opponent)
        | Check(reason, _, _, _, against) -> $"{action.Intent} {reason}", against |> Option.map Id.obstacle
        | _ -> action.Intent, None

    let isToAnother =
        told
        |> Option.exists (fun id ->
            id <> Id.character held.Giver.Id
            && not (inParty world (CharacterId id))
            && world.Characters.ContainsKey(CharacterId id))

    not isToAnother && Cues.namesThing words held.Item

/// A lost lie about this thing.
let isCaughtLyingAbout (world: World) (held: Held) (played: (PlannedAction * RollResult list) list) =
    lostLies world played |> List.exists (isAbout world held)

/// The answer pays just the whole reward, and with it the giver has every thing that the goal names: they hold the quest done, however
/// the beat tells it (quest-12). Not beside a lie about the thing (quest-06), nor where only code moved it (`moved`): the quest question
/// judges that.
let isPaidOff (world: World) (moved: Held option) (actions: PlannedAction list) (ops: Op list) (quest: Quest) =
    match exchanged world ops with
    | Some held when held.Quest.Id = quest.Id && moved.IsNone ->
        QuestPaid.named world quest
        |> List.forall (fun item ->
            item.Holder = HeldBy held.Giver.Id || ops |> List.exists (hands { held with Item = item }))
        && not (actions |> List.exists (fun action -> isLie world action && isAbout world held action))
    | _ -> false

/// Did a hero talk the giver round, or win something of them? A look or a leap that was won moves no purse.
let isWonFrom (denials: Denials.Denials) (held: Held) =
    denials.Swayed.Contains None
    || denials.Swayed.Contains(Some held.Giver.Id)
    || denials.WonAgainst.Contains held.Giver.Id

/// Once the quest question is answered: where the quest stays open, the whole reward was paid for the thing, and goes with the note that
/// the quest is done. Not where a won roll talked it out of the giver (`won`), or where the answer holds other business that the coin
/// may be for. The giver's own promise of the reward is for nothing else: it goes where the words were not clear, and beside coin that the
/// heroes spend, as far as the player's words (`said`) name that sum. `written`: the answer before that question. The line tells the page.
let unpaid
    (world: World)
    (said: string)
    (won: bool)
    (stay: Stay)
    (written: Op list)
    (ops: Op list)
    : (Op list * string option) =
    let held = stay.Held

    if ops |> List.exists (fun op -> ends held op || hands held op) then
        ops, None
    else
        let isSpent op =
            match op with
            | ChangeGold(who, gold) -> inParty world who && gold < 0
            | _ -> false

        let spent =
            ops
            |> List.filter isSpent
            |> List.sumBy (function
                | ChangeGold(_, gold) -> -gold
                | _ -> 0)

        // Only the promise itself is judged where something else may be going on.
        let isNarrow = not stay.IsSure || spent > 0

        // They may owe the party for something else too, a second job: that pay stands though this thing is kept.
        let isForIt = held.Promise |> Option.exists (fun promise -> Cues.namesThing promise.For held.Item)

        let isPay (op: Op) =
            pays world held op && (if op.IsPayPromise || op.IsKeepPromise then isForIt else not isNarrow)

        /// Less than they owe for it is a part ahead, though the goal names that sum: "30 gold for each of you", and 30 of the 60 now.
        let isPart (ops: Op list) = isForIt && owed held |> Option.exists (fun owed -> gained world held ops < owed)

        /// Another's coin for the heroes' own, in the words' sum.
        let isTheirDeal op =
            spent > 0
            && (Text.sums said).Contains spent
            && match op with
               | ChangeGold(who, gold) -> isSpent op || (not (inParty world who) && gold > 0)
               | _ -> false

        let isOther op =
            match op with
            | CompleteQuest _ -> true
            | TransferItem(id, _) -> id <> held.Item.Id
            | ChangeGold(who, gold) ->
                (inParty world who && gold < 0) || (not (inParty world who) && who <> held.Giver.Id)
            | PayPromise _ -> not (pays world held op)
            | _ -> false

        let isOther op = isOther op && not (isTheirDeal op)

        let isEndNote op =
            match op with
            | UpdateQuest(id, note) -> List.contains (CompleteQuest(id, note)) written && id = held.Quest.Id
            | _ -> false

        let ops = ops |> List.filter (isEndNote >> not)

        if
            not won
            && not (ops |> List.exists isOther)
            && isWhole world held (List.filter isPay ops)
            && not (isPart (List.filter isPay ops))
        then
            let line =
                if stay.IsSure then
                    $"{held.Giver.Name} pays nothing on this page."
                else
                    $"{held.Holder.Name} still has {the held.Item}, so {held.Giver.Name} pays nothing on this page."

            ops |> List.filter (isPay >> not), Some line
        else
            ops, None
