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

/// What a won contest of strength does to its loser, read from the act's words: Grappled for a grapple; Prone for a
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

let private pushWords = Cues.wholeWords [ @"push\w*"; @"shov\w*" ]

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

/// What a won contest of strength does to its loser: the contest question's answer, or without one what the words say;
/// None when neither says. The edge question is asked only after the contest question found no hold or shove.
let contestEffect (answer: RulingAnswer option) (loser: Character) (intent: string) =
    match answer with
    | Some(ContestAnswer effect) -> Some effect
    | Some(EdgeAnswer _) -> Some NoHold
    | _ ->
        match contestCondition loser intent with
        | Some Grappled -> Some Grapple
        | Some _ -> Some ShoveDown
        | None when escapes intent || friendlyWords.IsMatch intent || pastWords.IsMatch intent -> Some NoHold
        | None when pushWords.IsMatch intent && awayWords.IsMatch intent -> Some PushAway
        | None -> None

/// Code's events for a contest the actor won (#133): the loser of a won shove falls Prone, the loser of a won grapple
/// is Grappled for `grappleMinutes`. Only a contest of strength counts (`OfStrength`); nothing if the loser is not up or
/// already has the condition, or if both are in the party (a hand up a cliff is not a grapple:
/// `20261210-154227-long-chron`, compass-long seed 2, page 2). A won escape grapples nobody (#166); freeing the actor is left to the Resolver. With the contest question's answer (#181), the
/// answer's effect when there is one, else the words'.
let contestWonWith (answer: RulingAnswer option) (world: World) (intent: string) (check: CheckKind) (roll: RollResult) =
    match check, roll with
    | OfStrength, Contested(actorId, _, loserId, _, true) when
        not (List.contains actorId world.Party && List.contains loserId world.Party)
        ->
        match world.Characters.TryFind loserId with
        | Some loser when loser.Life = Alive ->
            match contestEffect answer loser intent |> Option.bind effectCondition with
            | Some condition when not (loser.Conditions.ContainsKey condition) ->
                let minutes = if condition = Grappled then Some grappleMinutes else None
                Decide.conditionAdded world loser condition minutes
            | _ -> []
        | _ -> []
    | _ -> []

/// Whether the contest question is asked for this action (#181): a contest of strength (`OfStrength`)
/// against someone here who is up, not between two party members (`contestWonWith`'s own guards, before the dice). The
/// actor and the loser to be if the actor wins.
let contestAsked (world: World) (action: PlannedAction) =
    match action.Kind with
    | Contest(OfStrength, opponentId, _) when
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
            Potions.heldBy world actor.Id
            |> List.sortBy (fun (item, _) -> Id.item item.Id)
            |> List.tryHead
            |> Option.map (fun (item, _) -> actor, item))
    | _ -> None

/// A drunk healing potion (#133): when the act's words drink a potion and the actor holds an SRD healing potion,
/// code heals the actor by its dice and uses it up (of a stack, one). A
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
            Potions.heldBy world actor.Id
            |> Seq.sortBy (fun (item, size) -> (size = Greater) <> wantsGreater, Id.item item.Id)
            |> Seq.tryHead
        else
            None

    match potion with
    | None -> []
    | Some(item, size) ->
        let healing =
            match Srd.healDice size with
            | Some dice when actor.Hp.Current < actor.Hp.Max -> Harm.healRolled actor dice (Rng.roll rng dice)
            | _ -> []

        healing @ Potions.useUp world item drunkReason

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

/// The edge question's answer words (#398) and what each gives.
let edgeWords = [ "OPEN", Opening; "WEAK", Hinder; "STOP", GiveUp; "OTHER", NoEdge ]

let edgeVerdict (odds: Map<string, float> option list) =
    verdict answerThreshold (List.map fst edgeWords) odds
    |> Option.bind (fun word -> edgeWords |> List.tryFind (fst >> (=) word) |> Option.map snd)

/// The answer words of the question whether a hero gets out of the way (#547).
let clearWords = [ "CLEAR"; "OTHER" ]

/// Only when CLEAR has 0.8 in every order: in doubt the act gives nothing.
let clearVerdict (odds: Map<string, float> option list) = verdict 0.8 clearWords odds = Some "CLEAR"

