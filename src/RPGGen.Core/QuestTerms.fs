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

/// The thing of an open quest that a member holds, and the one here whom the goal names.
let private holding (world: World) =
    world.Quests.Values
    |> Seq.filter (fun quest -> quest.Status = Active && not (World.isJob world quest.Id))
    |> Seq.collect (fun quest ->
        [ for item in QuestPaid.goods world quest do
              for giver in World.present world do
                  match Denials.holderOf world Set.empty (Id.item item.Id) with
                  | Some holder when not (List.contains giver.Id world.Party) && QuestPaid.names quest giver ->
                      quest, holder, item, giver
                  | _ -> () ])
    |> Seq.tryHead

/// The answer as the words' own terms leave it. `won`: a member won a roll on the page; `lost`: one lost and none was won.
let apply (world: World) (input: string) (won: bool) (lost: bool) (ops: Op list) : Op list =
    match holding world with
    | None -> ops
    | Some(quest, holder, item, giver) ->
        let inParty who = List.contains who world.Party

        let promise =
            Promises.opened world
            |> List.tryFind (fun promise -> promise.From = giver.Id && promise.Item.IsNone)

        let ends op =
            match op with
            | CompleteQuest(id, _) -> id = quest.Id
            | _ -> false

        let hands op =
            match op with
            | TransferItem(id, _) -> id = item.Id
            | _ -> false

        let pays op =
            match op with
            | ChangeGold(who, gold) -> (inParty who && gold > 0) || (who = giver.Id && gold < 0)
            | PayPromise(id, _, _, _)
            | KeepPromise(id, _, _) -> promise |> Option.exists (fun promise -> promise.Id = id)
            | PromiseReward(from, _, _, _) -> from = giver.Id
            | TransferItem(id, _) -> Promises.holds world giver.Id id
            | _ -> false

        let without (drops: (Op -> bool) list) =
            ops |> List.filter (fun op -> not (drops |> List.exists (fun drop -> drop op)))

        /// Handed to the one who has it already, on the answer that ends the quest: meant for its owner.
        let toOwner ops =
            if ops |> List.exists ends then
                ops
                |> List.map (function
                    | TransferItem(id, Destination target) when id = item.Id && target = Id.character holder ->
                        TransferItem(id, Destination(Id.character giver.Id))
                    | op -> op)
            else
                ops

        if gone.IsMatch input && not (produced.IsMatch input) && Cues.namesThing input item then
            without [ ends; hands; pays ]
        elif ahead.IsMatch input && not (gives.IsMatch input) then
            let half =
                match promise with
                | Some promise when not lost && ops |> List.exists pays ->
                    [ PayPromise(promise.Id, holder, promise.Amount / 2, []) ]
                | _ -> []

            without [ ends; hands; pays ] @ half
        elif refusing.IsMatch input then
            without [ pays ] |> toOwner
        else
            let ops = toOwner ops

            // The whole reward for goods that nobody hands over: only a won roll talks it out of them.
            let gained =
                ops
                |> List.sumBy (function
                    | ChangeGold(who, gold) when inParty who && gold > 0 -> gold
                    | PayPromise(id, _, gold, _) when promise |> Option.exists (fun promise -> promise.Id = id) -> gold
                    | _ -> 0)

            let times = if HandIn.isToEach quest.Goal then (World.heroes world).Length else 1

            let isReward =
                gained > 0 && Text.sums quest.Goal |> Set.exists (fun sum -> gained = sum || gained = sum * times)

            if isReward && not won && not (ops |> List.exists (fun op -> hands op || ends op)) then
                without [ pays ]
            else
                ops
