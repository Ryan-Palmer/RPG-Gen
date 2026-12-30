/// What a quest's own goal names (#587): the things it means, who of them the party holds, and the one end that code knows, a promise
/// that is paid whole. Every other end is the quest question's.
module RPGGen.Core.QuestPaid

let private inParty (world: World) who = List.contains who world.Party

let names (quest: Quest) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) quest.Goal

/// The things there are: one that is destroyed is kept with a tag, and nobody has it.
let private things (world: World) = world.Items.Values |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed"))

/// The things that the goal means: every word of the thing's name stands in it (a wolf's pelt is not "the wolf"), but for the "s" of whose
/// it is: "Bring Marta the silver locket" means Marta's Silver Locket, and "the lantern" is not Bram's Lantern. The goal names no other
/// thing more fully (the stolen Brass Lantern, not Bram's own Lantern).
let named (world: World) (quest: Quest) : Item list =
    let goal = Cues.words quest.Goal

    let named =
        things world
        |> Seq.map (fun item -> item, Cues.words item.Name |> Set.remove "s")
        |> Seq.filter (fun (_, own) -> not own.IsEmpty && Set.isSubset own goal)
        |> Seq.toList

    named
    |> List.filter (fun (_, own) -> not (named |> List.exists (fun (_, other) -> Set.isProperSubset own other)))
    |> List.map fst

let private isHeld (world: World) (item: Item) =
    Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (inParty world)

/// Those of them that the party holds.
let goods (world: World) (quest: Quest) : Item list = named world quest |> List.filter (isHeld world)

/// The party's things that have to do with the quest, its goods or proof of the deed (the wolf's pelt).
let proofs (world: World) (quest: Quest) : Item list =
    things world
    |> Seq.filter (fun item -> isHeld world item && Cues.namesThing $"{quest.Title} {quest.Goal}" item)
    |> Seq.toList

/// The answer pays whole the one promise of somebody whom the goal names, and the party holds proof of the deed.
let private isPaid (world: World) (quest: Quest) (ops: Op list) =
    let paid (promise: Promise) =
        ops
        |> List.sumBy (function
            | PayPromise(id, _, gold, _) when id = promise.Id -> int64 gold
            | _ -> 0L)

    not (proofs world quest).IsEmpty
    && Promises.opened world
       |> List.groupBy _.From
       |> List.exists (function
           | from, [ promise ] ->
               promise.Amount > 0
               && paid promise >= int64 promise.Amount
               && world.Characters.TryFind from |> Option.exists (names quest)
           | _ -> false)

/// Code knows that this quest ends in the answer, whatever the beat says of it. A goal that names a thing asks for more than the
/// pay: then the quest question is asked.
let isDone (world: World) (ops: Op list) (quest: Quest) =
    not (World.isJob world quest.Id) && isPaid world quest ops && (named world quest).IsEmpty

/// Handing this thing to them is a delivery that an open quest asks for, not a sale. A shopkeeper buys it when the goal names
/// somebody else and not them ("Bring Marta the silver locket"). Whose the thing is, in its own name, is nobody to bring it to.
let isAwaited (world: World) (taker: CharacterId) (item: Item) =
    world.Quests.Values
    |> Seq.filter (fun quest -> quest.Status = Active && Cues.namesThing quest.Goal item)
    |> Seq.exists (fun quest ->
        let goal =
            { quest with
                Goal = quest.Goal.Replace(item.Name, " ", System.StringComparison.OrdinalIgnoreCase) }

        let isNamed, others =
            world.Characters.Values
            |> Seq.filter (names goal)
            |> List.ofSeq
            |> List.partition (fun person -> person.Id = taker)

        let isForOther = isNamed.IsEmpty && others |> List.exists (fun person -> not (inParty world person.Id))

        not (world.Shops.ContainsKey taker && isForOther))
