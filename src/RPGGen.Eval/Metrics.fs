/// Story metrics (docs/evals.md), computed by code from a played story's pages.
module RPGGen.Eval.Metrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type StoryMetrics =
    { Pages: int // turns played (excluding the opening)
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
      Timings: Map<string, float list> }

let private gameWords =
    Regex(
        @"\bDC\s*\d|\bHP\b|\bhit points?\b|\bsaving throw|\bd20\b|\b\d+\s+(points? of\s+)?damage\b|\barmou?r class\b|\blevel\s+\d|\bnatural (1|20|one|twenty)\b",
        RegexOptions.IgnoreCase
    )

let private stop =
    set [ "the"; "a"; "an"; "and"; "of"; "to"; "in"; "on"; "at"; "her"; "his"; "their"; "it"; "as"; "with"; "was"; "is"; "for"; "from"; "into"; "that"; "they"; "she"; "he"; "by"; "but"; "had"; "were" ]

let private words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Seq.toArray

let private fourGrams (text: string) =
    words text
    |> Array.windowed 4
    |> Array.filter (Array.exists (stop.Contains >> not))
    |> Array.map (String.concat " ")
    |> Set.ofArray

/// Share of this page's 4-word phrases already used in the previous `window` pages.
let echoRate (previous: string list) (text: string) =
    let mine = fourGrams text
    if mine.IsEmpty then 0.0
    else
        let seen = previous |> List.map fourGrams |> Set.unionMany
        float (Set.intersect mine seen).Count / float mine.Count

let private allow =
    set [ "I"; "Monday"; "Tuesday"; "Wednesday"; "Thursday"; "Friday"; "Saturday"; "Sunday"; "God"; "Gods"; "Lord"; "Lady"; "Sir"; "Mister" ]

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

/// The non-player characters this page creates under the name of someone who, in the state before the page
/// (what the Resolver saw), is not dead (Down counts) and is at the party's location or where the new one is made.
/// Someone created earlier on the same page is not in that state, so a crowd ("Thug", "Thug" on one page) is fine.
let recreations (before: World) (page: Page) =
    if page.Number = 0 then
        []
    else
        page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer -> Some created
            | _ -> None)
        |> List.filter (fun created ->
            let key = nameKey created.Name

            before.Characters
            |> Map.exists (fun _ earlier ->
                nameKey earlier.Name = key
                && earlier.Life <> Dead
                && (earlier.Location = before.PartyLocation || earlier.Location = created.Location)))
        |> List.map _.Name

let private socialSkills =
    set [ Persuasion; Deception; Insight; Intimidation; Performance ]

/// Talk or a trivial act: no roll, or a check of a social skill.
let private calmAction (action: PlannedAction) =
    match action.Kind with
    | NoRoll _ -> true
    | AbilityOrSkillCheck(_, SkillCheck skill, _) -> socialSkills.Contains skill
    | _ -> false

/// A page after the opening with at least one action, every one of them calm (no fight, no risky act).
let calmPage (page: Page) =
    page.Number > 0 && not page.Actions.IsEmpty && page.Actions |> List.forall calmAction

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
    [ "goblin"; "wolf"; "skeleton"; "zombie"; "rat"; "spider"; "bandit"; "thug"; "cultist"; "ghoul"; "beast"; "bear"
      "boar"; "orc"; "kobold"; "bat"; "crab"; "snake"; "scout" ]
    |> List.map (fun word -> word + "(?:e?s)?")
    |> Cues.wholeWords

/// A person, not a creature: no monster word in the concept or the name.
let isPerson (character: Character) =
    not (monsterWords.IsMatch(character.Concept + " " + character.Name))

let ofStory (pages: Page list) (turnFailures: int) (retries: int) =
    let turns = pages |> List.filter (fun page -> page.Number > 0)

    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

    let violations =
        List.pairwise worlds
        |> List.collect (fun (before, after) -> Invariants.check before after)
        |> fun broken ->
            // Page-level ones too (#95: fights begin one at a time with a foe; the fallen take no turns).
            broken @ [ for index in 1 .. pages.Length - 1 do yield! Invariants.checkPage worlds[index - 1] pages[index] ]
        |> List.distinct

    let narrations = pages |> List.map _.Narration

    let echo =
        [ for index in 1 .. pages.Length - 1 do
              let previous = narrations |> List.take index |> List.rev |> List.truncate 8
              echoRate previous narrations[index] ]

    let unknown =
        [ for index in 1 .. pages.Length - 1 do
              // The state the narrator saw: after this page's events, plus the player's own words.
              let slice = Prompts.stateSlice worlds[index] [] + " " + pages[index].Input
              unknownNames slice narrations[index] ]

    // Each page against the world before it (worlds[index - 1] is the state after page index - 1).
    let recreated =
        [ for index in 1 .. pages.Length - 1 -> recreations worlds[index - 1] pages[index] ]

    let calmHostile = turns |> List.collect calmHostiles

    let checks =
        turns
        |> List.collect _.Rolls
        |> List.choose (function
            | Checked(_, _, dc, _, ok) -> Some(dc, ok)
            | _ -> None)

    let wordCounts = turns |> List.map (fun page -> (words page.Narration).Length)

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
      FirstOpsRequested =
        turns
        |> List.sumBy (fun page -> page.FirstOps |> Option.map List.length |> Option.defaultValue page.Requested.Length)
      FirstOpsRejected =
        turns
        |> List.sumBy (fun page -> page.FirstRejected |> Option.map List.length |> Option.defaultValue page.Rejected.Length)
      RepairPages = turns |> List.filter _.Repaired |> List.length
      Actions = turns |> List.sumBy _.Actions.Length
      RollingActions = turns |> List.sumBy rolling
      Checks = checks.Length
      ChecksPassed = checks |> List.filter snd |> List.length
      Dcs = checks |> List.map fst
      GameWordPages = turns |> List.filter (fun page -> gameWords.IsMatch page.Narration) |> List.length
      LengthOkPages = wordCounts |> List.filter (fun count -> count >= 90 && count <= 160) |> List.length
      Words = wordCounts
      EchoRates = echo
      UnknownNamePages = unknown |> List.filter (List.isEmpty >> not) |> List.length
      UnknownNames = unknown |> List.concat |> List.distinct
      RecreationPages = recreated |> List.filter (List.isEmpty >> not) |> List.length
      Recreations = recreated |> List.concat
      CalmPages = turns |> List.filter calmPage |> List.length
      CalmHostileCreated = calmHostile.Length
      CalmHostilePeople = calmHostile |> List.filter isPerson |> List.map _.Name
      Timings =
        turns
        |> List.collect (fun page -> page.Timings |> Map.toList)
        |> List.groupBy fst
        |> List.map (fun (stage, timings) -> stage, timings |> List.map snd)
        |> Map.ofList }
