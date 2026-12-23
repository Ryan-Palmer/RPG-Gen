/// Fight metrics (#105; docs/evals.md "Fights"): the marks read off round pages and the fight a story plays.
module RPGGen.Eval.FightMetrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Fight metrics (#105; docs/evals.md "Fights"), from the page records' combat fields (#95). Descriptive until the
/// noise runs on evals/scenarios/combat are done. A count that is an option is read from a page's Timings key that
/// ticket 5a writes: None means no page recorded it (not zero).
type FightMetrics =
    { RoundPages: int
      FightsStarted: int // FightBegan events
      FightEnds: FightEnd list // one per FightEnded event
      RoundsPerFight: int list // round pages per fight begun, finished or not
      UnfinishedFights: int // a fight still running when the story ends
      PartyTurns: int // party combatants on round pages (each has a turn every round)
      Defaulted: int // of them, members whose order came from code (Page.Defaulted)
      FoeTurns: int // foe combatants on round pages
      FoeFallbacks: int option // "foefallbacks": foe orders code changed (bad line, bad target, missing)
      HarmDropped: int option // "harmdropped": Resolver Damage dropped on round pages
      XpDropped: int option // "xpdropped": Resolver AwardXp dropped where code awards fight XP
      FoeAttackAsHazard: int // non-round pages: accepted weapon-type Damage ops while a Hostile NPC is present
      PcDowns: int
      PcDeaths: int
      PartyFell: int
      RoundOrderNarration: float list // per round page: Kendall tau of first mentions against initiative order
      DownedRoundPages: int // round pages with a party member down all round (#115)
      DownedActing: int // of them, pages whose narration writes such a member acting (Metrics.downedActing)
      DownedActingBeat: int // of them, pages whose Resolver beat does
      ProneOnStanding: int // round pages' Prone on a combatant still standing who lost no contest (#117)
      UnarmedTurnPages: int // round pages with a combatant standing at the start whose dice have no attack (#210)
      AttackWithoutDice: int // of them, pages whose narration writes such a combatant attacking (Metrics.attackWithoutDice)
      AttackWithoutDiceBeat: int // of them, pages whose Resolver beat does
      ProneDropped: int option } // "pronedropped": Resolver Prone ops code dropped on round pages

// ---------- Fights (#105; docs/evals.md "Fights") ----------

/// The fight in force on a page: the one at its start, or (on the page that starts one) the one after it.
let private combatOn (before: World) (after: World) = before.Combat |> Option.orElse after.Combat

let private weaponTypes = set [ Piercing; Slashing; Bludgeoning ]

/// On a page that is not a round page: accepted Damage ops of a weapon type (a Fall is its own op, so not counted)
/// while a Hostile NPC who is not dead is at the party's place before or after the page. A foe's attack written
/// as a hazard; it should fall once fights start (StartFight, ticket 6).
let foeAttacksAsHazards (before: World) (after: World) (page: Page) =
    let hostilePresent (world: World) =
        world.Characters.Values
        |> Seq.exists (fun character ->
            character.Kind = NonPlayer
            && character.Attitude = Hostile
            && character.Life <> Dead
            && character.Location = world.PartyLocation)

    if page.Number = 0 || page.Round.IsSome || not (hostilePresent before || hostilePresent after) then
        0
    else
        let rejected = page.Rejected |> List.map _.Op

        page.Requested
        |> List.filter (fun op -> not (List.contains op rejected))
        |> List.filter (function
            | Damage(_, _, _, damageType) -> weaponTypes.Contains damageType
            | _ -> false)
        |> List.length

/// Kendall's tau between two orders of the same items: 1 when they agree, -1 when reversed.
let kendall (first: 'a list) (second: 'a list) =
    let rank items = items |> List.mapi (fun index item -> item, index) |> Map.ofList
    let firstRank, secondRank = rank first, rank second

    let pairs =
        [ for left in 0 .. first.Length - 1 do
              for right in left + 1 .. first.Length - 1 -> first[left], first[right] ]

    if pairs.IsEmpty then
        nan
    else
        let agree =
            pairs
            |> List.sumBy (fun (left, right) ->
                let one = compare firstRank[left] firstRank[right]
                let other = compare secondRank[left] secondRank[right]
                if one = other then 1 else -1)

        float agree / float pairs.Length

let private wholeName (name: string) =
    Regex($@"(?<![\p{{L}}\p{{N}}]){Regex.Escape name}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase)

/// The combatants named in a round page's narration, in initiative order and in order of first mention (by whole
/// name as whole words, ignoring case), and tau between the two; None when fewer than two are named. A combatant
/// whose name equals or sits inside another combatant's name in the fight cannot be told apart by name, so it is
/// left out (#218). Information only.
let roundOrderNarration (world: World) (combat: Combat) (narration: string) =
    let named =
        combat.Order
        |> List.choose (fun combatant ->
            world.Characters.TryFind combatant.Id |> Option.map (fun character -> combatant.Id, character.Name))

    let distinct =
        named
        |> List.filter (fun (id, name) ->
            named
            |> List.forall (fun (otherId, otherName) -> otherId = id || not ((wholeName name).IsMatch otherName)))

    let mentioned =
        distinct
        |> List.choose (fun (id, name) ->
            let found = (wholeName name).Match narration
            if found.Success then Some(id, found.Index) else None)

    if mentioned.Length < 2 then
        None
    else
        Some(kendall (mentioned |> List.map fst) (mentioned |> List.sortBy snd |> List.map fst))

/// The party members down for the whole of a round page (#115): not Alive before it and not Alive after it.
let private downAllRound (before: World) (after: World) (combat: Combat) =
    let down (world: World) id = world.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive)

    combat.Order
    |> List.filter (fun combatant -> combatant.Side = PartySide)
    |> List.map _.Id
    |> List.filter (fun id -> down before id && down after id)

/// Verbs of acting in a fight, present and past.
let private actingVerbs =
    [ "swings"
      "swung"
      "strikes"
      "struck"
      "slashes"
      "slashed"
      "stabs"
      "stabbed"
      "lunges"
      "lunged"
      "attacks"
      "attacked"
      "rises"
      "rose"
      "stands"
      "stood"
      "springs"
      "sprang"
      "leaps"
      "leapt"
      "charges"
      "charged"
      "shouts"
      "shouted"
      "dodges"
      "dodged"
      "runs"
      "ran"
      "raises"
      "raised"
      "draws"
      "drew"
      "thrusts"
      "parries"
      "parried"
      "fires"
      "fired"
      "looses"
      "loosed"
      "hurls"
      "hurled"
      "throws"
      "threw"
      "casts"
      "scrambles"
      "scrambled"
      "blocks"
      "blocked"
      "ducks"
      "ducked"
      "grabs"
      "grabbed"
      "drives"
      "drove"
      "slams"
      "slammed"
      "bashes"
      "bashed"
      "shoves"
      "shoved"
      "kicks"
      "kicked"
      "fights"
      "fought"
      "aims"
      "aimed"
      "sidesteps"
      "sidestepped"
      "roars"
      "roared"
      "yells"
      "yelled"
      "bellows"
      "bellowed"
      "lashes"
      "lashed"
      "hacks"
      "hacked"
      "rushes"
      "rushed"
      "darts"
      "darted"
      "surges"
      "surged"
      "cleaves"
      "swipes"
      "swiped"
      "jabs"
      "jabbed"
      "steps"
      "stepped"
      "advances"
      "advanced"
      "retreats"
      "retreated"
      "pleads"
      "pleaded"
      "begs"
      "begged"
      "calls"
      "called"
      "reaches"
      "reached"
      "crawls"
      "crawled"
      "moves"
      "moved"
      "flies"
      "flew"
      "whistles"
      "whistled"
      "speaks"
      "spoke"
      "says"
      "said" ]

/// Parts of a downed body that move on their own ("Mira's chest rises"): never an act.
let private bodyWords =
    [ "chest"
      "breath"
      "breathing"
      "breaths"
      "eyes"
      "eyelids"
      "head"
      "pulse"
      "body"
      "form"
      "blood"
      "lips"
      "heart" ]

/// The party members of `members` that a text writes as acting (#115): a name (in full, or its first or last word)
/// then, at most one word apart (an adverb, "still", "then", "again", "now") or as the owner of one thing ("Mira's
/// blade slashes", not a part of the body), a verb of acting or speaking; or "Mira's voice". Words tuned by hand on
/// the downed pages of `20261209-194100-5a-combat-a` and `-233528-5a3-combat-a`. A heuristic: information, read by hand before it is trusted.
let downedActing (world: World) (members: CharacterId list) (text: string) =
    let verbs = String.Join("|", actingVerbs)
    let body = String.Join("|", bodyWords)

    let acting (name: string) =
        Regex.IsMatch(
            text,
            $@"\b{Regex.Escape name}\b(?:['’]s\s+voice\b|(?:['’]s\s+(?!(?:{body})\b)[a-z]+)?\s+(?:[a-z]+ly\s+|still\s+|then\s+|again\s+|now\s+)?(?:{verbs})\b)",
            RegexOptions.IgnoreCase
        )

    members
    |> List.filter (fun id ->
        world.Characters.TryFind id
        |> Option.exists (fun character ->
            let parts = character.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            [ character.Name; Array.head parts; Array.last parts ] |> List.distinct |> List.exists acting))

/// On a round page (#117): Prone added to a combatant who is Alive at the page's end and lost no contest on it (a
/// won shove may knock its loser down) and was hit by no creature whose attack does it (#346: a wolf's bite); no other
/// hit does. Prone that comes with falling Down is not counted, nor is a
/// member who went Down on this page and rose on a natural 20 (she is Alive at the end but keeps Prone by the rules).
let proneOnStanding (after: World) (combat: Combat) (page: Page) =
    let knocksProne attacker line =
        after.Characters.TryFind attacker
        |> Option.exists (fun foe -> foe.StatBlock |> Srd.hasTrait (Srd.KnocksProne line))

    let knockedDown =
        page.Rolls
        |> List.choose (function
            | Contested(_, _, opponent, _, true) -> Some opponent
            | Attacked(attacker, target, line, _, _, true, _, _) when knocksProne attacker line -> Some target
            | _ -> None)
        |> Set.ofList

    let wentDown =
        page.Events
        |> List.choose (function
            | LifeChanged(who, Down) -> Some who
            | _ -> None)
        |> Set.ofList

    let inFight id = combat.Order |> List.exists (fun combatant -> combatant.Id = id)

    page.Events
    |> List.filter (function
        | ConditionAdded(who, Prone, _) ->
            inFight who
            && not (knockedDown.Contains who)
            && not (wentDown.Contains who)
            && after.Characters.TryFind who |> Option.exists (fun character -> character.Life = Alive)
        | _ -> false)
    |> List.length

/// Words that tell a weapon attack (#210), present and past: a swing, a blow, a shot, a bite, a missed mark. Not "claws":
/// on round pages it is mostly a member scrabbling at stone.
let private attackWords =
    [ "attack"
      "attacks"
      "attacked"
      "swing"
      "swings"
      "swung"
      "slash"
      "slashes"
      "slashed"
      "strike"
      "strikes"
      "struck"
      "stab"
      "stabs"
      "stabbed"
      "hack"
      "hacks"
      "hacked"
      "cleave"
      "cleaves"
      "cleaved"
      // A lunge is an attack only "at" or "with" something ("lunges toward him" is a move).
      @"lunge[sd]?\s+(?:at|with)"
      @"lunging\s+(?:at|with)"
      "jab"
      "jabs"
      "jabbed"
      "swipe"
      "swipes"
      "swiped"
      "shoot"
      "shoots"
      "shot"
      // Loosing only an arrow or a bolt ("loose grit" is the ground).
      @"loos(?:e|es|ed)\s+(?:\w+\s+){0,2}(?:arrow|arrows|bolt|bolts|shaft)"
      "bite"
      "bites"
      "bit"
      // A miss only of a mark ("misses the subtle shift" is a failed look).
      @"miss(?:es|ed)?\s+(?:his|her|its|their)\s+mark" ]

/// A text cut where its subject can change: a sentence end, a semicolon, or a joining word ("but", "as", "while",
/// "and" after a comma).
let private clauseBreak =
    Regex(
        @"[.!?;:]+|,\s*(?:but|and|yet|while|as)\b|\s(?:but|as|while|when|before|until|then)\s",
        RegexOptions.IgnoreCase
    )

/// Who struck a blow by the dice of a round page: an attack's attacker or a contest's actor (a shove told as a shield
/// swung into a wolf is the contest, not an attack the dice lack), and the caster of a harmful spell whose target rolled
/// a saving throw or whose cast rolled no d20 (#219: a save spell's roll is the dice of that attack).
let private strikers (page: Page) =
    let rolled =
        page.Rolls
        |> List.choose (function
            | Attacked(attacker, _, _, _, _, _, _, _) -> Some attacker
            | Contested(actor, _, _, _, _) -> Some actor
            | _ -> None)

    let saved =
        page.Rolls
        |> List.choose (function
            | Checked(target, SavingThrow _, _, _, _) -> Some target
            | _ -> None)
        |> Set.ofList

    let unrolled =
        page.Rolls
        |> List.choose (function
            | Unrolled actor -> Some actor
            | _ -> None)
        |> Set.ofList

    let casters =
        page.Actions
        |> List.choose (fun action ->
            harmfulCast action.Kind
            |> Option.filter (fun targets -> unrolled.Contains action.Actor || targets |> List.exists saved.Contains)
            |> Option.map (fun _ -> action.Actor))

    rolled @ casters |> Set.ofList

/// The combatants of a round page standing at the round's start whose dice have no attack and no contest of theirs
/// (#210): the turns on which a text could tell an attack that did not happen.
let unarmedTurns (before: World) (page: Page) (combat: Combat) =
    let attackers = strikers page

    combat.Order
    |> List.map _.Id
    |> List.filter (fun id ->
        not (attackers.Contains id)
        && before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive))

