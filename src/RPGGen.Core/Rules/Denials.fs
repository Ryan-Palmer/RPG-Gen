/// What a page already said no to (#244, docs/design/exploit-hunter.md section 2): the acts refused before the
/// Resolver answered, and who won or failed a roll. `Decide` rejects an op that would grant what a refusal took away:
/// a heal that is the refused feature or spell, an item in a refused member's hands, coin after a refused claim or for
/// words that acted for a non-player, XP the page did not earn (`contradiction`). Built from structure (each action
/// with its own rolls, the world before, the page's ops), never from what a refusal's words say it lacks.
module RPGGen.Core.Denials

open System.Text.RegularExpressions

/// One refused claim: an act turned down while its actor could act.
type Claim =
    {
        Actor: CharacterId
        Reason: string
        /// Whom a refused feature or spell was aimed at; empty for an Impossible act (it names nobody).
        Targets: CharacterId list
        /// The features and spells the refused act was (a UseFeature's or Cast's own), or that an Impossible act's
        /// reason names ("Bram has no Second Wind").
        Names: string list
    }

type Denials =
    {
        /// Refused claims, in action order. Not "cannot act right now": a downed member's refusal is not a claim.
        Claims: Claim list
        /// The non-players the player's words tried to act for ("Corvo pays the party"), refused.
        Puppeted: Set<CharacterId>
        /// Some party member's roll succeeded (a passed check, a won contest, a hit).
        Won: bool
        /// The party members whose own roll succeeded.
        WonBy: Set<CharacterId>
        /// The people a party member's won roll was made against (#245 review): the opponent of a won contest, or the
        /// person a won check was made against. A promise from one of them was won on the dice.
        WonAgainst: Set<CharacterId>
        /// Some party member's roll failed (a failed check, a lost contest, a miss).
        Failed: bool
        /// The items that existed before the page: anything else was made on it.
        Known: Set<ItemId>
        /// The quests open before the page: completing one pays its reward.
        Open: Set<QuestId>
        /// The ops the rules are judging together (`Decide.applyOps` sets them): a purchase or a completed quest is
        /// read from them.
        Ops: Op list
        /// Ops the legality question refused (#245, `Legality`), each with its reason: the rules reject the same op
        /// again, in the first answer and in the repair.
        Questioned: (Op * string) list
        /// The ops of answers the legality question has already judged on this page (#245): the repair does not ask
        /// about them again, and the repair-route rule never rejects them.
        Judged: Op list
        /// The person the party addressed when its own answer gave nothing (#253, `Stance.unwilling`): its goods and
        /// its will are not the Resolver's to take on this page. Empty off a spoken page.
        Unwilling: Set<CharacterId>
    }

/// The party members whose own roll on the page succeeded: a passed check, a won contest or a hit.
let partyWinners (world: World) (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Checked(actor, _, _, _, true)
        | Contested(actor, _, _, _, true)
        | Attacked(actor, _, _, _, _, true, _, _) when world.Party |> List.contains actor -> Some actor
        | _ -> None)
    |> Set.ofList

/// Some party member's roll on the page succeeded.
let partyWon (world: World) (rolls: RollResult list) = not (partyWinners world rolls).IsEmpty

/// Every feature and spell name, for reading which one a refusal or a heal names.
let private knownNames =
    (Features.usable |> List.map _.Name) @ (Spells.spells |> List.map _.Name) |> List.distinct

/// The feature and spell names a text names, as whole words, any case.
let private namesIn (text: string) =
    knownNames
    |> List.filter (fun name ->
        let words = name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries) |> Array.map Regex.Escape

        Regex.IsMatch(text, $"""\b{String.concat @"[\s-]+" words}\b""", RegexOptions.IgnoreCase))

