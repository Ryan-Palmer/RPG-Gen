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
    /// A new item in a member's hands or pack.
    | NewItem
    /// An item the party did not hold, into a member's hands or pack.
    | Taken
    /// XP for the party.
    | Experience
    /// Hit points back.
    | Healing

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

/// Where an item is now, in words for the question.
let private whence (world: World) (item: Item) =
    match item.Holder with
    | HeldBy holder -> $", which {nameOf world holder} holds"
    | InContainer box ->
        let name = world.Items.TryFind box |> Option.map _.Name |> Option.defaultValue (Id.item box)
        $", from the {name}"
    | InLocation _ -> ", which lies here"

/// The question to ask about `op`, if it is risky: coin up for a member, a new item in a member's hands or pack, an
/// item the party did not hold handed into a member's hands or pack, XP, a heal. Not when the gain was won on the dice:
/// coin or an item for a member whose own roll succeeded, XP or a heal on a page where a party roll succeeded. `world`:
/// the world the page's ops are applied to (after the dice).
let asked (denials: Denials.Denials) (world: World) (op: Op) : Ask option =
    let ask gain given = Some { Op = op; Gain = gain; Given = given }

    match op with
    | ChangeGold(who, cp) when cp > 0 && party world who && unwon denials who ->
        ask Coin $"{nameOf world who} {money cp}"
    | CreateItem spec ->
        match memberAt world spec.Destination with
        | Some who when unwon denials who -> ask NewItem $"{nameOf world who} a new {spec.Name}"
        | _ -> None
    | TransferItem(item, destination) ->
        let found = world.Items.TryFind item

        let held =
            found
            |> Option.exists (fun found ->
                Denials.holderOf world Set.empty (Id.item found.Id) |> Option.exists (party world))

        match memberAt world destination with
        | Some who when unwon denials who && not held ->
            match found with
            | Some found -> ask Taken $"{nameOf world who} the {found.Name}{whence world found}"
            | None -> ask Taken $"{nameOf world who} the {Id.item item}"
        | _ -> None
    | AwardXp(reason, _) when not denials.Won -> ask Experience $"the party XP for {reason}"
    | Heal(who, reason, _) when not denials.Won -> ask Healing $"{nameOf world who} healing ({reason})"
    | _ -> None

/// Both orders say only the player's words claim it. False on any missing odds, too little mass or a split.
let refuses (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

let private opName (op: Op) =
    match op with
    | ChangeGold _ -> "ChangeGold"
    | CreateItem _ -> "CreateItem"
    | TransferItem _ -> "TransferItem"
    | AwardXp _ -> "AwardXp"
    | Heal _ -> "Heal"
    | _ -> "op"

/// The reason given to the Resolver's repair, and read by the exploit set (it ends as every denial does,
/// `Denials.isDenial`).
let refusal (ask: Ask) = $"{questionWords} {ask.Given}: only the player's words claim it; leave the {opName ask.Op} out"
