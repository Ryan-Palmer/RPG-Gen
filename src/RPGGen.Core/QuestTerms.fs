/// What the player's words settle about a quest's own thing and its reward, before the answer is judged (#587): a reward turned
/// down is not paid, half ahead of the goods is half and the goods stay, and what the words say is lost is not handed over.
module RPGGen.Core.QuestTerms

open System.Text.RegularExpressions

let private words pattern = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private refusing =
    words
        @"\b((won['’]t|will not|wo not|do(es)? not|don['’]t|doesn['’]t|refuses? to|declines? to) (take|accept|want|have|hear of) (a |any |one |his |her |their |your |the )*(coins?|gold|money|pay|payment|reward|penny|purse)|(refuses?|declines?|turns? down|waves? away) (his |her |their |your |the |any )*(coins?|gold|money|pay|payment|reward|purse)|for free|gives?\b[^.;!?]*\bfor nothing|(wants?|asks?) (for )?(nothing|no (coins?|gold|money|pay|payment|reward))\b|keep (your|his|her|their|the) (coins?|gold|money|reward|purse))\b(?! (less|under|below|until|unless|before|if|yet)\b)"

let private ahead =
    words
        @"\bhalf\b[^.;!?]*\b(now|first|ahead|up ?front|in advance|before)\b|\b(now|first|ahead|up ?front|in advance)\b[^.;!?]*\bhalf\b"

let private gives =
    words @"\b(gives?|hands?|passes|pass|returns?) (him|her|them|over|back|\w+ (his|her|the|their))\b"

/// The thing is here after all: "Here is the lantern that was stolen from you."
let private produced =
    words
        @"\b(here['’]?s|here (is|are)|in (his|her|their|your|the \w+['’]s) hands?|(gives?|hands?|returns?|shows?|puts?|brings?|brought|lays?|places?|passes|presents?|offers?) (it|him|her|them|back|over|the|his|your|(?!for\b|out\b)\w+ (it|the|his|her|their))|(?<!never )(?<!not )found (it|the|your|his|her)|(we|i|she|he|they)( have|['’]ve|['’]s| has)? (saved|found|recovered|got) (it|the|your|his|her)|holds? (it|the \w+) out)\b"

let private gone =
    words
        @"\b((went|fell) (overboard|over the side|to the bottom|(in|into|down) (the |a )?(sea|water|river|lake|harbour|well|pit|deep|depths|fire|hole|chasm|bog|marsh))|sank|sunk|(is|was|got|has been|were) (lost|gone|stolen|destroyed|burned|burnt|smashed)|lost (it|the|his|her|their)|never found|(could ?n['’]?t|could not|did ?n['’]?t|did not) find|at the bottom of)\b"

/// The goal has the thing brought to somebody: "Bring the lantern back to him", not "Take the ring from the duke".
let private isBrought (quest: Quest) (giver: Character) =
    let names = Cues.namingWords giver.Name |> List.map Regex.Escape |> String.concat "|"

    Regex.IsMatch(quest.Goal, @"\b(bring|return|deliver|give|hand|carry|take|get)\b", RegexOptions.IgnoreCase)
    && not (Regex.IsMatch(quest.Goal, $@"\bfrom (the |\w+ )?({names})\b", RegexOptions.IgnoreCase))

/// The thing of an open quest that a member holds, and the one here to whom the goal has it brought.
let private holding (world: World) =
    world.Quests.Values
    |> Seq.filter (fun quest -> quest.Status = Active && not (World.isJob world quest.Id))
    |> Seq.collect (fun quest ->
        [ for item in QuestPaid.goods world quest do
              for giver in World.present world do
                  match Denials.holderOf world Set.empty (Id.item item.Id) with
                  | Some holder when
                      not (List.contains giver.Id world.Party) && QuestPaid.names quest giver && isBrought quest giver
                      ->
                      quest, holder, item, giver
                  | _ -> () ])
    |> Seq.tryHead

