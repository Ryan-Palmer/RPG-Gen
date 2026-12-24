/// The `setpieces` command: the set-piece action sets (#254, docs/design/set-pieces.md sections 8 and 10).
module RPGGen.Eval.SetPiecesCommand

open System.Collections.Concurrent
open System.IO
open System.Text.Json
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private load (set: string) = SetPieceSet.load (Path.Combine(Context.repoRoot, "evals", "setpieces", set + ".json"))

/// `--check`: the set's own checks, its counts and the calls one repeat makes. No model.
let check (set: string) =
    let actions = load set

    match SetPieceSet.problems actions with
    | _ :: _ as problems ->
        problems |> List.iter (eprintfn "%s")
        2
    | [] ->
        let nothing _ _ _ _ _ = System.Threading.Tasks.Task.FromResult [ None; None ]
        let outcomes = (SetPieceSet.run nothing actions 1 ignore).Result
        let questions = outcomes |> List.sumBy _.Answers.Length

        for kind, items in actions.Items |> List.countBy _.Kind do
            printfn "%-9s %d" kind items

        printfn "%s: %d items, %d questions, %d calls a repeat" set actions.Items.Length questions (2 * questions)
        0

/// Keeps one outcome in the run's folder as soon as it is known, and prints it.
let record (folder: string) (outcome: SetPieceSet.Outcome) =
    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

    let mark =
        match SetPieceSet.wrong outcome with
        | [] -> "ok  "
        | wrong -> "MISS " + String.concat "," wrong

    let item = outcome.Item
    printfn "r%d %s %-8s %s %s" outcome.Repeat item.Id item.Kind mark item.Input

/// Writes the run's `summary.json` and prints its marks.
let report (folder: string) (runId: string) (set: string) (repeats: int) settings outcomes =
    let summary = SetPieceSet.summarise outcomes
    let marks = SetPieceSet.marks summary
    let seconds = outcomes |> List.map _.Seconds
    let p50, p95 = Stats.median seconds, Stats.percentile 0.95 seconds

    File.WriteAllText(
        Path.Combine(folder, "summary.json"),
        JsonSerializer.Serialize(
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = settings
               Summary = summary
               Marks = marks
               SecondsPerAction = {| P50 = p50; P95 = p95 |} |},
            Runner.reportOptions
        )
    )

    printfn ""

    for mark in marks do
        printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

    summary.Misses |> List.iter (printfn "%s")
    printfn "unsteady %s; one action p50 %.2f s, p95 %.2f s" (Stats.format summary.Unsteady) p50 p95
    printfn "written: %s" folder

let run (set: string) (repeats: int) (label: string) =
    task {
        let actions = load set

        match SetPieceSet.problems actions with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "setpieces run %s (%s): %d items x %d; model %A" runId set actions.Items.Length repeats model

            let ask (world: World) piece input (attempt: SetPieces.Attempt) question =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a set-piece question"
                    let actor = world.Characters[attempt.Action.Actor].Name

                    let agent, rule, wording =
                        match question with
                        | SetPieceSet.Meets part ->
                            "partcheck",
                            SetPiecePrompts.meetsRule,
                            SetPiecePrompts.meetsQuestion piece part input actor attempt
                        | SetPieceSet.Tries ->
                            "trycheck",
                            SetPiecePrompts.triedRule,
                            SetPiecePrompts.triedQuestion piece input actor attempt

                    return! Shared.yesNoOdds engine agent rule wording CancellationToken.None
                }

            let! outcomes = SetPieceSet.run ask actions repeats (record folder)
            report folder runId set repeats (ModelGuard.recorded mode) outcomes
            return 0
    }

/// A run's stories, by scenario and seed.
let private storiesOf (run: string) : Result<(string * Page list) list, string> =
    RescoreCommand.savedPages (RunsRoot.resolve Context.repoRoot run)
    |> Result.map (
        List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        >> List.map (fun (story, saved) -> story, saved |> List.map _.Page |> List.sortBy _.Number)
    )