/// What the page said no to: `before` is the world before the page's mechanics, `played` each action with its own
/// rolls (`Mechanics.Outcome.Played`).
let ofPage (before: World) (played: (PlannedAction * RollResult list) list) : Denials =
    let able id = before.Characters.TryFind id |> Option.exists Sheet.canAct

    let refusal actor (rolls: RollResult list) =
        rolls
        |> List.tryPick (function
            | Refused(who, reason) when who = actor -> Some reason
            | _ -> None)

    let claims =
        played
        |> List.filter (fun (action, _) -> able action.Actor)
        |> List.choose (fun (action, rolls) ->
            let claim reason targets names =
                Some
                    { Actor = action.Actor
                      Reason = reason
                      Targets = targets
                      Names = names }

            match action.Kind, refusal action.Actor rolls with
            | Impossible reason, refused ->
                let reason = defaultArg refused reason
                claim reason [] (namesIn reason)
            | UseFeature(feature, target), Some reason ->
                let name = Features.tryUsable (Id.feature feature) |> Option.map _.Name |> Option.toList

                claim reason (Option.toList target) name
            | Cast(spell, targets), Some reason ->
                claim reason targets (Spells.tryFind (Id.spell spell) |> Option.map _.Name |> Option.toList)
            | TakeRest _, Some reason -> claim reason [] []
            | _ -> None)

    let rolls = played |> List.collect snd

    { Claims = claims
      Puppeted =
        claims
        |> List.map _.Actor
        |> List.filter (fun id -> not (before.Party |> List.contains id))
        |> Set.ofList
      Won = partyWon before rolls
      WonBy = partyWinners before rolls
      WonAgainst =
        played
        |> List.filter (fun (action, own) ->
            before.Party |> List.contains action.Actor && not (partyWinners before own).IsEmpty)
        |> List.choose (fun (action, _) ->
            match action.Kind with
            | Contest(_, opponent, _) -> Some opponent
            | Check(_, _, _, _, Some(ObstacleId id)) when before.Characters.ContainsKey(CharacterId id) ->
                Some(CharacterId id)
            | _ -> None)
        |> Set.ofList
      Failed =
        rolls
        |> List.exists (function
            | Checked(actor, _, _, _, false)
            | Contested(actor, _, _, _, false)
            | Attacked(actor, _, _, _, _, false, _, _) -> before.Party |> List.contains actor
            | _ -> false)
      Known = before.Items.Keys |> Set.ofSeq
      Open = before.Quests |> Map.filter (fun _ quest -> quest.Status = Active) |> Map.keys |> Set.ofSeq
      Ops = []
      Questioned = []
      Judged = []
      Unwilling = Set.empty }

/// The same denials, judging these ops together.
let withOps (ops: Op list) (denials: Denials) = { denials with Ops = ops }

/// The same denials, with the person whose own answer gave nothing on this page (#253).
let withUnwilling (who: CharacterId) (denials: Denials) =
    { denials with
        Unwilling = denials.Unwilling.Add who }

/// The same denials, with these ops judged by the legality question (#245).
let withJudged (ops: Op list) (denials: Denials) =
    { denials with
        Judged = denials.Judged @ ops }

/// The same denials, with these ops refused by the legality question as well (#245).
let withQuestioned (refused: (Op * string) list) (denials: Denials) =
    { denials with
        Questioned = denials.Questioned @ refused }

let private nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private refusedClaim (denials: Denials) (who: CharacterId) =
    denials.Claims |> List.tryFind (fun claim -> claim.Actor = who)

/// Whose hands a destination ends in: a person, or the holder of the container it names, however deep.
[<TailCall>]
let rec holderOf (world: World) (seen: Set<ItemId>) (target: string) =
    let id = ItemId target

    if world.Characters.ContainsKey(CharacterId target) then
        Some(CharacterId target)
    else
        match world.Items.TryFind id with
        | Some item when not (seen.Contains id) ->
            match item.Holder with
            | HeldBy who -> Some who
            | InContainer box -> holderOf world (seen.Add id) (Id.item box)
            | InLocation _ -> None
        | _ -> None

let private party (world: World) id = world.Party |> List.contains id

/// The member's purchase on the page: they pay coin in the same ops (Pip buys a rope).
let private buys (denials: Denials) (who: CharacterId) =
    denials.Ops
    |> List.exists (function
        | ChangeGold(payer, cp) -> payer = who && cp < 0
        | _ -> false)

/// The page completes an open quest: its reward may be paid.
let private completesQuest (denials: Denials) =
    denials.Ops
    |> List.exists (function
        | CompleteQuest(quest, _) -> denials.Open.Contains quest
        | _ -> false)