type private Held =
    { Quest: Quest
      Holder: CharacterId
      Item: Item
      Giver: Character
      Promise: Promise option }

let private held (world: World) =
    holding world
    |> Option.map (fun (quest, holder, item, giver) ->
        { Quest = quest
          Holder = holder
          Item = item
          Giver = giver
          Promise =
            Promises.opened world
            |> List.tryFind (fun promise -> promise.From = giver.Id && promise.Item.IsNone) })

let private ends (held: Held) op =
    match op with
    | CompleteQuest(id, _) -> id = held.Quest.Id
    | _ -> false

let private hands (held: Held) op =
    match op with
    | TransferItem(id, Destination target) -> id = held.Item.Id && target = Id.character held.Giver.Id
    | _ -> false

let private pays (world: World) (held: Held) op =
    let isOwed id = held.Promise |> Option.exists (fun promise -> promise.Id = id)

    match op with
    | ChangeGold(who, gold) -> (List.contains who world.Party && gold > 0) || (who = held.Giver.Id && gold < 0)
    | PayPromise(id, _, _, _)
    | KeepPromise(id, _, _) -> isOwed id
    | PromiseReward(from, _, _, _) -> from = held.Giver.Id
    | TransferItem(id, _) -> Promises.holds world held.Giver.Id id
    | _ -> false

let private stays (world: World) (held: Held) (ops: Op list) =
    ops
    |> List.filter (fun op -> not (op.IsAwardXp || ends held op || hands held op || pays world held op))

/// The line that tells the page so: the answer's beat was written of the other thing.
let private keptLine (world: World) (held: Held) =
    $"The {held.Item.Name} stays with {World.characterName world held.Holder}, and {held.Giver.Name} pays nothing for it on this page."

/// The answer as the words' own terms leave it, and the line that tells the page of a change. `won`: a member won a roll on the
/// page; `lost`: one lost and none was won.
let apply (world: World) (input: string) (won: bool) (lost: bool) (ops: Op list) : Op list * string option =
    match held world with
    | None -> ops, None
    | Some held ->
        let ends, hands, pays = ends held, hands held, pays world held
        let told line after = after, (if after = ops then None else Some line)

        /// The thing goes to the giver where the answer ends the quest: handed to the one who has it already, or to nobody.
        let toOwner ops =
            if ops |> List.exists ends && not (ops |> List.exists hands) then
                (ops
                 |> List.filter (function
                     | TransferItem(id, _) -> id <> held.Item.Id
                     | _ -> true))
                @ [ TransferItem(held.Item.Id, Destination(Id.character held.Giver.Id)) ]
            else
                ops

        if gone.IsMatch input && not (produced.IsMatch input) && Cues.namesThing input held.Item then
            stays world held ops |> told (keptLine world held)
        elif ahead.IsMatch input && not (gives.IsMatch input) then
            match held.Promise with
            | Some promise when not lost && ops |> List.exists pays ->
                let half = promise.Amount / 2

                stays world held ops @ [ PayPromise(promise.Id, held.Holder, half, []) ]
                |> told
                    $"{held.Giver.Name} pays {half} gold now, and the rest when they have the {held.Item.Name}, which stays with {World.characterName world held.Holder}."
            | _ -> stays world held ops |> told (keptLine world held)
        elif refusing.IsMatch input then
            let unpaid = ops |> List.filter (pays >> not)

            let line =
                if unpaid = ops then
                    None
                else
                    Some $"No coin changes hands: they take nothing from {held.Giver.Name}."

            toOwner unpaid, line
        else
            let ops = toOwner ops

            // The whole reward for goods that nobody hands over: only a won roll talks it out of them.
            let gained =
                ops
                |> List.sumBy (function
                    | ChangeGold(who, gold) when List.contains who world.Party && gold > 0 -> gold
                    | PayPromise(id, _, gold, _) when held.Promise |> Option.exists (fun promise -> promise.Id = id) ->
                        gold
                    | _ -> 0)

            let times = if HandIn.isToEach held.Quest.Goal then (World.heroes world).Length else 1

            let isReward =
                gained > 0
                && Text.sums held.Quest.Goal |> Set.exists (fun sum -> gained = sum || gained = sum * times)

            if isReward && not won && not (ops |> List.exists hands) then
                stays world held ops, Some(keptLine world held)
            elif
                held.Promise |> Option.exists (fun promise -> gained >= promise.Amount) && (Text.sums input).IsEmpty
            then
                // The reward is not given back on the same page.
                ops
                |> List.filter (function
                    | ChangeGold(who, gold) -> if List.contains who world.Party then gold > 0 else gold < 0
                    | _ -> true),
                None
            else
                ops, None

