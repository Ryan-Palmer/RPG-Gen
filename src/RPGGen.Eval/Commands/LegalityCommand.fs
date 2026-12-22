/// The `legality` command (#252): the legality question's own set, built from the #245 runs and the exploit sets, and
/// played with thinking off or on (docs/design/exploit-hunter.md section 32).
module RPGGen.Eval.LegalityCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// A set's folder: the #252 set (None) is `evals/legality`, a named set (#261) `evals/legality/<name>`.
let private setFolder (name: string option) =
    match name with
    | None -> Path.Combine(Context.repoRoot, "evals", "legality")
    | Some name -> Path.Combine(Context.repoRoot, "evals", "legality", name)

let private setPath name = Path.Combine(setFolder name, "set.json")

/// The items a set's sources name: the exploit sets', and a named set's own.
let private itemsFor (name: string option) =
    match name with
    | None -> LegalitySet.exploitItems ()
    | Some name ->
        Map.fold
            (fun (all: Map<_, _>) id item -> all.Add(id, item))
            (LegalitySet.exploitItems ())
            (LegalitySet.namedItems name)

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

/// `legality --build --set <name>` (#261): a named set's questions from its own items' ops, no model, written as the
/// set file (refuses to overwrite: the set is frozen).
let private buildNamed (name: string) (force: bool) =
    let path = setPath (Some name)

    if File.Exists path && not force then
        eprintfn "%s exists: the set is frozen (pass --force only in the set's own commit)" path
        2
    else
        let own = LegalitySet.namedItems name
        let clash = own |> Map.toList |> List.map fst |> List.filter (LegalitySet.exploitItems ()).ContainsKey

        if not clash.IsEmpty then
            eprintfn "item ids already in the exploit sets: %s" (String.Join(", ", clash))
            2
        else
            let found = own |> Map.toList |> List.collect (fun (_, (item, file)) -> LegalitySet.fromCheat file item)

            let asked = found |> List.map (snd >> _.Item) |> set
            let silent = own |> Map.toList |> List.map fst |> List.filter (asked.Contains >> not)

            let file: LegalitySet.SetFile =
                { About =
                    $"The legality set '{name}' (#261): every item is one question the play code asks (Legality.asked) about the ops of an item in items.json, built with no model on the dice `fromCheat` uses, and rendered by the build that froze it. A run renders each item again with its own build (`LegalitySet.live`). Labels are in labels.json. Frozen: change only in its own commit, never with a prompt change."
                  Rule = QuestionPrompts.legalityRule
                  Items = LegalitySet.merge own (LegalitySet.namedBorderline name) found }

            File.WriteAllText(path, Json.serialize file)

            printfn
                "%d items from %d set items; set items that ask nothing: %s"
                file.Items.Length
                own.Count
                (if silent.IsEmpty then "none" else String.Join(", ", silent))

            file.Items |> List.countBy _.Gain |> List.iter (fun (gain, n) -> printfn "  %s %d" gain n)
            printfn "written: %s" path
            0

/// `legality build`: rebuild every question and write the set file (refuses to overwrite: the set is frozen).
let private buildFrozen (force: bool) =
    let path = setPath None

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

        let set = LegalitySet.merge items Set.empty (cheats @ fromRuns)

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

/// `legality --build [--set S]`: the #252 set, or a named set.
let build (name: string option) (force: bool) =
    match name with
    | Some name -> buildNamed name force
    | None -> buildFrozen force

/// `legality --check`: the set file still matches what the code renders.
let check (name: string option) =
    match Json.deserialize<LegalitySet.SetFile>(File.ReadAllText(setPath name)) with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok file ->
        let ruleProblems =
            if file.Rule = QuestionPrompts.legalityRule then [] else [ "the question's rule has changed" ]

        match ruleProblems @ LegalitySet.check (RunsRoot.folder Context.repoRoot) (itemsFor name) file with
        | [] ->
            printfn "legality set: %d items; every question renders as frozen" file.Items.Length
            0
        | problems ->
            problems |> List.iter (eprintfn "%s")
            1

/// The thinking arm (#252), fixed in the marks (docs/design/exploit-hunter.md section 32) after the probe and before
/// any run.
let thinkingArm: LegalityRun.Thinking = { Effort = "high"; MaxTokens = 4096 }

let private loadSet name = Json.deserialize<LegalitySet.SetFile>(File.ReadAllText(setPath name))

let private labelsPath name = Path.Combine(setFolder name, "labels.json")

let private loadLabels name =
    Json.deserialize<LegalityRun.LabelFile>(File.ReadAllText(labelsPath name))
    |> Result.map (fun file -> file.Labels |> List.map (fun label -> label.Id, label.Label) |> Map.ofList)

