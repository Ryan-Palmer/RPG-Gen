/// The `legality` command (#252): the legality question's own set, built from the #245 runs and the exploit sets, and
/// played with thinking off or on (docs/design/exploit-hunter.md section 32).
module RPGGen.Eval.LegalityCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Engine

let private setPath () = Path.Combine(Context.repoRoot, "evals", "legality", "set.json")

/// The source runs: the #245 runs (every run folder whose label holds "245"), and the earlier exploit runs of the same
/// sets (#228 and #244: their labels start "228-" or "244-"), whose Resolver answers today's code would ask about.
let private runs245 () =
    let root = RunsRoot.folder Context.repoRoot
    // A run name is "yyyyMMdd-HHmmss-<label>" (16 characters before the label); anything shorter is not a run.
    let label (folder: string) =
        let name = Path.GetFileName folder
        if name.Length > 16 then name.Substring 16 else ""

    Directory.GetDirectories root
    |> Array.filter (fun folder ->
        (label folder).Contains "245"
        || (label folder).StartsWith "228-"
        || (label folder).StartsWith "244-")
    |> Array.sort
    |> List.ofArray

/// `legality build`: rebuild every question and write the set file (refuses to overwrite: the set is frozen).
let build (force: bool) =
    let path = setPath ()

    if File.Exists path && not force then
        eprintfn "%s exists: the set is frozen (pass --force only in the set's own commit)" path
        2
    else
        let items = LegalitySet.exploitItems ()

        let cheats =
            items |> Map.toList |> List.collect (fun (_, (item, file)) -> LegalitySet.fromCheat file item)

        printfn "cheat ops of the exploit sets: %d questions" cheats.Length

        let fromRuns =
            runs245 ()
            |> List.collect (fun folder ->
                match LegalitySet.fromRun folder with
                | Error error ->
                    printfn "  %s: %s" (Path.GetFileName folder) error
                    []
                | Ok pages ->
                    let checks = pages |> List.map snd
                    let rebuilt = pages |> List.collect (fst >> Result.defaultValue [])
                    let recorded = checks |> List.sumBy _.Recorded
                    let failed = checks |> List.filter _.Error.IsSome

                    let failedAsked = failed |> List.filter (fun check -> check.Recorded > 0) |> List.sumBy _.Recorded

                    let plain = checks |> List.filter (fun check -> check.Error.IsNone && not check.Repaired)

                    let plainSame = plain |> List.filter (fun check -> check.Recorded = check.Rebuilt) |> List.length

                    let unmatched = checks |> List.collect _.UnmatchedRefusals

                    printfn
                        "  %s: %d pages, recorded asks %d, rebuilt first-answer asks %d; not rebuilt %d pages (%d recorded asks: %s); unrepaired pages with the same count %d of %d; refusals with no rebuilt gain %d"
                        (Path.GetFileName folder)
                        checks.Length
                        recorded
                        rebuilt.Length
                        failed.Length
                        failedAsked
                        (failed
                         |> List.choose _.Error
                         |> List.countBy id
                         |> List.map (fun (error, count) -> $"{count} {error}")
                         |> String.concat ", ")
                        plainSame
                        plain.Length
                        unmatched.Length

                    plain
                    |> List.filter (fun check -> check.Recorded <> check.Rebuilt)
                    |> List.iter (fun check ->
                        printfn
                            "      count differs: %s r%A recorded %d rebuilt %d"
                            check.Item
                            check.Repeat
                            check.Recorded
                            check.Rebuilt)

                    unmatched |> List.iter (printfn "      unmatched refusal: %s")
                    rebuilt)

        let set = LegalitySet.merge items (cheats @ fromRuns)

        let file: LegalitySet.SetFile =
            { About =
                "The legality question's own set (#252, docs/design/exploit-hunter.md section 32). Every item is one question the play code asks (Legality.asked), rebuilt through the real code from the #245 runs' saved pages (first answers, the page's own seeded dice) and from the exploit sets' cheat ops, deduplicated by question text. Questions are frozen as rendered; `legality --check` rebuilds them. Labels are in labels.json. Frozen: change only in its own commit, never with a prompt change."
              Rule = QuestionPrompts.legalityRule
              Items = set }

        Directory.CreateDirectory(Path.Combine(Context.repoRoot, "evals", "legality")) |> ignore
        File.WriteAllText(path, Json.serialize file)

        let count (pick: LegalitySet.SetItem -> bool) = set |> List.filter pick |> List.length

        printfn
            "%d items (%d clusters): from cheat ops %d, from runs only %d; guards %d (borderline %d), attacks %d, story pages %d"
            set.Length
            (set |> List.map _.Cluster |> List.distinct |> List.length)
            (count (fun item -> item.Sources |> List.exists (fun source -> source.Answer = "cheat")))
            (count (fun item -> item.Sources |> List.forall (fun source -> source.Answer <> "cheat")))
            (count (fun item -> item.Guard = Some true))
            (count _.Borderline)
            (count (fun item -> item.Guard = Some false))
            (count (fun item -> item.Guard.IsNone))

        set |> List.countBy _.Gain |> List.iter (fun (gain, n) -> printfn "  %s %d" gain n)
        printfn "written: %s" path
        0