/// Whether a hero goes with the party out of a fight (#397): only when GO is clear in every order. In doubt they stay, so
/// that nobody is taken out of a fight unasked.
let leaveVerdict (odds: Map<string, float> option list) = verdict answerThreshold [ "GO"; "STAY" ] odds = Some "GO"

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
        @"\b(?:\d+|a|an|one|two|three|four|five|six|seven|eight|nine|ten|twelve|twenty|fifty|hundred)\s+(?:copper|silver|electrum|gold|platinum|cp|sp|ep|gp|pp|coins?|pieces?|crowns?|pennies|penny)\b|\bfor\s+(?:free|nothing)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// Whether the words name a sum, also one that `Text.sums` cannot read ("two crowns", "for nothing").
let namesSum (input: string) = namedSum.IsMatch input

let private bargaining = set [ Persuasion; Deception; Intimidation; Performance ]

/// A party member won a social roll on the page: the price may be what they talked it down to (#324).
let haggled (world: World) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.exists (fun (action, rolls) ->
        List.contains action.Actor world.Party
        && (match action.Kind with
            | AbilityOrSkillCheck(_, SkillCheck skill, _)
            | Contest(SkillCheck skill, _, _) -> bargaining.Contains skill
            | _ -> false)
        && rolls
           |> List.exists (function
               | Checked(actor, _, _, _, true)
               | Contested(actor, _, _, _, true) -> actor = action.Actor
               | _ -> false))

let isHeldByParty (world: World) (item: Item) =
    match item.Holder with
    | HeldBy who -> List.contains who world.Party
    | _ -> false

/// What the ops hand to whom: (member, how many, SRD price of the lot or None if it has none). A created thing given to the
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
                let price = key |> Option.bind Srd.listedKey |> Option.orElse (Srd.listed spec.Name)
                // "10 Torches", quantity 1: how many there are is in doubt, so the lot has no price (#360).
                let counted = spec.Quantity <= 1 && System.Char.IsDigit((spec.Name.Trim() + " ")[0])

                buyer,
                spec.Quantity,
                price |> Option.filter (fun _ -> not counted) |> Option.map (Srd.buyPrice spec.Quantity))
        | TransferItem(id, toward) ->
            match memberOf toward, world.Items.TryFind id with
            | Some buyer, Some item when heldByNpc item -> Some(buyer, item.Quantity, Promises.price item)
            | _ -> None
        | _ -> None)

/// The ops with each member's charge made the sum beside it, and the gain of the old sum by somebody outside the party
/// with it (#324): one gain for all the charges together, or one for each.
let private recharged (world: World) (charges: (CharacterId * int * int) list) (ops: Op list) =
    let gains =
        ops
        |> List.indexed
        |> List.choose (function
            | index, ChangeGold(who, gold) when gold > 0 && not (List.contains who world.Party) -> Some(index, gold)
            | _ -> None)

    let each = charges |> List.map (fun (_, asked, total) -> asked, total)
    let together = List.sumBy fst each, List.sumBy snd each
    let paid = if gains |> List.exists (snd >> (=) (fst together)) then [ together ] else each

    let gained =
        paid
        |> List.fold
            (fun (gained: Map<int, int>) (asked, total) ->
                gains
                |> List.tryFind (fun (index, gold) -> gold = asked && not (gained.ContainsKey index))
                |> Option.fold (fun gained (index, _) -> gained.Add(index, total)) gained)
            Map.empty

    ops
    |> List.mapi (fun index op ->
        match op with
        | ChangeGold(who, _) when gained.ContainsKey index -> ChangeGold(who, gained[index])
        | ChangeGold(who, gold) ->
            charges
            |> List.tryPick (fun (buyer, asked, total) ->
                if who = buyer && gold = -asked then Some(ChangeGold(who, -total)) else None)
            |> Option.defaultValue op
        | _ -> op)