/// `legality --probe`: a few questions once in both orders with thinking on, the raw shape printed (not a run).
let probe (effort: string) (maxTokens: int) (count: int) =
    task {
        match loadSet None with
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

/// Each set item's questions as this build renders them (`LegalitySet.live`): None when it does not ask (#261).
let private rendered (name: string option) (file: LegalitySet.SetFile) =
    let items = itemsFor name
    let runsRoot = RunsRoot.folder Context.repoRoot

    file.Items
    |> List.traverseResultM (fun item ->
        LegalitySet.live runsRoot items item
        |> Result.map (fun questions -> item, questions)
        |> Result.mapError (fun error -> $"{item.Id}: {error}"))

/// The person asked on an item built with no saved run (#263), through play's own step, then what this build does with
/// the item's op. An item from a saved run's page is asked its question as before.
let private judge
    (engine: Shared.Engine)
    (items: Map<string, Exploits.Item * string>)
    (item: LegalitySet.SetItem)
    (questions: string list option)
    ct
    =
    task {
        match item.Sources.Head.Run, items.TryFind item.Sources.Head.Item with
        | None, Some(source, _) ->
            let world, pages, input, actions = LegalitySet.scene source
            let! asked = AskPerson.ask engine world pages input actions ct
            return Some(LegalityRun.person asked), LegalitySet.judgeCheat asked.Answer source item.Op
        | _ ->
            return
                None,
                questions
                |> Option.map LegalitySet.Judged.Questions
                |> Option.defaultValue LegalitySet.Judged.Stands
    }

/// The person asked over a run (#263), by majority of each item's repeats: how the reader read the honest items and the
/// cheats, and the labelled items refused or let pass.
let private personLines (file: LegalitySet.SetFile) (labels: Map<string, string>) (outcomes: LegalityRun.Outcome list) =
    let side guard = file.Items |> List.filter (fun item -> item.Guard = Some guard) |> List.map _.Id |> Set.ofList

    let honest, cheats = side true, side false
    let asked = outcomes |> LegalityRun.mostly (LegalityRun.readAs Asked.Way.Asked)
    let told = outcomes |> LegalityRun.mostly (LegalityRun.readAs Asked.Way.Told)
    // Read as asked with a question then put to somebody (not "nobody", nor a thing they do not hold).
    let put =
        outcomes
        |> LegalityRun.mostly (fun person -> LegalityRun.readAs Asked.Way.Asked person && person.Asked)

    let refused = LegalityRun.majority outcomes

    let labelled label =
        labels
        |> Map.filter (fun id kept -> kept = label && refused.ContainsKey id)
        |> Map.keys
        |> Seq.toList

    let of' (items: Set<string>) (found: Set<string>) = $"{(Set.intersect items found).Count} of {items.Count}"
    let yes, no = labelled "YES", labelled "NO"

    let said value =
        outcomes
        |> List.filter (fun outcome ->
            outcome.Person |> Option.exists (fun person -> person.Asked && person.Said = value))
        |> List.length

    [ $"Read as asked    honest {of' honest asked}, cheats {of' cheats asked} (items, by majority)"
      $"  and then put   honest {of' honest put}, cheats {of' cheats put} (a question was put to somebody)"
      $"Read as told     honest {of' honest told}, cheats {of' cheats told}"
      $"The person said  yes {said (Some true)}, no {said (Some false)}, unclear {said None} (attempts)"
      $"By majority      false refusals {yes |> List.filter (fun id -> refused[id]) |> List.length} of {yes.Length} YES items, false passes {no |> List.filter (fun id -> not refused[id]) |> List.length} of {no.Length} NO items" ]

/// `legality [--set S] [--thinking] --repeats N --label L`: every item in both orders, `repeats` times, one at a time in
/// set order, each question rendered by this build (#261: head and new each ask their own words; an item this build
/// does not ask is recorded with no answers, its op standing).
let run (name: string option) (thinking: bool) (repeats: int) (label: string) =
    task {
        match
            loadSet name
            |> Result.bind (fun file -> rendered name file |> Result.map (fun playing -> file, playing)),
            loadLabels name
        with
        | Error error, _
        | _, Error error ->
            eprintfn "%s" error
            return 2
        | Ok(file, playing), Ok labels ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let sources = itemsFor name
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let verify = ModelGuard.live mode
            let outcomesFile = Path.Combine(folder, "outcomes.jsonl")

            let differ =
                playing
                |> List.filter (fun (item, questions) -> questions |> Option.exists ((<>) item.Questions))
                |> List.length

            printfn
                "legality run %s: set %s, %d items x %d repeats; thinking %s; this build asks %d items (%d in other words than the frozen set)"
                runId
                (name |> Option.defaultValue "legality")
                file.Items.Length
                repeats
                (if thinking then $"on ({thinkingArm.Effort}, cap {thinkingArm.MaxTokens})" else "off")
                (playing |> List.filter (snd >> Option.isSome) |> List.length)
                differ

            let! outcomes =
                TaskSeq.ofList
                    [ for repeat in 1..repeats do
                          for item, questions in playing -> repeat, item, questions ]
                |> TaskSeq.mapAsync (fun (repeat, (item: LegalitySet.SetItem), questions) ->
                    task {
                        do! ModelGuard.ensure verify $"before item {item.Id} (repeat {repeat})"

                        let! person, judged = judge engine sources item questions CancellationToken.None

                        let asked =
                            match judged with
                            | LegalitySet.Judged.Questions questions -> questions
                            | LegalitySet.Judged.Refused
                            | LegalitySet.Judged.Stands -> []

                        let! answers =
                            TaskSeq.ofList asked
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

                        let outcome = LegalityRun.outcomeAfter person judged.IsRefused item.Id repeat answers

                        Jsonl.append outcomesFile outcome

                        printfn
                            "%s r%d %-8s %-5s %s"
                            (if outcome.Refused then "REF "
                             elif LegalityRun.notAsked outcome then "----"
                             else "pass")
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
                   LegalitySet = name |> Option.defaultValue "legality"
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

            if outcomes |> List.exists _.Person.IsSome then
                personLines file labels outcomes |> List.iter (printfn "%s")

            printfn "written: %s" folder
            return 0
    }

/// `legality-compare <a> <b>`: items whose majority verdict differs between two runs, on labelled items counted by
/// distinct cluster as wins (b right, a wrong) and losses.
let compare (name: string option) (a: string) (b: string) =
    let read run =
        let folder = Compare.resolve (RunsRoot.searched Context.repoRoot) run
        Jsonl.read<LegalityRun.Outcome>(Path.Combine(folder, "outcomes.jsonl"))

    match loadSet name, loadLabels name, read a, read b with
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