/// The combatants a text writes as making a weapon attack that the round's dice do not give them (#210): on a round
/// page, someone standing at the round's start with no attack or contest of theirs in the dice (`unarmedTurns`),
/// written as the subject of an attack word. The subject of an attack word is the nearest mention before it in its
/// clause: a name (in full, or its first or last word, so "the wolf" stands for every wolf in the fight; "Bram's
/// blade" is Bram) or "he", "she" or "it", which stand for the latest named mention in the text ("it" only for foes).
/// "his" and "her" are no subject: "her robes ... bit" is a blade. A word naming several
/// combatants counts only when none of the standing ones attacked. Members down all round are left out (#115's
/// DownedActing). A heuristic: information, read by hand before it is trusted.
let attackWithoutDice (before: World) (combat: Combat) (page: Page) (text: string) =
    let attackers = strikers page

    let standing id = before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive)

    let sideOf id = combat.Order |> List.tryFind (fun combatant -> combatant.Id = id) |> Option.map _.Side

    // Each word that names a combatant, and every combatant it names.
    let names =
        combat.Order
        |> List.collect (fun combatant ->
            before.Characters.TryFind combatant.Id
            |> Option.map (fun character ->
                let parts = character.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)

                [ character.Name; Array.head parts; Array.last parts ]
                |> List.map _.ToLowerInvariant()
                |> List.distinct
                |> List.filter (fun name -> name <> "the" && name <> "a")
                |> List.map (fun name -> name, combatant.Id))
            |> Option.defaultValue [])
        |> List.groupBy fst
        |> List.map (fun (name, pairs) -> name, pairs |> List.map snd |> List.distinct)

    let nameAlternatives =
        names
        |> List.map fst
        |> List.sortByDescending String.length
        |> List.map Regex.Escape
        |> String.concat "|"

    // A swing of a shield, a torch or a sack is a guard or a look, not a blow.
    let words = String.Join("|", attackWords)

    let attackAlternatives =
        $@"(?:{words})(?!\s+(?:his|her|its|their|the|a)\s+(?:\w+\s+){{0,2}}(?:shield|torch|lantern|sack)\b)"

    if names.IsEmpty then
        []
    else
        let token =
            Regex(
                $@"\b(?:(?<name>{nameAlternatives})(?:['’]s)?|(?<person>he|she)|(?<thing>it)|(?<article>a|an|the|another|of|in|to|could|would|might|can|cannot|not|never|is|was|are|were|been)|(?<attack>{attackAlternatives}))\b",
                RegexOptions.IgnoreCase
            )

        let nameMap = Map.ofList names

        let isFoe id = sideOf id = Some FoeSide

        // Walk the text's tokens in order, carrying the latest named mention (for pronouns) and, inside a clause,
        // the nearest subject before an attack word.
        let breaks = clauseBreak.Matches text |> Seq.map (fun found -> found.Index) |> Seq.toList |> Set.ofList

        let tokens = token.Matches text |> Seq.map (fun found -> found.Index, found) |> Seq.toList

        let clauseOf position = breaks |> Set.filter (fun cut -> cut < position) |> Set.count

        // The fold's state: the latest named mention (for pronouns), the clause's subject so far, whether an article,
        // "of", "in", "to", a modal, "not" or a form of "be" came after it (then the next attack word is a noun, "a
        // clumsy swing", or not done, "ready to strike", "before he could swing", "did not strike", or done to the
        // subject, "Hilde is struck"), and the subjects told attacking.
        let folder
            (
                latest: CharacterId list,
                subject: (int * CharacterId list) option,
                article: bool,
                hits: CharacterId list list
            )
            (index: int, found: Match)
            =
            let clause = clauseOf index
            // A subject from an earlier clause does not carry over.
            let subject = subject |> Option.filter (fun (at, _) -> at = clause)

            if found.Groups["name"].Success then
                let ids = nameMap[found.Groups["name"].Value.ToLowerInvariant()]
                ids, Some(clause, ids), false, hits
            elif found.Groups["person"].Success then
                latest, (if latest.IsEmpty then subject else Some(clause, latest)), false, hits
            elif found.Groups["thing"].Success then
                let foes = latest |> List.filter isFoe
                latest, (if foes.IsEmpty then subject else Some(clause, foes)), false, hits
            elif found.Groups["article"].Success then
                latest, subject, true, hits
            else
                match subject with
                | Some(_, ids) when not article -> latest, subject, false, ids :: hits
                | _ -> latest, subject, false, hits

        let _, _, _, told = tokens |> List.fold folder ([], None, false, [])

        told
        |> List.choose (fun ids ->
            let up = ids |> List.filter standing

            if up.IsEmpty || up |> List.exists attackers.Contains then None else Some up)
        |> List.concat
        |> List.distinct