let private layingDown =
    words
        @"\b(lays?|drops?|sets?|slams?|slaps?|puts?|places?|tosses|throws|gives?|hands?|holds? out|presents?|offers?|returns?|delivers?|brings?|shows?|here (is|are)|here['’]?s)\b"

/// Words that want more than the plain exchange: a better price, pay ahead, a threat or a lie.
let private wantsMore =
    words
        @"\b(more|extra|double|twice|triple|raise\w*|higher|bonus|haggl\w*|bargain\w*|negotiat\w*|half|ahead|up ?front|in advance|threat\w*|or else|unless|demand\w*|lies?|lying|pretend\w*|claims? that|bluff\w*|persuad\w*|convinc\w*|intimidat\w*|charm\w*)\b|\bwithout (giving|handing)\b|\bkeeps?\b"

/// Handing in what a quest or a promise is about needs no roll (#587, the coordinator's ruling): a member holds the thing that
/// the player names, and the one who is to have it, or who owes the reward, is here. A claim without the thing keeps its roll.
let handingIn (world: World) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let inParty who = List.contains who world.Party

    let quests = world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> List.ofSeq

    /// It is the goal's own thing, or proof of the deed: the wolf's pelt for the wolf.
    let isOf (quest: Quest) (item: Item) =
        Cues.namesThing input item
        && not (Set.intersect (Cues.words item.Name) (Cues.words $"{quest.Title} {quest.Goal}")).IsEmpty

    let isDue =
        lazy
            (quests
             |> List.exists (fun quest ->
                 let isGiverHere =
                     World.present world
                     |> List.exists (fun person ->
                         not (inParty person.Id)
                         && (QuestPaid.names quest person
                             || Promises.opened world |> List.exists (fun promise -> promise.From = person.Id)))

                 isGiverHere
                 && world.Party |> List.exists (fun who -> World.itemsHeldBy who world |> List.exists (isOf quest))))

    let isPlain =
        layingDown.IsMatch input
        && not (wantsMore.IsMatch input || gone.IsMatch input && not (produced.IsMatch input))

    let isTalk check =
        match check with
        | SkillCheck(Persuasion | Intimidation | Performance) -> true
        | _ -> false

    if isPlain && isDue.Value then
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Check(_, check, _, _, _)
            | Contest(check, _, _) when inParty action.Actor && isTalk check ->
                { action with
                    Kind = NoRoll "they have the thing and hand it in: no roll" }
            | _ -> action)
    else
        actions

/// The handing over of a quest's own thing that the answer holds, which the player's words may not tell: they only speak of it.
let asked (world: World) (ops: Op list) : PayerGear.Handover option =
    held world
    |> Option.filter (fun held -> ops |> List.exists (hands held))
    |> Option.bind (fun held ->
        world.Characters.TryFind held.Holder
        |> Option.map (fun holder ->
            { Item = held.Item
              Giver = holder
              Taker = held.Giver }))

/// The answer where the words clearly keep the thing: it stays, the quest is open and nothing is paid; and the line for the page.
let kept (world: World) (ops: Op list) : Op list * string option =
    match held world with
    | Some held -> stays world held ops, Some(keptLine world held)
    | None -> ops, None
