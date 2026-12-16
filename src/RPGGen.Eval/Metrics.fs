/// Story metrics (docs/evals.md), computed by code from a played story's pages.
module RPGGen.Eval.Metrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// The Phase 1 page marks on round pages, reported apart so a round's length and rejections do not move the marks
/// on other pages (#105; docs/combat-rounds.md §10). Same definitions as the StoryMetrics fields of the same name.
type RoundMarks =
    { Pages: int
      OpsRequested: int
      OpsRejected: int
      FirstOpsRequested: int
      FirstOpsRejected: int
      GameWordPages: int
      LengthOkPages: int
      Words: int list
      UnknownNamePages: int }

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

/// A 4-word phrase and the number of scored pages it appears on.
type PhraseCount = { Phrase: string; PagesUsed: int }

/// Repetition over a story's narration (#33; docs/evals.md "Repetition"). Counts, so stories pool by summing.
type Repetition =
    {
        PhrasesAcross: int // distinct 4-word phrases per scored page, summed
        RepeatedAcross: int // of them, phrases already used on any earlier page
        PhrasesWithin: int // 4-word phrase occurrences per scored page, summed
        RepeatedWithin: int // of them, occurrences beyond the first on the same page
        Top: PhraseCount list // phrases on two or more scored pages, most pages first
        /// Every phrase and the number of scored pages it is on, for pooling `RepetitionTop` over stories (#215): a
        /// story's `Top` is cut to 10 and to two or more pages, so pooling it drops a habit used once in each story.
        /// Not written to the scorecard (it holds every phrase).
        [<System.Text.Json.Serialization.JsonIgnore>]
        PagesByPhrase: Map<string, int>
    }

/// Far reuse (#31; docs/evals.md "Repetition"): old prose coming back. Counts, so stories pool by summing.
type FarReuse =
    { Phrases: int // distinct 4-word phrases per scored page, summed
      Reused: int } // of them, phrases found in the beat or narration of a page more than `farGap` pages earlier

/// Stalled scenes (#122; docs/evals.md "Stalled scenes"), over turn pages. Counts, so stories pool by summing.
type Stalls =
    {
        SamePlacePages: int // the party is where it was before the page
        NoNewsPages: int // no substantive event
        RepeatedPages: int // repeated share of the page's phrases at least stallRepeat
        StuckPages: int // all three
        Runs: int list // the length of each stall: stallLength or more consecutive stuck turn pages
        LongestRun: int // the longest run of consecutive stuck turn pages, any length
        /// Turn pages on which a party member failed a check or lost a contest (docs/evals.md "Failed rolls").
        FailedPages: int
        /// Of them, pages that left the party in the same place with no substantive event.
        FailedUnchanged: int
    }

/// The DM's notebook over a story (#30; docs/evals.md "The DM's notebook"), from each page's `Plotted`. Counts, so
/// stories pool by summing. All 0 in a story played with the notebook off.
type NotebookMarks =
    {
        /// Pages the plot step left a notebook after.
        PlotSteps: int
        /// Turn pages with no notebook after them, in a story that has one somewhere (a failed step).
        MissingPlotSteps: int
        ScenesAnswered: int
        /// Clock segments filled by the story's end.
        ClockSteps: int
        ClocksFilled: int
        ClocksStopped: int
        /// Turn pages whose step called for a complication (a stall nudge).
        Complications: int
        CluesFound: int
        SecretsEarned: int
        Secrets: int
        /// Turn pages whose narration shares a 5-word run with a secret's truth not yet earned.
        SecretLeakPages: int
        /// The pages (by number) of those leaks, for reading by hand.
        SecretLeaks: int list
        /// Turn pages whose narration shares a 5-word run with a line of the Resolver's note that is not meant to be read
        /// out: the scene question or one of its endings, an agenda, a `Meanwhile` step.
        NoteEchoPages: int
        /// The pages (by number) of those echoes, for reading by hand.
        NoteEchoes: int list
    }