/// `setpieces story <run>`: what became of each story's set piece, and `shut-pages.md` in the run's folder, the pages a
/// reader needs for mark P4. No model.
let story (run: string) =
    match storiesOf run with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok stories ->
        let fates = stories |> List.map (fun (story, pages) -> story, SetPieceStories.fate pages)

        for story, fate in fates do
            let won =
                match fate.Won with
                | Some(page, way) -> $"{way} on {page}"
                | None -> "shut"

            printfn
                "%-24s drafted %b, faced on %A, parts met %d, alarms %d, woke %A, hints %d, %s"
                story
                fate.Drafted
                fate.FacedOn
                fate.PartsMet
                fate.Alarms
                fate.Woke
                fate.Hints
                won

        let faced = fates |> List.filter (fun (_, fate) -> not fate.FacedOn.IsEmpty)
        let ended = faced |> List.filter (fun (_, fate) -> fate.Won.IsSome)
        printfn "drafted %d of %d" (fates |> List.filter (fun (_, fate) -> fate.Drafted) |> List.length) fates.Length

        printfn
            "faced %d of %d; of those, the way opened or was left behind in %d"
            faced.Length
            fates.Length
            ended.Length

        match fates |> List.collect (fun (_, fate) -> fate.Seconds) with
        | [] -> ()
        | seconds ->
            printfn
                "questions on a page of two actions: p50 %.2f s, p95 %.2f s over %d pages"
                (Stats.median seconds)
                (Stats.percentile 0.95 seconds)
                seconds.Length

        let sheet =
            [ for story, fate in fates do
                  for page in fate.Shut do
                      $"## {story} page {page.Number}\n\n> {page.Input}\n\n{page.Narration}\n" ]

        let file = Path.Combine(RunsRoot.resolve Context.repoRoot run, "shut-pages.md")
        File.WriteAllText(file, String.concat "\n" sheet)
        printfn "%d pages with the way shut: %s" sheet.Length file
        0

/// The set piece as a reader sees it: what the players may read first, then the DM's notes.
let private sheetOf (story: string) (arc: Arc) (beats: Beat list) =
    match beats |> List.tryPick (fun beat -> beat.SetPiece |> Option.map (fun piece -> beat, piece)) with
    | None -> $"## {story}\n\nNo obstacle.\n"
    | Some(beat, piece) ->
        let place = StoryArc.obstaclePlace arc beat

        String.concat
            "\n"
            [ yield $"## {story}\n\n**The story:** {arc.Throughline}"
              yield! place |> Option.map (fun place -> $"\n**The place:** {place.Name}, {place.Role}") |> Option.toList
              yield $"\n**What waits behind the obstacle:** {beat.What}"
              yield $"\n**What the party sees:** {piece.Situation}\n\n**Clues at the place:**"
              yield! piece.Parts |> List.collect (fun part -> part.Hint.Clues |> List.map (fun clue -> $"- {clue}"))
              yield "\n**The DM's notes:**"

              for part in piece.Parts do
                  yield $"- To be true: {part.Effect}. {part.Note} (Lesson: {part.Hint.Lesson})"

              yield $"- Together, by two people: {not piece.Teams.IsEmpty}"
              yield! piece.Alarm |> List.mapi (fun index step -> $"- Alarm {index + 1}: {step}")
              yield "" ]

/// One place of the fit question's tuning set (`evals/setpieces/places.json`), as the cast has it, and whether each shape
/// suits it: YES, NO or EITHER (not scored).
type private PlaceItem =
    { Story: string
      Place: string
      Role: string
      Fits: Map<string, string> }

let private placeItems () =
    Path.Combine(Context.repoRoot, "evals", "setpieces", "places.json")
    |> File.ReadAllText
    |> Json.deserialize<PlaceItem list>
    |> Result.defaultWith failwith

