/// Results the dice and the SRD already fix (#133, move 6 of the #130 audit, docs/design/code-vs-model.md): code
/// applies them, and the Resolver's ops that would apply them a second time are dropped, never rejected (like the
/// fall drops: the page counts them in its timings, "ruledropped"). A won fight's XP stays in Combat.close;
/// a completed quest's XP is in Decide (CompleteQuest).
module RPGGen.Core.Rulings

open FsToolkit.ErrorHandling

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
/// out of its grip". Not "to free Mira" or "sets Mira free": a grapple to rescue someone is still a grapple. Not "his
/// free hand" or "a loose rope" (#172): "free" and "loose" after a determiner describe a thing.
let private escapeWords =
    Cues.wholeWords
        [ @"(?<!\b(?:to|his|her|their|my|its|our|your|a|an|the|one)\s)(?<!\b(?:set|sets|setting)\s(?:\w+\s){1,2})(?:free|loose)"
          @"escap(?:e|es|ed|ing)"
          @"slip\w*\s+(?:out|away)" ]

/// Words just before an escape word that make it someone else's (#172): "before it can escape", "so it cannot slip
/// away", "to keep it from wriggling free". A third-person pronoun up to three words back (not across "and", "then",
/// "but" or punctuation), or a modal just before it ("before the wolf can escape"). Not a pronoun that starts the act
/// or a sentence: that is the actor ("He wrestles free of the wolf"; intents usually start with the actor's name).
let private othersEscape =
    System.Text.RegularExpressions.Regex(
        @"(?:(?<!(?:^|[.;:!?])\s*)\b(?:it|he|she|they|him|them)\b(?:\s+(?!(?:and|then|but)\b)\w+){0,3}|\b(?:can|cannot|could|might|may|will|would|won['’]t|can['’]t|couldn['’]t))\s+$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// The words get the actor away from a hold: an escape word that is not someone else's (`othersEscape`).
let private escapes (intent: string) =
    escapeWords.Matches intent
    |> Seq.exists (fun found -> not (othersEscape.IsMatch(intent.Substring(0, found.Index))))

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
    if escapes intent || friendlyWords.IsMatch intent || pastWords.IsMatch intent then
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

/// The condition a contest effect (the contest question's answer, #181) puts on the loser.
let effectCondition =
    function
    | Grapple -> Some Grappled
    | ShoveDown -> Some Prone
    | PushAway
    | NoHold -> None

/// Code's events for a contest the actor won (#133): the loser of a won shove falls Prone, the loser of a won grapple
/// is Grappled for `grappleMinutes`. Only an Athletics contest counts (a shove or grapple is Athletics against
/// Athletics or Acrobatics); nothing if the loser is not up or already has the condition, or if both are in the party
/// (a hand up a cliff is not a grapple: `20261210-154227-long-chron`, compass-long seed 2, page 2). A won escape
/// grapples nobody (#166); freeing the actor is left to the Resolver. With the contest question's answer (#181), the
/// answer's effect when there is one, else the words'.
let contestWonWith (answer: RulingAnswer option) (world: World) (intent: string) (check: CheckKind) (roll: RollResult) =
    match check, roll with
    | SkillCheck Athletics, Contested(actorId, _, loserId, _, true) when
        not (List.contains actorId world.Party && List.contains loserId world.Party)
        ->
        match world.Characters.TryFind loserId with
        | Some loser when loser.Life = Alive ->
            let condition =
                match answer with
                | Some(ContestAnswer effect) -> effectCondition effect
                | _ -> contestCondition loser intent

            match condition with
            | Some condition when not (loser.Conditions.ContainsKey condition) ->
                let minutes = if condition = Grappled then Some grappleMinutes else None
                Decide.conditionAdded world loser condition minutes
            | _ -> []
        | _ -> []
    | _ -> []

/// Whether the contest question is asked for this action (#181): an Athletics contest (a shove or grapple is Athletics)
/// against someone here who is up, not between two party members (`contestWonWith`'s own guards, before the dice). The
/// actor and the loser to be if the actor wins.
let contestAsked (world: World) (action: PlannedAction) =
    match action.Kind with
    | Contest(SkillCheck Athletics, opponentId, _) when
        not (List.contains action.Actor world.Party && List.contains opponentId world.Party)
        ->
        match world.Characters.TryFind action.Actor, world.Characters.TryFind opponentId with
        | Some actor, Some opponent when opponent.Life = Alive && opponent.Location = actor.Location ->
            Some(actor, opponent)
        | _ -> None
    | _ -> None

// ---------- a drunk potion ----------

let private drinkWords =
    Cues.wholeWords [ @"drinks?"; "drank"; "drinking"; @"quaff\w*"; @"swig\w*"; @"gulp\w*"; "downs"; @"sips?" ]

/// Words just before a drink word that say it does not happen (#168): "will not drink it", "won't drink", "never
/// drinks", "instead of drinking", "before drinking", "without drinking", "rather than drink". The denial must govern
/// the drink word (#172): at most an adverb ("will not yet drink") or a wish ("does not want to drink") between, so
/// "doesn't wait and drinks" and "without hesitation Mira drinks" drink.
let private notYet =
    System.Text.RegularExpressions.Regex(
        @"(?:\bnot|n['’]t|\bnever|\binstead\s+of|\bbefore|\bwithout|\brather\s+than)"
        + @"(?:\s+(?:yet|ever|even|really|quite|just|immediately|actually|first|once|again))?"
        + @"(?:\s+(?:want|wants|wanting|wish|wishes|dare|dares|try|tries|trying|intend|intends|plan|plans|mean|means|need|needs|going|bother|bothers|care|cares|like|likes|choose|chooses|decide|decides|have|has|seem|seems)\s+to)?"
        + @"(?:\s+(?:yet|ever|even|really|just|first))?\s+$",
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

/// The SRD healing potions the actor holds that code can use up (one item, not a stack), each with its size.
let healingPotions (world: World) (actor: Character) =
    world.Items.Values
    |> Seq.filter (fun item ->
        item.Holder = HeldBy actor.Id && not (item.Tags.Contains "destroyed") && item.Quantity = 1)
    |> Seq.choose (fun item -> potionHealing item |> Option.map (fun size -> item, size))
    |> Seq.toList

/// A word for a potion or a drink in the act (the drink question's pre-filter, #181).
let private potionCue =
    Cues.wholeWords
        [ @"potions?"
          @"vials?"
          @"flasks?"
          @"draughts?"
          @"elixirs?"
          @"tonics?"
          @"drinks?"
          "drank"
          "drinking"
          @"quaff\w*"
          @"swig\w*"
          @"gulp\w*"
          "downs"
          @"sips?" ]

/// Whether the drink question is asked for this action (#181): a no-roll act by someone who holds an SRD healing
/// potion code can use up, whose words name a potion or a drink. The actor and the potion it would be.
let drinkAsked (world: World) (action: PlannedAction) =
    match action.Kind with
    | NoRoll _ ->
        world.Characters.TryFind action.Actor
        |> Option.filter (fun _ -> potionCue.IsMatch action.Intent)
        |> Option.bind (fun actor ->
            healingPotions world actor
            |> List.sortBy (fun (item, _) -> Id.item item.Id)
            |> List.tryHead
            |> Option.map (fun (item, _) -> actor, item))
    | _ -> None

/// A drunk healing potion (#133): when the act's words drink a potion and the actor holds an SRD healing potion (one
/// item, not a stack: there is no event for a smaller stack), code heals the actor by its dice and uses it up. A
/// Greater potion is chosen when the words say "greater", else a plain one first. A drinker at full HP rolls nothing.
/// Not when the words name someone else here (a potion given to another to drink), nor when they deny the drink or ask
/// about it ("he will not drink it yet", "is it safe to drink?", #168). With the drink question's answer (#181): YES
/// drinks, NO does not; without one, the words decide.
let drinkWith (answer: RulingAnswer option) (rng: Rng) (world: World) (actor: Character) (intent: string) =
    let wantsGreater = intent.ToLowerInvariant().Contains "greater"

    // "Mira helps Bram drink her potion": someone else drinks it; left to the Resolver.
    let forSomeoneElse =
        world.Characters.Values
        |> Seq.exists (fun other ->
            other.Id <> actor.Id
            && other.Location = actor.Location
            && Cues.namesSomeone other.Name (Id.character other.Id) intent)

    let drunk =
        match answer with
        | Some(DrinkAnswer yes) -> yes
        | _ -> drinks intent && intent.ToLowerInvariant().Contains "potion" && not forSomeoneElse

    let potion =
        if drunk then
            healingPotions world actor
            |> Seq.sortBy (fun (item, size) -> (size = Greater) <> wantsGreater, Id.item item.Id)
            |> Seq.tryHead
        else
            None

    match potion with
    | None -> []
    | Some(item, size) ->
        let healing =
            match Srd.healDice size with
            | Some dice when actor.Hp.Current < actor.Hp.Max -> Harm.heal actor (snd (Rng.roll rng dice))
            | _ -> []

        healing @ [ ItemDestroyed(item.Id, drunkReason) ]

// ---------- the focused questions' verdicts (#181) ----------

/// How sure every option order must be (normalised over the question's answers) for an answer to count: the roll
/// check's 0.7 (`Mechanics.rollCheckThreshold`). A drink YES uses an item up, so it needs the rest check's 0.8.
let answerThreshold = 0.7

let drinkThreshold = 0.8

/// The answer every order gives at least `threshold` of the odds, normalised over `answers` (which must hold at
/// least half the mass in each order). None on any missing odds, no orders, or no answer clear in all of them.
let verdict (threshold: float) (answers: string list) (odds: Map<string, float> option list) =
    Odds.verdict threshold answers odds

/// The contest question's answer words and what each means.
let contestWords = [ "GRAPPLE", Grapple; "PRONE", ShoveDown; "PUSH", PushAway; "OTHER", NoHold ]

let contestVerdict (odds: Map<string, float> option list) =
    verdict answerThreshold (List.map fst contestWords) odds
    |> Option.bind (fun word -> contestWords |> List.tryFind (fst >> (=) word) |> Option.map snd)

/// YES needs `drinkThreshold` in every order (a drink uses the potion up); NO needs `answerThreshold`.
let drinkVerdict (odds: Map<string, float> option list) =
    match verdict drinkThreshold [ "YES"; "NO" ] odds, verdict answerThreshold [ "YES"; "NO" ] odds with
    | Some "YES", _ -> Some true
    | _, Some "NO" -> Some false
    | _ -> None

/// The tend question's answer words: a number for each dying ally (1, 2, ...), then OTHER (no single one of them).
/// Not names: Gemma's first token of a name is often one letter ("G" of GARRICK, in any case), which the odds cannot
/// read (the probe, docs/design/rulings-questions.md section 4). None past nine dying: then the words decide.
let tendWords (dying: Character list) =
    if dying.Length > 9 then
        None
    else
        Some(
            (dying |> List.mapi (fun index character -> string (index + 1), Some character.Id))
            @ [ "OTHER", None ]
        )

let tendVerdict (words: (string * CharacterId option) list) (odds: Map<string, float> option list) =
    verdict answerThreshold (List.map fst words) odds
    |> Option.bind (fun word -> words |> List.tryFind (fst >> (=) word) |> Option.map snd)

/// Whether the tend question is asked for this action (#181): a Medicine check by someone with two or more dying
/// allies here (with one, it is that one), nine at most (`tendWords`). The actor, the dying and the words.
let tendAsked (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, SkillCheck Medicine, _, _, _) ->
        world.Characters.TryFind action.Actor
        |> Option.bind (fun actor ->
            match Harm.dyingNear world actor with
            | dying when dying.Length >= 2 -> tendWords dying |> Option.map (fun words -> actor, dying, words)
            | _ -> None)
    | _ -> None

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
                // "none" is no key (#184).
                let key = Srd.chosen spec.SrdKey
                let each = key |> Option.bind Srd.priceOfKey |> Option.orElse (Srd.priceOf spec.Name)
                // Ten Iron Spikes are one bundle at 1 GP (#168).
                let bundle = max (key |> Option.map Srd.bundleOf |> Option.defaultValue 1) (Srd.bundleOf spec.Name)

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

// ---------- a member's own goods sold (#274, docs/design/sale-direction.md) ----------

let private words (pattern: string) =
    System.Text.RegularExpressions.Regex(pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase)

let private sellWords =
    words
        @"\b(?:sell|sells|selling|sold|pawn\w*|hawk(?:s|ing)?|flog(?:s|ging)?|fences|buyers?|off (?:my|his|her|their|our) hands)\b|\b(?:how much|what)\b[^.?!]*\b(?:give|pay|offer)\b[^.?!]*\bfor\b"

let private offerWords =
    words @"\b(?:offer\w*|trad(?:e|es|ing)|swap\w*|exchang\w*|part(?:s|ing)? with|let\w* go|hands? over|gives?)\b"

/// A sum of money, a loose one too ("a couple of gold", "some coin").
let private anySum =
    $@"(?:{namedSum}|\b(?:a couple of|a few|some|a bit of)\s+(?:copper|silver|gold|coins?)\b)"

/// A sum asked for the goods: "for a gold piece", "for about ten silver".
let private forSum =
    words $@"\b(?:for|at)\s+(?:about\s+|around\s+|only\s+|just\s+|at\s+least\s+)?{anySum}"

/// The member pays: they pay or buy, or a sum goes along with the thing.
let private payWords = words @"\b(?:pays|paying|buys|buying|(?:i|we|i'll|we'll|and|to) (?:pay|buy))\b"

let private sumAlong = words $@"\b(?:and|plus|with|adds?|adding|slips?|tips?|leaves?)\s+{anySum}"

/// Work done on the thing, or a thing held for its owner: a sum named beside it is a fee.
let private serviceWords =
    words
        @"\b(?:mend\w*|repair\w*|sharpen\w*|fix\w*|hon(?:e|es|ed|ing)|polish\w*|clean\w*|patch\w*|engrav\w*|enchant\w*|apprais\w*|stor(?:e|es|ing)|deposit|pledge|collateral|security)\b"

/// The player's words sell the member's own goods, and nothing in them says the member pays.
let private sells (input: string) =
    not (payWords.IsMatch input)
    && (not (sumAlong.IsMatch input) || forSum.IsMatch input)
    && (sellWords.IsMatch input
        || (offerWords.IsMatch input && forSum.IsMatch input && not (serviceWords.IsMatch input)))

/// The words name the thing, by its name's last word ("his old quarterstaff", "the pelt").
let private names (input: string) (item: Item) =
    item.Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
    |> Array.tryLast
    |> Option.exists (fun noun ->
        (words $@"\b{System.Text.RegularExpressions.Regex.Escape noun}(?:s|es)?\b").IsMatch input)

/// A member who sells their own goods is not charged for them (#274): the Resolver often writes the sale backwards
/// (the seller's `ChangeGold` below 0, the buyer's above). When the player's words sell a thing the member holds, the
/// ops hand it to someone outside the party and bring the member no goods, the member's charge becomes the same sum
/// gained; or goes, if the ops already pay them (coin up, or treasure made in their hands). A thing is sold once: a
/// member gains no more sums than the things they sell. The buyer's coin up is turned too, into what the sellers gain,
/// so the rules judge both sides as any sale's (a buyer without the coin is refused, a member's gain is asked about).
/// A buyer's side the Resolver left out is not added. Returns the ops and the charges it changed (as the Resolver wrote them).
let fixSales (world: World) (input: string) (ops: Op list) =
    let holder = Denials.holderOf world Set.empty
    let member' (who: CharacterId) = world.Party |> List.contains who

    let sales =
        if sells input then
            ops
            |> List.choose (function
                | TransferItem(id, Destination target) ->
                    match holder (Id.item id), holder target, world.Items.TryFind id with
                    | Some seller, Some buyer, Some item when member' seller && not (member' buyer) && names input item ->
                        Some(id, seller, buyer)
                    | _ -> None
                | _ -> None)
            |> List.distinctBy (fun (id, _, _) -> id)
        else
            []

    let reaches (who: CharacterId) (Destination target) = holder target = Some who

    let buysToo (who: CharacterId) =
        ops
        |> List.exists (function
            | CreateItem spec -> spec.Category <> ItemCategory.Treasure && reaches who spec.Destination
            | TransferItem(id, target) -> reaches who target && holder (Id.item id) <> Some who
            | _ -> false)

    let paidAlready (who: CharacterId) =
        ops
        |> List.exists (function
            | ChangeGold(gainer, cp) -> gainer = who && cp > 0
            | CreateItem spec -> spec.Category = ItemCategory.Treasure && reaches who spec.Destination
            | _ -> false)

    let turned (op: Op) =
        match op with
        | ChangeGold(who, cp) -> cp < 0 && List.exists (fun (_, seller, _) -> seller = who) sales && not (buysToo who)
        | _ -> false

    let soldBy (who: CharacterId) = sales |> List.filter (fun (_, seller, _) -> seller = who)

    match ops |> List.filter turned with
    | [] -> ops, []
    | charges ->
        // What each seller gains, one sum for each thing they sell: the rest of their charges go.
        let gains =
            charges
            |> List.choose (function
                | ChangeGold(who, cp) when not (paidAlready who) -> Some(who, -cp)
                | _ -> None)
            |> List.groupBy fst
            |> List.collect (fun (who, sums) -> sums |> List.truncate (soldBy who).Length)

        let buyers =
            sales
            |> List.filter (fun (_, seller, _) -> List.exists (fst >> (=) seller) gains)
            |> List.map (fun (_, seller, buyer) -> buyer, seller)
            |> List.distinct

        let owed (buyer: CharacterId) =
            buyers
            |> List.filter (fst >> (=) buyer)
            |> List.collect (fun (_, seller) -> gains |> List.filter (fst >> (=) seller))
            |> List.sumBy snd

        // Each gain and each buyer's payment stands where the first op it replaces stood.
        ops
        |> List.mapFold
            (fun (left: (CharacterId * int) list, paid: CharacterId list) op ->
                match op with
                | ChangeGold(who, cp) when turned op ->
                    match left |> List.tryFindIndex ((=) (who, -cp)) with
                    | Some index -> Some(ChangeGold(who, -cp)), (List.removeAt index left, paid)
                    | None -> None, (left, paid)
                | ChangeGold(who, cp) when cp > 0 && List.exists (fun (_, _, buyer) -> buyer = who) sales ->
                    if owed who > 0 && not (List.contains who paid) then
                        Some(ChangeGold(who, -(owed who))), (left, who :: paid)
                    else
                        None, (left, paid)
                | _ -> Some op, (left, paid))
            (gains, [])
        |> fst
        |> List.choose id,
        charges

// ---------- foes overcome without a fight ----------

/// Foes overcome without a fight between `before` and `after` (#133): NPCs who were Hostile, up and with the party
/// before, and after are Down or Dead, or no longer Hostile after a party member's success on the page (a check or
/// contest won, a hit), so a failed plea that the Resolver still rewards pays nothing. None while a fight is on
/// before or after: a fight pays its own XP (Combat.close, `Xp.awardFightXp`). Known limit: a foe calmed, angered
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
/// won fight (`Xp.awardFightXp`).
let overcomeXp (before: World) (after: World) (rolls: RollResult list) =
    match overcome before after rolls with
    | [] -> []
    | foes -> Xp.awardFightXp after foes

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

/// The Resolver's AwardXp on a page where code pays XP by rule (#133): a foe overcome without a fight (by the dice
/// already, or by a SetAttitude in these ops after a party success). The award would pay twice, so it is dropped. A
/// completed quest is seen only after the ops (`applyPaying`, #193): the rules may refuse its CompleteQuest.
/// `before`: the world before the page's mechanics; `world`: after them.
let dropXp (before: World) (world: World) (rolls: RollResult list) (ops: Op list) =
    // The world as these ops' attitude changes would leave it: enough to see a foe they would overcome.
    let calmed =
        ops
        |> List.choose (function
            | SetAttitude(who, attitude) -> Some(AttitudeChanged(who, attitude))
            | _ -> None)
        |> Evolve.fold world

    if not (overcome before calmed rolls).IsEmpty then
        let drop, keep = ops |> List.partition _.IsAwardXp
        keep, drop |> List.map (dropped "code pays this page's XP by rule")
    else
        ops, []

/// What `applyPaying` did: the world and events after the ops and code's XP, the rejected ops, the AwardXp ops it
/// dropped, and code's XP events for foes overcome without a fight.
type Paid =
    {
        World: World
        Events: Event list
        Rejected: Rejection list
        XpDropped: Rejection list
        OvercomeXp: Event list
        /// Each accepted op with the world it was decided against, in the order applied (#251, `Decide.Applied`).
        Accepted: (Op * World) list
    }

/// Apply the page's ops and pay the XP for foes overcome without a fight (#133). The AwardXp ops wait until the other
/// ops are applied (#168): when those ops overcome a foe (a Fall or Damage that downs a hostile foe, which `dropXp`
/// cannot see before the dice) or complete a quest (which pays by rule, #193), code pays and the awards are dropped;
/// otherwise they are applied after the rest, so a CompleteQuest the rules refuse leaves the award to pay.
/// `before`: the world before the page's mechanics; `world`: the world to apply the ops to.
let applyPaying (context: Decide.Context) (before: World) (world: World) (rolls: RollResult list) (ops: Op list) =
    let awards, others = ops |> List.partition _.IsAwardXp
    let applied = Decide.applyInOrder context world others
    let after, events, rejected = applied.World, applied.Events, applied.Rejected

    let questCompleted =
        events
        |> List.exists (function
            | QuestEnded(_, Completed _) -> true
            | _ -> false)

    match overcomeXp before after rolls with
    | [] when questCompleted ->
        { World = after
          Events = events
          Rejected = rejected
          XpDropped = awards |> List.map (dropped "code pays this page's XP by rule")
          OvercomeXp = []
          Accepted = applied.Accepted }
    | [] ->
        let paid = Decide.applyInOrder context after awards

        { World = paid.World
          Events = events @ paid.Events
          Rejected = rejected @ paid.Rejected
          XpDropped = []
          OvercomeXp = []
          Accepted = applied.Accepted @ paid.Accepted }
    | xp ->
        { World = Evolve.fold after xp
          Events = events
          Rejected = rejected
          XpDropped = awards |> List.map (dropped "code pays this page's XP by rule")
          OvercomeXp = xp
          Accepted = applied.Accepted }