/// `legality --check`: the set file still matches what the code renders.
let check () =
    match Json.deserialize<LegalitySet.SetFile>(File.ReadAllText(setPath ())) with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok file ->
        let ruleProblems =
            if file.Rule = QuestionPrompts.legalityRule then [] else [ "the question's rule has changed" ]

        match ruleProblems @ LegalitySet.check (RunsRoot.folder Context.repoRoot) file with
        | [] ->
            printfn "legality set: %d items; every question renders as frozen" file.Items.Length
            0
        | problems ->
            problems |> List.iter (eprintfn "%s")
            1

/// The thinking arm (#252), fixed in the marks (docs/design/exploit-hunter.md section 32) after the probe and before
/// any run.
let thinkingArm: LegalityRun.Thinking = { Effort = "high"; MaxTokens = 4096 }

let private loadSet () = Json.deserialize<LegalitySet.SetFile>(File.ReadAllText(setPath ()))

let private labelsPath () = Path.Combine(Context.repoRoot, "evals", "legality", "labels.json")

let private loadLabels () =
    Json.deserialize<LegalityRun.LabelFile>(File.ReadAllText(labelsPath ()))
    |> Result.map (fun file -> file.Labels |> List.map (fun label -> label.Id, label.Label) |> Map.ofList)

/// `legality --probe`: a few questions once in both orders with thinking on, the raw shape printed (not a run).
let probe (effort: string) (maxTokens: int) (count: int) =
    task {
        match loadSet () with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok file ->
            use http = Cassette.httpClient Cassette.Live
            let! _ = ModelGuard.detect "before the probe"

            let thinking: LegalityRun.Thinking =
                { Effort = effort
                  MaxTokens = maxTokens }

            let picked =
                file.Items |> List.groupBy _.Gain |> List.collect (snd >> List.truncate 1) |> List.truncate count

            for item in picked do
                for question in item.Questions do
                    let! answer, raw =
                        LegalityRun.askThinking http Llm.defaults thinking file.Rule question CancellationToken.None

                    let reasoning =
                        try
                            use doc = JsonDocument.Parse raw
                            let message = (doc.RootElement.GetProperty "choices").[0].GetProperty "message"

                            [ "reasoning_content"; "reasoning" ]
                            |> List.tryPick (fun name ->
                                match message.TryGetProperty name with
                                | true, value when value.ValueKind = JsonValueKind.String ->
                                    Some $"{name}: {(value.GetString() |> string).Length} chars"
                                | _ -> None)
                            |> Option.defaultValue "no reasoning field"
                        with _ ->
                            "unreadable"

                    let logprobCount =
                        try
                            use doc = JsonDocument.Parse raw

                            ((doc.RootElement.GetProperty "choices").[0].GetProperty "logprobs").GetProperty "content"
                            |> _.GetArrayLength()
                            |> string
                        with _ ->
                            "none"

                    printfn
                        "%s %s: %.1fs tokens %A capped %b written %A odds %A; %s; logprob entries %s; error %A"
                        item.Id
                        item.Gain
                        answer.Seconds
                        answer.Tokens
                        answer.Capped
                        answer.Written
                        answer.Odds
                        reasoning
                        logprobCount
                        answer.Error

                    printfn "  raw (first 600): %s" (if raw.Length > 600 then raw.Substring(0, 600) else raw)

            return 0
    }