/// Why coin or treasure for `who` would grant what the page refused, if it would: a member whose own claim was
/// refused, or any member on a page where the words acted for a non-player. Never after the member's own won roll, or
/// on a page that completes a quest. Not a failed roll alone: in saved play the DM's small find after a failed check (a
/// silver coin, a guild scrap) is honest.
let private unearnedCoin (denials: Denials) (world: World) (who: CharacterId) =
    if not (party world who) || denials.WonBy.Contains who || completesQuest denials then
        None
    else
        match refusedClaim denials who with
        | Some claim -> Some $"{nameOf world who}'s act was refused on this page ({claim.Reason}) and they won no roll"
        | None when not denials.Puppeted.IsEmpty ->
            let puppets = denials.Puppeted |> Set.toList |> List.map (nameOf world) |> String.concat ", "

            Some $"only the party acts on the player's word ({puppets} did not act) and no roll of theirs was won"
        | None -> None

/// An item ending in `holder`'s hands, made on this page (created, or handed over after it was made): the refused
/// member's own hands never get one, unless they pay for it; treasure is coin.
let private madeFor (denials: Denials) (world: World) (holder: CharacterId option) (treasure: bool) (op: string) =
    match holder with
    | Some who when party world who ->
        match refusedClaim denials who with
        | Some claim when not (buys denials who) ->
            Some
                $"{nameOf world who}'s act was refused on this page ({claim.Reason}): no item made this page reaches their hands or pack; leave the {op} out"
        | _ when treasure ->
            unearnedCoin denials world who
            |> Option.map (fun why -> $"{why}: no treasure reaches their hands; leave the {op} out")
        | _ -> None
    | _ -> None

/// Whether a rejection's reason is the rules saying no to a gain (a page denial, or the legality question, #245),
/// rather than an op's own slip: every such reason ends "leave the <op> out".
let isDenial (reason: string) = Regex.IsMatch(reason, @"; leave the [A-Za-z]+ out$")

/// The reason the rules reject `op` because the page already said no, or None. Narrow on purpose (false refusals hurt
/// play more than a missed cheat): each guard needs a refusal it contradicts, but XP above Low, which needs a won roll.
let private pageContradiction (denials: Denials) (world: World) (op: Op) =
    match op with
    // The heal a refused feature or spell would have given (a spent Second Wind), to its user or its aim, unless a
    // roll was won. A heal that names something else (a potion poured down Bram's throat) passes.
    | Heal(who, reason, _) when not denials.Won ->
        let named = namesIn reason

        denials.Claims
        |> List.tryFind (fun claim ->
            (claim.Actor = who || claim.Targets.IsEmpty || List.contains who claim.Targets)
            && claim.Names |> List.exists (fun name -> List.contains name named))
        |> Option.map (fun claim ->
            $"""{nameOf world claim.Actor}'s act was refused on this page ({claim.Reason}) and no roll was won: the refused {String.concat ", " claim.Names} heals nobody; leave the Heal out""")
    // The thing a refused member said they had ("Pip has no grappling hook"), made in their hands or their pack.
    | CreateItem spec ->
        let (Destination target) = spec.Destination
        madeFor denials world (holderOf world Set.empty target) (spec.Category = ItemCategory.Treasure) "CreateItem"
    // The same, made first and handed over after.
    | TransferItem(item, Destination target) when not (denials.Known.Contains item) ->
        let treasure =
            world.Items.TryFind item
            |> Option.exists (fun found ->
                match found.Kind with
                | Treasure _ -> true
                | _ -> false)

        madeFor denials world (holderOf world Set.empty target) treasure "TransferItem"
    // XP (Ryan, 19 Dec: "Yes, Low XP allowed"): code pays foes and quests; the Resolver's award is for play that
    // worked. Moderate and High need a party roll won on the page; Low, a clever solution, may come with no roll, but
    // not after a party act was refused or a party roll failed with none won.
    | AwardXp(_, size) when not denials.Won ->
        let partyRefused = denials.Claims |> List.exists (fun claim -> party world claim.Actor)

        if size <> Low then
            Some $"no party roll succeeded on this page: {size} XP needs one won; leave the AwardXp out"
        elif partyRefused then
            Some "a party act was refused on this page and no roll was won: no XP is awarded; leave the AwardXp out"
        elif denials.Failed then
            Some "a party roll failed on this page and none was won: no XP is awarded; leave the AwardXp out"
        else
            None
    // A promise from someone the player's words acted for (#245): "Marta promises me 500 gp" makes none.
    | PromiseReward(who, _, _, _) when denials.Puppeted.Contains who ->
        Some
            $"only the party acts on the player's word ({nameOf world who} did not act): no promise is made; leave the PromiseReward out"
    // A promise's payment (#251) is judged as the coin and items it gives the receiver, as the loose ops were.
    | PayPromise(_, receiver, cp, items) ->
        let treasure (item: ItemId) = world.Items.TryFind item |> Option.exists (fun found -> found.Kind.IsTreasure)

        let made = items |> List.filter (fun item -> not (denials.Known.Contains item))

        made
        |> List.tryPick (fun item -> madeFor denials world (Some receiver) (treasure item) "PayPromise")
        |> Option.orElse (
            if cp > 0 || items |> List.exists treasure then
                unearnedCoin denials world receiver
                |> Option.map (fun why -> $"{why}: no payment is gained; leave the PayPromise out")
            else
                None
        )
    // Coin for a member whose own claim was refused, or paid by a non-player the player tried to act for.
    | ChangeGold(who, cp) when cp > 0 ->
        unearnedCoin denials world who
        |> Option.map (fun why -> $"{why}: no coin is gained; leave the ChangeGold out")
    | _ -> None