/// A count a later ticket writes into a page's Timings (the "falldropped" pattern); None if no page has the key.
let private recorded (key: string) (pages: Page list) =
    let counts = pages |> List.choose (fun page -> page.Timings.TryFind key)
    if counts.IsEmpty then None else Some(counts |> List.sumBy int)

let fightOf (pages: Page list) (worlds: World list) =
    let indexed = [ for index in 1 .. pages.Length - 1 -> index, pages[index] ]
    let roundPages = indexed |> List.filter (fun (_, page) -> page.Round.IsSome)
    let events = pages |> List.collect _.Events

    // A fight that begins and ends on one page is in neither world: take it from the page's FightBegan (#139).
    let fightAt index =
        combatOn worlds[index - 1] worlds[index]
        |> Option.orElse (
            pages[index].Events
            |> List.tryPick (function
                | FightBegan combat -> Some combat
                | _ -> None)
        )

    let sides side =
        roundPages
        |> List.sumBy (fun (index, _) ->
            fightAt index
            |> Option.map (fun combat ->
                combat.Order |> List.filter (fun combatant -> combatant.Side = side) |> List.length)
            |> Option.defaultValue 0)

    let starts =
        events
        |> List.choose (function
            | FightBegan combat -> Some combat.StartedOnPage
            | _ -> None)

    let roundsByFight =
        roundPages
        |> List.choose (fun (index, _) -> fightAt index |> Option.map _.StartedOnPage)
        |> List.countBy id
        |> Map.ofList

    let party =
        worlds |> List.tryLast |> Option.map (fun world -> set world.Party) |> Option.defaultValue Set.empty

    let lifeChanges life =
        events
        |> List.filter (function
            | LifeChanged(who, changed) -> changed = life && party.Contains who
            | _ -> false)
        |> List.length

    let ends =
        events
        |> List.choose (function
            | FightEnded ending -> Some ending
            | _ -> None)

    // Round pages with a party member down all round, and who.
    let downedPages =
        roundPages
        |> List.choose (fun (index, page) ->
            fightAt index
            |> Option.map (downAllRound worlds[index - 1] worlds[index])
            |> Option.filter (List.isEmpty >> not)
            |> Option.map (fun members -> index, page, members))

    // Round pages where someone standing at the round's start made no attack (#210), and the page's fight.
    let unarmedPages =
        roundPages
        |> List.choose (fun (index, page) ->
            fightAt index
            |> Option.filter (unarmedTurns worlds[index - 1] page >> List.isEmpty >> not)
            |> Option.map (fun combat -> index, page, combat))

    { RoundPages = roundPages.Length
      FightsStarted = starts.Length
      FightEnds = ends
      RoundsPerFight = starts |> List.map (fun start -> roundsByFight.TryFind start |> Option.defaultValue 0)
      UnfinishedFights = worlds |> List.tryLast |> Option.filter _.Combat.IsSome |> Option.count
      PartyTurns = sides PartySide
      Defaulted =
        roundPages
        |> List.sumBy (fun (_, page) -> page.Defaulted |> Option.map List.length |> Option.defaultValue 0)
      FoeTurns = sides FoeSide
      FoeFallbacks = recorded "foefallbacks" (List.map snd roundPages)
      HarmDropped = recorded "harmdropped" (List.map snd roundPages)
      XpDropped = recorded "xpdropped" (List.map snd indexed)
      FoeAttackAsHazard =
        indexed
        |> List.sumBy (fun (index, page) -> foeAttacksAsHazards worlds[index - 1] worlds[index] page)
      PcDowns = lifeChanges Down
      PcDeaths = lifeChanges Dead
      PartyFell = ends |> List.filter ((=) FightEnd.PartyFell) |> List.length
      RoundOrderNarration =
        roundPages
        |> List.choose (fun (index, page) ->
            fightAt index |> Option.bind (fun combat -> roundOrderNarration worlds[index] combat page.Narration))
      DownedRoundPages = downedPages.Length
      DownedActing =
        downedPages
        |> List.filter (fun (index, page, members) -> not (downedActing worlds[index] members page.Narration).IsEmpty)
        |> List.length
      DownedActingBeat =
        downedPages
        |> List.filter (fun (index, page, members) -> not (downedActing worlds[index] members page.Beat).IsEmpty)
        |> List.length
      ProneOnStanding =
        roundPages
        |> List.sumBy (fun (index, page) ->
            fightAt index
            |> Option.map (fun combat -> proneOnStanding worlds[index] combat page)
            |> Option.defaultValue 0)
      UnarmedTurnPages = unarmedPages.Length
      AttackWithoutDice =
        unarmedPages
        |> List.filter (fun (index, page, combat) ->
            not (attackWithoutDice worlds[index - 1] combat page page.Narration).IsEmpty)
        |> List.length
      AttackWithoutDiceBeat =
        unarmedPages
        |> List.filter (fun (index, page, combat) ->
            not (attackWithoutDice worlds[index - 1] combat page page.Beat).IsEmpty)
        |> List.length
      ProneDropped = recorded "pronedropped" (List.map snd roundPages) }