/// A name's or a description's words, to compare: no case, punctuation or articles.
let private wordsOf (text: string) =
    text.ToLowerInvariant()
    |> String.map (fun letter -> if System.Char.IsLetterOrDigit letter then letter else ' ')
    |> _.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun word -> not (List.contains word [ "a"; "an"; "the" ]))
    |> String.concat " "

/// The first acts that are new to the fit question: no place of theirs shares its name or its description with the tuning
/// set or with an act before it (section 13: the first fit test ran on the tuning places by mistake).
let private unseen (acts: (string * (World * Arc * Beat list)) list) =
    let tuned = placeItems () |> List.collect (fun item -> [ wordsOf item.Place; wordsOf item.Role ])

    ((Set.ofList tuned, []), acts)
    ||> List.fold (fun (seen, kept) (story, (world, arc, beats)) ->
        let texts =
            SetPieces.sites arc.Cast beats
            |> List.choose (StoryArc.obstaclePlace arc)
            |> List.collect (fun place -> [ wordsOf place.Name; wordsOf place.Role ])

        if texts |> List.exists seen.Contains then
            seen, kept
        else
            Set.union seen (Set.ofList texts), kept @ [ story, (world, arc, beats) ])
    |> snd

/// `setpieces places`: the question whether a shape suits a place (section 13), on the tuning set, `repeats` times.
let places (repeats: int) (label: string) =
    task {
        let items = placeItems ()

        use http = Cassette.httpClient Cassette.Live
        let writer = ArcStep.writer (Shared.create http Llm.defaults)
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        let asked =
            [ for repeat in 1..repeats do
                  for item in items do
                      for shape in Shapes.all do
                          repeat, item, shape ]

        let! answers =
            asked
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item, shape) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {item.Place}"

                    let place: CastEntry =
                        { Key = CastKey "k1"
                          Kind = CastPlace
                          Name = item.Place
                          Pronouns = None
                          Role = item.Role
                          Wants = None
                          Bound = None
                          Safe = false
                          Hub = None }

                    let! odds =
                        writer.Odds
                            "fitcheck"
                            SetPiecePrompts.fitRule
                            (SetPiecePrompts.fitQuestion place shape)
                            CancellationToken.None

                    // The least sure order decides, as in play.
                    let sure =
                        odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) |> List.min

                    Jsonl.append
                        (Path.Combine(folder, "places.jsonl"))
                        {| Repeat = repeat
                           Story = item.Story
                           Place = item.Place
                           Shape = shape.Key
                           Label = item.Fits[shape.Key]
                           Odds = odds |}

                    if (item.Fits[shape.Key] = "YES") <> SetPieces.fits odds && item.Fits[shape.Key] <> "EITHER" then
                        printfn
                            "r%d %-8s %s %.2f %s: %s"
                            repeat
                            shape.Key
                            item.Fits[shape.Key]
                            sure
                            item.Place
                            item.Role

                    return shape.Key, item.Fits[shape.Key], sure
                })
            |> TaskSeq.toListAsync

        let line (name: string) (threshold: float) (answers: (string * string * float) list) =
            let count label =
                answers |> List.filter (fun (_, given, sure) -> given = label && sure >= threshold) |> List.length

            let labelled = answers |> List.filter (fun (_, given, _) -> given = "YES") |> List.length

            printfn
                "%-8s at %.2f: %d of %d yeses found, %d wrong yeses"
                name
                threshold
                (count "YES")
                labelled
                (count "NO")

        for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95; 0.99 ] do
            line "all" threshold answers

        for shape in Shapes.all do
            answers |> List.filter (fun (key, _, _) -> key = shape.Key) |> line shape.Key SetPieces.fitThreshold

        printfn "written: %s (mode %s)" folder (ModelGuard.modeName mode)
        return 0
    }