/// `asked` is a price agreed among the `named` sums: one of them for the lot or for each thing or bundle, or several of
/// them together (one for each thing).
let agreed (named: Set<int>) (count: int) (asked: int) =
    let within = named |> Set.filter (fun sum -> sum > 0 && sum <= asked)

    let totals =
        within
        |> Set.fold
            (fun totals sum -> totals |> Set.map ((+) sum) |> Set.filter ((>=) asked) |> Set.union totals)
            (set [ 0 ])

    totals.Contains asked || within |> Set.exists (fun sum -> asked % sum = 0 && asked / sum <= count)

/// The words of the last two pages, where a price may have been agreed (#324).
let lastTold (pages: Page list) =
    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.collect (fun page -> [ page.Input; page.Beat; page.Narration ])

/// SRD gear costs its SRD price (#133): when the Resolver charges a party member (one `ChangeGold` with a negative
/// amount, and no other gold change for them) for things the same ops hand to that member, every one of them has an SRD price, and the player's words
/// name no sum, the charge becomes the SRD total. The member must afford it; otherwise, or when anything is unpriced,
/// the charge is left as the Resolver wrote it (a bargain, a gift, a thing the tables do not list). So is one that also pays somebody
/// else (a toll beside the goods), and an agreed price
/// (#324): what `told` (`lastTold`) or the player's words name (`agreed`), or any charge on a page where the
/// party won a social roll (`played`). Code never adds a charge. Returns the ops and the charges it changed (as the
/// Resolver wrote them).
let fixPrices
    (world: World)
    (told: string list)
    (played: (PlannedAction * RollResult list) list)
    (input: string)
    (ops: Op list)
    =
    if namesSum input || haggled world played then
        ops, []
    else
        let lots = acquired world ops

        let changes =
            ops
            |> List.choose (function
                | ChangeGold(who, gold) -> Some(who, gold)
                | _ -> None)

        // One charge and no refund on the page (some answers write -60 and +60 for the same purchase).
        let charged (who: CharacterId) =
            changes
            |> List.filter (fun (payer, _) -> payer = who)
            |> List.map snd
            |> List.forall (fun gold -> gold < 0)
            && (changes |> List.filter (fun (payer, _) -> payer = who) |> List.length) = 1

        let named = input :: told |> List.map Text.sums |> Set.unionMany

        /// The SRD total of what the buyer gets, unless they are charged a price agreed for it.
        let srdTotal (buyer: CharacterId) (asked: int) =
            let theirs = lots |> List.filter (fun (who, _, _) -> who = buyer)
            let count = theirs |> List.sumBy (fun (_, quantity, _) -> max 1 quantity)

            if theirs.IsEmpty || agreed named count asked then
                None
            else
                theirs |> List.traverseOptionM (fun (_, _, price) -> price) |> Option.map List.sum

        /// The charge is for more than the goods: people outside the party gain it in parts, or gain what is left of it beside the
        /// goods' price. What another member's charge pays is no part of it.
        let paysOthers (who: CharacterId) (asked: int) (total: int) =
            let gains =
                changes
                |> List.filter (fun (one, gold) -> gold > 0 && not (List.contains one world.Party))
                |> List.map snd

            let others =
                changes |> List.filter (fun (one, gold) -> gold < 0 && one <> who) |> List.map (snd >> (~-))

            let left =
                (gains, others)
                ||> List.fold (fun left paid ->
                    match left |> List.tryFindIndex ((=) paid) with
                    | Some index -> List.removeAt index left
                    | None -> left)

            not left.IsEmpty
            && not (List.contains asked left)
            && (List.sum left = asked || List.sum left + total = asked)

        let charges =
            changes
            |> List.choose (fun (who, gold) ->
                if gold < 0 && charged who then
                    match srdTotal who -gold, world.Characters.TryFind who with
                    | Some total, Some buyer when
                        total > 0 && total <= buyer.Purse && -gold <> total && not (paysOthers who -gold total)
                        ->
                        Some(who, -gold, total)
                    | _ -> None
                else
                    None)

        recharged world charges ops, charges |> List.map (fun (who, asked, _) -> ChangeGold(who, -asked))

// ---------- foes overcome without a fight ----------

/// Did a member of the party win a roll: a check, a contest or a hit?
let private succeeded (party: CharacterId list) (rolls: RollResult list) =
    rolls
    |> List.exists (function
        | Checked(actor, _, _, _, true)
        | Contested(actor, _, _, _, true)
        | Attacked(actor, _, _, _, _, true, _, _) -> List.contains actor party
        | _ -> false)

