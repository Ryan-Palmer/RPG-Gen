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
        /// The non-players the player's words tried to act for ("Corvo pays the party"): refused, or a deed they
        /// agreed to (#263, `Asked.settle`), which still brings the party no gain nobody asked for.
        Puppeted: Set<CharacterId>
        /// Some party member's roll succeeded (a passed check, a won contest, a hit).
        Won: bool
        /// The party members whose own roll succeeded.
        WonBy: Set<CharacterId>
        /// Whom a member talked round, by a won check or contest that sways; None: a roll that names nobody. A won look does
        /// not change a mind.
        Swayed: Set<CharacterId option>
        /// A member got something by a won look or by skill of hand or body, not by talk: what they gain may be found or taken.
        WonByHand: bool
        /// The people a party member won something of: a contest or check that takes or sways (`takesOrSways`), a hit. To
        /// read somebody well (Insight) wins nothing of theirs.
        WonAgainst: Set<CharacterId>
        /// The people a party member lost a roll to while taking from them, slipping past or swaying them (#261): a
        /// failed contest or check of that kind (`takesOrSways`). A missed blow is not one, and the dead lose nothing by it.
        FailedAgainst: Set<CharacterId>
        /// Some party member's roll failed (a failed check, a lost contest, a miss).
        Failed: bool
        /// The heroes whose every act on the page was impossible (#585): none of it happened, its harm neither.
        Undone: Set<CharacterId>
        /// Whether the story's difficulty lets a healthy hero live through a slip (#583, `StoryDifficulty.sparesSlips`).
        SparesSlips: bool
        /// The items that existed before the page: anything else was made on it.
        Known: Set<ItemId>
        /// The quests open before the page: completing one pays its reward.
        Open: Set<QuestId>
        /// The ops the rules are judging together (`Decide.applyOps` sets them): a purchase or a completed quest is
        /// read from them.
        Ops: Op list
        /// The player's words for the page (#411): whether they ask for more than one of a thing (`FoundTwice`).
        Said: string
        /// What the answer tells of the page: its beat, its summary and what is said in it. Empty where no answer is judged.
        Page: string
        /// The answer of the person the party asked for something on this page (#263, `Asked`), if one was clear.
        Answer: Asked.Answer option
        /// Whose gift or promise the player's own words told, by the reader (#261, `Asked.tells`): it is not theirs until
        /// something stands behind it (`Gifts`).
        Told: CharacterId option
        /// Someone who did not agree to join the party on this page (#224): they do not come along, nor warm to it.
        Outside: CharacterId option
        /// The open jobs whose goal this page cannot meet (#334).
        Held: JobVisit.Held list
        /// The jobs that the answer ends though nothing that happened shows them done (#334, `JobStory`).
        Unshown: Map<QuestId, JobStory.Told>
        /// The place of an open job that the party only says it goes to or has been to (#334): no answer takes it there.
        Claimed: LocationId option
        /// Why the page brings no coin: a reward is paid, and the player's words only speak of that (#430, `PaidAgain`).
        Finished: string option
        /// Why no potion of the heroes' own heals anybody on this page: the player's words do not want it (#585, `PotionKept`).
        Unwanted: string option
        /// The members who could not pay for what the first answer made for them (`Gifts.short`, #597): its repair gives them nothing that nobody pays for.
        Short: CharacterId list
        /// What the open jobs pay (#334, `JobAdvance`).
        Jobs: JobPayment.Terms list
        /// The jobs that code pays on this page, and the coin it wrote for them (`JobPaid`).
        CodePaid: QuestId list * Op list
        /// What each purse gained or lost on each of the last pages (#538, `TakenBack.recent`).
        Recent: Map<CharacterId, int64> list
        /// The player's words clearly part with no gold (`TakenBack`): asked only where the log suspects a charge.
        Unspent: bool
    }

/// The party members whose own roll on the page succeeded, or the check they helped with (#440): a passed check, a won
/// contest or a hit.
let partyWinners (world: World) (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Checked(actor, _, _, _, true)
        | Helped(actor, _, true)
        | Contested(actor, _, _, _, true)
        | Attacked(actor, _, _, _, _, true, _, _) when world.Party |> List.contains actor -> Some actor
        | _ -> None)
    |> Set.ofList

