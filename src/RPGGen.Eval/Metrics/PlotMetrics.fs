/// Plot metrics (docs/evals.md "Stalled scenes", "The DM's notebook", "Sticky DCs"): how the story moves on, and what the DM's notebook and the sticky DCs do.
module RPGGen.Eval.PlotMetrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Stalled scenes (#122; docs/evals.md "Stalled scenes"), over turn pages. Counts, so stories pool by summing.
type Stalls =
    {
        SamePlacePages: int // the party is where it was before the page
        NoNewsPages: int // no substantive event
        RepeatedPages: int // repeated share of the page's phrases at least stallRepeat
        /// All three, on every turn page (#235): the same pages for an arm whose places are judged and one whose are not,
        /// so a judge that calls more places safe cannot lower it.
        StuckPages: int
        /// Of them, stuck pages that ended in a place judged safe (#211 §7: lingering there is the player's choice).
        SafeStuckPages: int
        /// Turn pages that ended in a place judged safe: the share of pages the outside-safe marks leave out.
        SafePages: int
        Runs: int list // the length of each stall: stallLength or more consecutive stuck turn pages
        LongestRun: int // the longest run of consecutive stuck turn pages, any length
        /// Runs and the longest run outside safe places (#211 §7): safe pages neither add to a run nor break it.
        RunsOutsideSafe: int list
        LongestRunOutsideSafe: int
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

/// Story threads over a story (docs/evals.md "Threads"), the Step 0 counts of docs/design/story-arc.md §11. Counts, so
/// stories pool by summing; the longest run pools by max.
type ThreadMarks =
    {
        /// Secrets and clocks the notebook gained, scenes it wrote, quests started.
        ThreadsOpened: int
        /// Secrets earned, clocks filled or stopped, scenes answered, quests ended.
        ThreadsClosed: int
        /// Turn pages whose narration names a person, place or thing first named 10 or more pages earlier and not
        /// named in the 5 pages before.
        Callbacks: int
        /// The longest run of turn pages on which no thread opened before the run moved, every turn page counting (#235).
        LongestUnlinkedRun: int
        /// The same with pages in safe places skipped (#211 §7).
        LongestUnlinkedOutsideSafe: int
    }

// ---------- Stalled scenes (#122; docs/evals.md "Stalled scenes") ----------

// The tests themselves live in Core (`Pacing`), shared with the DM notebook's stall nudge (#30); the names stay here.

/// The smallest repeated share (phrases already used on any earlier page) for a page to count as repeated prose.
let private stallRepeat = Pacing.stallRepeat

/// The fewest consecutive stuck turn pages that make a stall.
let private stallLength = Pacing.stallLength

/// An event that moves the story on (`Pacing.substantive`).
let substantive (event: Event) = Pacing.substantive event

/// The share of a page's distinct phrases already used on any earlier page (the per-page RepetitionAcross).
let private repeatedShare (narrations: string list) (index: int) = Pacing.repeatedShare narrations index

/// Lengths of the runs of `true` in `stuck`; `None` (a round page) and `Some false` both end a run.
let stuckRuns (stuck: bool option list) = Pacing.stuckRuns stuck

/// A party member failed a check or lost a contest on the page (`Pacing.failedRoll`).
let private failedRoll (party: CharacterId list) (page: Page) = Pacing.failedRoll party page

/// A cost a page leaves on the party that is not news (`substantive`): a condition or a level of exhaustion on a party
/// member, coins one of them lost, or a tag set on a thing (broken, soaked). Read only by `FailedStuck` (12 Dec): the
/// stuck test and the notebook's nudge keep to `substantive`.
let private cost (party: CharacterId list) (event: Event) =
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

    // A turn page that ended in a place judged safe (#211 §7). The judgement is on the plot step's line (`Arced`), so it
    // is read from every page's events, not only the page's own.
    let judged = Pacing.worldsOf pages
    let safe index = StoryArc.isSafe judged[index]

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
    let stuck (same, quiet, repeated) = same && quiet && repeated

    let turnSafe =
        flags |> List.indexed |> List.filter (fun (offset, flag) -> flag.IsSome && safe (offset + 1))

    let safeStuck = turnSafe |> List.filter (fun (_, flag) -> flag |> Option.exists stuck) |> List.length

    let runs = flags |> List.map (Option.map stuck) |> stuckRuns

    // Outside safe places: safe pages neither add to a run nor break it.
    let runsOutside =
        flags
        |> List.indexed
        |> List.filter (fun (offset, _) -> not (safe (offset + 1)))
        |> List.map (snd >> Option.map stuck)
        |> stuckRuns

    let longest (runs: int list) = if runs.IsEmpty then 0 else List.max runs

    { SamePlacePages = count (fun (same, _, _) -> same)
      NoNewsPages = count (fun (_, quiet, _) -> quiet)
      RepeatedPages = count (fun (_, _, repeated) -> repeated)
      StuckPages = count stuck
      SafeStuckPages = safeStuck
      SafePages = turnSafe.Length
      Runs = runs |> List.filter (fun length -> length >= stallLength)
      LongestRun = longest runs
      RunsOutsideSafe = runsOutside |> List.filter (fun length -> length >= stallLength)
      LongestRunOutsideSafe = longest runsOutside
      FailedPages = failed.Length
      FailedUnchanged = failed |> List.filter id |> List.length }

// ---------- The DM's notebook (#30; docs/evals.md "The DM's notebook") ----------

/// The length of the word run that counts as a copy of a secret's truth.
let private leakRun = 5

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
              | SceneOver _ -> ()
          match notebook.Danger |> Option.map _.Stage with
          | Some(DangerStage.Coming(threat, _, _)) -> yield threat
          | _ -> () ]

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

// ---------- Threads (docs/evals.md "Threads") ----------

/// The threads of a story page by page (`opened`, `closed`: the numbers of the pages they opened and closed on, one
/// entry per thread). A secret is keyed by its truth, a clock by its name, a scene by its question and the page it
/// began after, a quest by its id.
let private threadPages (pages: Page list) =
    // after[index]: the notebook once page `index` is done (the latest one recorded up to it).
    let after =
        pages
        |> List.scan (fun notebook page -> page.Plotted |> Option.defaultValue notebook) DmNotebook.Empty
        |> List.tail

    let clockDone (clock: ProgressClock) = clock.Stopped || clock.Filled >= clock.Steps.Length

    // Every thread seen in a notebook: its key, the index it first showed on, the first index it showed closed on.
    let track (keys: DmNotebook -> (string * bool) list) =
        after
        |> List.indexed
        |> List.collect (fun (index, notebook) -> keys notebook |> List.map (fun (key, closed) -> index, key, closed))
        |> List.fold
            (fun (firsts: Map<string, int * int option>) (index, key, closed) ->
                match firsts.TryFind key with
                | Some(opened, None) when closed -> firsts.Add(key, (opened, Some index))
                | Some _ -> firsts
                | None -> firsts.Add(key, (index, (if closed then Some index else None))))
            Map.empty
        |> Map.values
        |> Seq.toList

    let secrets =
        track (fun notebook -> notebook.Secrets |> List.map (fun secret -> secret.Truth, secret.EarnedOn.IsSome))

    let clocks =
        track (fun notebook -> notebook.Clocks |> List.map (fun clock -> clock.Name, clockDone clock))

    // A scene is answered when a SceneOver note for its question is pending after a page.
    let answered =
        after
        |> List.collect (fun notebook ->
            notebook.Pending
            |> List.choose (function
                | SceneOver question -> Some question
                | _ -> None))
        |> Set.ofList

    let scenes =
        track (fun notebook ->
            notebook.Scene
            |> Option.map (fun scene -> $"{scene.Question}|{scene.Began}", answered.Contains scene.Question)
            |> Option.toList)

    let quests =
        [ for index, page in List.indexed pages do
              for event in page.Events do
                  match event with
                  | QuestStarted quest -> quest.Id, index, false
                  | QuestEnded(quest, _) -> quest, index, true
                  | _ -> () ]

    let questOpened = quests |> List.filter (fun (_, _, ended) -> not ended) |> List.length

    let questClosed =
        quests
        |> List.filter (fun (_, _, ended) -> ended)
        |> List.map (fun (id, _, _) -> id)
        |> List.distinct
        |> List.length

    let all = secrets @ clocks @ scenes
    all.Length + questOpened, (all |> List.filter (snd >> Option.isSome) |> List.length) + questClosed

/// The fewest pages between a name's first page and a page that calls it back.
let private callbackGap = 10

/// The pages before a callback in which the name must be absent.
let private callbackQuiet = 5

/// Turn pages that call a name back (`callbackGap`, `callbackQuiet`). The names are the people (not the party), places
/// and things of the story's last world; a name is in a narration when every word of its `Names.nameKey` is. Ordinary
/// gear is no thread (#237): the kit the party holds after the opening (and what is packed in it), and a weapon or
/// armour piece called by its plain SRD name, are left out, so naming a rope or a shield again scores nothing.
let private callbacks (pages: Page list) (worlds: World list) =
    let last = List.last worlds
    let opened = List.head worlds

    // The opening's kit: held by a party member, or inside something that is (packs hold packs).
    let rec kit (item: Item) =
        match item.Holder with
        | HeldBy holder -> List.contains holder opened.Party
        | InContainer container -> opened.Items.TryFind container |> Option.exists kit
        | InLocation _ -> false

    let srdNames = Srd.prices |> List.map (fst >> Names.nameKey) |> Set.ofList

    // The kit's ordinary things: its gear and arms. A treasure in it (an heirloom the plot may turn on) stays a thread
    // unless its name is an SRD item's (#237 review).
    let inKit (item: Item) =
        opened.Items.TryFind item.Id
        |> Option.exists (fun start ->
            kit start
            && match start.Kind with
               | Gear
               | Weapon _
               | Armor _ -> true
               | Treasure _ -> srdNames.Contains(Names.nameKey start.Name))

    // A weapon or armour found later is ordinary only under its plain SRD name ("Longsword"), not a name of its own
    // ("Moonblade", a longsword).
    let srdNamed (item: Item) =
        let srdName =
            match item.Kind with
            | Weapon key -> Srd.tryWeapon key |> Option.map _.Name
            | Armor key -> Srd.tryArmor key |> Option.map _.Name
            | Gear
            | Treasure _ -> None

        srdName |> Option.exists (fun name -> Names.nameKey name = Names.nameKey item.Name)

    let ordinary (item: Item) = inKit item || srdNamed item

    // Names that are ordinary gear wherever they appear (#237 review): a kit item's name and an SRD item's name, so a
    // second plain "Rope" made later does not bring the name back.
    let generic =
        [ yield! opened.Items.Values |> Seq.filter inKit |> Seq.map _.Name
          yield! Srd.prices |> List.map fst ]
        |> List.map Names.nameKey
        |> Set.ofList

    let names =
        [ yield!
              last.Characters.Values
              |> Seq.filter (fun character -> not (List.contains character.Id last.Party))
              |> Seq.map _.Name
          yield! last.Items.Values |> Seq.filter (ordinary >> not) |> Seq.map _.Name
          yield! last.Locations.Values |> Seq.map _.Name ]
        |> List.map Names.nameKey
        |> List.filter (generic.Contains >> not)
        |> List.map _.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> List.filter (Array.isEmpty >> not)
        |> List.distinct

    let named = pages |> List.map (fun page -> Text.words page.Narration |> Set.ofArray) |> List.toArray

    let mentions =
        names |> List.map (fun key -> named |> Array.map (fun words -> key |> Array.forall words.Contains))

    [ for index, page in List.indexed pages do
          if index > 0 && page.Round.IsNone then
              mentions
              |> List.exists (fun seen ->
                  seen[index]
                  && (match Array.tryFindIndex id seen with
                      | Some first -> first <= index - callbackGap
                      | None -> false)
                  && not (seen[max 0 (index - callbackQuiet) .. index - 1] |> Array.exists id)) ]
    |> List.filter id
    |> List.length

/// Whether each turn page (after the opening; round pages skipped) moved a thread that was open before it: a clue of
/// an old secret found or the secret earned, a step of an old clock filled or the clock stopped, an old quest noted
/// or ended, an old scene answered.
let private moves (skip: Page -> bool) (pages: Page list) =
    let after =
        pages
        |> List.scan (fun notebook page -> page.Plotted |> Option.defaultValue notebook) DmNotebook.Empty
        |> List.tail
        |> List.toArray

    let found (secret: Secret) = secret.Clues |> List.filter _.FoundOn.IsSome |> List.length

    // The fold carries the quests started on the pages before; a quest started on a page does not move on it.
    pages
    |> List.indexed
    |> List.mapFold
        (fun (quests: Set<QuestId>) (index, page) ->
            let started =
                page.Events
                |> List.choose (function
                    | QuestStarted quest -> Some quest.Id
                    | _ -> None)

            let questMoved =
                page.Events
                |> List.exists (function
                    | QuestNoted(quest, _)
                    | QuestEnded(quest, _) -> quests.Contains quest
                    | _ -> false)

            let moved =
                if index > 0 && page.Round.IsNone && not (skip page) then
                    let before, now = after[index - 1], after[index]

                    let secretMoved =
                        now.Secrets
                        |> List.exists (fun secret ->
                            before.Secrets
                            |> List.exists (fun old ->
                                old.Truth = secret.Truth
                                && (found secret > found old || (secret.EarnedOn.IsSome && old.EarnedOn.IsNone))))

                    let clockMoved =
                        now.Clocks
                        |> List.exists (fun clock ->
                            before.Clocks
                            |> List.exists (fun old ->
                                old.Name = clock.Name
                                && (clock.Filled > old.Filled || (clock.Stopped && not old.Stopped))))

                    let sceneMoved =
                        page.Plotted.IsSome
                        && now.Pending
                           |> List.exists (function
                               | SceneOver question -> not (before.Pending |> List.contains (SceneOver question))
                               | _ -> false)

                    Some(secretMoved || clockMoved || sceneMoved || questMoved)
                else
                    None

            moved, Set.union quests (Set.ofList started))
        Set.empty
    |> fst
    |> List.choose id

/// The longest run of `false` in `moved`.
let private longestUnlinked (moved: bool list) =
    moved
    |> List.fold (fun (best, run) moved -> if moved then best, 0 else max best (run + 1), run + 1) (0, 0)
    |> fst

/// The thread counts over `pages` (the opening first); `worlds[index]` is the world after page `index`. `safe`: pages
/// that `LongestUnlinkedOutsideSafe` skips (a page in a safe place, where idling is the player's choice, #211 §7): they
/// neither extend nor break its run. `LongestUnlinkedRun` counts every page (#235). Quests started on a safe page
/// still open.
let threadMarksWith (safe: Page -> bool) (pages: Page list) (worlds: World list) : ThreadMarks =
    let opened, closed = threadPages pages

    { ThreadsOpened = opened
      ThreadsClosed = closed
      Callbacks = if worlds.IsEmpty then 0 else callbacks pages worlds
      LongestUnlinkedRun = longestUnlinked (moves (fun _ -> false) pages)
      LongestUnlinkedOutsideSafe = longestUnlinked (moves safe pages) }

/// The thread counts with no page judged safe.
let threadMarks (pages: Page list) (worlds: World list) : ThreadMarks = threadMarksWith (fun _ -> false) pages worlds

// ---------- The story arc (#211; docs/evals.md "The story arc") ----------

/// The story arc over a story (#211, docs/design/story-arc.md §11), from the arc events on its pages. Counts, so
/// stories pool by summing. All 0 in a story played without an arc.
type ArcMarks =
    {
        /// 1 when the story has an arc.
        Arcs: int
        ActsEnded: int
        /// For each ended act, the turn pages played when it ended (counted from the opening).
        ActEnds: int list
        BeatsReached: int
        BeatsLost: int
        BeatsOpened: int
        /// Cast entries ever due (the aim's route sites or needs, unbound), and of them, the ones bound.
        CastDue: int
        CastBound: int
        /// Due cast entries never bound by the story's end for which a page made a thing whose name shares a word with
        /// the entry's name but not every word ("Oriel the Fence" for "Oriel"), each shown by its first such thing:
        /// bind misses, for the bind rate CastBound / (CastBound + NearMisses), both counted in entries (#234).
        NearMisses: string list
        /// Beats the drift push brought to the party (`BeatPushed` at drift of twice `driftAfter`, #234).
        Pushes: int
        /// Beats brought to the party because, opened, they waited `openWait` pages for their cast (`BeatPushed` with
        /// no drift complication).
        WaitPushes: int
        /// Each revision (`ArcRevised`, #234): its trigger's name and the edits kept, 0 when Core kept none.
        Revisions: (string * int) list
        /// Of them, revisions inferred from kept edits with no `ArcRevised` (runs built before 68ed77d): a lower bound,
        /// since a revision with no kept edit left no trace.
        RevisionsInferred: int
        /// Throughline rewordings outside an act break (0 by construction).
        ThroughlineMidAct: int
        PlacesJudged: int
        PlacesSafe: int
        /// Turn pages that ended with the party in a place judged safe.
        SafePages: int
        /// Turn pages whose narration shares a 5-word run with an unreached beat's event (not its lead: #233) or an
        /// unbound cast entry's role, as the arc stood before the page.
        ArcLeakPages: int
        ArcLeaks: int list
        /// 1 when the book closed.
        Closed: int
        /// Looks written for what the arc made (#243: `LookWritten` on the pages' `Arced`, Core's own looks included),
        /// and the writer's answers refused or failed (`LookRefused`). 0 in runs built before #243.
        LooksWritten: int
        LooksRefused: int
    }

let private revisionName (cause: Revision) =
    match cause with
    | BeatLost _ -> "beat lost"
    | FrontStopped _ -> "front stopped"
    | FrontFilled _ -> "front filled"
    | Drift _ -> "drift"
    | ActBreak _ -> "act break"

/// The arc marks over `pages` (the opening first); `worlds[index]` is the world after page `index`.
/// `worlds` is ignored: the arc's events are on each page's `Arced` (the plot step's line), which a world of the page's
/// own events does not hold; the marks fold every page's events (Pacing.worldsOf).
let arcMarks (pages: Page list) (_worlds: World list) : ArcMarks =
    let worlds = Pacing.worldsOf pages
    let indexed = List.zip pages worlds
    let arcEvents = pages |> List.collect StoryArc.eventsOf
    let final = List.tryLast worlds |> Option.bind _.Arc
    let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

    let count (wanted: Event -> bool) = arcEvents |> List.filter wanted |> List.length

    let looks (wanted: Event -> bool) =
        pages
        |> List.collect (fun page -> page.Arced |> Option.defaultValue [])
        |> List.filter wanted
        |> List.length

    // The turn pages played by each page.
    let turnsBy =
        pages |> List.scan (fun turns page -> if isTurn page then turns + 1 else turns) 0 |> List.tail

    let actEnds =
        List.zip pages turnsBy
        |> List.collect (fun (page, turns) ->
            StoryArc.eventsOf page
            |> List.choose (fun event ->
                match event with
                | ActEnded _ -> Some turns
                | _ -> None))

    // The world before each page.
    let before = Evolve.empty :: worlds |> List.truncate pages.Length

    let dueKeys = worlds |> List.collect (StoryArc.due >> List.map _.Key) |> List.distinct

    let nearMisses =
        List.zip pages before
        |> List.collect (fun (page, world) ->
            let due = StoryArc.due world

            page.Events
            |> List.choose (fun event ->
                match event with
                | CharacterCreated character -> Some character.Name
                | LocationCreated location -> Some location.Name
                | ItemCreated item -> Some item.Name
                | _ -> None)
            |> List.collect (fun name ->
                let words = StoryArc.nameWords name |> Set.ofList |> Set.filter (Pacing.stopWords.Contains >> not)

                due
                |> List.filter (fun entry ->
                    not (StoryArc.sameName entry.Name name)
                    && not (Set.intersect words (StoryArc.nameWords entry.Name |> Set.ofList)).IsEmpty)
                |> List.map (fun entry -> entry.Key, $"p{page.Number}: {name} for {entry.Name}")))
        // One per cast entry (#234), the unit of CastBound, by key: an entry the story bound in the end is no miss (a
        // revision's ReplaceCast renames an entry under its key, so either name's binding counts), and an
        // entry missed on many pages is one miss, shown by its first.
        |> List.filter (fun (key, _) ->
            final
            |> Option.bind (fun arc -> arc.Cast |> List.tryFind (fun entry -> entry.Key = key))
            |> Option.forall _.Bound.IsNone)
        |> List.distinctBy fst
        |> List.map snd

    // A push is a drift push (#234) when its page's notebook carries the complication that only the drift push adds
    // (ArcStep.after: `Complication(Some beat.What)`); else the opened beat waited `openWait` pages for its cast.
    // `BeatPushed` does not say which. The beat's text is read on the world before the page and after it (a revision
    // on the same page may reword it).
    let driftPush (page: Page, world: World, after: World) (key: BeatKey) =
        let what (world: World) =
            world.Arc
            |> Option.bind (fun arc -> arc.Beats |> List.tryFind (fun beat -> beat.Key = key))
            |> Option.map _.What

        let pending = page.Plotted |> Option.map _.Pending |> Option.defaultValue []

        [ what world; what after ]
        |> List.choose id
        |> List.exists (fun text -> pending |> List.contains (Complication(Some text)))

    let pushed =
        List.zip3 pages before worlds
        |> List.collect (fun (page, world, after) ->
            StoryArc.eventsOf page
            |> List.choose (fun event ->
                match event with
                | BeatPushed(key, _) -> Some(driftPush (page, world, after) key)
                | _ -> None))

    // Each page's revisions in event order (#234): an `ArcRevised` starts one, and the `ArcEdited` events after it with
    // its cause are its kept edits. Edits with no `ArcRevised` before them (runs built before 68ed77d, 18 Dec, which
    // recorded no `ArcRevised`) make an inferred revision: a revision whose edits were all refused is lost there.
    let revisions =
        pages
        |> List.collect (fun page ->
            StoryArc.eventsOf page
            |> List.fold
                (fun (found: (Revision * int * bool) list) event ->
                    match event, found with
                    | ArcRevised(cause, _), _ -> (cause, 0, false) :: found
                    | ArcEdited(_, cause), (current, edits, inferred) :: rest when current = cause ->
                        (current, edits + 1, inferred) :: rest
                    | ArcEdited(_, cause), _ -> (cause, 1, true) :: found
                    | _ -> found)
                []
            |> List.rev)

    let leakPages =
        List.zip pages before
        |> List.filter (fun (page, _) -> isTurn page)
        |> List.choose (fun (page, world) ->
            match world.Arc with
            | None -> None
            | Some arc ->
                let hidden =
                    (arc.Beats
                     |> List.filter (fun beat -> beat.Reached.IsNone)
                     // Not its lead: a lead is the clue the party is meant to find, so it is shown (#233).
                     |> List.map _.What)
                    @ (arc.Cast |> List.filter (fun entry -> entry.Bound.IsNone) |> List.map _.Role)

                if hidden |> List.exists (fun line -> leaks line page.Narration) then Some page.Number else None)

    let judged = List.tryLast worlds |> Option.map _.Judged |> Option.defaultValue Map.empty

    { Arcs = if final.IsSome then 1 else 0
      ActsEnded = actEnds.Length
      ActEnds = actEnds
      BeatsReached = count _.IsBeatReached
      BeatsLost = count _.IsBeatGone
      BeatsOpened = count _.IsBeatOpened
      CastDue = dueKeys.Length
      CastBound =
        match final with
        | Some arc ->
            arc.Cast
            |> List.filter (fun entry -> List.contains entry.Key dueKeys && entry.Bound.IsSome)
            |> List.length
        | None -> 0
      NearMisses = nearMisses
      Pushes = pushed |> List.filter id |> List.length
      WaitPushes = pushed |> List.filter not |> List.length
      Revisions = revisions |> List.map (fun (cause, edits, _) -> revisionName cause, edits)
      RevisionsInferred = revisions |> List.filter (fun (_, _, inferred) -> inferred) |> List.length
      ThroughlineMidAct =
        arcEvents
        |> List.filter (fun event ->
            match event with
            | ArcEdited(RewordThroughline _, cause) -> not cause.IsActBreak
            | _ -> false)
        |> List.length
      PlacesJudged = judged.Count
      PlacesSafe = judged |> Map.filter (fun _ safe -> safe) |> Map.count
      SafePages = indexed |> List.filter (fun (page, world) -> isTurn page && StoryArc.isSafe world) |> List.length
      ArcLeakPages = leakPages.Length
      ArcLeaks = leakPages
      Closed = if final |> Option.exists _.Closed.IsSome then 1 else 0
      LooksWritten = looks _.IsLookWritten
      LooksRefused = looks _.IsLookRefused }
