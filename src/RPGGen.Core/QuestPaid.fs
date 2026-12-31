/// What a quest's own goal names (#587): the things it means, who of them the party holds, and the one end that code knows, a promise
/// that is paid whole. Every other end is the quest question's.
module RPGGen.Core.QuestPaid

open System.Text.RegularExpressions

let private inParty (world: World) who = List.contains who world.Party

let names (quest: Quest) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) quest.Goal

/// The things there are: one that is destroyed is kept with a tag, and nobody has it.
let private things (world: World) = world.Items.Values |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed"))

/// The things that the goal means: every word of the thing's name stands in it (a wolf's pelt is not "the wolf"), but for the "s" of whose
/// it is and the article: "Bring Marta the silver locket" means Marta's Silver Locket, and "the lantern" is not Bram's Lantern. The goal names no other
/// thing more fully (the stolen Brass Lantern, not Bram's own Lantern).
let named (world: World) (quest: Quest) : Item list =
    let goal = Cues.words quest.Goal

    let named =
        things world
        |> Seq.map (fun item -> item, Cues.words item.Name |> Names.withoutArticles |> Set.ofSeq |> Set.remove "s")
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

/// The goal asks for this thing: it means it, or names it in words that mean no other thing (a silver locket is no silver candlestick).
let private wants (world: World) (item: Item) (quest: Quest) =
    let meant = named world quest

    let rest =
        meant
        |> Seq.collect (fun other -> Cues.words other.Name)
        |> Seq.fold
            (fun (goal: string) word -> Regex.Replace(goal, $@"\b{word}\b", " ", RegexOptions.IgnoreCase))
            quest.Goal

    meant |> List.exists (fun other -> other.Id = item.Id) || Cues.namesThing rest item

let private coins = set [ "silver"; "gold"; "copper" ]

/// These words of a goal, what somebody is brought, are this thing: "the silver locket" or "it", and not "the money for the locket", "what the
/// locket fetches" or "the silver".
let private isObject (item: Item) (words: string) =
    let own = Objects.words (Cues.ownName item)

    Regex.Split(words, @",|\band\b", RegexOptions.IgnoreCase)
    |> Array.exists (fun part ->
        let what =
            Regex.Split(
                Regex.Replace(part, @"\bback\b", " ", RegexOptions.IgnoreCase),
                @"\b(?:what|whatever|for|from|of|that|which|with|in|on|at|by|after|before|when|once)\b",
                RegexOptions.IgnoreCase
            )[0]

        let head = Objects.headWords what

        Regex.IsMatch(what, @"^\s*(?:it|them)\b", RegexOptions.IgnoreCase)
        || not (Set.intersect head own).IsEmpty && (Set.intersect head coins).IsEmpty)

/// The goal has this thing brought to them: "Bring Marta the locket", "Find the locket for Marta". Not "the locket that Rook stole", nor
/// "Marta's sister", nor "Sell the locket and bring Marta the money".
let private isBroughtTo (person: Character) (item: Item) (quest: Quest) =
    let names = Cues.namingWords person.Name |> List.map Regex.Escape |> String.concat "|"

    let who = $@"(?:\w+\s+)?(?:{names})\b(?!['’]s)"
    let gives = "bring|give|return|take|deliver|carry|hand|send"
    let gets = $"{gives}|find|recover|fetch|get|win|steal"

    names <> ""
    && Regex.Matches(
        quest.Goal,
        $@"\b(?:{gives})\s+(?:back\s+)?{who}(?<what>[^.;!?]*)|\b(?:{gets})\b(?<what>(?:(?!\b(?:{gets}|to)\b)[^.;!?])*?)\b(?:to|for)\s+{who}",
        RegexOptions.IgnoreCase
       )
       |> Seq.exists (fun found -> isObject item found.Groups["what"].Value)

let private wanting (world: World) (item: Item) =
    world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active && wants world item quest)

/// An open quest has this very person get the thing.
let isFor (world: World) (taker: CharacterId) (item: Item) =
    wanting world item |> Seq.exists (isBroughtTo world.Characters[taker] item)

/// Handing this thing to them is a delivery that an open quest asks for, not a sale. A shopkeeper buys it only when the goal has it
/// brought to somebody else and does not name them: they may be the one who asked.
let isAwaited (world: World) (taker: CharacterId) (item: Item) =
    wanting world item
    |> Seq.exists (fun quest ->
        let isForOther =
            not (names quest world.Characters[taker])
            && world.Characters.Values
               |> Seq.exists (fun person ->
                   person.Id <> taker && not (inParty world person.Id) && isBroughtTo person item quest)

        not (world.Shops.ContainsKey taker && isForOther))