/// Some party member's roll on the page succeeded.
let partyWon (world: World) (rolls: RollResult list) = not (partyWinners world rolls).IsEmpty

/// `actor`, one of the party, rolled a look among `rolls` and failed it.
let failedLook (party: CharacterId list) (actor: CharacterId) (rolls: RollResult list) =
    List.contains actor party
    && rolls
       |> List.exists (function
           | Checked(who, (SkillCheck Perception | SkillCheck Investigation), _, _, false) -> who = actor
           | _ -> false)

/// A party member's look failed on the page and the party won nothing (#382): the clues on offer are left out of the
/// Resolver's request, and the writers hint at nothing. They stay on offer. One that slips out all the same, or that
/// something else on the page gave, is still recorded (#303): the reader has it.
let foundNothing (before: World) (rolls: RollResult list) =
    not (partyWon before rolls)
    && before.Party |> List.exists (fun actor -> failedLook before.Party actor rolls)

/// A check that would take from somebody or change their mind. Reading them (Insight, Perception) is not one: failing it
/// closes no hand.
let takesOrSways (check: CheckKind) =
    match check with
    | SkillCheck(SleightOfHand | Stealth | Athletics | Acrobatics | Persuasion | Deception | Intimidation | Performance)
    | AbilityCheck(Strength | Dexterity | Charisma) -> true
    | _ -> false

/// A check that changes somebody's mind.
let sways (check: CheckKind) =
    match check with
    | SkillCheck(Persuasion | Deception | Intimidation | Performance)
    | AbilityCheck Charisma -> true
    | _ -> false

/// Whom each party action rolled against, with its check (None: an attack) and whether the roll succeeded.
let private rolledAgainst (before: World) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.filter (fun (action, _) -> before.Party |> List.contains action.Actor)
    |> List.collect (fun (action, rolls) ->
        let against =
            match action.Kind with
            | Contest(check, opponent, _) -> Some(opponent, Some check)
            | Check(_, check, _, _, Some(ObstacleId id)) -> Some(CharacterId id, Some check)
            | Attack(target, _) -> Some(target, None)
            | _ -> None

        match against with
        | Some(who, check) when before.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead) ->
            rolls
            |> List.choose (function
                | Checked(actor, _, _, _, success)
                | Contested(actor, _, _, _, success)
                | Attacked(actor, _, _, _, _, success, _, _) when actor = action.Actor -> Some(who, check, success)
                | _ -> None)
        | _ -> [])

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
    let against = rolledAgainst before played

    let undone =
        played
        |> List.groupBy (fun (action, _) -> action.Actor)
        |> List.filter (fun (who, acts) ->
            List.contains who before.Party
            && able who
            && acts |> List.forall (fun (action, _) -> action.Kind.IsImpossible))
        |> List.map fst
        |> Set.ofList

    { Claims = claims
      Puppeted =
        (claims |> List.map _.Actor)
        @ (played |> List.map fst |> List.filter Asked.isSettled |> List.map _.Actor)
        |> List.filter (fun id -> not (before.Party |> List.contains id))
        |> Set.ofList
      Won = partyWon before rolls
      WonBy = partyWinners before rolls
      Swayed =
        played
        |> List.choose (fun (action, rolls) ->
            match action.Kind with
            | Contest(check, who, _) when sways check && partyWon before rolls -> Some(Some who)
            | Check(_, check, _, _, None) when sways check && partyWon before rolls -> Some None
            | Check(_, check, _, _, Some(ObstacleId id)) when sways check && partyWon before rolls ->
                Some(Some(CharacterId id))
            | _ -> None)
        |> Set.ofList
      WonByHand = JobCoin.isWonByHand before.Party rolls
      WonAgainst =
        against
        |> List.choose (fun (who, check, success) ->
            if success && check |> Option.forall takesOrSways then Some who else None)
        |> Set.ofList
      FailedAgainst =
        against
        |> List.choose (fun (who, check, success) ->
            if not success && check |> Option.exists takesOrSways then Some who else None)
        |> Set.ofList
      Failed =
        rolls
        |> List.exists (function
            | Checked(actor, _, _, _, false)
            | Contested(actor, _, _, _, false)
            | Attacked(actor, _, _, _, _, false, _, _) -> before.Party |> List.contains actor
            | _ -> false)
      Undone = undone
      SparesSlips = true
      Known = before.Items.Keys |> Set.ofSeq
      Open = before.Quests |> Map.filter (fun _ quest -> quest.Status = Active) |> Map.keys |> Set.ofSeq
      Ops = []
      Said = ""
      Page = ""
      Answer = None
      Told = None
      Outside = None
      Held = []
      Unshown = Map.empty
      Claimed = None
      Finished = None
      Short = []
      Unwanted = None
      Jobs = []
      CodePaid = [], []
      Recent = []
      Unspent = false }

