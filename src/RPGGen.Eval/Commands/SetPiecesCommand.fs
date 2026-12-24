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

// ---------- `setpieces acts`: the last test (section 14) ----------

/// One story of `evals/setpieces/spines.json`.
type private Spine =
    { Set: string
      Run: string
      Story: string
      World: string }

/// One act as written by one side: "head" (no shape on offer, which is head's own request) or "new".
type private Written =
    {
        Story: string
        Arm: string
        /// None: no act after the retry.
        Act: ArcStep.ActWritten option
        Error: string option
        /// Each answer of the detail call, in order, and what head's own checks said of it.
        Replies:
            {| Draft: ArcDraft.Detail option
               Problems: string list |} list
        Noted: string list
        Seconds: float
    }

/// Accepted by head's own checks within two tries (mark R6).
let private accepted (written: Written) = written.Replies |> List.truncate 2 |> List.exists _.Problems.IsEmpty

let private shapeOf (written: Written) =
    written.Act |> Option.bind (_.Beats >> List.tryPick (_.SetPiece >> Option.bind _.Shape))

/// An act for a reader who is told nothing of obstacles or builds: its beats and their places.
let private plainSheet (arc: Arc) (written: Written) =
    match written.Act with
    | None -> "(no act)"
    | Some act ->
        let cast = arc.Cast @ act.Cast

        [ for index, beat in List.indexed act.Beats do
              $"{index + 1}. {beat.What}"

              for entry in cast do
                  if entry.Kind = CastPlace && List.contains entry.Key beat.Needs then
                      $"   - Place: {entry.Name}. {entry.Role}" ]
        |> String.concat "\n"

/// The set piece as a reader sees it: what the players may read first, then the DM's notes.
let private obstacleSheet (world: World) (arc: Arc) (act: ArcStep.ActWritten) =
    [ for beat in act.Beats do
          match beat.SetPiece with
          | None -> ()
          | Some piece ->
              $"**The world:** {world.Bible.Title}. {world.Bible.Genre}\n\n**The story:** {arc.Throughline}\n"

              for entry in arc.Cast @ act.Cast do
                  if entry.Kind = CastPlace && List.contains entry.Key beat.Needs then
                      $"**The place:** {entry.Name}, {entry.Role}\n"

              $"**What waits behind the obstacle:** {beat.What}\n\n**What the party sees:** {piece.Situation}\n\n**Clues at the place:**"

              for part in piece.Parts do
                  for clue in part.Hint.Clues do
                      $"- {clue}"

              "\n**The DM's notes:**"

              for part in piece.Parts do
                  $"- To be true: {part.Effect}. {part.Note} (Lesson: {part.Hint.Lesson})"

              $"- Together, by two people: {not piece.Teams.IsEmpty}" ]
    |> String.concat "\n"