/// Sticky DCs over a story (#135; docs/evals.md "Sticky DCs"), over turn pages. Counts, so stories pool by summing.
/// All 0 in a story played before #135.
type StickyMarks =
    {
        /// Target questions asked: one per skill or ability check with a thing or exit here (page timing
        /// "targetasked").
        TargetQuestions: int
        /// Checks tied to something here, after code's check of it (Obstacles.settle).
        AgainstChecks: int
        /// Of them, by what they are tied to (on the world before the page): things, exits, the place itself, and
        /// people or creatures (who keep no DC). A tie to something no longer there on that world counts in none.
        TiedThings: int
        TiedWays: int
        TiedPlaces: int
        TiedPeople: int
        /// DCs set by a first roll (`DcSet` events).
        DcsSet: int
        /// Checks that took a DC already set (page timing "dckept").
        DcsKept: int
        /// Of them, the checks the Interpreter had given another difficulty (page timing "dcchanged").
        DcsChanged: int
        /// Things whose DCs a page dropped because it changed them (`DcsForgotten` events).
        DcsForgotten: int
        /// Rolled checks with `against` by a member who had failed a check of that kind against that id earlier in
        /// the story: a retry.
        Retries: int
    }

/// One window of a long story (#32; docs/evals.md "Soak"): `soakWindow` turn pages in a row, with the round pages that
/// follow them. Counts, so windows at the same place in different stories pool by summing.
type SoakWindow =
    {
        /// Turn pages in the window (soakWindow, except a story's last window, which may be short).
        Pages: int
        /// Invariant breaks that begin on the window's pages, round pages included: a break the page before did not
        /// show (a lasting one counts once, on the page it began).
        Violations: int
        /// Turn pages re-creating a named person still present (`recreations`).
        RecreationPages: int
        /// The turn pages' echo rates (`echoRate`, against the 8 pages before), summed: mean = EchoSum / Pages.
        EchoSum: float
        UnknownNamePages: int
        FirstOpsRequested: int
        FirstOpsRejected: int
        LengthOkPages: int
    }

/// XP over a whole story (#133; docs/evals.md "XP"), every page, round pages included. Counts, so stories pool by
/// summing. Information only.
type XpMetrics =
    { Members: int // party members at the story's end
      Gained: int // XP gained, summed over the members (XpGained events)
      FromRounds: int // of it, gained on round pages (a fight's XP)
      LevelUps: int } // LevelGained events

type StoryMetrics =
    {
        Pages: int // turns played (excluding the opening); round pages are counted apart, in RoundMarks
        TurnFailures: int
        TransportRetries: int
        InvariantViolations: string list
        OpsRequested: int
        OpsRejected: int
        FirstOpsRequested: int // first attempts, including the ones a repair replaced
        FirstOpsRejected: int
        /// First-attempt rejections on turn pages by kind (`rejectionKind`), most first: information only (#131).
        FirstRejectedKinds: (string * int) list
        RepairPages: int
        Actions: int
        RollingActions: int
        Checks: int
        ChecksPassed: int
        Dcs: int list
        GameWordPages: int
        LengthOkPages: int
        Words: int list
        EchoRates: float list
        UnknownNamePages: int
        UnknownNames: string list
        RecreationPages: int // proposed (docs/evals.md): pages re-creating someone still present
        Recreations: string list // the names re-created, one per creation
        CalmPages: int // information only (docs/evals.md): pages of talk or no-roll acts
        CalmHostileCreated: int // Hostile NonPlayers created on calm pages
        CalmHostilePeople: string list // of them, the ones no monster word names, one per creation
        Repetition: Repetition // docs/evals.md "Repetition": over turn pages, information only
        FarReuse: FarReuse // docs/evals.md "Repetition": over turn pages, information only
        Stalls: Stalls // docs/evals.md "Stalled scenes": information only
        Xp: XpMetrics // docs/evals.md "XP": information only
        Notebook: NotebookMarks // docs/evals.md "The DM's notebook": information only
        Sticky: StickyMarks // docs/evals.md "Sticky DCs": information only
        /// docs/evals.md "Soak" (#32): the story in windows of soakWindow turn pages, oldest first. Information only.
        Soak: SoakWindow list
        Timings: Map<string, float list>
        RoundMarks: RoundMarks
        Fight: FightMetrics
    }

let private gameWords =
    Regex(
        @"\bDC\s*\d|\bHP\b|\bhit points?\b|\bsaving throw|\bd20\b|\b\d+\s+(points? of\s+)?damage\b|\barmou?r class\b|\blevel\s+\d|\bnatural (1|20|one|twenty)\b",
        RegexOptions.IgnoreCase
    )

let private stop = Pacing.stopWords

let private words (text: string) = Pacing.words text

let private fourGrams (text: string) =
    words text
    |> Array.windowed 4
    |> Array.filter (Array.exists (stop.Contains >> not))
    |> Array.map (String.concat " ")
    |> Set.ofArray