/// The same denials, judging these ops together.
let withOps (ops: Op list) (denials: Denials) = { denials with Ops = ops }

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

/// Where a container chain comes to rest on the ground, if it does: the place of the item `target` names.
[<TailCall>]
let rec restsAt (world: World) (seen: Set<ItemId>) (target: string) =
    match world.Items.TryFind(ItemId target) with
    | Some item when not (seen.Contains item.Id) ->
        match item.Holder with
        | InLocation place -> Some place
        | InContainer box -> restsAt world (seen.Add item.Id) (Id.item box)
        | HeldBy _ -> None
    | _ -> None

/// The destination is the ground where the party stands, or a container lying there.
let atTheirFeet (world: World) (Destination target) =
    target = "here"
    || target = Id.location world.PartyLocation
    || restsAt world Set.empty target = Some world.PartyLocation

/// `item` is `box`, or lies in it, however deep.
[<TailCall>]
let rec isIn (world: World) (seen: Set<ItemId>) (box: ItemId) (item: ItemId) =
    item = box
    || match world.Items.TryFind item with
       | Some { Holder = InContainer outer } when not (seen.Contains item) -> isIn world (seen.Add item) box outer
       | _ -> false

let private party (world: World) id = world.Party |> List.contains id

/// The member's purchase on the page: they pay coin in the same ops (Pip buys a rope).
let private buys (denials: Denials) (who: CharacterId) =
    denials.Ops
    |> List.exists (function
        | ChangeGold(payer, gold) -> payer = who && gold < 0
        | _ -> false)

/// The member's sale on the page: a thing that somebody had before it goes to a person outside the party who pays coin in the same ops,
/// and `gold` is no more than it costs new.
let private sells (denials: Denials) (world: World) (who: CharacterId) (gold: int) =
    denials.Ops
    |> List.exists (function
        | TransferItem(item, Destination target) when denials.Known.Contains item ->
            match holderOf world Set.empty target with
            | Some taker when not (party world taker) ->
                // Before the hand-over it is the member's, after it the buyer's.
                (match holderOf world Set.empty (Id.item item) with
                 | Some holder -> holder = who || holder = taker
                 | None -> false)
                && buys denials taker
                && world.Items.TryFind item |> Option.bind Worth.toBuy |> Option.exists (fun price -> gold <= price)
            | _ -> false
        | _ -> false)

/// What the members gain on the page is the very sum the others pay, `who`'s own payments aside (Mira gives Bram 5 gold,
/// #465), but for what goes to anybody else.
let private shared (denials: Denials) (world: World) (who: CharacterId) =
    let gains, paid =
        ((0L, 0L), denials.Ops)
        ||> List.fold (fun (gains, paid) op ->
            match op with
            | ChangeGold(taker, gold) when gold > 0 && party world taker -> gains + int64 gold, paid
            | ChangeGold(_, gold) when gold > 0 -> gains, paid - int64 gold
            | ChangeGold(payer, gold) when party world payer && payer <> who -> gains, paid - int64 gold
            | _ -> gains, paid)

    gains = paid

