/// The `mechanics` command: the mechanics sheet (#582, docs/design/mechanics-sheet.md).
module RPGGen.Eval.MechanicsCommand

open System
open System.IO
open System.Text.Json
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

let private report (outcomes: MechanicsSheet.Outcome list) =
    let rows = MechanicsSheet.summary outcomes

    for part, right, wrong, none in rows do
        printfn "%-9s right %3d  wrong %3d  no page %d" part right wrong none

    printfn "all       right %3d of %d" (rows |> List.sumBy (fun (_, right, _, _) -> right)) outcomes.Length

/// The lines of the first sheet (`1`), of the second (`2`), which is blind, or of a named file of `evals/mechanics/`.
let private linesOf (sheet: string) =
    let root = Context.repoRoot

    let file =
        match sheet with
        | "1" -> MechanicsSheet.sheetFile root
        | "2" -> MechanicsSheet.sheet2File root
        | path when path.EndsWith ".json" -> path
        | name -> Path.Combine(root, "evals", "mechanics", name + ".json")

    if File.Exists file then MechanicsSheet.load file else Error [ $"no mechanics sheet {sheet}" ]

let private withLines (lines: Result<MechanicsSheet.Line list, string list>) (act: MechanicsSheet.Line list -> int) =
    match lines with
    | Error errors ->
        errors |> List.iter (eprintfn "%s")
        2
    | Ok lines -> act lines

/// No model: every fact reads and every scene can be made.
let check (sheet: string) =
    withLines (linesOf sheet) (fun lines ->
        lines |> List.map _.Scene |> List.distinct |> List.iter (MechanicsScenes2.scene >> ignore)

        printfn "%d lines; every fact reads and every scene is made" lines.Length
        0)

/// A saved run of either sheet judged again by this build (no model). No id is in both.
let rejudge (run: string) =
    let both =
        linesOf "1" |> Result.bind (fun first -> linesOf "2" |> Result.map (fun second -> first @ second))

    withLines both (fun lines ->
        let folder = if Directory.Exists run then run else Path.Combine(RunsRoot.folder Context.repoRoot, run)

        let again (outcome: MechanicsSheet.Outcome) =
            match lines |> List.tryFind (fun line -> line.Id = outcome.Id), outcome.Right with
            | Some line, Some _ ->
                let judgment = MechanicsSheet.judgeAll line (MechanicsScenes2.scene line.Scene).Page outcome.Pages

                { outcome with
                    Right = Some judgment.IsRight
                    Shown = judgment.Shown
                    Broken = judgment.Broken
                    Unnamed = judgment.Unnamed }
            | _ -> outcome

        match Jsonl.read<MechanicsSheet.Outcome>(Path.Combine(folder, "outcomes.jsonl")) with
        | Error error ->
            eprintfn "%s" error
            2
        | Ok saved ->

            let outcomes = saved |> List.map again

            for outcome in outcomes |> List.filter (fun outcome -> outcome.Right <> Some true) do
                let why = outcome.Broken @ (outcome.Unnamed |> List.map (fun change -> "+ " + change))
                let error = outcome.Error |> Option.toList
                printfn "%s r%d: %s" outcome.Id outcome.Repeat (String.Join("; ", why @ error))

            report outcomes
            0)

let private folderOf (run: string) =
    if Directory.Exists run then run else Path.Combine(RunsRoot.folder Context.repoRoot, run)

let private callsFile (folder: string) = Path.Combine(folder, "calls.jsonl")

/// The saved lines of a run to play again: those of these parts or ids, or all. The second sheet is blind: nobody may read
/// what its lines do, so a run with one of them is refused.
let private savedLines (folder: string) (parts: string list option) =
    result {
        let! saved = Jsonl.read<MechanicsSheet.Outcome>(Path.Combine(folder, "outcomes.jsonl"))
        let! blind = linesOf "2" |> Result.mapError (String.concat "; ")
        let ids = blind |> List.map _.Id |> set

        do!
            saved
            |> List.exists (fun outcome -> ids.Contains outcome.Id)
            |> Result.requireFalse "a run of the second sheet, which is blind: it is not played again"

        return
            saved
            |> List.filter (fun outcome ->
                parts
                |> Option.forall (fun parts -> List.contains outcome.Part parts || List.contains outcome.Id parts))
    }