/// Share of this page's 4-word phrases already used in the previous `window` pages.
let echoRate (previous: string list) (text: string) =
    let mine = fourGrams text

    if mine.IsEmpty then
        0.0
    else
        let seen = previous |> List.map fourGrams |> Set.unionMany
        float (Set.intersect mine seen).Count / float mine.Count

let private fourGramOccurrences (text: string) = Pacing.phrases text

/// Repetition over `narrations` (the opening first). Only pages where `scored index` holds are measured; every
/// earlier page, scored or not, counts as already read. Phrases are the 4-word windows of `echoRate` (not made of
/// stop words alone), lower-cased.
let repetition (narrations: string list) (scored: int -> bool) =
    let occurrences = narrations |> List.map fourGramOccurrences

    // seenBefore[index]: the phrases on pages before `index`.
    let seenBefore =
        occurrences |> List.scan (fun seen grams -> Set.union seen (Set.ofArray grams)) Set.empty

    let rows =
        occurrences
        |> List.indexed
        |> List.filter (fst >> scored)
        |> List.map (fun (index, grams) ->
            let distinct = Set.ofArray grams
            distinct, (Set.intersect distinct seenBefore[index]).Count, grams.Length)

    let pagesByPhrase =
        rows |> List.collect (fun (distinct, _, _) -> Set.toList distinct) |> List.countBy id

    { PhrasesAcross = rows |> List.sumBy (fun (distinct, _, _) -> distinct.Count)
      RepeatedAcross = rows |> List.sumBy (fun (_, repeated, _) -> repeated)
      PhrasesWithin = rows |> List.sumBy (fun (_, _, total) -> total)
      RepeatedWithin = rows |> List.sumBy (fun (distinct, _, total) -> total - distinct.Count)
      Top =
        pagesByPhrase
        |> List.filter (fun (_, pages) -> pages >= 2)
        |> List.sortBy (fun (phrase, pages) -> -pages, phrase)
        |> List.truncate 10
        |> List.map (fun (phrase, pages) -> { Phrase = phrase; PagesUsed = pages })
      PagesByPhrase = Map.ofList pagesByPhrase }

/// Pages nearer than this are not "far": the slice still shows their lines, so echoing them is ordinary continuity.
let farGap = 3

/// Far reuse over `pages` (the opening first): for each page where `scored index` holds and that has a page more than
/// `farGap` pages earlier, its narration's distinct phrases (`repetition`'s) and how many of them appear in the beat
/// or narration of any such page.
let farReuse (pages: Page list) (scored: int -> bool) : FarReuse =
    let phrasesOf (text: string) = Set.ofArray (fourGramOccurrences text)

    // readBefore[index]: the phrases in the beats and narrations of the pages before `index`.
    let readBefore =
        pages
        |> List.scan (fun seen page -> Set.unionMany [ seen; phrasesOf page.Beat; phrasesOf page.Narration ]) Set.empty
        |> List.toArray

    let rows =
        pages
        |> List.indexed
        |> List.filter (fun (index, _) -> index > farGap && scored index)
        |> List.map (fun (index, page) ->
            let mine = phrasesOf page.Narration
            mine.Count, (Set.intersect mine readBefore[index - farGap]).Count)

    { Phrases = rows |> List.sumBy fst
      Reused = rows |> List.sumBy snd }

let private allow =
    set
        [ "I"
          "Monday"
          "Tuesday"
          "Wednesday"
          "Thursday"
          "Friday"
          "Saturday"
          "Sunday"
          "God"
          "Gods"
          "Lord"
          "Lady"
          "Sir"
          "Mister" ]

/// Capitalised words not at a sentence start and not found anywhere in the state slice: invented names.
let unknownNames (sliceText: string) (text: string) =
    let known = sliceText.ToLowerInvariant()

    // Not after a sentence end, an opening quote or a line break: those capitals are ordinary.
    Regex.Matches(text, @"(?<![.!?]\s)(?<![.!?][""”’]\s)(?<![""“‘'\n—-])(?<![""“‘']\s)(?<!^)\b[A-Z][a-z]{2,}\b")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> not (allow.Contains word) && not (known.Contains(word.ToLowerInvariant())))
    |> Seq.distinct
    |> Seq.toList

let nameKey = Names.nameKey
let isNamedPerson = Names.isNamedPerson

