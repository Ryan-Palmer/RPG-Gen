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

/// Why a story takes no more turns, as the Server decides it: every hero is dead (#126), or the book is closed (#211 §6).
type EndCause =
    | PartyDead
    | BookClosed

/// How a story ended, and the page after which it was over.
type StoryEnd = { Cause: EndCause; Page: int }

type StoryMetrics =
    {
        Pages: int // turns played (excluding the opening); round pages are counted apart, in RoundMarks
        /// How the story ended (#279); None when it could still take a turn.
        Ended: StoryEnd option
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
        Repetition: ProseMetrics.Repetition // docs/evals.md "Repetition": over turn pages, information only
        FarReuse: ProseMetrics.FarReuse // docs/evals.md "Repetition": over turn pages, information only
        Stalls: PlotMetrics.Stalls // docs/evals.md "Stalled scenes": information only
        Xp: XpMetrics // docs/evals.md "XP": information only
        Notebook: PlotMetrics.NotebookMarks // docs/evals.md "The DM's notebook": information only
        Sticky: PlotMetrics.StickyMarks // docs/evals.md "Sticky DCs": information only
        Threads: PlotMetrics.ThreadMarks // docs/evals.md "Threads": information only
        Arc: PlotMetrics.ArcMarks // docs/evals.md "The story arc" (#211): information only
        /// docs/evals.md "Soak" (#32): the story in windows of soakWindow turn pages, oldest first. Information only.
        Soak: SoakWindow list
        Timings: Map<string, float list>
        RoundMarks: RoundMarks
        Fight: FightMetrics.FightMetrics
        /// docs/evals.md "Nets" (#259): each net's asked, fired and changed counts, over every page. Information only.
        Nets: NetMetrics.StoryNets
    }


/// A rejection's kind (#131): the op's case and its first reason, with the world's names, quoted text and numbers
/// blanked, so "Fenn is in the party" and "Bram is in the party" count as one kind. `world`: after the page, so names
/// created on it are known too.
let private rejectionKind (world: World) (rejection: Rejection) =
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
let private xpOf (pages: Page list) (worlds: World list) =
    let gained (page: Page) =
        page.Events
        |> List.sumBy (function
            | XpGained(_, amount) -> amount
            | _ -> 0)

    { Members = worlds |> List.tryLast |> Option.map _.Party.Length |> Option.defaultValue 0
      Gained = pages |> List.sumBy gained
      FromRounds = pages |> List.filter _.Round.IsSome |> List.sumBy gained
      LevelUps = pages |> List.collect _.Events |> List.filter _.IsLevelGained |> List.length }

let private isTurn (pages: Page list) index = index > 0 && pages[index].Round.IsNone
let private isRound (pages: Page list) index = index > 0 && pages[index].Round.IsSome

/// The indices of the pages after the opening that satisfy `keep`.
let private indicesWhere (keep: int -> bool) (pages: Page list) =
    [ for index in 1 .. pages.Length - 1 do
          if keep index then
              index ]

let private firstRequested (page: Page) =
    page.FirstOps |> Option.map List.length |> Option.defaultValue page.Requested.Length

let private firstRejected (page: Page) =
    page.FirstRejected |> Option.map List.length |> Option.defaultValue page.Rejected.Length

let private wordCount (page: Page) = (Pacing.words page.Narration).Length
let private lengthOk count = count >= 90 && count <= 160

let private rolling (page: Page) =
    page.Actions
    |> List.filter (fun action ->
        match action.Kind with
        | Rolls -> true
        | _ -> false)
    |> List.length

/// The world after each page.
let private worldsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail

let private violationsOf (pages: Page list) (worlds: World list) =
    List.pairwise worlds
    |> List.collect (fun (before, after) -> Invariants.check before after)
    |> fun broken ->
        // Page-level ones too (#95: fights begin one at a time with a foe; the fallen take no turns).
        broken
        @ [ for index in 1 .. pages.Length - 1 do
                yield! Invariants.checkPage worlds[index - 1] pages[index] ]
    |> List.distinct