/// `setpieces acts [--set tune|test]`: each story's first act written twice from its spine, once with no obstacle asked
/// for and once with one, for the marks R1 to R6. `blind.md` has both acts of each story in a random order (which is
/// which: `key.json`), `obstacles.md` the obstacles.
let acts (set: string) (label: string) =
    task {
        let spines =
            Path.Combine(Context.repoRoot, "evals", "setpieces", "spines.json")
            |> File.ReadAllText
            |> Json.deserialize<Spine list>
            |> Result.defaultWith failwith
            |> List.filter (fun spine -> spine.Set = set)

        let read =
            spines
            |> List.map _.Run
            |> List.distinct
            |> List.traverseResultM (fun run -> storiesOf run |> Result.map (fun stories -> run, Map.ofList stories))

        match read with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok runs ->
            let runs = Map.ofList runs

            let starts =
                spines
                |> List.map (fun spine ->
                    let pages = runs[spine.Run] |> Map.find spine.Story
                    spine.Story, (SetPieceStories.beforeAct pages).Value)

            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"

            let write (story: string) (world: World, arc: Arc, act: Act) (arm: string) (shapes: Shapes.Shape list) =
                task {
                    let replies = ConcurrentQueue<Result<ArcDraft.Detail, string>>()
                    let noted = ConcurrentQueue<string>()
                    let play = ArcStep.writer engine

                    let writer =
                        { play with
                            Detail =
                                fun nodes shapes prompt ct ->
                                    task {
                                        let! reply = play.Detail nodes shapes prompt ct
                                        replies.Enqueue reply
                                        return reply
                                    }
                            Noted = noted.Enqueue }

                    let clock = System.Diagnostics.Stopwatch.StartNew()
                    let! made = ArcStep.writeAct None writer world [] 0 arc act shapes CancellationToken.None

                    let written =
                        { Story = story
                          Arm = arm
                          Act = Result.toOption made
                          Error =
                            match made with
                            | Ok _ -> None
                            | Error error -> Some error
                          Replies =
                            replies
                            |> List.ofSeq
                            |> List.map (fun reply ->
                                {| Draft = Result.toOption reply
                                   Problems =
                                    match
                                        reply
                                        |> Result.mapError List.singleton
                                        |> Result.bind (StoryArc.ofDetail world 0 act.Number arc)
                                    with
                                    | Ok _ -> []
                                    | Error problems -> problems |})
                          Noted = List.ofSeq noted
                          Seconds = clock.Elapsed.TotalSeconds }

                    Jsonl.append (Path.Combine(folder, "acts.jsonl")) written
                    let shape = shapeOf written |> Option.defaultValue "-"

                    printfn
                        "%s %s: %s, %d calls, %.1f s %A"
                        story
                        arm
                        shape
                        written.Replies.Length
                        written.Seconds
                        written.Noted

                    return written
                }

            let! written =
                starts
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (story, start) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) $"before {story}"
                        let world, _, _ = start
                        let! head = write story start "head" []
                        let! made = write story start "new" (SetPieces.shapesFor world)
                        return story, start, head, made
                    })
                |> TaskSeq.toListAsync

            let order = System.Random 275

            let sheets =
                [ for index, (story, (world, arc, act), head, made) in List.indexed written do
                      let first, second = if order.Next 2 = 0 then head, made else made, head
                      let turn = StoryArc.turnOf act.Number arc |> Option.map _.What |> Option.defaultValue ""

                      let sheet =
                          String.concat
                              "\n"
                              [ $"## Story {index + 1}\n"
                                $"**The world:** {world.Bible.Title}. {world.Bible.Genre}"
                                $"**The story:** {arc.Throughline}"
                                $"**The act's question:** {act.Question}"
                                $"**The act's turning point:** {turn}"
                                $"\n### Act A\n\n{plainSheet arc first}\n\n### Act B\n\n{plainSheet arc second}\n" ]

                      sheet,
                      {| Number = index + 1
                         Story = story
                         A = first.Arm
                         B = second.Arm |} ]

            File.WriteAllText(Path.Combine(folder, "blind.md"), sheets |> List.map fst |> String.concat "\n")
            File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize (List.map snd sheets))

            let obstacles =
                written
                |> List.choose (fun (_, (world, arc, _), _, made) ->
                    made.Act |> Option.filter (fun _ -> (shapeOf made).IsSome) |> Option.map (obstacleSheet world arc))

            File.WriteAllText(
                Path.Combine(folder, "obstacles.md"),
                obstacles
                |> List.mapi (fun index sheet -> $"## Case {index + 1}\n\n{sheet}\n")
                |> String.concat "\n"
            )

            let heads, news =
                written |> List.map (fun (_, _, head, _) -> head), written |> List.map (fun (_, _, _, made) -> made)

            let count test acts = acts |> List.filter test |> List.length
            printfn "R5, obstacles placed: %d of %d" obstacles.Length news.Length

            for shape, many in news |> List.countBy (shapeOf >> Option.defaultValue "none") do
                printfn "  %-8s %d" shape many

            printfn
                "R6, accepted within two tries: head %d, new %d of %d"
                (count accepted heads)
                (count accepted news)
                news.Length

            for name, acts in [ "head", heads; "new", news ] do
                printfn
                    "%s: p50 %.1f s, %d calls"
                    name
                    (acts |> List.map _.Seconds |> Stats.median)
                    (acts |> List.sumBy _.Replies.Length)

            printfn "written: %s (mode %s)" folder (ModelGuard.modeName mode)
            return 0
    }