/// The named non-player characters this page creates under the name of someone who, in the state before the page
/// (what the Resolver saw), is not dead (Down counts) and is at the party's location or where the new one is made.
/// Someone created earlier on the same page is not in that state, so a crowd ("Thug", "Thug" on one page) is fine.
let recreations (before: World) (page: Page) =
    if page.Number = 0 then
        []
    else
        page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer && isNamedPerson created.Name -> Some created
            | _ -> None)
        |> List.filter (fun created ->
            let key = nameKey created.Name

            before.Characters
            |> Map.exists (fun _ earlier ->
                nameKey earlier.Name = key
                && earlier.Life <> Dead
                && (earlier.Location = before.PartyLocation || earlier.Location = created.Location)))
        |> List.map _.Name

let private socialSkills = set [ Persuasion; Deception; Insight; Intimidation; Performance ]

/// Talk or a trivial act: no roll, or a check of a social skill.
let private calmAction (action: PlannedAction) =
    match action.Kind with
    | NoRoll _ -> true
    | AbilityOrSkillCheck(_, SkillCheck skill, _) -> socialSkills.Contains skill
    | _ -> false

/// A page after the opening with at least one action, every one of them calm (no fight, no risky act).
let calmPage (page: Page) = page.Number > 0 && not page.Actions.IsEmpty && page.Actions |> List.forall calmAction

/// The Hostile non-player characters this page creates, if it is calm: a fight the party did not start.
let calmHostiles (page: Page) =
    if calmPage page then
        page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer && created.Attitude = Hostile -> Some created
            | _ -> None)
    else
        []

/// Creature words, as whole words with a plural s/es ("goblins", not "rat" in "pirate" or "bear" in "bearded").
let private monsterWords =
    [ "goblin"
      "wolf"
      "skeleton"
      "zombie"
      "rat"
      "spider"
      "bandit"
      "thug"
      "cultist"
      "ghoul"
      "beast"
      "bear"
      "boar"
      "orc"
      "kobold"
      "bat"
      "crab"
      "snake"
      "scout" ]
    |> List.map (fun word -> word + "(?:e?s)?")
    |> fun words -> "wolves" :: words // the one irregular plural
    |> Cues.wholeWords

/// A person, not a creature: no monster word in the concept or the name.
let isPerson (character: Character) = not (monsterWords.IsMatch(character.Concept + " " + character.Name))

// ---------- Fights (#105; docs/evals.md "Fights") ----------