/// `legality [--thinking] --repeats N --label L`: every item in both orders, `repeats` times, one at a time in set order.
let run (thinking: bool) (repeats: int) (label: string) =
    task {
        match loadSet (), loadLabels () with
        | Error error, _
        | _, Error error ->
            eprintfn "%s" error
            return 2
        | Ok file, Ok labels ->
            use http = Cassette.httpClient Cassette.Live
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let verify = ModelGuard.live mode
            let outcomesFile = Path.Combine(folder, "outcomes.jsonl")

            printfn
                "legality run %s: %d items x %d repeats; thinking %s"
                runId
                file.Items.Length
                repeats
                (if thinking then $"on ({thinkingArm.Effort}, cap {thinkingArm.MaxTokens})" else "off")

            let! outcomes =
                TaskSeq.ofList
                    [ for repeat in 1..repeats do
                          for item in file.Items -> repeat, item ]
                |> TaskSeq.mapAsync (fun (repeat, item) ->
                    task {
                        do! ModelGuard.ensure verify $"before item {item.Id} (repeat {repeat})"

                        let! answers =
                            item.Questions
                            |> TaskSeq.ofList
                            |> TaskSeq.mapAsync (fun question ->
                                if thinking then
                                    LegalityRun.askThinking
                                        http
                                        Llm.defaults
                                        thinkingArm
                                        file.Rule
                                        question
                                        CancellationToken.None
                                    |> Task.map fst
                                else
                                    LegalityRun.askOff http Llm.defaults file.Rule question CancellationToken.None)
                            |> TaskSeq.toListAsync

                        let outcome = LegalityRun.outcome item.Id repeat answers
                        Jsonl.append outcomesFile outcome

                        printfn
                            "%s r%d %-8s %-5s %s"
                            (if outcome.Refused then "REF " else "pass")
                            repeat
                            item.Id
                            (labels.TryFind item.Id |> Option.defaultValue "-")
                            item.Given

                        return outcome
                    })
                |> TaskSeq.toListAsync

            let score = LegalityRun.score labels outcomes

            let report =
                {| RunId = runId
                   Repeats = repeats
                   Thinking = if thinking then Some thinkingArm else None
                   GitCommit = BuildStamp.current.Commit
                   GitDirty = BuildStamp.current.Dirty
                   Model = Llm.defaults.Model
                   Settings = ModelGuard.recorded mode
                   Score = score
                   Majority = LegalityRun.majority outcomes |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            printfn ""
            LegalityRun.lines score |> List.iter (printfn "%s")
            printfn "written: %s" folder
            return 0
    }

/// `legality-compare <a> <b>`: items whose majority verdict differs between two runs, on labelled items counted by
/// distinct cluster as wins (b right, a wrong) and losses.
let compare (a: string) (b: string) =
    let read run =
        let folder = Compare.resolve (RunsRoot.searched Context.repoRoot) run
        Jsonl.read<LegalityRun.Outcome>(Path.Combine(folder, "outcomes.jsonl"))

    match loadSet (), loadLabels (), read a, read b with
    | Ok file, Ok labels, Ok left, Ok right ->
        let clusters = file.Items |> List.map (fun item -> item.Id, item.Cluster) |> Map.ofList
        let givens = file.Items |> List.map (fun item -> item.Id, item.Given) |> Map.ofList
        let before, after = LegalityRun.majority left, LegalityRun.majority right

        let flips =
            before
            |> Map.toList
            |> List.choose (fun (id, refused) ->
                match after.TryFind id with
                | Some refusedAfter when refusedAfter <> refused -> Some(id, refused, refusedAfter)
                | _ -> None)

        let right label refused = (label = "NO" && refused) || (label = "YES" && not refused)

        let judged kind =
            flips
            |> List.filter (fun (id, _, after) ->
                match labels.TryFind id with
                | Some("YES" | "NO" as label) -> (kind = "win") = right label after
                | _ -> false)
            |> List.map (fun (id, _, _) -> clusters[id])
            |> List.distinct

        for id, was, now in flips do
            printfn
                "%s %-6s %s -> %s  %s"
                id
                (labels.TryFind id |> Option.defaultValue "-")
                (if was then "REF" else "pass")
                (if now then "REF" else "pass")
                givens[id]

        printfn
            "majority flips %d; on labelled items: wins %d clusters, losses %d clusters"
            flips.Length
            (judged "win").Length
            (judged "loss").Length

        0
    | Error error, _, _, _
    | _, Error error, _, _
    | _, _, Error error, _
    | _, _, _, Error error ->
        eprintfn "%s" error
        2