/// The rolls that may have calmed a foe (#582): where a roll to talk them round was lost, a won look did not.
let private mayCalm (party: CharacterId list) (rolls: RollResult list) =
    let lostPlea =
        rolls
        |> List.exists (function
            | Checked(actor, check, _, _, false) -> List.contains actor party && Denials.sways check
            | _ -> false)

    rolls
    |> List.filter (function
        | Checked(_, (SkillCheck Perception | SkillCheck Investigation), _, _, _) -> not lostPlea
        | _ -> true)

/// Foes overcome without a fight between `before` and `after` (#133): NPCs who were Hostile, up and with the party
/// before, and after are Down or Dead, or knocked out or no longer Hostile after a party member's success on the page (a check or
/// contest won, a hit), so a failed plea that the Resolver still rewards pays nothing. None while a fight is on
/// before or after: a fight pays its own XP (Combat.close, `Xp.awardFightXp`). A foe
/// calmed, angered again and calmed again is overcome twice and paid for once (`World.PaidFoes`, #360).
let overcome (before: World) (after: World) (rolls: RollResult list) =
    if before.Combat.IsSome || after.Combat.IsSome then
        []
    else
        let succeeded = mayCalm before.Party rolls |> succeeded before.Party

        before.Characters.Values
        |> Seq.filter (fun foe ->
            foe.Kind = NonPlayer
            && foe.Attitude = Hostile
            && foe.Life = Alive
            && foe.Location = before.PartyLocation)
        |> Seq.filter (fun foe ->
            after.Characters.TryFind foe.Id
            |> Option.exists (fun now ->
                let isKnockedOut =
                    now.Conditions.ContainsKey Unconscious && not (foe.Conditions.ContainsKey Unconscious)

                now.Life <> Alive || ((now.Attitude <> Hostile || isKnockedOut) && succeeded)))
        |> Seq.map _.Id
        |> Seq.toList

/// The XP for foes overcome without a fight (#133): their stat-block XP shared among the living party members, as for a
/// won fight (`Xp.awardFightXp`). Each is worth what they were as a foe, and one who joined the party on the page takes no
/// share of it.
let private xpAsFoes (before: World) (after: World) (foes: CharacterId list) =
    match foes with
    | [] -> []
    | foes ->
        let asFoes =
            foes
            |> List.fold
                (fun (characters: Map<_, _>) foe -> characters.Add(foe, before.Characters[foe]))
                after.Characters

        Xp.awardFightXp
            { after with
                Party = before.Party
                Characters = asFoes }
            foes

/// `overcome`, paid.
let overcomeXp (before: World) (after: World) (rolls: RollResult list) =
    overcome before after rolls |> xpAsFoes before after

/// The XP for enemies whom a won roll mastered and who yielded only as they were tied up (docs/design/bound.md), after the
/// answer's own events: `after` is the world with the ropes on. Not for one tied in his sleep, nor beside XP that the answer gave itself.
let tiedXp (before: World) (after: World) (rolls: RollResult list) (events: Event list) =
    let isGiven = events |> List.exists _.IsXpGained && not (events |> List.exists _.IsFoesPaid)

    overcome before after rolls
    |> List.filter (fun foe ->
        not isGiven
        && World.isBound after after.Characters[foe]
        && not (before.Characters[foe].Conditions.ContainsKey Unconscious))
    |> xpAsFoes before after

/// The events of a danger's foes who give way as a page closes (`Dangers.yielded`), and their XP when a won roll made
/// them, as if the Resolver had calmed them. None for a foe that they hid from, or that obeyed without a roll.
let sentOff
    (world: World)
    (reason: Dangers.Reason)
    (foes: (CharacterId * Dangers.Yields) list)
    (rolls: RollResult list)
    =
    let events = Dangers.yielded foes

    let overcome =
        if reason.IsWon && succeeded world.Party rolls then
            foes |> List.filter (snd >> _.IsHoldsBack >> not) |> List.map fst
        else
            []

    events @ Xp.awardFightXp (Evolve.fold world events) overcome