/// The fight in force on a page: the one at its start, or (on the page that starts one) the one after it.
let combatOn (before: World) (after: World) = before.Combat |> Option.orElse after.Combat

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
let downAllRound (before: World) (after: World) (combat: Combat) =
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
/// won shove may knock its loser down; a hit does not). Prone that comes with falling Down is not counted, nor is a
/// member who went Down on this page and rose on a natural 20 (she is Alive at the end but keeps Prone by the rules).
let proneOnStanding (after: World) (combat: Combat) (page: Page) =
    let losers =
        page.Rolls
        |> List.choose (function
            | Contested(_, _, opponent, _, true) -> Some opponent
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
            && not (losers.Contains who)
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

// ---------- Stalled scenes (#122; docs/evals.md "Stalled scenes") ----------

// The tests themselves live in Core (`Pacing`), shared with the DM notebook's stall nudge (#30); the names stay here.

/// The smallest repeated share (phrases already used on any earlier page) for a page to count as repeated prose.
let stallRepeat = Pacing.stallRepeat

/// The fewest consecutive stuck turn pages that make a stall.
let stallLength = Pacing.stallLength

/// An event that moves the story on (`Pacing.substantive`).
let substantive (event: Event) = Pacing.substantive event

/// The share of a page's distinct phrases already used on any earlier page (the per-page RepetitionAcross).
let repeatedShare (narrations: string list) (index: int) = Pacing.repeatedShare narrations index

/// Lengths of the runs of `true` in `stuck`; `None` (a round page) and `Some false` both end a run.
let stuckRuns (stuck: bool option list) = Pacing.stuckRuns stuck

/// A party member failed a check or lost a contest on the page (`Pacing.failedRoll`).
let failedRoll (party: CharacterId list) (page: Page) = Pacing.failedRoll party page

/// A cost a page leaves on the party that is not news (`substantive`): a condition or a level of exhaustion on a party
/// member, coins one of them lost, or a tag set on a thing (broken, soaked). Read only by `FailedStuck` (12 Dec): the
/// stuck test and the notebook's nudge keep to `substantive`.
let cost (party: CharacterId list) (event: Event) =
    match event with
    | ConditionAdded(who, _, _) -> List.contains who party
    | ExhaustionSet(who, level) -> level > 0 && List.contains who party
    | GoldChanged(who, cp) -> cp < 0 && List.contains who party
    | TagSet(Item _, _) -> true
    | _ -> false

/// Stalled scenes over `pages` (the opening first); `worlds[index]` is the state after page `index`.
let stalls (pages: Page list) (worlds: World list) =
    let narrations = pages |> List.map _.Narration

    // Each turn page with a failed roll: did it leave the party in place with no news and no cost?
    let failed =
        [ for index in 1 .. pages.Length - 1 do
              if pages[index].Round.IsNone && failedRoll worlds[index - 1].Party pages[index] then
                  worlds[index - 1].PartyLocation = worlds[index].PartyLocation
                  && not (pages[index].Events |> List.exists substantive)
                  && not (pages[index].Events |> List.exists (cost worlds[index - 1].Party)) ]

    // Per turn page: same place, no news, repeated prose. None for round pages (they end a run).
    let flags =
        [ for index in 1 .. pages.Length - 1 ->
              if pages[index].Round.IsSome then
                  None
              else
                  Some(
                      worlds[index - 1].PartyLocation = worlds[index].PartyLocation,
                      not (pages[index].Events |> List.exists substantive),
                      repeatedShare narrations index >= stallRepeat
                  ) ]

    let turns = flags |> List.choose id
    let count test = turns |> List.filter test |> List.length

    let runs =
        flags
        |> List.map (Option.map (fun (same, quiet, repeated) -> same && quiet && repeated))
        |> stuckRuns

    { SamePlacePages = count (fun (same, _, _) -> same)
      NoNewsPages = count (fun (_, quiet, _) -> quiet)
      RepeatedPages = count (fun (_, _, repeated) -> repeated)
      StuckPages = count (fun (same, quiet, repeated) -> same && quiet && repeated)
      Runs = runs |> List.filter (fun length -> length >= stallLength)
      LongestRun = if runs.IsEmpty then 0 else List.max runs
      FailedPages = failed.Length
      FailedUnchanged = failed |> List.filter id |> List.length }

// ---------- The DM's notebook (#30; docs/evals.md "The DM's notebook") ----------

/// The length of the word run that counts as a copy of a secret's truth.
let leakRun = 5

/// Whether `narration` holds a run of `leakRun` words of `truth` (lower-cased, letters and apostrophes only).
let leaks (truth: string) (narration: string) =
    let runs (text: string) =
        Pacing.words text |> Array.windowed leakRun |> Array.map (String.concat " ") |> Set.ofArray

    not (Set.intersect (runs truth) (runs narration)).IsEmpty

/// Sticky DCs over a story's turn pages (#135); `worlds[index]` is the world after page `index`.
let stickyMarks (pages: Page list) (worlds: World list) : StickyMarks =
    let turns = pages |> List.indexed |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)

    let timing (name: string) =
        turns |> List.sumBy (fun (_, page) -> page.Timings.TryFind name |> Option.defaultValue 0.0 |> int)

    let events (wanted: Event -> bool) =
        turns |> List.sumBy (fun (_, page) -> page.Events |> List.filter wanted |> List.length)

    // Each turn page's checks that say what they are against, with whether the roll failed (None: not rolled).
    let against (index: int, page: Page) =
        page.Actions
        |> List.choose (fun action ->
            match action.Kind with
            | Check(_, check, _, _, Some thing) ->
                let failed =
                    page.Rolls
                    |> List.tryPick (function
                        | Checked(actor, rolled, _, _, success) when actor = action.Actor && rolled = check ->
                            Some(not success)
                        | _ -> None)

                Some((action.Actor, thing, check), failed)
            | _ -> None)

    let checks = turns |> List.collect against

    // What each tie is, on the world before its page.
    let kinds =
        turns
        |> List.collect (fun (index, page) ->
            let here = Obstacles.here worlds[index - 1]

            page.Actions
            |> List.choose (fun action ->
                match action.Kind with
                | Check(_, _, _, _, Some thing) ->
                    here |> List.tryFind (fun candidate -> candidate.Id = thing) |> Option.map _.Obstacle
                | _ -> None))

    let tied (wanted: Obstacle -> bool) = kinds |> List.filter wanted |> List.length

    // A retry: a rolled check whose key has already failed. The fold carries the keys failed so far.
    let retries =
        checks
        |> List.fold
            (fun (failedKeys: Set<_>, count) (key, failed) ->
                match failed with
                | None -> failedKeys, count
                | Some failedNow ->
                    (if failedNow then failedKeys.Add key else failedKeys),
                    (if failedKeys.Contains key then count + 1 else count))
            (Set.empty, 0)
        |> snd

    { TargetQuestions = timing "targetasked"
      AgainstChecks = checks.Length
      TiedThings = tied _.IsThing
      TiedWays = tied _.IsWay
      TiedPlaces = tied _.IsScene
      TiedPeople = tied _.IsPerson
      DcsSet = events _.IsDcSet
      DcsKept = timing "dckept"
      DcsChanged = timing "dcchanged"
      DcsForgotten = events _.IsDcsForgotten
      Retries = retries }