/// The answers behind a run that kept none, found by the build that played it (no model): `calls.jsonl` in the run's folder.
let answers (run: string) (parts: string list option) =
    task {
        let folder = folderOf run

        match savedLines folder parts with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok saved ->
            let known =
                if File.Exists(callsFile folder) then
                    Jsonl.read<MechanicsReplay.PageCalls>(callsFile folder) |> Result.defaultValue []
                else
                    []

            // Lines whose answers were not found are looked at again.
            let known =
                known
                |> List.groupBy (fun page -> page.Id, page.Repeat, page.Scene)
                |> List.filter (fun (_, pages) ->
                    pages |> List.forall (fun page -> page.Fits && not (List.exists MechanicsReplay.isOpen page.Off)))
                |> List.collect snd

            File.Delete(callsFile folder)
            known |> List.iter (Jsonl.append (callsFile folder))

            let isKnown (outcome: MechanicsSheet.Outcome) =
                known
                |> List.exists (fun page ->
                    page.Id = outcome.Id && page.Repeat = outcome.Repeat && List.contains page.Input outcome.Inputs)

            let! found =
                TaskSeq.ofList (saved |> List.filter (isKnown >> not))
                |> TaskSeq.mapAsync (fun outcome ->
                    task {
                        let! pages = MechanicsReplay.find outcome

                        for page in pages do
                            Jsonl.append (callsFile folder) page
                            let mark = if page.Fits then "fits" else "OFF "

                            printfn
                                "%s r%d %-10s p%d %s"
                                mark
                                page.Repeat
                                page.Id
                                page.Page
                                (String.Join(", ", page.Off))

                        return pages
                    })
                |> TaskSeq.toListAsync

            let pages = known @ List.concat found
            printfn "%d of %d pages come out again" (pages |> List.filter _.Fits |> List.length) pages.Length
            return 0
    }

/// What the replay says of one line.
type private Verdict =
    | NotPlayed
    | Hangs
    | Repairs
    | Plain