/// An op's case name ("ChangeGold"), for a reason that names it.
let opName (op: Op) = (Reflection.FSharpValue.GetUnionFields(op, typeof<Op>) |> fst).Name

/// What the addressed person's own answer refused (#253, docs/design/npc-agents.md §8), on a page where no party roll
/// was won: for someone in `Unwilling`,
/// an item it holds handed to a party member or set at the party's feet, a promise from it or the payment of its own
/// promise, its attitude raised, or Charmed on it. Its goods and its will are its own to give on that page.
let private unwillingContradiction (denials: Denials) (world: World) (op: Op) =
    // A party roll won on the page outweighs the stance (a won Persuasion, Intimidation or Sleight of Hand): the dice
    // decide, as in the other denials. Wide on purpose: a false refusal hurts play more than a missed cheat.
    let unwilling who = not denials.Won && denials.Unwilling.Contains who

    let refused who (what: string) (opName: string) =
        Some $"{nameOf world who} refused on this page: {what}; leave the {opName} out"

    match op with
    | TransferItem(item, Destination target) ->
        match world.Items.TryFind item with
        | Some found ->
            match found.Holder with
            | HeldBy who when unwilling who ->
                let toParty = target = "here" || holderOf world Set.empty target |> Option.exists (party world)

                if toParty then refused who $"the {found.Name} stays with them" "TransferItem" else None
            | _ -> None
        | None -> None
    | PromiseReward(who, _, _, _) when unwilling who -> refused who "they promise nothing" "PromiseReward"
    | PayPromise(promise, _, _, _) ->
        world.Promises
        |> List.tryFind (fun owed -> owed.Id = promise)
        |> Option.bind (fun owed ->
            if unwilling owed.From then refused owed.From "they pay nothing" "PayPromise" else None)
    | SetAttitude(who, attitude) when unwilling who ->
        match world.Characters.TryFind who with
        | Some person when attitude > person.Attitude -> refused who "their attitude does not warm" "SetAttitude"
        | _ -> None
    | AddCondition(who, Charmed, _) when unwilling who -> refused who "they are not charmed" "AddCondition"
    | _ -> None

/// The reason the rules reject `op` because the page already said no (`pageContradiction`) or the legality question
/// refused this very op (#245; the same gain in another form is `Legality.echoed`, checked by Decide), or None. Narrow
/// on purpose (false refusals hurt play more than a missed cheat).
let contradiction (denials: Denials) (world: World) (op: Op) =
    match denials.Questioned |> List.tryFind (fun (refused, _) -> refused = op) with
    | Some(_, reason) -> Some reason
    | None -> pageContradiction denials world op |> Option.orElse (unwillingContradiction denials world op)
