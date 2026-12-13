/// Pacing tests shared by the eval metrics and the DM notebook (#122, #30; docs/evals.md "Stalled scenes"): which
/// events move a story on, how much of a page repeats earlier prose, and which turn pages are stuck. Moved here from
/// Eval `Metrics` on 10 Dec, unchanged, so the notebook's stall nudge and the stall metric share one definition.
module RPGGen.Core.Pacing

open System.Text.RegularExpressions

/// Words that make no phrase on their own.
let stopWords =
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


/// The lower-cased words of a text (letters and apostrophes only).
let words (text: string) = Regex.Matches(text.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Seq.toArray

/// Every 4-word phrase of a text, in order, repeats included; a window of stop words alone is no phrase.
let phrases (text: string) =
    words text
    |> Array.windowed 4
    |> Array.filter (Array.exists (stopWords.Contains >> not))
    |> Array.map (String.concat " ")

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
    | ConditionTimed _
    | ExhaustionSet _
    | TagSet _
    | TagRemoved _
    | TimeAdvanced _
    | LongRestEnded _
    | SecondsPassed _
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
    | DcSet _
    | DcsForgotten _
    | TemporaryHpGained _ -> false

/// The share of a page's distinct phrases already used on any earlier page (the per-page RepetitionAcross).
/// The share of a page's distinct phrases already used on any earlier page (the per-page RepetitionAcross).
let repeatedShare (narrations: string list) (index: int) =
    let distinct = narrations[index] |> phrases |> Set.ofArray

    if distinct.IsEmpty then
        0.0
    else
        let seen = narrations |> List.truncate index |> List.map (phrases >> Set.ofArray) |> Set.unionMany
        float (Set.intersect distinct seen).Count / float distinct.Count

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

/// A party member failed a check or lost a contest among `rolls`. A missed attack is not counted: the fight goes on.
let failed (party: CharacterId list) (rolls: RollResult list) =
    rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor, _, _, _, false)
        | Contested(actor, _, _, _, false) -> List.contains actor party
        | _ -> false)

/// A party member failed a check or lost a contest on the page (`failed`).
let failedRoll (party: CharacterId list) (page: Page) = failed party page.Rolls

/// What a failed roll costs the party (#30, 12 Dec). Code picks the kind and the Resolver writes what it is: left to
/// choose, it sent a threat on 15 of 18 failed pages read, and a passive story's fights doubled.
type FailCost =
    /// A new problem that is not a fight.
    | Trouble
    /// Whoever failed ends up worse placed.
    | Position
    /// The attempt takes much longer, and the delay matters.
    | Time
    /// Something the party carries is lost or spoiled.
    | Gear
    /// A danger shows itself or comes closer.
    | Threat

/// The costs in the order they come round: a threat is one failure in five.
let failCosts = [ Trouble; Position; Time; Gear; Threat ]

/// The cost of a failed roll on the page after `pages`: the next in `failCosts`, counted by the earlier turn pages on
/// which a member of `party` failed a roll. No dice: a story's costs depend only on its pages.
let failCost (party: CharacterId list) (pages: Page list) =
    let earlier =
        pages |> List.filter (fun page -> page.Round.IsNone && failedRoll party page) |> List.length

    failCosts[earlier % failCosts.Length]

/// One turn page's three tests.
type TurnFlags =
    { SamePlace: bool // the party is where it was before the page
      NoNews: bool // no substantive event
      Repeated: bool } // its repeated share is at least stallRepeat

    /// All three.
    member flags.Stuck = flags.SamePlace && flags.NoNews && flags.Repeated

/// The tests for each page after the opening, in order; `worlds[index]` is the state after page `index`. None for a
/// round page (never scored; it ends a run).
let turnFlags (pages: Page list) (worlds: World list) : TurnFlags option list =
    let narrations = pages |> List.map _.Narration

    [ for index in 1 .. pages.Length - 1 ->
          if pages[index].Round.IsSome then
              None
          else
              Some
                  { SamePlace = worlds[index - 1].PartyLocation = worlds[index].PartyLocation
                    NoNews = not (pages[index].Events |> List.exists substantive)
                    Repeated = repeatedShare narrations index >= stallRepeat } ]

/// The state after each page, the opening first.
let worldsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail

/// How many stuck turn pages in a row the story ends with (0 when the last page is not stuck, or is a round page).
let stuckRun (pages: Page list) =
    turnFlags pages (worldsOf pages)
    |> List.rev
    |> List.takeWhile (Option.exists _.Stuck)
    |> List.length