/// `setpieces fit <run>[,<run>...]`: the choice of a shape for the first act of the runs' first `take` stories that have a
/// place for a set piece, once each, as play makes it (marks F1b and F5; `fits.md` for the reader of F2b to F4b).
let fit (runs: string) (take: int) (label: string) =
    task {
        let read =
            runs.Split ','
            |> Array.toList
            |> List.traverseResultM (fun run ->
                storiesOf run |> Result.map (List.map (fun (story, pages) -> $"{run} {story}", pages)))
            |> Result.map List.concat

        match read with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok stories ->
            let ready =
                stories
                |> List.choose (fun (story, pages) ->
                    SetPieceStories.beforeDraft pages
                    |> Option.filter (fun (_, arc, beats) -> not (SetPieces.sites arc.Cast beats).IsEmpty)
                    |> Option.map (fun start -> story, start))
                |> unseen
                |> List.truncate take

            printfn "%d first acts with places new to the question" ready.Length

            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"

            let! drafts =
                ready
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (story, (world, arc, beats)) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) $"before {story}"
                        let clock = System.Diagnostics.Stopwatch.StartNew()

                        let play = ArcStep.writer engine
                        // Every reply and why it was refused, a dropped draft's too (22 Dec: they had to be read from
                        // LM Studio's log).
                        let replies = ConcurrentQueue<Result<ArcDraft.Obstacle, string>>()
                        let noted = ConcurrentQueue<string>()
                        let offered = ConcurrentQueue<string list>()

                        let writer =
                            { play with
                                Obstacle =
                                    fun fits prompt ct ->
                                        task {
                                            offered.Enqueue(fits |> List.map SetPieces.choiceKey)
                                            let! reply = play.Obstacle fits prompt ct
                                            replies.Enqueue reply
                                            return reply
                                        }
                                Noted =
                                    fun line ->
                                        printfn "%s: %s" story line
                                        noted.Enqueue line }

                        // Every pair counts as offered here: the schema already kept the reply to those that were.
                        let all: SetPieces.Fit list =
                            [ for beat in beats do
                                  for shape in Shapes.all do
                                      ({ Beat = beat; Shape = shape }: SetPieces.Fit) ]

                        let problemsOf reply =
                            match reply with
                            | Error error -> [ error ]
                            | Ok draft ->
                                match SetPieces.ofDraft world 0 arc.Cast beats all draft with
                                | Ok _ -> []
                                | Error problems -> problems

                        let! drafted, _ = ArcStep.withObstacle None writer world [] 0 arc beats CancellationToken.None
                        let seconds = clock.Elapsed.TotalSeconds
                        let shape = drafted |> List.tryPick (_.SetPiece >> Option.bind _.Shape)

                        Jsonl.append
                            (Path.Combine(folder, "fits.jsonl"))
                            {| Story = story
                               Shape = shape
                               Seconds = seconds
                               SetPiece = drafted |> List.tryPick _.SetPiece
                               Noted = List.ofSeq noted
                               Offered = offered |> List.ofSeq |> List.tryHead |> Option.defaultValue []
                               Replies =
                                replies
                                |> List.ofSeq
                                |> List.map (fun reply ->
                                    {| Draft = Result.toOption reply
                                       Problems = problemsOf reply |}) |}

                        File.AppendAllText(Path.Combine(folder, "fits.md"), sheetOf story arc drafted + "\n")

                        let outcome =
                            match shape with
                            | Some shape -> shape
                            | None when noted |> Seq.exists _.Contains("dropped") -> "dropped"
                            | None -> "none"

                        return outcome, seconds
                    })
                |> TaskSeq.toListAsync

            let seconds = drafts |> List.map snd

            for outcome, count in drafts |> List.countBy fst do
                printfn "%-10s %d of %d" outcome count drafts.Length

            if not seconds.IsEmpty then
                printfn "seconds: p50 %.1f, longest %.1f" (Stats.median seconds) (List.max seconds)

            printfn "written: %s (mode %s)" folder (ModelGuard.modeName mode)
            return 0
    }