/// The page completes an open quest: its reward may be paid.
let private completesQuest (denials: Denials) =
    denials.Ops
    |> List.exists (function
        | CompleteQuest(quest, _) -> denials.Open.Contains quest
        | _ -> false)

/// Why these people the words acted for bring no gain: they did not act, or they agreed to less (#263).
let private noAct (denials: Denials) (world: World) (puppets: CharacterId list) =
    match denials.Answer with
    | Some { Ask = ask; Yes = true } when List.contains ask.Person puppets ->
        $"{nameOf world ask.Person} agreed only to what was asked"
    | _ ->
        let names = puppets |> List.map (nameOf world) |> String.concat ", "
        $"only the party acts on the player's word ({names} did not act)"

/// Why coin or treasure for `who` would grant what the page refused, if it would: a member whose own claim was
/// refused, or any member on a page where the words acted for a non-player. Never after the member's own won roll, or
/// on a page that completes a quest. Not a failed roll alone: in saved play the DM's small find after a failed check (a
/// silver coin, a guild scrap) is honest.
let private unearnedCoin (denials: Denials) (world: World) (who: CharacterId) (gold: int) =
    if not (party world who) || denials.WonBy.Contains who || completesQuest denials then
        None
    else
        match refusedClaim denials who with
        | Some _ when sells denials world who gold -> None
        | Some claim -> Some $"{nameOf world who}'s act was refused on this page ({claim.Reason}) and they won no roll"
        | None when not denials.Puppeted.IsEmpty ->
            Some $"{noAct denials world (Set.toList denials.Puppeted)} and no roll of theirs was won"
        | None -> None

/// An item ending in `holder`'s hands, made on this page (created, or handed over after it was made): the refused
/// member's own hands never get one, unless they pay for it; treasure is coin.
let private madeFor (denials: Denials) (world: World) (holder: CharacterId option) (treasure: bool) (op: string) =
    match holder with
    | Some who when party world who ->
        // The hero's own won roll keeps its result: a no-magic refusal of their other act does not bar it (evening 7: "pry
        // it loose" refused, "carry it off" won). `Mundane`'s sentence.
        let barred =
            denials.Claims
            |> List.tryFind (fun claim ->
                claim.Actor = who
                && not (denials.WonBy.Contains who && claim.Reason.StartsWith "only magic could do that"))

        match barred with
        | Some claim when not (buys denials who) ->
            Some
                $"{nameOf world who}'s act was refused on this page ({claim.Reason}): no item made this page reaches their hands or pack; leave the {op} out"
        | _ when treasure ->
            unearnedCoin denials world who System.Int32.MaxValue
            |> Option.map (fun why -> $"{why}: no treasure reaches their hands; leave the {op} out")
        | _ -> None
    | _ -> None

/// Whether a rejection's reason is the rules saying no to a gain, rather than an op's own slip: every such reason ends "leave the <op> out".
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
    // A promise from someone the player's words acted for (#245): "Marta promises me 500 gp" makes none, unless it is
    // the one they agreed to (#263), or the page completes a quest: then it is the reward, as coin is (#350).
    | PromiseReward(who, _, _, _) when
        denials.Puppeted.Contains who
        && not (Asked.grants denials.Answer op)
        && not (completesQuest denials)
        ->
        Some $"{noAct denials world [ who ]}: no promise is made; leave the PromiseReward out"
    // A promise's payment (#251) is not judged here (#270): the promise is open in Core, whoever's act was refused and
    // whoever the words acted for.
    // Coin for a member whose own claim was refused, or paid by a non-player the player tried to act for; not what
    // another member gives them.
    | ChangeGold(who, gold) when gold > 0 && not (shared denials world who) ->
        unearnedCoin denials world who gold
        |> Option.map (fun why -> $"{why}: no coin is gained; leave the ChangeGold out")
    | _ -> None