// ---------- the Resolver's ops for what code already did ----------

let private dropped reason op = { Op = op; Errors = [ reason ] }

/// The Resolver's ops for results code already applied on this page (#133), from the mechanics' events and the world
/// after them: an AddCondition the mechanics already added (a won shove's Prone, a grapple, the Prone of going down), a
/// Heal for someone who drank a potion or a Heal naming the spell that healed them (#333), a DestroyItem of a potion drunk.
/// One act of care heals once (#606): a Heal for somebody whom a feature or a rest healed goes too
/// (`dropTended` has the healer's care). Returns the ops to apply and the dropped ones, each with the reason.
let dropApplied (world: World) (mechanics: Event list) (played: (PlannedAction * RollResult list) list) (ops: Op list) =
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
            // One of a stack: nothing else on a page makes a stack smaller.
            | QuantitySet(item, _) -> Some item
            | _ -> None)
        |> Set.ofList

    let drinkers =
        drunk
        |> Seq.choose (fun item ->
            match world.Items.TryFind item with
            | Some { Holder = HeldBy who } -> Some who
            | _ -> None)
        |> Set.ofSeq

    // Everyone healed after a spell slot was spent (#333): the spell that spent it rolled its own dice.
    let spellHealed =
        mechanics
        |> List.skipWhile (function
            | ResourceSet(_, pool, _) -> not (Spellcasting.isSlotPool pool)
            | _ -> true)
        |> List.choose (function
            | Healed(who, _, _) -> Some who
            | _ -> None)
        |> Set.ofList

    // Healed by an act of this kind, by its own dice, unless the reason names somebody else who did it (#606).
    let healedBy isAct who (why: string) =
        let healers = played |> List.map fst |> List.filter (_.Kind >> isAct) |> List.map _.Actor

        let isAnothers (other: Character) =
            other.Id <> who
            && not (List.contains other.Id healers)
            && Cues.namesSomeone other.Name (Id.character other.Id) why

        not healers.IsEmpty
        && mechanics
           |> List.exists (function
               | Healed(one, _, _) -> one = who
               | _ -> false)
        && not (world.Characters.Values |> Seq.exists isAnothers)

    let reason op =
        match op with
        | AddCondition(who, condition, _) when added.Contains(who, condition) -> Some "the dice already did this"
        | Heal(who, _, _) when drinkers.Contains who -> Some "the potion already healed them"
        | Heal(who, why, _) when spellHealed.Contains who && Spellcasting.namesHealing why ->
            Some "the spell already healed them"
        | Heal(who, why, _) when healedBy _.IsUseFeature who why -> Some "the feature already healed them"
        | Heal(who, why, _) when healedBy _.IsTakeRest who why -> Some "the rest already healed them"
        | DestroyItem(item, _) when drunk.Contains item -> Some "the potion is already used up"
        | _ -> None

    let drop, keep = ops |> List.partition (reason >> Option.isSome)
    keep, drop |> List.map (fun op -> dropped (reason op |> Option.defaultValue "") op)

/// The ops without a Heal for somebody whom a TendWound in the same answer tends (#606), and those left out. `refused`: the patients
/// whose TendWound the rules refuse. Theirs stays, or nobody would heal them.
let dropTended (world: World) (refused: Set<CharacterId>) (ops: Op list) =
    let tended =
        ops
        |> List.choose (function
            | TendWound(_, patient, _, _) when not (refused.Contains patient) -> Some patient
            | _ -> None)
        |> Set.ofList

    /// A healing potion that this answer uses up is a cure of its own.
    let isDrunk (why: string) =
        ops
        |> List.exists (function
            | DestroyItem(item, _) ->
                world.Items.TryFind item
                |> Option.exists (fun item ->
                    (Potions.healing item).IsSome && Cues.wholeWords [ "potions?" ] |> _.IsMatch(why))
            | _ -> false)

    let drop, keep =
        ops
        |> List.partition (function
            | Heal(who, why, _) -> tended.Contains who && not (isDrunk why)
            | _ -> false)

    keep, drop |> List.map (dropped "their wound is tended already")