/// A saved run's pages by this build, with the answers of the build that played them (no model).
let replay (sheet: string) (run: string) (parts: string list option) =
    match linesOf sheet with
    | Error errors ->
        errors |> List.iter (eprintfn "%s")
        Threading.Tasks.Task.FromResult 2
    | Ok lines ->
        task {
            let folder = folderOf run

            let read =
                result {
                    let! saved = savedLines folder parts

                    do!
                        File.Exists(callsFile folder)
                        |> Result.requireTrue
                            "this run kept no calls: find them first with `mechanics answers`, in the build that played it"

                    let! calls = Jsonl.read<MechanicsReplay.PageCalls>(callsFile folder)
                    let typed = lines |> List.map (fun line -> line.Id, line.Inputs) |> set

                    do!
                        saved
                        |> List.forall (fun outcome -> typed.Contains(outcome.Id, outcome.Inputs))
                        |> Result.requireTrue "some lines of this run are of another sheet: name it with --sheet"

                    return saved, calls
                }

            match read with
            | Error error ->
                eprintfn "%s" error
                return 2
            | Ok(saved, calls) ->
                let! rows =
                    TaskSeq.ofList saved
                    |> TaskSeq.mapAsync (fun outcome ->
                        task {
                            let! pages = MechanicsReplay.replay calls outcome

                            let line =
                                lines |> List.find (fun line -> line.Id = outcome.Id && line.Inputs = outcome.Inputs)

                            let opening = (MechanicsScenes2.scene line.Scene).Page
                            let judged pages = (MechanicsSheet.judgeAll line opening pages)
                            let was = judged outcome.Pages

                            let made = List.zip outcome.Pages pages

                            let now =
                                made
                                |> List.map (fun (saved, page) ->
                                    match page with
                                    | Some { Now = Ok page } -> page
                                    | Some _ ->
                                        { saved with
                                            Events = []
                                            Rolls = []
                                            Actions = [] }
                                    | None -> saved)
                                |> judged

                            let played = pages |> List.choose id

                            let verdict =
                                if played.Length < pages.Length then
                                    NotPlayed
                                elif played |> List.exists _.AsksRepair then
                                    Repairs
                                elif
                                    played |> List.exists (fun page -> not (page.HangsOn.IsEmpty && page.New.IsEmpty))
                                then
                                    Hangs
                                else
                                    Plain

                            let isSame =
                                made
                                |> List.forall (fun (saved, page) ->
                                    match page with
                                    | Some { Now = Ok page } -> page.Events = saved.Events
                                    | Some { Now = Error _ } -> saved.Beat.StartsWith "(no page"
                                    | None -> true)

                            let side (judgment: MechanicsSheet.Judgment) =
                                if judgment.IsRight then "right" else "wrong"

                            if not isSame || verdict = Repairs then
                                printfn
                                    "\n## %s r%d: %s then, %s now; %A"
                                    outcome.Id
                                    outcome.Repeat
                                    (side was)
                                    (side now)
                                    verdict

                                let why = now.Broken @ (now.Unnamed |> List.map (fun change -> "+ " + change))

                                if not now.IsRight then
                                    printfn "now: %s" (String.Join("; ", why))

                                for saved, page in made do
                                    match page with
                                    | None -> ()
                                    | Some page ->
                                        printfn "words: %s" saved.Input

                                        if page.SceneChanged then
                                            printfn "the scene is another now"

                                        match page.Now with
                                        | Error error -> printfn "no page: %s" error
                                        | Ok now ->
                                            let without (others: Event list) (events: Event list) =
                                                events |> List.filter (fun event -> not (List.contains event others))

                                            for event in without now.Events saved.Events do
                                                printfn "  - %s" (Json.serialize event)

                                            for event in without saved.Events now.Events do
                                                printfn "  + %s" (Json.serialize event)

                                            if now.Actions <> saved.Actions then
                                                printfn "  acts: %s" (Json.serialize now.Actions)

                                            if now.Rolls <> saved.Rolls then
                                                printfn "  dice: %s" (Json.serialize now.Rolls)

                                            for rejection in now.Rejected do
                                                if not (List.contains rejection saved.Rejected) then
                                                    printfn
                                                        "  refused: %s: %s"
                                                        (Json.serialize rejection.Op)
                                                        (String.Join("; ", rejection.Errors))

                                            for KeyValue(name, value) in now.Timings do
                                                let then' = saved.Timings.TryFind name |> Option.defaultValue 0.0

                                                if value >= 1.0 && value = Math.Floor value && value <> then' then
                                                    printfn "  count: %s %g, was %g" name value then'

                                        for call in page.New do
                                            printfn
                                                "  new question: %s"
                                                (call.Asks.Replace("\r", "").Replace("\n", " "))

                                        for call, answer in page.HangsOn do
                                            printfn
                                                "  as then with %s to: %s"
                                                answer
                                                (call.Asks.Replace("\r", "").Replace("\n", " "))

                                        for call in page.Reworded do
                                            printfn "  request changed: %A" call.Form

                            return (was.IsRight, now.IsRight, isSame, verdict), played
                        })
                    |> TaskSeq.toListAsync

                let rows, played = List.unzip rows
                let count test = rows |> List.filter test |> List.length

                printfn
                    "\n%d lines; %d cannot be played again (their answers were not found)"
                    rows.Length
                    (count (fun (_, _, _, verdict) -> verdict = NotPlayed))

                printfn "same log %d" (count (fun (_, _, same, verdict) -> same && verdict <> NotPlayed))

                printfn
                    "right then, wrong now %d; wrong then, right now %d"
                    (count (fun (was, now, _, _) -> was && not now))
                    (count (fun (was, now, _, _) -> not was && now))

                printfn
                    "of all, a repair would be asked now %d; hangs on a question %d"
                    (count (fun (_, _, _, verdict) -> verdict = Repairs))
                    (count (fun (_, _, same, verdict) -> verdict = Hangs && not same))


                let pages = List.concat played
                let onPages test = pages |> List.filter test |> List.length

                printfn
                    "refused now and not then: %d pages"
                    (onPages (fun page ->
                        match page.Now with
                        | Ok now ->
                            now.Rejected |> List.exists (fun one -> not (List.contains one page.Saved.Rejected))
                        | Error _ -> false))

                let open' (page: MechanicsReplay.Replayed) = page.Missing |> List.exists MechanicsReplay.isOpen
                let isSame (page: MechanicsReplay.Replayed) = page.Now |> Result.map _.Events = Ok page.Saved.Events
                let weak = pages |> List.filter (fun page -> not page.Missing.IsEmpty)

                printfn
                    "of %d pages, %d have a counter that the found answers do not bring back (%d with the same log): %d hang on an answer, %d on what the Resolver first wrote"
                    pages.Length
                    weak.Length
                    (weak |> List.filter isSame |> List.length)
                    (weak |> List.filter open' |> List.length)
                    (weak |> List.filter (open' >> not) |> List.length)

                for counter, times in weak |> List.collect _.Missing |> List.countBy id |> List.sortByDescending snd do
                    printf "  %s %d" counter times

                printfn ""

                // What a replay cannot show: another answer to what is asked anew or in other words.
                printfn "pages with a question that was not asked then %d:" (onPages (fun page -> not page.New.IsEmpty))

                for asks, times in
                    pages
                    |> List.collect _.New
                    |> List.countBy (fun call -> call.Asks[max 0 (call.Asks.Length - 160) ..]) do
                    printfn "  %d x %s" times (asks.Replace("\r", "").Replace("\n", " "))

                for outcome, pages in List.zip saved played do
                    if pages |> List.exists (fun page -> not page.Reworded.IsEmpty) then
                        printfn "  other words in a request: %s r%d" outcome.Id outcome.Repeat

                let reworded (name: string) =
                    onPages (fun page ->
                        page.Reworded |> List.exists (fun call -> call.Form = MechanicsReplay.Shape name))

                printfn
                    "pages with other words to the Interpreter %d, to the Resolver %d"
                    (reworded "Interpretation" + reworded "RoundOrders")
                    (reworded "Resolution")

                return 0
        }

/// `parts`: only lines whose id or part is one of these.
/// `first`: the first repeat's number, so that a later run has other dice than an earlier one.
let run (sheet: string) (parts: string list option) (first: int) (repeats: int) (label: string) =
    task {
        match linesOf sheet with
        | Error errors ->
            errors |> List.iter (eprintfn "%s")
            return 2
        | Ok all ->
            let lines =
                match parts with
                | None -> all
                | Some parts ->
                    all |> List.filter (fun line -> List.contains line.Part parts || List.contains line.Id parts)

            use recorder = new MechanicsReplay.Recorder(new Net.Http.SocketsHttpHandler())
            use http = new Net.Http.HttpClient(recorder, Timeout = TimeSpan.FromMinutes 10.0)
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "mechanics run %s: %d lines x %d repeats; model %A" runId lines.Length repeats model

            let! outcomes =
                MechanicsSheet.run
                    (ModelGuard.live mode)
                    engine
                    lines
                    [ first .. first + repeats - 1 ]
                    (printfn "%s")
                    (fun outcome ->
                        Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                        // For `mechanics replay` by a later build.
                        MechanicsReplay.kept outcome (recorder.Take()) |> List.iter (Jsonl.append (callsFile folder)))

            let summary =
                {| RunId = runId
                   First = first
                   Repeats = repeats
                   GitCommit = BuildStamp.current.Commit
                   GitDirty = BuildStamp.current.Dirty
                   Model = Llm.defaults.Model
                   Settings = ModelGuard.recorded mode
                   Parts =
                    [ for part, right, wrong, none in MechanicsSheet.summary outcomes ->
                          {| Part = part
                             Right = right
                             Wrong = wrong
                             NoPage = none |} ] |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(summary, Runner.reportOptions)
            )

            report outcomes
            printfn "written: %s" folder
            return 0
    }