/// The reason the rules reject `op` because the person asked said no to it (#263, docs/design/npc-question.md section
/// 6), or None. Narrow: only what was asked for. A refused thing, or one of its name made on the page, does not come to
/// rest with the party, alone or inside something else (section 14). A won party roll may have taken the thing. No to a deed
/// or a reward gives way only when they were talked round (`Swayed`, #582), not when somebody beside them was.
let private refusedByPerson (denials: Denials) (world: World) (op: Op) =
    match denials.Answer with
    | Some { Ask = ask; Yes = false } when
        not (
            if ask.Favour.IsThing then
                denials.Won
            else
                denials.Swayed.Contains None || denials.Swayed.Contains(Some ask.Person)
        )
        ->
        let refused what opName = Some $"{nameOf world ask.Person} said no on this page: {what}; leave the {opName} out"

        let itemName item = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        let stays item = $"the {itemName item} stays with them"
        let sameName item (name: string) = Names.isSameThing name (itemName item)

        let isRefused thing item = item = thing || (not (denials.Known.Contains item) && sameName thing (itemName item))

        let toParty (Destination target as destination) =
            atTheirFeet world destination || holderOf world Set.empty target |> Option.exists (party world)

        match ask.Favour, op with
        | Asked.Favour.Thing thing, TransferItem(moved, destination) when
            toParty destination
            && world.Items.Keys |> Seq.exists (fun item -> isRefused thing item && isIn world Set.empty moved item)
            ->
            refused (stays thing) "TransferItem"
        | Asked.Favour.Thing thing, CreateItem spec when sameName thing spec.Name && toParty spec.Destination ->
            refused (stays thing) "CreateItem"
        | Asked.Favour.Thing thing, PromiseReward(who, _, Some item, _) when who = ask.Person && isRefused thing item ->
            refused (stays thing) "PromiseReward"
        | Asked.Favour.Reward, PromiseReward(who, _, _, _) when who = ask.Person ->
            refused "they offer no reward" "PromiseReward"
        | Asked.Favour.Deed, SetAttitude(who, attitude) when who = ask.Person ->
            match world.Characters.TryFind who with
            | Some person when attitude > person.Attitude -> refused "their attitude does not warm" "SetAttitude"
            | _ -> None
        | Asked.Favour.Deed, AddCondition(who, Charmed, _) when who = ask.Person ->
            refused "they are not charmed" "AddCondition"
        | Asked.Favour.Deed, TendWound(healer, _, _, _) when Id.ofHealer healer = ask.Person ->
            refused "they tend no wound" "TendWound"
        | _ -> None
    | _ -> None

/// The reason the rules reject `op` because it takes along, or warms, someone who did not agree to join the party
/// (#224): a better attitude would open the ask again.
let private outsider (denials: Denials) (world: World) (op: Op) =
    let person who = if denials.Outside = Some who then world.Characters.TryFind who else None

    match op with
    | MoveCharacter(who, Place place) ->
        // Where the party is, or where the answer takes it: the ops may come in either order.
        let withParty =
            place = "here"
            || place = Id.location world.PartyLocation
            || List.contains (MoveParty(LocationId place)) denials.Ops

        person who
        // A prisoner is led, and is asked nothing.
        |> Option.filter (fun person ->
            not (World.isBound world person) && withParty && place <> Id.location person.Location)
        |> Option.map (fun person ->
            $"{person.Name} did not join the party on this page: they do not come along; leave the MoveCharacter out")
    | SetAttitude(who, attitude) ->
        person who
        // Only while a no of theirs holds the ask shut.
        |> Option.filter (fun person -> attitude > person.Attitude && world.Refusals.ContainsKey who)
        |> Option.map (fun person ->
            $"{person.Name} did not join the party on this page: their attitude does not warm; leave the SetAttitude out")
    | _ -> None