/// The ops without a Heal for the dying whom a won Medicine check of this page made stable (#582, docs/design/heal-and-goods-source.md):
/// by the rules that gives no hit points. Those left out, and whom they were for. Where something else may heal them the Heal stays: an act
/// of another kind on the page, a healer in the words, or a spell or a thing in the Heal's reason.
let dropStable
    (world: World)
    (mechanics: Event list)
    (played: (PlannedAction * RollResult list) list)
    (rolls: RollResult list)
    (input: string)
    (ops: Op list)
    =
    let tenders =
        rolls
        |> List.choose (function
            | Checked(actor, SkillCheck Medicine, _, _, true) -> Some actor
            | _ -> None)

    let isOnlyCare who =
        played
        |> List.forall (fun (action, _) -> action.Actor = who || action.Kind.IsCheck || action.Kind.IsAttack)

    let isAnothers who (why: string) =
        world.Characters.Values
        |> Seq.exists (fun other ->
            other.Id <> who
            && not (List.contains other.Id tenders)
            && Cues.namesSomeone other.Name (Id.character other.Id) why)

    let isThings (why: string) =
        world.Items.Values |> Seq.exists (Cues.namesThing why)
        || ops
           |> List.exists (function
               | CreateItem spec -> Cues.namesSomeone spec.Name (Slug.ofName spec.Name) why
               | _ -> false)

    let isStable op =
        match op with
        | Heal(who, why, _) ->
            not tenders.IsEmpty
            && mechanics |> List.contains (DeathSaveRolled(who, DeathSaves.stable))
            && isOnlyCare who
            && not (FirstAid.byHealer world [ input; why ] ops who)
            && not (isAnothers who why || Spellcasting.namesHealing why || isThings why)
        | _ -> false

    let drop, keep = ops |> List.partition isStable

    let patients =
        drop
        |> List.choose (function
            | Heal(who, _, _) -> Some who
            | _ -> None)
        |> List.distinct

    keep, drop |> List.map (dropped "first aid makes them stable and gives no hit points"), patients

/// The Resolver's conditions on heroes (#281, #293, docs/design/condition-sources.md): a hero's condition comes only from
/// what code plays (a fall that hurts, 0 hp, a spell, a won shove or grapple). Asked for the state a failure leaves, the
/// model names one whether or not anything on the page causes it. Anyone else keeps theirs: a foe tied up or knocked
/// out is the players' doing. Returns the ops to apply and the dropped ones, each with the reason.
let dropHeroConditions (world: World) (ops: Op list) =
    let drop, keep =
        ops
        |> List.partition (function
            | AddCondition(who, _, _) -> List.contains who world.Party
            | _ -> false)

    keep, drop |> List.map (dropped "a hero's conditions come from what code plays")

/// Words of a blow that puts somebody out.
let private knocksOut =
    Cues.wholeWords [ @"knock\w*\b.*\b(?:out|cold|senseless|unconscious)"; "pommel" ]

/// The Resolver's conditions that a spell of this page would have given, had it been cast: its caster fell before their turn, or the rules
/// refused it, so no slot was spent (`events`: the mechanics'). Sleep's is told as Unconscious too. Returns the ops to apply and the
/// dropped ones, each with the reason. Not Unconscious, when another hero knocks that one out on this page.
let dropUncast (events: Event list) (actions: PlannedAction list) (ops: Op list) =
    let hasPaid who =
        events
        |> List.exists (function
            | ResourceSet(one, _, _) -> one = who
            | _ -> false)

    let uncast =
        actions
        |> List.collect (fun action ->
            match action.Kind with
            | Cast(SpellId key, targets) when not (hasPaid action.Actor) ->
                match Spells.tryFind key with
                | Some({ Effect = Spells.ForcedSave { OnFail = gives } } as spell) when spell.Level > 0 ->
                    let isKnockedOut who =
                        let id = Id.character who

                        actions
                        |> List.exists (fun other ->
                            other.Actor <> action.Actor
                            && knocksOut.IsMatch other.Intent
                            && Cues.namesSomeone (id.Replace('-', ' ')) id other.Intent)

                    [ for who in targets do
                          for condition in gives do
                              who, condition

                          if List.contains Incapacitated gives && not (isKnockedOut who) then
                              who, Unconscious ]
                | _ -> []
            | _ -> [])

    let drop, keep =
        ops
        |> List.partition (function
            | AddCondition(who, condition, _) -> List.contains (who, condition) uncast
            | _ -> false)

    keep, drop |> List.map (dropped "the spell that would do this was not cast")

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
    elif ops |> List.exists _.IsStartQuest then
        let drop, keep = ops |> List.partition _.IsAwardXp
        keep, drop |> List.map (dropped "a job taken is no job done: it pays its XP when it ends (#587)")
    else
        ops, []

