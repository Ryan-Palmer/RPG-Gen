/// Results the dice and the SRD already fix (#133, move 6 of the #130 audit, docs/design/code-vs-model.md): code
/// applies them, and the Resolver's ops that would apply them a second time are dropped, never rejected (like the
/// fall and rest drops: the page counts them in its timings, "ruledropped"). A won fight's XP stays in Combat.close;
/// a completed quest's XP is in Decide (CompleteQuest).
module RPGGen.Core.Rulings

// ---------- a won shove or grapple ----------

let private grappleWords =
    Cues.wholeWords [ @"grappl\w*"; @"wrestl\w*"; "pins?"; @"pinn\w*"; "headlock" ]

/// "Grabs" or "seizes" is a grapple only when aimed at the loser ("grabs the goblin", "seizes him"), not at a thing
/// ("grabs the rope from the bandit") or a hand.
let private seizes (loser: Character) (intent: string) =
    let names =
        loser.Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.filter (fun word -> word.Length >= 3)
        |> Array.map System.Text.RegularExpressions.Regex.Escape
        |> Array.toList

    let target = String.concat "|" ([ "him"; "her"; "them"; "it" ] @ names)

    System.Text.RegularExpressions.Regex.IsMatch(
        intent,
        $@"\b(?:grab\w*|seiz\w*)\s+(?:hold\s+of\s+|onto\s+)?(?:the\s+)?(?:{target})\b(?!['’]s)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

let private shoveWords =
    Cues.wholeWords [ @"shov\w*"; @"trip\w*"; @"tackl\w*"; @"knock\w*(?:\s+\w+){0,3}?\s+(?:down|over|flat)" ]

/// Words that put the shoved one on the ground.
let private downWords =
    Cues.wholeWords [ "prone"; "down"; "flat"; "ground"; "floor"; @"trip\w*"; @"tackl\w*"; @"off\s+\w+\s+feet" ]

/// Words that push the shoved one away instead (SRD: a shove pushes 5 feet or knocks Prone).
let private awayWords = Cues.wholeWords [ @"push\w*"; "back"; "away"; "aside"; "off"; "into"; "out" ]

/// Words that get away from a hold rather than take one (#166): "breaks free", "wrestles loose", "escapes", "slips
/// out of its grip". Not "to free Mira": a grapple to rescue someone is still a grapple.
let private escapeWords =
    Cues.wholeWords [ @"(?<!\bto\s)(?:free|loose)"; @"escap(?:e|es|ed|ing)"; @"slip\w*\s+(?:out|away)" ]

/// A contest for fun, not a grapple (#166): "arm-wrestles the blacksmith".
let private friendlyWords = Cues.wholeWords [ @"arm[- ]?wrestl\w*"; @"thumb[- ]?wrestl\w*" ]

/// A shove that gets past the loser, not one that knocks them over (#166): "shoves past the wolf", "pushes his way
/// through the guards".
let private pastWords =
    Cues.wholeWords
        [ @"(?:shov|push|barg|elbow|shoulder)\w*\s+(?:(?:his|her|their|my|its|our|your)\s+way\s+)?(?:past|through|by)" ]

/// What a won Athletics contest does to its loser, read from the act's words: Grappled for a grapple; Prone for a
/// shove, unless the words push the loser away and do not put them down (then nothing: the Resolver tells where they
/// go); None for any other contest. None too for an escape, a friendly contest, or a shove past the loser (#166).
let contestCondition (loser: Character) (intent: string) =
    if escapeWords.IsMatch intent || friendlyWords.IsMatch intent || pastWords.IsMatch intent then
        None
    elif grappleWords.IsMatch intent || seizes loser intent then
        Some Grappled
    elif shoveWords.IsMatch intent then
        if awayWords.IsMatch intent && not (downWords.IsMatch intent) then None else Some Prone
    else
        None

/// How long code's Grappled lasts: a minute (10 rounds in a fight), a cut of the SRD's "until the grappler lets go or
/// the target escapes" (docs/rules-cuts.md). Untimed, it would stay to the end of the story (#131).
let grappleMinutes = 1

/// Code's events for a contest the actor won (#133): the loser of a won shove falls Prone, the loser of a won grapple
/// is Grappled for `grappleMinutes`. Only an Athletics contest counts (a shove or grapple is Athletics against
/// Athletics or Acrobatics); nothing if the loser is not up or already has the condition, or if both are in the party
/// (a hand up a cliff is not a grapple: `20261210-154227-long-chron`, compass-long seed 2, page 2). A won escape
/// grapples nobody (#166); freeing the actor is left to the Resolver.
let contestWon (world: World) (intent: string) (check: CheckKind) (roll: RollResult) =
    match check, roll with
    | SkillCheck Athletics, Contested(actorId, _, loserId, _, true) when
        not (List.contains actorId world.Party && List.contains loserId world.Party)
        ->
        match world.Characters.TryFind loserId with
        | Some loser when loser.Life = Alive ->
            match contestCondition loser intent with
            | Some condition when not (loser.Conditions.ContainsKey condition) ->
                let minutes = if condition = Grappled then Some grappleMinutes else None
                Decide.conditionAdded world loser condition minutes
            | _ -> []
        | _ -> []
    | _ -> []

// ---------- a drunk potion ----------

let private drinkWords =
    Cues.wholeWords [ @"drinks?"; "drank"; "drinking"; @"quaff\w*"; @"swig\w*"; @"gulp\w*"; "downs"; @"sips?" ]

/// Words just before a drink word that say it does not happen (#168): "will not drink it", "won't drink", "never
/// drinks", "instead of drinking", "before drinking", "without drinking", "rather than drink".
let private notYet =
    System.Text.RegularExpressions.Regex(
        @"(?:\bnot|n['’]t|\bnever|\binstead\s+of|\bbefore|\bwithout|\brather\s+than)(?:\s+\w+){0,2}\s+$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// The words drink something: a drink word not denied just before it (`notYet`) and not asked about (its sentence
/// ends in "?": "is it safe to drink?").
let private drinks (intent: string) =
    drinkWords.Matches intent
    |> Seq.exists (fun found ->
        let after = intent.Substring(found.Index)
        let mark = after.IndexOfAny [| '.'; '!'; '?'; ';' |]

        not (notYet.IsMatch(intent.Substring(0, found.Index))) && (mark < 0 || after[mark] <> '?'))

/// The reason on a potion's ItemDestroyed when code uses it up.
let drunkReason = "drunk"

/// The SRD healing a potion's name gives: Light for a Potion of Healing (2d4+2), Greater for a Potion of Greater
/// Healing (4d4+4) (Srd.healDice). None for anything else, the Superior and Supreme potions included (no dice for them
/// in Srd.healDice yet).
let potionHealing (item: Item) =
    let name = item.Name.ToLowerInvariant()

    if not (name.Contains "potion" && name.Contains "heal") then None
    elif name.Contains "superior" || name.Contains "supreme" then None
    elif name.Contains "greater" then Some Greater
    else Some Light

/// A drunk healing potion (#133): when the act's words drink a potion and the actor holds an SRD healing potion (one
/// item, not a stack: there is no event for a smaller stack), code heals the actor by its dice and uses it up. A
/// Greater potion is chosen when the words say "greater", else a plain one first. A drinker at full HP rolls nothing.
/// Not when the words name someone else here (a potion given to another to drink), nor when they deny the drink or ask
/// about it ("he will not drink it yet", "is it safe to drink?", #168).
let drink (rng: Rng) (world: World) (actor: Character) (intent: string) =
    let wantsGreater = intent.ToLowerInvariant().Contains "greater"

    // "Mira helps Bram drink her potion": someone else drinks it; left to the Resolver.
    let forSomeoneElse =
        world.Characters.Values
        |> Seq.exists (fun other ->
            other.Id <> actor.Id
            && other.Location = actor.Location
            && Cues.namesSomeone other.Name (Id.character other.Id) intent)

    let potion =
        if drinks intent && intent.ToLowerInvariant().Contains "potion" && not forSomeoneElse then
            world.Items.Values
            |> Seq.filter (fun item ->
                item.Holder = HeldBy actor.Id && not (item.Tags.Contains "destroyed") && item.Quantity = 1)
            |> Seq.choose (fun item -> potionHealing item |> Option.map (fun size -> item, size))
            |> Seq.sortBy (fun (item, size) -> (size = Greater) <> wantsGreater, Id.item item.Id)
            |> Seq.tryHead
        else
            None

    match potion with
    | None -> []
    | Some(item, size) ->
        let healing =
            match Srd.healDice size with
            | Some dice when actor.Hp.Current < actor.Hp.Max -> Decide.heal actor (snd (Rng.roll rng dice))
            | _ -> []

        healing @ [ ItemDestroyed(item.Id, drunkReason) ]

// ---------- SRD gear at its SRD price ----------

/// A sum of money in the player's words ("for a copper", "two silver", "10 gp"): then the table set the price.
let private namedSum =
    System.Text.RegularExpressions.Regex(
        @"\b(?:\d+|a|an|one|two|three|four|five|six|seven|eight|nine|ten|twelve|twenty|fifty|hundred)\s+(?:copper|silver|gold|cp|sp|gp|coins?|pieces?|crowns?|pennies|penny)\b|\bfor\s+(?:free|nothing)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// What the ops hand to whom: (member, SRD price of the lot or None if it has none). A created thing given to the
/// member, or one an NPC held passed to them (bought from a seller); a thing picked up elsewhere is not counted.
let private acquired (world: World) (ops: Op list) =
    let memberOf (Destination text) =
        let text = text.Trim().ToLowerInvariant()

        world.Party
        |> List.tryFind (fun id ->
            Id.character id = text
            || world.Characters.TryFind id
               |> Option.exists (fun character -> character.Name.ToLowerInvariant() = text))

    let heldByNpc (item: Item) =
        match item.Holder with
        | HeldBy holder -> world.Characters.TryFind holder |> Option.exists (fun npc -> npc.Kind = NonPlayer)
        | _ -> false

    ops
    |> List.choose (function
        | CreateItem spec ->
            memberOf spec.Destination
            |> Option.map (fun buyer ->
                // The Resolver gives gear an SRD key too ("Bundle of Torches", key "torch", quantity 6, in the
                // confirmation set's tinker item): the key first, then the name.
                let each =
                    Srd.chosen spec.SrdKey |> Option.bind Srd.priceOfKey |> Option.orElse (Srd.priceOf spec.Name)
                // Ten Iron Spikes are one bundle at 1 GP (#168).
                let bundle =
                    max
                        (Srd.chosen spec.SrdKey |> Option.map Srd.bundleOf |> Option.defaultValue 1)
                        (Srd.bundleOf spec.Name)

                buyer, each |> Option.map (Srd.lotPrice bundle spec.Quantity))
        | TransferItem(id, toward) ->
            match memberOf toward, world.Items.TryFind id with
            | Some buyer, Some item when heldByNpc item ->
                let each =
                    match item.Kind with
                    | Weapon key
                    | Armor key -> Srd.priceOfKey key
                    | _ -> Srd.priceOf item.Name

                Some(buyer, each |> Option.map (Srd.lotPrice (Srd.bundleOf item.Name) item.Quantity))
            | _ -> None
        | _ -> None)

/// SRD gear costs its SRD price (#133): when the Resolver charges a party member (one `ChangeGold` with a negative
/// amount, and no other gold change for them) for things the same ops hand to that member, every one of them has an SRD price, and the player's words
/// name no sum, the charge becomes the SRD total. The member must afford it; otherwise, or when anything is unpriced,
/// the charge is left as the Resolver wrote it (a bargain, a gift, a thing the tables do not list). Code never adds a
/// charge. Returns the ops and the charges it changed (as the Resolver wrote them).
let fixPrices (world: World) (input: string) (ops: Op list) =
    if namedSum.IsMatch input then
        ops, []
    else
        let lots = acquired world ops

        let changes =
            ops
            |> List.choose (function
                | ChangeGold(who, cp) -> Some(who, cp)
                | _ -> None)

        // One charge and no refund on the page (some answers write -60 and +60 for the same purchase).
        let charged (who: CharacterId) =
            changes
            |> List.filter (fun (payer, _) -> payer = who)
            |> List.map snd
            |> List.forall (fun cp -> cp < 0)
            && (changes |> List.filter (fun (payer, _) -> payer = who) |> List.length) = 1

        let srdTotal (buyer: CharacterId) =
            let theirs = lots |> List.filter (fun (who, _) -> who = buyer) |> List.map snd

            if theirs.IsEmpty || theirs |> List.exists Option.isNone then
                None
            else
                Some(theirs |> List.sumBy (Option.defaultValue 0))

        let fixedOp op =
            match op with
            | ChangeGold(who, cp) when cp < 0 && charged who ->
                match srdTotal who, world.Characters.TryFind who with
                | Some total, Some buyer when total > 0 && total <= buyer.Gold && -cp <> total ->
                    Some(ChangeGold(who, -total))
                | _ -> None
            | _ -> None

        let changed = ops |> List.choose (fun op -> fixedOp op |> Option.map (fun _ -> op))
        ops |> List.map (fun op -> fixedOp op |> Option.defaultValue op), changed

// ---------- foes overcome without a fight ----------

/// Foes overcome without a fight between `before` and `after` (#133): NPCs who were Hostile, up and with the party
/// before, and after are Down or Dead, or no longer Hostile after a party member's success on the page (a check or
/// contest won, a hit), so a failed plea that the Resolver still rewards pays nothing. None while a fight is on
/// before or after: a fight pays its own XP (Combat.close, `Decide.awardFightXp`). Known limit: a foe calmed, angered
/// again and calmed again pays twice; there is no once-per-foe mark.
let overcome (before: World) (after: World) (rolls: RollResult list) =
    if before.Combat.IsSome || after.Combat.IsSome then
        []
    else
        let party = Set.ofList before.Party

        let succeeded =
            rolls
            |> List.exists (function
                | Checked(actor, _, _, _, true)
                | Contested(actor, _, _, _, true)
                | Attacked(actor, _, _, _, _, true, _, _) -> party.Contains actor
                | _ -> false)

        before.Characters.Values
        |> Seq.filter (fun foe ->
            foe.Kind = NonPlayer
            && foe.Attitude = Hostile
            && foe.Life = Alive
            && foe.Location = before.PartyLocation)
        |> Seq.filter (fun foe ->
            after.Characters.TryFind foe.Id
            |> Option.exists (fun now -> now.Life <> Alive || (now.Attitude <> Hostile && succeeded)))
        |> Seq.map _.Id
        |> Seq.toList

/// The XP for foes overcome without a fight (#133): their stat-block XP shared among the living party members, as for a
/// won fight (`Decide.awardFightXp`).
let overcomeXp (before: World) (after: World) (rolls: RollResult list) =
    match overcome before after rolls with
    | [] -> []
    | foes -> Decide.awardFightXp after foes

// ---------- the Resolver's ops for what code already did ----------

let private dropped reason op = { Op = op; Errors = [ reason ] }

/// The Resolver's ops for results code already applied on this page (#133), from the mechanics' events and the world
/// after them: an AddCondition the mechanics already added (a won shove's Prone, a grapple, the Prone of going down), a
/// Heal for someone who drank a potion, a DestroyItem of a potion drunk. Returns the ops to apply and the dropped ones,
/// each with the reason.
let dropApplied (world: World) (mechanics: Event list) (ops: Op list) =
    let added =
        mechanics
        |> List.choose (function
            | ConditionAdded(who, condition, _) -> Some(who, condition)
            | _ -> None)
        |> Set.ofList

    let drunk =
        mechanics
        |> List.choose (function
            | ItemDestroyed(item, reason) when reason = drunkReason -> Some item
            | _ -> None)
        |> Set.ofList

    let drinkers =
        drunk
        |> Seq.choose (fun item ->
            match world.Items.TryFind item with
            | Some { Holder = HeldBy who } -> Some who
            | _ -> None)
        |> Set.ofSeq

    let reason op =
        match op with
        | AddCondition(who, condition, _) when added.Contains(who, condition) -> Some "the dice already did this"
        | Heal(who, _, _) when drinkers.Contains who -> Some "the potion already healed them"
        | DestroyItem(item, _) when drunk.Contains item -> Some "the potion is already used up"
        | _ -> None

    let drop, keep = ops |> List.partition (reason >> Option.isSome)
    keep, drop |> List.map (fun op -> dropped (reason op |> Option.defaultValue "") op)

/// The Resolver's AwardXp on a page where code pays XP by rule (#133): a CompleteQuest of an active quest, or a foe
/// overcome without a fight (by the dice already, or by a SetAttitude in these ops after a party success). The award
/// would pay twice, so it is dropped. `before`: the world before the page's mechanics; `world`: after them.
let dropXp (before: World) (world: World) (rolls: RollResult list) (ops: Op list) =
    let questDone =
        ops
        |> List.exists (function
            | CompleteQuest(id, _) -> world.Quests.TryFind id |> Option.exists (fun quest -> quest.Status = Active)
            | _ -> false)

    // The world as these ops' attitude changes would leave it: enough to see a foe they would overcome.
    let calmed =
        ops
        |> List.choose (function
            | SetAttitude(who, attitude) -> Some(AttitudeChanged(who, attitude))
            | _ -> None)
        |> Evolve.fold world

    if questDone || not (overcome before calmed rolls).IsEmpty then
        let drop, keep = ops |> List.partition _.IsAwardXp
        keep, drop |> List.map (dropped "code pays this page's XP by rule")
    else
        ops, []

/// What `applyPaying` did: the world and events after the ops and code's XP, the rejected ops, the AwardXp ops it
/// dropped, and code's XP events for foes overcome without a fight.
type Paid =
    { World: World
      Events: Event list
      Rejected: Rejection list
      XpDropped: Rejection list
      OvercomeXp: Event list }

/// Apply the page's ops and pay the XP for foes overcome without a fight (#133). The AwardXp ops wait until the other
/// ops are applied (#168): when those ops overcome a foe (a Fall or Damage that downs a hostile foe, which `dropXp`
/// cannot see before the dice), code pays and the awards are dropped; otherwise they are applied after the rest.
/// `before`: the world before the page's mechanics; `world`: the world to apply the ops to.
let applyPaying (context: Decide.Ctx) (before: World) (world: World) (rolls: RollResult list) (ops: Op list) =
    let awards, others = ops |> List.partition _.IsAwardXp
    let after, events, rejected = Decide.applyOps context world others

    match overcomeXp before after rolls with
    | [] ->
        let paid, awarded, refused = Decide.applyOps context after awards

        { World = paid
          Events = events @ awarded
          Rejected = rejected @ refused
          XpDropped = []
          OvercomeXp = [] }
    | xp ->
        { World = Evolve.fold after xp
          Events = events
          Rejected = rejected
          XpDropped = awards |> List.map (dropped "code pays this page's XP by rule")
          OvercomeXp = xp }