/// The state the narrator saw (Pipeline's narrator slice): after this page's events, with the story so far over the
/// pages before it (#237), plus the player's own words.
let private unknownOn (pages: Page list) (worlds: World list) index =
    let slice = Slice.stateSlice worlds[index] (List.take index pages) + " " + pages[index].Input
    ProseMetrics.unknownNames slice pages[index].Narration

/// Each turn page's first-attempt rejections by kind, against the world after it (worlds[index]).
let private firstKindsOf (pages: Page list) (worlds: World list) =
    [ for index in indicesWhere (isTurn pages) pages do
          let page = pages[index]
          yield! page.FirstRejected |> Option.defaultValue page.Rejected |> List.map (rejectionKind worlds[index]) ]
    |> List.countBy id
    |> List.sortBy (fun (kind, count) -> -count, kind)

/// Stage timings of the turn pages by stage name.
let private timingsOf (turns: Page list) =
    turns
    // "repair" is 0.0 on a page with no repair (Pipeline writes it for every page): that is no reading (#153).
    |> List.collect (fun page ->
        page.Timings |> Map.toList |> List.filter (fun (stage, _) -> stage <> "repair" || page.Repaired))
    |> List.groupBy fst
    |> List.map (fun (stage, timings) -> stage, timings |> List.map snd)
    |> Map.ofList

/// Soak windows (#32): turn pages in runs of soakWindow by turn order; a round page rides with the turn page before.
/// `echo`, `unknown` and `recreated` hold one entry per turn page, in order.
let private soakWindowsOf
    (pages: Page list)
    (worlds: World list)
    (echo: float list)
    (unknown: string list list)
    (recreated: string list list)
    =
    let turnIndices = indicesWhere (isTurn pages) pages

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

    let windows = if turnIndices.IsEmpty then 0 else windowOf (List.last turnIndices) + 1

    [ for window in 0 .. windows - 1 ->
          // (ordinal among turn pages, page index).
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

/// The marks of the round pages, apart from the turn pages' (#105).
let private roundMarksOf (pages: Page list) (worlds: World list) =
    let rounds = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsSome)

    { Pages = rounds.Length
      OpsRequested = rounds |> List.sumBy _.Requested.Length
      OpsRejected = rounds |> List.sumBy _.Rejected.Length
      FirstOpsRequested = rounds |> List.sumBy firstRequested
      FirstOpsRejected = rounds |> List.sumBy firstRejected
      GameWordPages = rounds |> List.filter (fun page -> ProseMetrics.gameWords.IsMatch page.Narration) |> List.length
      LengthOkPages = rounds |> List.map wordCount |> List.filter lengthOk |> List.length
      Words = rounds |> List.map wordCount
      UnknownNamePages =
        indicesWhere (isRound pages) pages
        |> List.map (unknownOn pages worlds)
        |> List.filter (List.isEmpty >> not)
        |> List.length }

/// The page without the companion ops held and not carried out (#224), in neither count of ops: Core never judged
/// them, and older runs have none. The "companion" net counts them (NetMetrics).
let private withoutStays (page: Page) =
    let stays, rejected = page.Rejected |> List.partition CompanionCheck.isStay

    { page with
        Rejected = rejected
        Requested = page.Requested |> List.filter (fun op -> not (stays |> List.exists (fun stay -> stay.Op = op))) }

/// How the story ended, on the first page after which the Server would refuse a turn; None when it could take one.
let endOf (pages: Page list) =
    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail

    List.zip pages worlds
    |> List.tryPick (fun (page, world) ->
        if World.partyDead world then
            Some
                { Cause = PartyDead
                  Page = page.Number }
        elif StoryArc.closed world then
            Some
                { Cause = BookClosed
                  Page = page.Number }
        else
            None)

