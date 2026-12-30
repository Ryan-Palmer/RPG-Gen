/// The `mechanics` command: the mechanics sheet (#582, docs/design/mechanics-sheet.md).
module RPGGen.Eval.MechanicsCommand

open System
open System.IO
open System.Text.Json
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

            use http = Cassette.httpClient Cassette.Live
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
                    (Jsonl.append (Path.Combine(folder, "outcomes.jsonl")))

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
