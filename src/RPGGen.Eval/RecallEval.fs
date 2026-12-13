/// Retrieval alone over a saved run (#31; docs/evals.md "Retrieval"): what each turn page would have recalled (for
/// reading by hand), the counts, and `EvidenceRecalled`: of the continuity quiz's questions whose evidence has left the
/// slice, how often retrieval brings the evidence back. No Gemma: only the embedder, or with `--lexical` no model at
/// all (the word-hash stand-in: the offline baseline).
module RPGGen.Eval.RecallEval

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// The first page whose events (asides' included) hold each key `pick` finds.
let private firstPages (pick: Event -> 'key option) (pages: Page list) : Map<'key, int> =
    pages
    |> List.collect (fun page -> Evolve.pageEvents page |> List.choose pick |> List.map (fun key -> key, page.Number))
    |> List.distinctBy fst
    |> Map.ofList

/// The pages that hold a quiz question's answer, from the log of `before` (the pages before its checkpoint): where
/// each non-player it names came in (AppearedFirst); where the party first reached each place it names (ReachedFirst,
/// Visited YES); where the place was made (Visited NO: it was never reached); where the quest began and, if it has,
/// ended (QuestDone). Names are matched as the quiz wrote them into the question, as whole words ("Ann" is not in
/// "Anna").
let evidence (before: Page list) (question: Quiz.Question) : int list =
    let world = Evolve.ofPages before
    let asked = Quiz.queryOf question

    let named (name: string) = name.Trim() <> "" && Regex.IsMatch(asked, $@"(?<!\w){Regex.Escape(name.Trim())}(?!\w)")

    let places =
        world.Locations.Values |> Seq.filter (fun place -> named place.Name) |> Seq.map _.Id |> Seq.toList

    let pagesOf (found: Map<'key, int>) (keys: 'key list) = keys |> List.choose found.TryFind

    let made =
        before
        |> firstPages (function
            | LocationCreated place -> Some place.Id
            | _ -> None)

    let reached =
        before
        |> firstPages (function
            | StoryBegan(_, start) -> Some start
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)

    match question.Kind, question.Form with
    | Quiz.AppearedFirst, _ ->
        let people =
            world.Characters.Values
            |> Seq.filter (fun person -> person.Kind = NonPlayer && named person.Name)
            |> Seq.map _.Id
            |> Seq.toList

        let came =
            before
            |> firstPages (function
                | CharacterCreated person -> Some person.Id
                | _ -> None)

        pagesOf came people
    | Quiz.ReachedFirst, _
    | Quiz.Visited, Quiz.YesNo true -> pagesOf reached places
    | Quiz.Visited, _ -> pagesOf made places
    | Quiz.QuestDone, _ ->
        let quests =
            world.Quests.Values |> Seq.filter (fun quest -> named quest.Title) |> Seq.map _.Id |> Seq.toList

        let began =
            before
            |> firstPages (function
                | QuestStarted quest -> Some quest.Id
                | _ -> None)

        let ended =
            before
            |> firstPages (function
                | QuestEnded(quest, _) -> Some quest
                | _ -> None)

        pagesOf began quests @ pagesOf ended quests
    |> List.distinct
    |> List.sort

/// The evidence pages that have left the slice by the time the page after `before` is written: those at or before
/// the latest chronicle entry's page (their summary lines are gone).
let lostEvidence (before: Page list) (question: Quiz.Question) : int list =
    match Prompts.latestChronicle before with
    | None -> []
    | Some(chronicled, _) -> evidence before question |> List.filter (fun number -> number <= chronicled.Number)

/// One turn page's retrieval, as the run would have done it.
type PageRecall =
    {
        Scenario: string
        Seed: int
        Page: int
        Query: string
        /// Each recalled line with its score.
        Items: {| Line: string; Score: float |} list
        Candidates: int
        BelowFloor: int
        Seconds: float
        Problem: string option
        /// Every candidate's score, for the floors table (never written to recall.jsonl).
        Scores: float list
    }

/// One quiz question whose evidence has left the slice, and whether retrieval brings it back.
type EvidenceAsked =
    {
        Scenario: string
        Seed: int
        Checkpoint: int
        Kind: string
        Question: string
        /// The evidence pages that have left the slice.
        Lost: int list
        /// The candidates' ranked sources and scores (page, entry's first page if an entry, score), closest first.
        Ranked: (int * int option * float) list
    }

/// The memories a ranked list would recall at `floor`, as (page, entry's first page) pairs: `Recall.pick` needs the
/// texts for its budget, so the evidence table uses items and entries only (an upper bound of at most one long item).
let private pickedAt (settings: Recall.Settings) (floor: float) (ranked: (int * int option * float) list) =
    ranked
    |> List.filter (fun (_, _, score) -> score >= floor)
    |> List.fold
        (fun (kept: (int * int option) list, entries: int) (number, from, _) ->
            if kept.Length >= settings.Items || (from.IsSome && entries >= settings.Entries) then
                kept, entries
            else
                (number, from) :: kept, entries + (if from.IsSome then 1 else 0))
        ([], 0)
    |> fst

let private coversAt (picked: (int * int option) list) (number: int) =
    picked
    |> List.exists (fun (page, from) ->
        match from with
        | None -> page = number
        | Some first -> first <= number && number <= page)

/// Evidence totals at one floor: questions asked, those with every lost evidence page recalled, those with any.
let evidenceAt (settings: Recall.Settings) (floor: float) (asked: EvidenceAsked list) =
    let picked = asked |> List.map (fun one -> one, pickedAt settings floor one.Ranked)

    {| Floor = floor
       Questions = asked.Length
       All =
        Stats.ratio
            (picked
             |> List.filter (fun (one, chosen) -> one.Lost |> List.forall (coversAt chosen))
             |> List.length)
            asked.Length
       Any =
        Stats.ratio
            (picked
             |> List.filter (fun (one, chosen) -> one.Lost |> List.exists (coversAt chosen))
             |> List.length)
            asked.Length |}

/// One timed recall for the page written after `before`, as the server does it: the earlier pages are embedded first
/// and untimed (the server embeds each page after it is written, `Memories.recorder`), so the outcome's seconds and
/// any failure are the turn's own step. A failed untimed embedding is logged (#193): `Recall.recall` embeds those pages
/// again inside its timed step, and names the failure in its Problem if it fails again.
let recallAfter (recaller: Recall.Recaller) (story: string) (before: Page list) (query: string) =
    task {
        match! Recall.remember recaller story before CancellationToken.None with
        | Ok _ -> ()
        | Error error ->
            eprintfn
                $"recall: {story}, the earlier pages could not be embedded first (the timed step embeds them): {error}"

        let world = Evolve.ofPages before

        return! Recall.recall recaller story (Prompts.stateSlice world before) world before query CancellationToken.None
    }

/// The floors the table shows.
let floors = [ for step in 6..16 -> float step * 0.05 ]

/// `recall <run> [--lexical] [--floors] [--label <name>]`: retrieval over every story of a saved run, written to
/// evals/runs/<stamp>-<label>/ as recall.txt (each turn page's query and recalled lines, for reading by hand),
/// recall.jsonl (one line per turn page) and recall.json (counts, seconds, EvidenceRecalled, and with `--floors`
/// the counts at each floor). With the nomic embedder it must be loaded in LM Studio; `--lexical` needs nothing.
let run (root: string) (source: string) (label: string) (lexical: bool) (withFloors: bool) =
    task {
        let saved =
            File.ReadAllLines(Path.Combine(source, "pages.jsonl"))
            |> Array.toList
            |> List.filter (fun line -> line.Trim() <> "")
            |> List.mapi (fun index line ->
                Json.deserialize<Runner.SavedPage> line |> Result.mapError (sprintf "line %d: %s" (index + 1)))
            |> List.sequenceResultM

        match saved with
        | Error error ->
            eprintfn "recall: %s does not read as saved pages (%s)" source error
            return 2
        | Ok saved ->
            use http = Cassette.httpClient Cassette.Live

            if not lexical then
                do! ModelGuard.ensureHas Recall.model "before the recall run"

            let recaller = Runner.recaller http lexical
            let settings = recaller.Settings
            let stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss")
            let runId = $"{stamp}-{label}"
            let folder = Path.Combine(root, "evals", "runs", runId)
            Directory.CreateDirectory folder |> ignore

            let stories =
                saved
                |> List.groupBy (fun line -> line.Scenario, line.Seed)
                |> List.map (fun (key, lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)

            printfn
                $"recall {runId}: {stories.Length} stories from {source}; embedder {recaller.Model}; floor {settings.Floor}"

            let recallFor (scenario: string) (seed: int) (before: Page list) (query: string) =
                recallAfter recaller $"{scenario}-s{seed}" before query

            // Every turn page outside a fight, as its turn would have asked.
            let! pages =
                TaskSeq.ofList
                    [ for (scenario, seed), pages in stories do
                          for page in pages do
                              if page.Number > 0 && page.Round.IsNone then
                                  scenario, seed, pages |> List.filter (fun other -> other.Number < page.Number), page ]
                |> TaskSeq.mapAsync (fun (scenario, seed, before, page) ->
                    task {
                        let query = Recall.question page.Input page.Actions
                        let! (outcome: Recall.Outcome) = recallFor scenario seed before query

                        return
                            { Scenario = scenario
                              Seed = seed
                              Page = page.Number
                              Query = query
                              Items =
                                outcome.Picked
                                |> List.map (fun scored ->
                                    {| Line = Recall.line settings scored.Memory
                                       Score = Math.Round(scored.Score, 3) |})
                              Candidates = outcome.Candidates
                              BelowFloor = outcome.BelowFloor
                              Seconds = outcome.Seconds
                              Problem = outcome.Problem
                              Scores = outcome.Ranked |> List.map _.Score }
                    })
                |> TaskSeq.toListAsync

            // The quiz's questions whose evidence has left the slice, asked of retrieval alone.
            let! asked =
                TaskSeq.ofList
                    [ for (scenario, seed), pages in stories do
                          for checkpoint in Quiz.checkpoints Quiz.defaultEvery pages do
                              let before = pages |> List.filter (fun page -> page.Number < checkpoint)

                              for question in Quiz.questions before do
                                  match lostEvidence before question with
                                  | [] -> ()
                                  | lost -> scenario, seed, checkpoint, before, question, lost ]
                |> TaskSeq.mapAsync (fun (scenario, seed, checkpoint, before, question, lost) ->
                    task {
                        let! (outcome: Recall.Outcome) = recallFor scenario seed before (Quiz.queryOf question)

                        return
                            { Scenario = scenario
                              Seed = seed
                              Checkpoint = checkpoint
                              Kind = string question.Kind
                              Question = Quiz.queryOf question
                              Lost = lost
                              Ranked =
                                outcome.Ranked
                                |> List.map (fun scored ->
                                    scored.Memory.Page,
                                    (match scored.Memory.Source with
                                     | Recall.OfEntry from -> Some from
                                     | _ -> None),
                                    scored.Score) }
                    })
                |> TaskSeq.toListAsync

            let text =
                [ for page in pages do
                      let first = page.Query.Split('\n')[0]
                      $"{page.Scenario} s{page.Seed} p{page.Page}: {first}"

                      match page.Problem with
                      | Some problem -> $"  FAILED: {problem}"
                      | None -> ()

                      for item in page.Items do
                          $"  %.3f{item.Score}  {item.Line}"

                      if page.Items.IsEmpty then
                          $"  (nothing; {page.Candidates} candidates, {page.BelowFloor} under the floor)" ]

            File.WriteAllLines(Path.Combine(folder, "recall.txt"), text)

            File.WriteAllLines(
                Path.Combine(folder, "recall.jsonl"),
                pages |> List.map (fun page -> Json.serialize { page with Scores = [] })
            )

            let withCandidates = pages |> List.filter (fun page -> page.Candidates > 0)
            let seconds = withCandidates |> List.map _.Seconds

            // Pages recalled and items at a floor, from the candidates' scores (items alone bound it: at most 4).
            let pagesAt (floor: float) =
                let counts =
                    withCandidates
                    |> List.map (fun page ->
                        page.Scores |> List.filter (fun score -> score >= floor) |> List.length |> min settings.Items)

                {| Recalled = counts |> List.filter (fun count -> count > 0) |> List.length
                   Items = List.sum counts |}

            let report =
                {| RunId = runId
                   Source = Path.GetFileName(Path.TrimEndingDirectorySeparator source)
                   Embedder = recaller.Model
                   Settings = settings
                   GitCommit = Runner.git "rev-parse --short HEAD"
                   GitDirty = Runner.git "status --porcelain" <> ""
                   TurnPages = pages.Length
                   WithCandidates = withCandidates.Length
                   Recalled =
                    Stats.ratio
                        (pages |> List.filter (fun page -> not page.Items.IsEmpty) |> List.length)
                        withCandidates.Length
                   Items = pages |> List.sumBy _.Items.Length
                   Characters = pages |> List.sumBy (fun page -> page.Items |> List.sumBy _.Line.Length)
                   Failures = pages |> List.filter _.Problem.IsSome |> List.length
                   Seconds =
                    {| P50 = Stats.median seconds
                       P95 = Stats.percentile 0.95 seconds |}
                   EvidenceRecalled = evidenceAt settings settings.Floor asked
                   EvidenceByKind =
                    asked
                    |> List.groupBy _.Kind
                    |> List.map (fun (kind, some) ->
                        {| Kind = kind
                           Evidence = evidenceAt settings settings.Floor some |})
                   Floors =
                    if withFloors then
                        floors
                        |> List.map (fun floor ->
                            {| Floor = Math.Round(floor, 2)
                               Pages = pagesAt floor
                               Evidence = evidenceAt settings floor asked |})
                    else
                        [] |}

            File.WriteAllText(
                Path.Combine(folder, "recall.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            printfn
                "  turn pages %d; with candidates %d; recalled on %s; %d items, %d characters; %d failures; seconds p50 %.3f p95 %.3f"
                report.TurnPages
                report.WithCandidates
                (Stats.format report.Recalled)
                report.Items
                report.Characters
                report.Failures
                report.Seconds.P50
                report.Seconds.P95

            printfn
                "  evidence recalled (quiz questions whose evidence left the slice): all %s; any %s"
                (Stats.format report.EvidenceRecalled.All)
                (Stats.format report.EvidenceRecalled.Any)

            for kind in report.EvidenceByKind do
                printfn
                    "    %-14s all %s; any %s"
                    kind.Kind
                    (Stats.format kind.Evidence.All)
                    (Stats.format kind.Evidence.Any)

            if withFloors then
                printfn "  floor  pages recalled  items  evidence all  evidence any"

                for row in report.Floors do
                    printfn
                        "  %.2f   %14d  %5d  %12s  %12s"
                        row.Floor
                        row.Pages.Recalled
                        row.Pages.Items
                        (Stats.format row.Evidence.All)
                        (Stats.format row.Evidence.Any)

            printfn $"written: {folder}"
            return if report.Failures = 0 then 0 else 1
    }