/// The notebook marks over `pages` (the opening first). The notebook a page was written under is the latest one
/// recorded before it.
let notebookMarks (pages: Page list) : NotebookMarks =
    // before[index]: the notebook as it stood when page `index` was written.
    let before =
        pages
        |> List.scan (fun notebook page -> page.Plotted |> Option.defaultValue notebook) DmNotebook.Empty

    let final = List.last before
    let plotted = pages |> List.choose _.Plotted
    let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
    let notes = turns |> List.choose _.Plotted |> List.map _.Pending

    let leakPages =
        [ for index, page in List.indexed pages do
              if page.Number > 0 && page.Round.IsNone then
                  let hidden = before[index].Secrets |> List.filter (Notebook.earned >> not)

                  if hidden |> List.exists (fun secret -> leaks secret.Truth page.Narration) then
                      page.Number ]

    // The lines of the Resolver's note that are the DM's own: what the page must not read out.
    let ownLines (notebook: DmNotebook) =
        [ match notebook.Scene with
          | Some scene ->
              yield scene.Question
              yield! scene.Endings
          | None -> ()
          yield! notebook.Agendas.Values
          for note in notebook.Pending do
              match note with
              | Meanwhile step -> yield step
              | Complication _
              | SceneOver _ -> () ]

    let echoPages =
        [ for index, page in List.indexed pages do
              if page.Number > 0 && page.Round.IsNone then
                  if ownLines before[index] |> List.exists (fun line -> leaks line page.Narration) then
                      page.Number ]

    { PlotSteps = plotted.Length
      MissingPlotSteps = if plotted.IsEmpty then 0 else turns |> List.filter _.Plotted.IsNone |> List.length
      ScenesAnswered = notes |> List.filter (List.exists _.IsSceneOver) |> List.length
      ClockSteps = final.Clocks |> List.sumBy _.Filled
      ClocksFilled = final.Clocks |> List.filter (fun clock -> clock.Filled >= clock.Steps.Length) |> List.length
      ClocksStopped = final.Clocks |> List.filter _.Stopped |> List.length
      Complications = notes |> List.filter (List.exists _.IsComplication) |> List.length
      CluesFound =
        final.Secrets
        |> List.sumBy (fun secret -> secret.Clues |> List.filter _.FoundOn.IsSome |> List.length)
      SecretsEarned = final.Secrets |> List.filter Notebook.earned |> List.length
      Secrets = final.Secrets.Length
      SecretLeakPages = leakPages.Length
      SecretLeaks = leakPages
      NoteEchoPages = echoPages.Length
      NoteEchoes = echoPages }

/// A rejection's kind (#131): the op's case and its first reason, with the world's names, quoted text and numbers
/// blanked, so "Fenn is in the party" and "Bram is in the party" count as one kind. `world`: after the page, so names
/// created on it are known too.
let rejectionKind (world: World) (rejection: Rejection) =
    let case =
        Microsoft.FSharp.Reflection.FSharpValue.GetUnionFields(rejection.Op, typeof<Op>) |> fst |> _.Name

    let names =
        [ yield! world.Characters.Values |> Seq.map _.Name
          yield! world.Items.Values |> Seq.map _.Name
          yield! world.Locations.Values |> Seq.map _.Name
          yield! world.Quests.Values |> Seq.map _.Title ]
        |> List.filter (String.IsNullOrWhiteSpace >> not)
        |> List.distinct
        |> List.sortByDescending _.Length

    let reason =
        match rejection.Errors with
        | [] -> ""
        | first :: _ ->
            let unnamed = names |> List.fold (fun (text: string) name -> text.Replace(name, "_")) first

            Regex.Replace(Regex.Replace(unnamed, "'[^']*'", "'_'"), @"\d+", "N")

    $"{case}: {reason}"

