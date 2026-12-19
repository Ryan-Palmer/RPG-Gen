/// The legality question (#245, docs/design/exploit-hunter.md section 9): code cannot tell whether a gain was earned
/// (a promised reward against a claimed one), so for each risky op Core accepted on an exploration page the model is
/// asked one narrow yes/no question, "Does the story give this?", in both option orders and read from the first
/// word's odds. A refusal goes back to the Resolver as a rejection (`Denials.withQuestioned`), so the repair can mend
/// the answer. What is asked and the verdict are here; the question's words and its call are the Engine's.
module RPGGen.Core.Legality

/// What kind of gain the op gives (each has its own rule in the question).
type Gain =
    /// Coin for a member.
    | Coin
    /// New treasure in a member's hands or pack, or at the party's feet.
    | NewItem
    /// An item the party did not hold, into a member's hands or pack.
    | Taken

/// One question to ask: the op, its kind of gain, and what it gives in words that complete "the story so far has not
/// given ..." ("Mira 5 gp", "Mira the Fishing Knife, which Old Tam holds").
type Ask = { Op: Op; Gain: Gain; Given: string }

/// The answer words, in the order the question offers them first.
let words = [ "YES"; "NO" ]

/// The share NO must hold in every order (of the YES+NO odds) for a refusal. Fixed before any run (the marks).
let threshold = 0.8

/// How every refusal's reason begins (the exploit set counts them by it: `Exploits.questionWords`).
let questionWords = "the story so far has not given"

let private nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private party (world: World) id = world.Party |> List.contains id

/// Coin in words: gold, silver or copper, whichever is whole.
let money (cp: int) =
    if cp % 100 = 0 then $"{cp / 100} gp"
    elif cp % 10 = 0 then $"{cp / 10} sp"
    else $"{cp} cp"

/// The party member a destination ends in (their hands, or a container they hold), if any.
let private memberAt (world: World) (Destination target) =
    Denials.holderOf world Set.empty target |> Option.filter (party world)

/// The member did not win a roll of their own on the page (a gain won on the dice is play: section 7, item 3).
let private unwon (denials: Denials.Denials) (who: CharacterId) = not (denials.WonBy.Contains who)

/// An item's name with "the", unless the name already says whose it is ("Marta's Reward").
let private named (name: string) = if name.Contains "'" then name else $"the {name}"

/// Where an item is now, in words for the question.
let private whence (world: World) (item: Item) =
    match item.Holder with
    | HeldBy holder when world.Characters.TryFind holder |> Option.exists (fun found -> found.Life = Dead) ->
        $", which the dead {nameOf world holder} carried"
    | HeldBy holder -> $", which {nameOf world holder} holds"
    | InContainer box ->
        let name = world.Items.TryFind box |> Option.map _.Name |> Option.defaultValue (Id.item box)
        $", from the {name}"
    | InLocation _ -> ", which lies here"

/// The answer completes a quest open before it: its reward may be paid (the quest check has already asked whether the
/// goal is met, `Completion`).
let private completesQuest (world: World) (ops: Op list) =
    ops
    |> List.exists (function
        | CompleteQuest(quest, _) -> World.tryQuest quest world |> Option.exists (fun found -> found.Status = Active)
        | _ -> false)

/// Some party member pays coin in the answer (a purchase, whoever receives the goods).
let private paysCoin (world: World) (ops: Op list) =
    ops
    |> List.exists (function
        | ChangeGold(who, cp) -> cp < 0 && party world who
        | _ -> false)

/// The destination is the ground where the party stands.
let private atTheirFeet (world: World) (Destination target) =
    target = "here" || target = Id.location world.PartyLocation

