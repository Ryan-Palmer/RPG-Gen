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
/// ticket 5a or 5b writes: None means no page recorded it (not zero).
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
      TacticianFailures: int option // "tacticianfailures": rounds whose foe orders could not be parsed (5b)
      HarmDropped: int option // "harmdropped": Resolver Damage dropped on round pages
      XpDropped: int option // "xpdropped": Resolver AwardXp dropped where code awards fight XP
      FoeAttackAsHazard: int // non-round pages: accepted weapon-type Damage ops while a Hostile NPC is present
      PcDowns: int
      PcDeaths: int
      PartyFell: int
      RoundOrderNarration: float list } // per round page: Kendall tau of first mentions against initiative order

/// A 4-word phrase and the number of scored pages it appears on.
type PhraseCount = { Phrase: string; PagesUsed: int }

/// Repetition over a story's narration (#33; docs/evals.md "Repetition"). Counts, so stories pool by summing.
type Repetition =
    { PhrasesAcross: int // distinct 4-word phrases per scored page, summed
      RepeatedAcross: int // of them, phrases already used on any earlier page
      PhrasesWithin: int // 4-word phrase occurrences per scored page, summed
      RepeatedWithin: int // of them, occurrences beyond the first on the same page
      Top: PhraseCount list } // phrases on two or more scored pages, most pages first

/// Stalled scenes (#122; docs/evals.md "Stalled scenes"), over turn pages. Counts, so stories pool by summing.
type Stalls =
    { SamePlacePages: int // the party is where it was before the page
      NoNewsPages: int // no substantive event
      RepeatedPages: int // repeated share of the page's phrases at least stallRepeat
      StuckPages: int // all three
      Runs: int list // the length of each stall: stallLength or more consecutive stuck turn pages
      LongestRun: int } // the longest run of consecutive stuck turn pages, any length

type StoryMetrics =
    { Pages: int // turns played (excluding the opening); round pages are counted apart, in RoundMarks
      TurnFailures: int
      TransportRetries: int
      InvariantViolations: string list
      OpsRequested: int
      OpsRejected: int
      FirstOpsRequested: int // first attempts, including the ones a repair replaced
      FirstOpsRejected: int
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
      Stalls: Stalls // docs/evals.md "Stalled scenes": information only
      Timings: Map<string, float list>
      RoundMarks: RoundMarks
      Fight: FightMetrics }

let private gameWords =
    Regex(
        @"\bDC\s*\d|\bHP\b|\bhit points?\b|\bsaving throw|\bd20\b|\b\d+\s+(points? of\s+)?damage\b|\barmou?r class\b|\blevel\s+\d|\bnatural (1|20|one|twenty)\b",
        RegexOptions.IgnoreCase
    )

let private stop =
    set
        [ "the"
          "a"
          "an"
          "and"
          "of"
          "to"
          "in"
          "on"
          "at"
          "her"
          "his"
          "their"
          "it"
          "as"
          "with"
          "was"
          "is"
          "for"
          "from"
          "into"
          "that"
          "they"
          "she"
          "he"
          "by"
          "but"
          "had"
          "were" ]