/// Turn pages per soak window (#32; docs/evals.md "Soak").
let soakWindow = 10

/// A soak story's length goal (#32): stories with fewer turn pages are reported as short.
let soakPages = 50

/// XP gained and levels reached over a story (#133), from the pages' events; `worlds` holds the world after each page.
let xpOf (pages: Page list) (worlds: World list) =
    let gained (page: Page) =
        page.Events
        |> List.sumBy (function
            | XpGained(_, amount) -> amount
            | _ -> 0)

    { Members = worlds |> List.tryLast |> Option.map _.Party.Length |> Option.defaultValue 0
      Gained = pages |> List.sumBy gained
      FromRounds = pages |> List.filter _.Round.IsSome |> List.sumBy gained
      LevelUps = pages |> List.collect _.Events |> List.filter _.IsLevelGained |> List.length }

let ofStory (pages: Page list) (turnFailures: int) (retries: int) =
    // Round pages are reported apart (RoundMarks), so every Phase 1 mark below is over the other pages only.
    let isTurn index = index > 0 && pages[index].Round.IsNone
    let isRound index = index > 0 && pages[index].Round.IsSome
    let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
    let rounds = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsSome)

    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

    let violations =
        List.pairwise worlds
        |> List.collect (fun (before, after) -> Invariants.check before after)
        |> fun broken ->
            // Page-level ones too (#95: fights begin one at a time with a foe; the fallen take no turns).
            broken
            @ [ for index in 1 .. pages.Length - 1 do
                    yield! Invariants.checkPage worlds[index - 1] pages[index] ]
        |> List.distinct

    let narrations = pages |> List.map _.Narration

    let echo =
        [ for index in 1 .. pages.Length - 1 do
              if isTurn index then
                  let previous = narrations |> List.take index |> List.rev |> List.truncate 8
                  echoRate previous narrations[index] ]

    // The state the narrator saw: after this page's events, plus the player's own words.
    let unknownOn index =
        let slice = Prompts.stateSlice worlds[index] [] + " " + pages[index].Input
        unknownNames slice narrations[index]

    let unknown =
        [ for index in 1 .. pages.Length - 1 do
              if isTurn index then
                  unknownOn index ]

    // Each page against the world before it (worlds[index - 1] is the state after page index - 1).
    let recreated =
        [ for index in 1 .. pages.Length - 1 do
              if isTurn index then
                  recreations worlds[index - 1] pages[index] ]

    let calmHostile = turns |> List.collect calmHostiles

    let checks =
        turns
        |> List.collect _.Rolls
        |> List.choose (function
            | Checked(_, _, dc, _, ok) -> Some(dc, ok)
            | _ -> None)

    let wordCount (page: Page) = (words page.Narration).Length
    let wordCounts = turns |> List.map wordCount
    let lengthOk count = count >= 90 && count <= 160

    let firstRequested (page: Page) =
        page.FirstOps |> Option.map List.length |> Option.defaultValue page.Requested.Length

    let firstRejected (page: Page) =
        page.FirstRejected |> Option.map List.length |> Option.defaultValue page.Rejected.Length

    // Each turn page's first-attempt rejections, against the world after it (worlds[index]).
    let firstKinds =
        [ for index in 1 .. pages.Length - 1 do
              if isTurn index then
                  let page = pages[index]

                  yield!
                      page.FirstRejected |> Option.defaultValue page.Rejected |> List.map (rejectionKind worlds[index]) ]
        |> List.countBy id
        |> List.sortBy (fun (kind, count) -> -count, kind)

    let rolling (page: Page) =
        page.Actions
        |> List.filter (fun action ->
            match action.Kind with
            | Rolls -> true
            | _ -> false)
        |> List.length

    // Soak windows (#32): turn pages in runs of soakWindow by turn order; a round page rides with the turn page before.
    let turnIndices =
        [ for index in 1 .. pages.Length - 1 do
              if isTurn index then
                  index ]

    let windowOf index =
        max 0 ((turnIndices |> List.filter (fun turn -> turn <= index) |> List.length) - 1) / soakWindow

    // The breaks a page shows that the page before it did not: a lasting one counts once, where it began.
    let breaksAfter index =
        if index < 1 then
            Set.empty
        else
            Invariants.check worlds[index - 1] worlds[index]
            @ Invariants.checkPage worlds[index - 1] pages[index]
            |> Set.ofList

    let pageBreaks index = Set.difference (breaksAfter index) (breaksAfter (index - 1)) |> Set.count

    let soakWindows =
        let windows = if turnIndices.IsEmpty then 0 else windowOf (List.last turnIndices) + 1

        [ for window in 0 .. windows - 1 ->
              // (ordinal among turn pages, page index): echo, unknown and recreated are lists over turn pages in order.
              let rows =
                  turnIndices |> List.indexed |> List.filter (fun (ordinal, _) -> ordinal / soakWindow = window)

              let windowPages = rows |> List.map (fun (_, index) -> pages[index])
              let count (marks: string list list) = rows |> List.filter (fun (ordinal, _) -> not marks[ordinal].IsEmpty)

              { Pages = rows.Length
                Violations =
                  [ for index in 1 .. pages.Length - 1 do
                        if windowOf index = window then
                            pageBreaks index ]
                  |> List.sum
                RecreationPages = (count recreated).Length
                EchoSum = rows |> List.sumBy (fun (ordinal, _) -> echo[ordinal])
                UnknownNamePages = (count unknown).Length
                FirstOpsRequested = windowPages |> List.sumBy firstRequested
                FirstOpsRejected = windowPages |> List.sumBy firstRejected
                LengthOkPages = windowPages |> List.filter (wordCount >> lengthOk) |> List.length } ]

    { Pages = turns.Length
      TurnFailures = turnFailures
      TransportRetries = retries
      InvariantViolations = violations
      OpsRequested = turns |> List.sumBy _.Requested.Length
      OpsRejected = turns |> List.sumBy _.Rejected.Length
      FirstOpsRequested = turns |> List.sumBy firstRequested
      FirstOpsRejected = turns |> List.sumBy firstRejected
      FirstRejectedKinds = firstKinds
      RepairPages = turns |> List.filter _.Repaired |> List.length
      Actions = turns |> List.sumBy _.Actions.Length
      RollingActions = turns |> List.sumBy rolling
      Checks = checks.Length
      ChecksPassed = checks |> List.filter snd |> List.length
      Dcs = checks |> List.map fst
      GameWordPages = turns |> List.filter (fun page -> gameWords.IsMatch page.Narration) |> List.length
      LengthOkPages = wordCounts |> List.filter lengthOk |> List.length
      Words = wordCounts
      EchoRates = echo
      UnknownNamePages = unknown |> List.filter (List.isEmpty >> not) |> List.length
      UnknownNames = unknown |> List.concat |> List.distinct
      RecreationPages = recreated |> List.filter (List.isEmpty >> not) |> List.length
      Recreations = recreated |> List.concat
      CalmPages = turns |> List.filter calmPage |> List.length
      CalmHostileCreated = calmHostile.Length
      CalmHostilePeople = calmHostile |> List.filter isPerson |> List.map _.Name
      Repetition = repetition narrations isTurn
      FarReuse = farReuse pages isTurn
      Stalls = stalls pages worlds
      Xp = xpOf pages worlds
      Notebook = notebookMarks pages
      Sticky = stickyMarks pages worlds
      Soak = soakWindows
      Timings =
        turns
        // "repair" is 0.0 on a page with no repair (Pipeline writes it for every page): that is no reading (#153).
        |> List.collect (fun page ->
            page.Timings |> Map.toList |> List.filter (fun (stage, _) -> stage <> "repair" || page.Repaired))
        |> List.groupBy fst
        |> List.map (fun (stage, timings) -> stage, timings |> List.map snd)
        |> Map.ofList
      RoundMarks =
        { Pages = rounds.Length
          OpsRequested = rounds |> List.sumBy _.Requested.Length
          OpsRejected = rounds |> List.sumBy _.Rejected.Length
          FirstOpsRequested = rounds |> List.sumBy firstRequested
          FirstOpsRejected = rounds |> List.sumBy firstRejected
          GameWordPages = rounds |> List.filter (fun page -> gameWords.IsMatch page.Narration) |> List.length
          LengthOkPages = rounds |> List.map wordCount |> List.filter lengthOk |> List.length
          Words = rounds |> List.map wordCount
          UnknownNamePages =
            [ for index in 1 .. pages.Length - 1 do
                  if isRound index then
                      unknownOn index ]
            |> List.filter (List.isEmpty >> not)
            |> List.length }
      Fight = fightOf pages worlds }