let ofStory (pages: Page list) (turnFailures: int) (retries: int) =
    let pages = pages |> List.map withoutStays
    // Round pages are reported apart (RoundMarks), so every Phase 1 mark below is over the other pages only.
    let turnPage = isTurn pages
    let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
    let worlds = worldsOf pages
    let narrations = pages |> List.map _.Narration
    let turnIndices = indicesWhere turnPage pages

    let echo =
        [ for index in turnIndices ->
              let previous = narrations |> List.take index |> List.rev |> List.truncate 8
              ProseMetrics.echoRate previous narrations[index] ]

    let unknown = turnIndices |> List.map (unknownOn pages worlds)
    // Each page against the world before it (worlds[index - 1] is the state after page index - 1).
    let recreated =
        turnIndices |> List.map (fun index -> ProseMetrics.recreations worlds[index - 1] pages[index])

    let calmHostile = turns |> List.collect ProseMetrics.calmHostiles

    let checks =
        turns
        |> List.collect _.Rolls
        |> List.choose (function
            | Checked(_, _, dc, _, ok) -> Some(dc, ok)
            | _ -> None)

    let wordCounts = turns |> List.map wordCount

    { Pages = turns.Length
      Ended = endOf pages
      TurnFailures = turnFailures
      TransportRetries = retries
      InvariantViolations = violationsOf pages worlds
      OpsRequested = turns |> List.sumBy _.Requested.Length
      OpsRejected = turns |> List.sumBy _.Rejected.Length
      FirstOpsRequested = turns |> List.sumBy firstRequested
      FirstOpsRejected = turns |> List.sumBy firstRejected
      FirstRejectedKinds = firstKindsOf pages worlds
      RepairPages = turns |> List.filter _.Repaired |> List.length
      Actions = turns |> List.sumBy _.Actions.Length
      RollingActions = turns |> List.sumBy rolling
      Checks = checks.Length
      ChecksPassed = checks |> List.filter snd |> List.length
      Dcs = checks |> List.map fst
      GameWordPages = turns |> List.filter (fun page -> ProseMetrics.gameWords.IsMatch page.Narration) |> List.length
      LengthOkPages = wordCounts |> List.filter lengthOk |> List.length
      Words = wordCounts
      EchoRates = echo
      UnknownNamePages = unknown |> List.filter (List.isEmpty >> not) |> List.length
      UnknownNames = unknown |> List.concat |> List.distinct
      RecreationPages = recreated |> List.filter (List.isEmpty >> not) |> List.length
      Recreations = recreated |> List.concat
      CalmPages = turns |> List.filter ProseMetrics.calmPage |> List.length
      CalmHostileCreated = calmHostile.Length
      CalmHostilePeople = calmHostile |> List.filter ProseMetrics.isPerson |> List.map _.Name
      Repetition = ProseMetrics.repetition narrations turnPage
      FarReuse = ProseMetrics.farReuse pages turnPage
      Stalls = PlotMetrics.stalls pages worlds
      Xp = xpOf pages worlds
      Notebook = PlotMetrics.notebookMarks pages
      Sticky = PlotMetrics.stickyMarks pages worlds
      Threads =
        // Safe pages (#211 §7) neither extend nor break the outside-safe unlinked run.
        let safePages =
            List.zip pages (Pacing.worldsOf pages)
            |> List.filter (fun (_, world) -> StoryArc.isSafe world)
            |> List.map (fun (page, _) -> page.Number)
            |> Set.ofList

        PlotMetrics.threadMarksWith (fun page -> safePages.Contains page.Number) pages worlds
      Arc = PlotMetrics.arcMarks pages worlds
      Soak = soakWindowsOf pages worlds echo unknown recreated
      Timings = timingsOf turns
      RoundMarks = roundMarksOf pages worlds
      Fight = FightMetrics.fightOf pages worlds
      Nets = NetMetrics.ofPages pages }