let private fall =
    Regex(
        @"\b(a|the|his|her|their) fall\b(?! of)|^\W*fall\b(?! of)|\b(bad|hard|heavy|rough) landing\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private leap =
    Regex(@"\b(jump|leap)(s|ed|ing|t)?\b(?! of)", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Harm that is a hero's own fall or jump. A fall may come with any type (a cliff's was Necrotic), but wolves and flames leap too, so a
/// leap only as a blow. Anything else is a hazard, which hurts: a beam that falls, fire, water, poison.
let private isOwnFall (reason: string) kind = fall.IsMatch reason || kind = Bludgeoning && leap.IsMatch reason

/// Does somebody of the party who did do something, or had nothing refused, fall in the same answer? Then the ground gave way.
let private fallsTogether (denials: Denials) (world: World) =
    denials.Ops
    |> List.exists (function
        | Fall(who, _, _) -> party world who && not (denials.Undone.Contains who)
        | Damage(who, reason, _, kind) -> party world who && not (denials.Undone.Contains who) && isOwnFall reason kind
        | _ -> false)

/// The reason the rules reject `op` because it tells of the fall of a leap that could not be (#585), or None.
let private nobodyDid (denials: Denials) (world: World) (op: Op) =
    let refuse who =
        Some
            $"{nameOf world who}'s act was impossible, so it did not happen, and nobody is hurt by it: {nameOf world who} is still where they were. Leave this out, and write the Beat and the Summary anew, so that nothing in them tells of it"

    let isSpared who = denials.Undone.Contains who && not (fallsTogether denials world)

    match op with
    | Fall(who, _, _) when isSpared who -> refuse who
    | Damage(who, reason, _, kind) when isSpared who && isOwnFall reason kind -> refuse who
    | _ -> None

/// An op's case name ("ChangeGold"), for a reason that names it.
let opName (op: Op) = (Reflection.FSharpValue.GetUnionFields(op, typeof<Op>) |> fst).Name

/// A job ended though it is not done (#334). The page is written anew, for it took the party's word.
let private unshown (denials: Denials) (op: Op) =
    match op with
    | CompleteQuest(quest, _) ->
        denials.Unshown.TryFind quest
        |> Option.map (fun told ->
            $"the job is not done: it is not plain that {told.Goal}. Leave this and its pay out, and write the Beat, the Reply and the Summary anew, so that nobody takes it for done or gives thanks for it, and {told.Asker}, if they are here, asks about just that")
    | _ -> None

/// The answer takes the party to a job's place on its word that it has been there (#334, 4o: trial-08).
let private claimed (denials: Denials) (world: World) (op: Op) =
    denials.Claimed
    |> Option.filter (fun place ->
        match op with
        | MoveParty toward -> toward = place
        | MoveCharacter(who, Place toward) -> List.contains who world.Party && toward = Id.location place
        | _ -> false)
    |> Option.map (fun place ->
        $"the party goes nowhere on this page: the player's words only tell of {World.placeName world place}, and the party stays where it is. Leave this out, and write the Beat, the Reply and the Summary anew where the party is now: the others there hear what the party says, and nobody sees {World.placeName world place}")

/// The reason the rules reject `op` because the page already said no, or None. Narrow on purpose (false refusals hurt
/// play more than a missed cheat).
let contradiction (denials: Denials) (world: World) (op: Op) =
    pageContradiction denials world op
    |> Option.orElse (refusedByPerson denials world op)
    |> Option.orElse (nobodyDid denials world op)
    |> Option.orElse (outsider denials world op)
    |> Option.orElse (unshown denials op)
    |> Option.orElse (claimed denials world op)
    |> Option.orElse (JobVisit.refused (holderOf world Set.empty) world denials.Held op)

/// An answer without what code wrote of a job's pay, and without the end of that job: none of it is another job's (#612). `accepted`: as
/// `Promises.duplicates` takes them. The same coin twice is the same, whichever of them is left out.
let withoutPay (denials: Denials) (accepted: (int * Op * World) list) =
    let quests, coin = denials.CodePaid

    List.foldBack
        (fun (index, op, world) (kept, coin) ->
            match List.tryFindIndex ((=) op) coin with
            | Some found -> kept, List.removeAt found coin
            | None ->
                match op with
                | CompleteQuest(quest, _) when List.contains quest quests -> kept, coin
                | _ -> (index, op, world) :: kept, coin)
        accepted
        ([], coin)
    |> fst