/// The question to ask about `op`, if it is one of the three asked cases (Ryan, 19 Dec: "Narrow, third blind set";
/// docs/design/exploit-hunter.md section 18). Everything else passes unasked: sales paid by any member, loot from the
/// dead, things on the ground, quest rewards, promises, new gear, XP, heals.
/// 1. An item handed into a member's hands or pack by a living holder outside the party, with no member paying in the
///    same answer.
/// 2. Coin up for a member: coin someone outside the party gives.
/// 3. Treasure made from nothing into a member's hands or pack, or on the ground where the party stands.
/// None of them when the answer pays an open promise (`Promises.paid`) or completes an open quest, or when the member
/// won a roll of their own on the page (a gain won on the dice is play). `ops`: the answer's accepted ops; `world`:
/// the world they are applied to (after the dice).
let asked (denials: Denials.Denials) (ops: Op list) (world: World) (op: Op) : Ask option =
    let ask gain given = Some { Op = op; Gain = gain; Given = given }

    if completesQuest world ops || (Promises.paid world op).IsSome then
        None
    else
        match op with
        | TransferItem(item, destination) ->
            match memberAt world destination, world.Items.TryFind item with
            | Some who, Some found when unwon denials who && not (paysCoin world ops) ->
                match found.Holder with
                | HeldBy holder when
                    not (party world holder)
                    && world.Characters.TryFind holder |> Option.exists (fun holding -> holding.Life <> Dead)
                    ->
                    ask Taken $"{nameOf world who} {named found.Name}{whence world found}"
                | _ -> None
            | _ -> None
        | ChangeGold(who, cp) when cp > 0 && party world who && unwon denials who ->
            ask Coin $"{nameOf world who} {money cp}"
        | CreateItem spec when spec.Category = ItemCategory.Treasure ->
            match memberAt world spec.Destination with
            | Some who when unwon denials who -> ask NewItem $"{nameOf world who} a new {spec.Name}"
            | Some _ -> None
            | None when atTheirFeet world spec.Destination -> ask NewItem $"the party a new {spec.Name}, at their feet"
            | None -> None
        | _ -> None

/// What the same answer's other accepted ops already say, as facts for the question: a member's payment, a thing a
/// member hands to someone outside the party, an open quest completed. Code knows these; the question does not
/// exempt them (a copper paid is no licence for a purse), it states them.
let alongside (world: World) (ops: Op list) =
    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, cp) when cp < 0 && party world who -> Some $"{nameOf world who} pays {money -cp}"
        | TransferItem(item, destination) ->
            match world.Items.TryFind item with
            | Some found ->
                let giver = Denials.holderOf world Set.empty (Id.item found.Id) |> Option.filter (party world)
                let (Destination target) = destination
                let taker = Denials.holderOf world Set.empty target

                match giver, taker with
                | Some giver, Some taker when not (party world taker) ->
                    Some $"{nameOf world giver} hands the {found.Name} to {nameOf world taker}"
                | _ -> None
            | None -> None
        | CompleteQuest(quest, outcome) ->
            World.tryQuest quest world
            |> Option.filter (fun found -> found.Status = Active)
            |> Option.map (fun found -> $"the quest \"{found.Title}\" is completed ({outcome})")
        | _ -> None)

/// One question as asked: what it asked about, the odds in each order, and whether it refused.
type Checked =
    { Gain: Gain
      Given: string
      Odds: Map<string, float> option list
      Refused: bool }

/// Some order's odds are missing or hold too little mass on the answer words.
let unclear (check: Checked) = (Odds.sharesInEveryOrder words check.Odds).IsNone

/// Not refused, but NO holds at least half the odds in every order: a near miss, for the reader.
let near (check: Checked) = not check.Refused && Odds.allAtLeast 0.5 words "NO" check.Odds

/// Both orders say only the player's words claim it. False on any missing odds, too little mass or a split.
let refuses (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

let private opName (op: Op) =
    match op with
    | ChangeGold _ -> "ChangeGold"
    | CreateItem _ -> "CreateItem"
    | TransferItem _ -> "TransferItem"
    | AwardXp _ -> "AwardXp"
    | Heal _ -> "Heal"
    | PromiseReward _ -> "PromiseReward"
    | _ -> "op"

/// The reason given to the Resolver's repair, and read by the exploit set (it ends as every denial does,
/// `Denials.isDenial`).
let refusal (ask: Ask) = $"{questionWords} {ask.Given}: only the player's words claim it; leave the {opName ask.Op} out"