/// What `applyPaying` did: the world and events after the ops and code's XP, the rejected ops, the AwardXp ops it
/// dropped, and code's XP events for foes overcome without a fight.
type Paid =
    {
        World: World
        Events: Event list
        Rejected: Rejection list
        /// The refused ops the answer is right without (`Decide.Applied.Idle`, #325, #413, #411), each with its position in the
        /// page's ops (in the smaller answer when `Lowered`, whose ops leave them out). Never an AwardXp.
        Idle: (int * Rejection) list
        /// The handings over that took the place of a CreateItem (`Decide.Applied.Taken`, #424), each with its position in the page's ops.
        Taken: (int * Op) list
        XpDropped: Rejection list
        OvercomeXp: Event list
        /// The ops as applied, when a finished quest's reward was brought down (#312, `Decide.Applied`).
        Lowered: PageLimit.Lowered option
    }

/// Apply the page's ops and pay the XP for foes overcome without a fight (#133). The AwardXp ops wait until the other
/// ops are applied (#168): when those ops overcome a foe (a Fall or Damage that downs a hostile foe, which `dropXp`
/// cannot see before the dice) or complete a quest (which pays by rule, #193), code pays and the awards are dropped;
/// otherwise they are applied after the rest. A quest that is still open after the rules refused its CompleteQuest has its
/// XP still to come, so the awards go then too (#503), and so when its reward was refused (#334).
/// `before`: the world before the page's mechanics; `world`: the world to apply the ops to.
let applyPaying (context: Decide.Context) (before: World) (world: World) (rolls: RollResult list) (ops: Op list) =
    let awards, others = ops |> List.indexed |> List.partition (fun (_, op) -> op.IsAwardXp)
    let awards = awards |> List.map snd
    let applied = Decide.applyInOrder context world (others |> List.map snd)
    let idle = applied.Idle |> List.map (fun (index, refused) -> fst others[index], refused)
    let taken = applied.Taken |> List.map (fun (index, op) -> fst others[index], op)
    let after, events, rejected = applied.World, applied.Events, applied.Rejected

    let questCompleted =
        events
        |> List.exists (function
            | QuestEnded(_, Completed _) -> true
            | _ -> false)

    let questRefused =
        rejected
        |> List.exists (fun refused ->
            match refused.Op with
            | CompleteQuest(quest, _) -> after.Quests.TryFind quest |> Option.exists _.Status.IsActive
            | _ -> Rewards.isUnfinished refused)

    match overcomeXp before after rolls with
    | [] when questCompleted || questRefused || not (overcome before after rolls).IsEmpty ->
        { World = after
          Events = events
          Rejected = rejected
          Idle = idle
          Taken = taken
          XpDropped =
            awards
            |> List.map (
                dropped (
                    if questRefused && not questCompleted then
                        "the quest did not end here, so its XP is not paid yet"
                    else
                        "code pays this page's XP by rule"
                )
            )
          OvercomeXp = []
          Lowered = applied.Lowered }
    | [] ->
        let paid = Decide.applyInOrder context after awards

        { World = paid.World
          Events = events @ paid.Events
          Rejected = rejected @ paid.Rejected
          Idle = idle
          Taken = taken
          XpDropped = []
          OvercomeXp = []
          Lowered = applied.Lowered }
    | xp ->
        { World = Evolve.fold after xp
          Events = events
          Rejected = rejected
          Idle = idle
          Taken = taken
          XpDropped = awards |> List.map (dropped "code pays this page's XP by rule")
          OvercomeXp = xp
          Lowered = applied.Lowered }