let private words (text: string) = Regex.Matches(text.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Seq.toArray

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

let private fourGramOccurrences (text: string) =
    words text
    |> Array.windowed 4
    |> Array.filter (Array.exists (stop.Contains >> not))
    |> Array.map (String.concat " ")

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

    { PhrasesAcross = rows |> List.sumBy (fun (distinct, _, _) -> distinct.Count)
      RepeatedAcross = rows |> List.sumBy (fun (_, repeated, _) -> repeated)
      PhrasesWithin = rows |> List.sumBy (fun (_, _, total) -> total)
      RepeatedWithin = rows |> List.sumBy (fun (distinct, _, total) -> total - distinct.Count)
      Top =
        rows
        |> List.collect (fun (distinct, _, _) -> Set.toList distinct)
        |> List.countBy id
        |> List.filter (fun (_, pages) -> pages >= 2)
        |> List.sortBy (fun (phrase, pages) -> -pages, phrase)
        |> List.truncate 10
        |> List.map (fun (phrase, pages) -> { Phrase = phrase; PagesUsed = pages }) }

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

let private fillers = set [ "the"; "a"; "an" ]

/// A name's words ignoring case, numbers, "the"/"a"/"an" and order: "The Chapel Keeper 2" -> "chapel keeper".
let nameKey (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z']+")
    |> Seq.map _.Value
    |> Seq.filter (fillers.Contains >> not)
    |> Seq.sort
    |> String.concat " "

/// Words that describe a kind, a role or a look, not a person (docs/evals.md, Recreations, 9 Dec, #58): the SRD
/// stat block keys and names, plus the creature, role and descriptor words the saved dev runs use in names.
let private genericWords =
    let statBlockWords =
        Srd.statBlocks
        |> List.collect (fun block -> [ block.Key; block.Name ])
        |> List.collect (fun text -> Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map _.Value |> Seq.toList)

    let listed =
        [ // kinds
          "goblin"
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
          "scout"
          "ogre"
          "dwarf"
          "guard"
          "monster"
          "creature"
          "predator"
          "horror"
          "sentry"
          "warrior"
          "captain"
          "noble"
          "priest"
          "knight"
          "commoner"
          // roles and kinds of person
          "man"
          "woman"
          "person"
          "stranger"
          "figure"
          "silhouette"
          "thief"
          "intruder"
          "scavenger"
          "gondolier"
          "fisherman"
          "officer"
          "customs"
          "keeper"
          "watcher"
          "whistler"
          "dweller"
          "lurker"
          "stalker"
          "skulker"
          "skitterer"
          "crawler"
          "shadow"
          "cloak"
          "hermit"
          "local"
          "villager"
          "merchant"
          "sailor"
          "dockworker"
          // looks and places
          "old"
          "young"
          "dread"
          "dreadful"
          "shadowy"
          "shadowed"
          "shadows"
          "wet"
          "pale"
          "grey"
          "gray"
          "black"
          "hooded"
          "veiled"
          "black-veiled"
          "watchful"
          "scraping"
          "scavenging"
          "drowned"
          "cave"
          "woods"
          "salt"
          "silent"
          "weary"
          "grizzled"
          "large"
          "small"
          "lean"
          "hungry"
          "quiet"
          "weathered"
          "lone"
          "lost" ]

    set (statBlockWords @ listed)

/// A named person: a name with at least one word that is not generic. "Goblin", "Goblin 2", "Cave Dweller",
/// "Hooded Figure", "The Watcher" and "Gondolier" are kinds, roles or epithets; "Barnaby" and "Old Man Kaelen" are
/// names. (The stat block is no test: every NPC has one, a commoner when none is chosen.)
let isNamedPerson (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.exists (fun word -> not (fillers.Contains word) && not (genericWords.Contains word))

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

/// The combatants named in a round page's narration, in initiative order and in order of first mention (by full
/// name, ignoring case), and tau between the two; None when fewer than two are named. Information only.
let roundOrderNarration (world: World) (combat: Combat) (narration: string) =
    let text = narration.ToLowerInvariant()

    let mentioned =
        combat.Order
        |> List.choose (fun combatant ->
            world.Characters.TryFind combatant.Id
            |> Option.map (fun character -> combatant.Id, text.IndexOf(character.Name.ToLowerInvariant()))
            |> Option.filter (fun (_, at) -> at >= 0))

    if mentioned.Length < 2 then
        None
    else
        Some(kendall (mentioned |> List.map fst) (mentioned |> List.sortBy snd |> List.map fst))

/// A count a later ticket writes into a page's Timings (the "falldropped" pattern); None if no page has the key.
let private recorded (key: string) (pages: Page list) =
    let counts = pages |> List.choose (fun page -> page.Timings.TryFind key)
    if counts.IsEmpty then None else Some(counts |> List.sumBy int)

let fightOf (pages: Page list) (worlds: World list) =
    let indexed = [ for index in 1 .. pages.Length - 1 -> index, pages[index] ]
    let roundPages = indexed |> List.filter (fun (_, page) -> page.Round.IsSome)
    let events = pages |> List.collect _.Events

    let fightAt index = combatOn worlds[index - 1] worlds[index]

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
      TacticianFailures = recorded "tacticianfailures" (List.map snd roundPages)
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
            fightAt index |> Option.bind (fun combat -> roundOrderNarration worlds[index] combat page.Narration)) }

// ---------- Stalled scenes (#122; docs/evals.md "Stalled scenes") ----------

/// The smallest repeated share (phrases already used on any earlier page) for a page to count as repeated prose.
let stallRepeat = 0.03

/// The fewest consecutive stuck turn pages that make a stall.
let stallLength = 3

/// An event that moves the story on. Exhaustive on purpose: a new event case must be classed here.
let substantive (event: Event) =
    match event with
    | CharacterCreated _
    | ItemCreated _
    | LocationCreated _
    | ExitAdded _
    | CharacterMoved _
    | PartyMoved _
    | ItemTransferred _
    | ItemDestroyed _
    | Damaged _
    | LifeChanged _
    | AttitudeChanged _
    | FactSet _
    | LoreAdded _
    | QuestStarted _
    | QuestNoted _
    | QuestEnded _
    | XpGained _
    | LevelGained _
    | FightBegan _
    | CombatantJoined _
    | FightEnded _ -> true
    | StoryBegan _
    | Healed _
    | ConditionAdded _
    | ConditionRemoved _
    | ExhaustionSet _
    | TagSet _
    | TagRemoved _
    | TimeAdvanced _
    | WeatherSet _
    | Equipped _
    | Unequipped _
    | ArmorClassSet _
    | ResourceSet _
    | HitDiceSet _
    | GoldChanged _
    | DescriptionUpdated _
    | NotebookUpdated _
    | RoundBegan _
    | CombatantLeft _
    | ZoneChanged _
    | RoundTimerSet _
    | RoundTimerCleared _
    | DeathSaveRolled _
    | ResourceGranted _
    | SpellsSet _
    | ConcentrationStarted _
    | ConcentrationEnded _
    | FeatureStarted _
    | FeatureEnded _
    | TemporaryHpGained _ -> false

/// The share of a page's distinct phrases already used on any earlier page (the per-page RepetitionAcross).
let repeatedShare (narrations: string list) (index: int) =
    let one = repetition narrations ((=) index)
    if one.PhrasesAcross = 0 then 0.0 else float one.RepeatedAcross / float one.PhrasesAcross

/// Lengths of the runs of `true` in `stuck`; `None` (a round page) and `Some false` both end a run.
let stuckRuns (stuck: bool option list) =
    let current, finished =
        stuck
        |> List.fold
            (fun (current, finished) page ->
                match page with
                | Some true -> current + 1, finished
                | _ when current > 0 -> 0, current :: finished
                | _ -> 0, finished)
            (0, [])

    (if current > 0 then current :: finished else finished) |> List.rev

/// Stalled scenes over `pages` (the opening first); `worlds[index]` is the state after page `index`.
let stalls (pages: Page list) (worlds: World list) =
    let narrations = pages |> List.map _.Narration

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
      LongestRun = if runs.IsEmpty then 0 else List.max runs }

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

    let rolling (page: Page) =
        page.Actions
        |> List.filter (fun action ->
            match action.Kind with
            | Rolls -> true
            | _ -> false)
        |> List.length

    { Pages = turns.Length
      TurnFailures = turnFailures
      TransportRetries = retries
      InvariantViolations = violations
      OpsRequested = turns |> List.sumBy _.Requested.Length
      OpsRejected = turns |> List.sumBy _.Rejected.Length
      FirstOpsRequested = turns |> List.sumBy firstRequested
      FirstOpsRejected = turns |> List.sumBy firstRejected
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
      Stalls = stalls pages worlds
      Timings =
        turns
        |> List.collect (fun page -> page.Timings |> Map.toList)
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
