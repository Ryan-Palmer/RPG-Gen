/// `images draw | judge | sheets | compare | calibrate` (docs/evals.md § 3): pictures for a frozen set of story
/// pages through ComfyUI, the Gemma 4 vision checklist over them, one contact sheet per scenario, the paired
/// comparison of two draws and the calibration sample for Ryan.
module RPGGen.Eval.Images

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

// ---------- The frozen set and the run folder ----------

/// What `images draw` made: images-run.json in the run folder.
type RunManifest =
    {
        Set: string
        Label: string
        Reseed: string option
        /// The art style preset drawn in (`--style`, a key of `Illustrate.styles`); None: each story's bible style.
        Style: string option
        GitCommit: string
        Created: string
        Stories: {| Scenario: string; Story: string |} list
    }

let manifestFile = "images-run.json"

/// A frozen set file (lines of a run's pages.jsonl) -> (scenario, seed, pages in order), by scenario name.
let readSet (path: string) =
    Jsonl.read<Scorecard.SavedPage> path
    |> Result.map (fun lines ->
        lines
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.map (fun ((scenario, seed), lines) -> scenario, seed, lines |> List.map _.Page |> List.sortBy _.Number)
        |> List.sortBy (fun (scenario, _, _) -> scenario))

/// The story folder of a scenario: its name, or its name and the reseed tag (the story id seeds every picture, so
/// a tag redraws the same pages with other seeds).
let storyId (scenario: string) (reseed: string option) =
    match reseed with
    | Some tag -> $"{scenario}-{tag}"
    | None -> scenario

/// Write a scenario's pages as a story the illustrator can draw (story.json and pages.jsonl), and load it back.
/// `style` is the header's art style preset (#10); None keeps the bible's own style.
let export
    (root: Store.StoriesRoot)
    (scenario: string)
    (seed: int)
    (reseed: string option)
    (style: string option)
    (pages: Page list)
    =
    result {
        let id = storyId scenario reseed

        let header =
            { LogVersion = Store.currentLogVersion
              Id = id
              Title = (Evolve.ofPages pages).Bible.Title
              Seed = uint64 seed
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = style
              Difficulty = None
              Follows = None }

        do! Store.create root header
        do! pages |> List.traverseResultM (Store.append root id) |> Result.ignore
        return! Store.load root id
    }

/// Where a run's stories, records and sheets are: a run folder from `images draw`, or one story folder.
type Source =
    {
        Folder: string
        RunId: string
        Root: Store.StoriesRoot
        Stories: {| Scenario: string; Story: string |} list
        SheetsFolder: string
        /// From the sheets folder to a story folder.
        Prefix: string -> string
    }

let source (path: string) : Result<Source, string> =
    let folder = Path.GetFullPath path
    let name = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

    if File.Exists(Path.Combine(folder, manifestFile)) then
        Json.deserialize<RunManifest>(File.ReadAllText(Path.Combine(folder, manifestFile)))
        |> Result.map (fun manifest ->
            { Folder = folder
              RunId = name
              Root = Store.StoriesRoot(Path.Combine(folder, "stories"))
              Stories = manifest.Stories
              SheetsFolder = Path.Combine(folder, "sheets")
              Prefix = fun story -> $"../stories/{story}/" })
    elif File.Exists(Path.Combine(folder, "story.json")) then
        let parent = Path.GetDirectoryName folder |> Option.ofObj |> Option.defaultValue "."

        Ok
            { Folder = folder
              RunId = name
              Root = Store.StoriesRoot parent
              Stories = [ {| Scenario = name; Story = name |} ]
              SheetsFolder = Path.Combine(folder, "sheets")
              Prefix = fun _ -> "../" }
    else
        Error $"{path} is neither an images run (no {manifestFile}) nor a story folder (no story.json)"

let private readLines<'T> (path: string) = if File.Exists path then Jsonl.read<'T> path else Ok []

let drawnFile (folder: string) = Path.Combine(folder, "drawn.jsonl")

/// judged.jsonl and images.json, or judged-<name>.jsonl and images-<name>.json (a second judging of one draw).
let judgedFile (folder: string) (name: string option) =
    Path.Combine(folder, name |> Option.map (sprintf "judged-%s.jsonl") |> Option.defaultValue "judged.jsonl")

let reportFile (folder: string) (name: string option) =
    Path.Combine(folder, name |> Option.map (sprintf "images-%s.json") |> Option.defaultValue "images.json")

let readDrawn (folder: string) = readLines<ImageSheets.Drawn>(drawnFile folder)

/// The saved answers that are still part of the checklist (`Vision.onChecklist`): a run judged before portrait-only
/// attributes left the pages is scored as if those page questions had never been asked. The file is not changed.
let readJudged (folder: string) (name: string option) =
    readLines<Vision.Judged>(judgedFile folder name)
    |> Result.map (List.filter (_.Question >> Vision.onChecklist))

let private hasImage (root: Store.StoriesRoot) (story: string) (relative: string) =
    File.Exists(Path.Combine(Store.folder root story, relative.Replace('/', Path.DirectorySeparatorChar)))

/// Only the named scenarios (`--scenarios a,b`), or all.
let private chosen (filter: string option) (scenario: string) =
    match filter with
    | Some names ->
        names.Split(',', StringSplitOptions.RemoveEmptyEntries)
        |> Array.exists (fun name -> name.Trim() = scenario)
    | None -> true

// ---------- Sheets ----------

/// Every scenario's contact sheet and the index, from the stories, drawn.jsonl and the judged answers on disk.
/// A planted-faults run (`images faults draw` copies faults.json into its folder, `Faults.runSetFile`) asks no control
/// by design; every other set asks them (#236).
let designOf (source: Source) =
    if File.Exists(Path.Combine(source.Folder, "faults.json")) then
        Vision.NoControlsByDesign
    else
        Vision.WithControls

let writeSheets (source: Source) (judgedName: string option) =
    result {
        let! drawn = readDrawn source.Folder
        let! judged = readJudged source.Folder judgedName
        let answers = Vision.majorities judged
        let flipped = (Vision.judgeNoise judged).FlippedKeys |> Set.ofList
        Directory.CreateDirectory source.SheetsFolder |> ignore

        let! perScenario =
            source.Stories
            |> List.traverseResultM (fun entry ->
                result {
                    let! story = Store.load source.Root entry.Story
                    let storyAnswers = answers |> List.filter (fun (question, _) -> question.Story = entry.Story)

                    let html =
                        ImageSheets.storySheet
                            { Scenario = entry.Scenario
                              Story = entry.Story
                              Prefix = source.Prefix entry.Story
                              Pages = story.Pages
                              Style = story.Header.Style
                              Drawn =
                                drawn
                                |> List.filter (fun line -> line.Story = entry.Story)
                                |> List.map (fun line -> line.Page, line)
                                |> Map.ofList
                              Answers = storyAnswers
                              Flipped = flipped
                              HasImage = hasImage source.Root entry.Story
                              Design = designOf source }

                    File.WriteAllText(Path.Combine(source.SheetsFolder, $"{entry.Scenario}.html"), html)

                    return
                        entry.Scenario,
                        (if storyAnswers.IsEmpty then None else Some(Vision.scoreWith (designOf source) storyAnswers))
                })

        let overall = if answers.IsEmpty then None else Some(Vision.scoreWith (designOf source) answers)
        let path = Path.Combine(source.SheetsFolder, "index.html")
        File.WriteAllText(path, ImageSheets.index $"RPGGen pictures {source.RunId}" perScenario overall)
        return path
    }

let sheets (path: string) (judgedName: string option) =
    match source path |> Result.bind (fun source -> writeSheets source judgedName) with
    | Ok index ->
        printfn "contact sheets: %s" index
        0
    | Error error ->
        eprintfn "%s" error
        2

// ---------- Draw ----------

/// What `images draw` draws: a frozen set (evals/images/<name>.jsonl), or one seed of a dev story run's pages
/// (for looking only: not frozen, so not for decisions).
type DrawFrom =
    | FrozenSet of name: string
    | StoryRun of folder: string * seed: int

/// The stories to draw, one per scenario.
let storiesOf (repoRoot: string) (from: DrawFrom) =
    match from with
    | FrozenSet name -> readSet (Path.Combine(repoRoot, "evals", "images", $"{name}.jsonl"))
    | StoryRun(folder, seed) ->
        readSet (Path.Combine(folder, "pages.jsonl"))
        |> Result.map (List.filter (fun (_, storySeed, _) -> storySeed = seed))

/// `images draw`: a new run folder with the stories drawn through ComfyUI (127.0.0.1:8188).
let draw
    (repoRoot: string)
    (from: DrawFrom)
    (label: string)
    (reseed: string option)
    (style: string option)
    (scenarios: string option)
    (pagesSpec: string option)
    =
    task {
        let set =
            match from with
            | FrozenSet name -> name
            | StoryRun(folder, seed) -> $"from {Path.GetFileName(Path.TrimEndingDirectorySeparator folder)} seed {seed}"

        let prepared =
            result {
                do!
                    reseed
                    |> Option.forall Store.isStoryId
                    |> Result.requireTrue "--reseed takes lower-case letters, digits and hyphens"

                do!
                    style
                    |> Option.forall (Illustrate.tryStyle >> Option.isSome)
                    |> Result.requireTrue (
                        "--style takes one of: " + (Illustrate.styles |> List.map _.Key |> String.concat ", ")
                    )

                let! stories = storiesOf repoRoot from
                let! pages = pagesSpec |> Option.map Illustrations.parsePages |> Option.sequenceResult
                return stories |> List.filter (fun (scenario, _, _) -> chosen scenarios scenario), pages
            }

        match prepared with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok([], _) ->
            eprintfn "no scenario of set %s matches %A" set scenarios
            return 2
        | Ok(stories, pagesWanted) ->
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder repoRoot, runId)
            let root = Store.StoriesRoot(Path.Combine(folder, "stories"))
            Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore

            let manifest =
                { Set = set
                  Label = label
                  Reseed = reseed
                  Style = style
                  GitCommit = BuildStamp.current.Commit
                  Created = DateTime.Now.ToString("s")
                  Stories =
                    stories
                    |> List.map (fun (scenario, _, _) ->
                        {| Scenario = scenario
                           Story = storyId scenario reseed |}) }

            File.WriteAllText(
                Path.Combine(folder, manifestFile),
                JsonSerializer.Serialize(manifest, Runner.reportOptions)
            )

            use http = new HttpClient()
            let client = Comfy.client http Comfy.defaults
            printfn "images draw %s: set %s, %d stories, reseed %A, style %A" runId set stories.Length reseed style

            let! fine =
                stories
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (scenario, seed, pages) ->
                    task {
                        match export root scenario seed reseed style pages with
                        | Error error ->
                            printfn "%s: cannot write the story: %s" scenario error
                            return [ false ]
                        | Ok story ->
                            let numbers =
                                story.Pages
                                |> List.map _.Number
                                |> List.filter (fun number -> pagesWanted |> Option.forall (List.contains number))

                            return!
                                numbers
                                |> TaskSeq.ofList
                                |> TaskSeq.mapAsync (fun number ->
                                    task {
                                        let! outcome =
                                            Illustrate.page client Gpu.used root story number CancellationToken.None

                                        let line: ImageSheets.Drawn =
                                            match outcome with
                                            | Ok made ->
                                                { Scenario = scenario
                                                  Story = story.Header.Id
                                                  Page = number
                                                  Image = Some made.Image
                                                  Prompt = made.Prompt
                                                  Seed = made.Seed
                                                  Cast = made.Cast |> List.map Id.character
                                                  Portraits = made.Portraits
                                                  Timings = made.Timings
                                                  GpuBefore = made.GpuBefore
                                                  GpuAfter = made.Freed |> Result.toOption
                                                  WordsOnCpu = made.WordsOnCpu
                                                  Error = made.Freed |> Result.either (fun _ -> None) Some }
                                            | Error error ->
                                                { Scenario = scenario
                                                  Story = story.Header.Id
                                                  Page = number
                                                  Image = None
                                                  Prompt = ""
                                                  Seed = Illustrate.pageSeed story.Header.Id number
                                                  Cast = []
                                                  Portraits = []
                                                  Timings = Map.empty
                                                  GpuBefore = 0
                                                  GpuAfter = None
                                                  WordsOnCpu = None
                                                  Error = Some error }

                                        Jsonl.append (drawnFile folder) line

                                        let timings =
                                            line.Timings
                                            |> Map.toList
                                            |> List.map (fun (stage, seconds) -> $"{stage} {seconds:F1}s")
                                            |> String.concat ", "

                                        line.WordsOnCpu |> Option.iter (printfn "  words read on the CPU: %s")

                                        printfn
                                            "  %s p%d %s %s"
                                            scenario
                                            number
                                            (line.Error |> Option.defaultValue "ok")
                                            timings

                                        return line.Error.IsNone
                                    })
                                |> TaskSeq.toListAsync
                    })
                |> TaskSeq.toListAsync

            match source folder |> Result.bind (fun source -> writeSheets source None) with
            | Ok index -> printfn "contact sheets: %s" index
            | Error error -> printfn "sheets: %s" error

            printfn "written: %s" folder
            return if fine |> List.concat |> List.forall id then 0 else 1
    }

// ---------- Judge ----------

/// Each metric's lowest and highest value over the repeats.
let ranges (byRepeat: Vision.ImageMetrics list) =
    match byRepeat |> List.map ImageSheets.metricRows with
    | [] -> []
    | first :: _ as rows ->
        first
        |> List.mapi (fun index (name, _) ->
            let rates =
                rows
                |> List.map (fun (row: (string * Stats.Ratio) list) -> (snd (List.item index row)).Rate)
                |> List.filter (Double.IsNaN >> not)

            {| Metric = name
               Min = (if rates.IsEmpty then nan else List.min rates)
               Max = (if rates.IsEmpty then nan else List.max rates) |})

let calibrationFile (repoRoot: string) = Path.Combine(repoRoot, "evals", "images", "calibration.json")

/// Ryan's portrait labels (`images label`, #114): a second sample in the calibration file's shape.
let portraitLabelsFile (repoRoot: string) = Path.Combine(repoRoot, "evals", "images", "calibration-portraits.json")

let readCalibrationFile (path: string) =
    if File.Exists path then
        Json.deserialize<Vision.CalibrationItem list>(File.ReadAllText path)
        |> Result.mapError (sprintf "%s: %s" path)
    else
        Ok []

/// Every calibration answer of Ryan's: the frozen sample and the portrait labels, merged (`Vision.mergeCalibration`).
let readCalibration (repoRoot: string) =
    result {
        let! frozen = readCalibrationFile (calibrationFile repoRoot)
        let! labels = readCalibrationFile (portraitLabelsFile repoRoot)
        return Vision.mergeCalibration frozen labels
    }

/// images.json: the metrics of a judged run (majority, per repeat, per scenario), the judge's noise, per character,
/// the most missed attributes, timings, and agreement with Ryan when the calibration file is about this run.
let report
    (repoRoot: string)
    (source: Source)
    (judgedName: string option)
    (judged: Vision.Judged list)
    (drawn: ImageSheets.Drawn list)
    (model: obj)
    =
    let answers = Vision.majorities judged
    let score = Vision.scoreWith (designOf source)
    let repeats = judged |> List.map _.Repeat |> List.distinct |> List.sort

    let byRepeat =
        repeats
        |> List.map (fun repeat ->
            judged
            |> List.filter (fun line -> line.Repeat = repeat)
            |> List.map (fun line -> line.Question, Vision.answerOf line)
            |> score)

    let noise = Vision.judgeNoise judged

    let calibration =
        match readCalibration repoRoot with
        | Ok items when items |> List.exists (fun item -> item.Run = source.RunId) ->
            Some(Vision.agreement (items |> List.filter (fun item -> item.Run = source.RunId)) answers)
        | _ -> None

    let seconds (key: string -> bool) =
        let values =
            drawn
            |> List.collect (fun line -> line.Timings |> Map.toList |> List.filter (fst >> key) |> List.map snd)

        {| P50 = Stats.median values
           P95 = Stats.percentile 0.95 values
           Count = values.Length |}

    {| RunId = source.RunId
       Judged = judgedName |> Option.defaultValue "judged"
       GitCommit = BuildStamp.current.Commit
       Model = model
       // The judge's LM Studio engine (#427; omitted when unknown).
       Runtime = ModelGuard.readRuntime (ModelGuard.runtimePreferencesPath ())
       Repeats = repeats.Length
       QuestionsPerRepeat = answers.Length
       SecondsPerQuestion =
        {| P50 = Stats.median (judged |> List.map _.Seconds)
           P95 = Stats.percentile 0.95 (judged |> List.map _.Seconds) |}
       Majority = score answers
       Readable =
        ImageSheets.metricRows (score answers)
        |> List.map (fun (name, ratio) -> $"{name}: {Stats.format ratio}")
       ByRepeat = byRepeat
       Range = ranges byRepeat
       ByScenario =
        answers
        |> List.groupBy (fun (question, _) -> question.Scenario)
        |> List.map (fun (scenario, rows) ->
            {| Scenario = scenario
               Metrics = score rows |})
       Noise =
        {| Flips = noise.Flips
           LargestSpread = noise.LargestSpread |}
       Characters = Vision.characters answers
       MissedAttributes = Vision.missedAttributes answers
       Drawing =
        {| Page = seconds ((=) "page")
           Portrait = seconds (fun stage -> stage.StartsWith "portrait-")
           Free = seconds ((=) "free")
           GpuMiBBefore = drawn |> List.map _.GpuBefore |> List.fold max 0
           GpuMiBAfter = drawn |> List.choose _.GpuAfter |> List.fold max 0
           Failed = drawn |> List.filter _.Error.IsSome |> List.length |}
       Calibration = calibration |}

/// `images judge`: every question of every drawn picture, `repeats` times, through LM Studio's Gemma 4 with vision.
/// `images judge`'s exit code: 1 when the run stopped or its numbers are not usable; a set with no controls by
/// design (the planted-faults set) reads n/a and exits 0 (#236).
let judgeExit (usable: Vision.Usability) (stopped: string option) =
    if usable = Vision.NotUsable || stopped.IsSome then 1 else 0

/// The console line for a run's usability.
let usableLine (usable: Vision.Usability) =
    match usable with
    | Vision.Usable -> "Usable"
    | Vision.NoControls -> "Usable: n/a (no controls in this set)"
    | Vision.NotUsable -> "NOT USABLE"

let judge
    (repoRoot: string)
    (path: string)
    (repeats: int)
    (judgedName: string option)
    (scenarios: string option)
    (pagesSpec: string option)
    =
    task {
        let prepared =
            result {
                let! source = source path
                let! drawn = readDrawn source.Folder
                let! pages = pagesSpec |> Option.map Illustrations.parsePages |> Option.sequenceResult

                do!
                    not (File.Exists(judgedFile source.Folder judgedName))
                    |> Result.requireTrue $"{judgedFile source.Folder judgedName} exists: judge again with --as <name>"

                let! questions =
                    source.Stories
                    |> List.filter (fun entry -> chosen scenarios entry.Scenario)
                    |> List.traverseResultM (fun entry ->
                        Store.load source.Root entry.Story
                        |> Result.map (fun story ->
                            let drawnCast (number: int) =
                                drawn
                                |> List.tryFind (fun line ->
                                    line.Story = entry.Story && line.Page = number && line.Image.IsSome)
                                |> Option.map _.Cast

                            Vision.questions
                                entry.Scenario
                                entry.Story
                                story.Pages
                                drawnCast
                                (hasImage source.Root entry.Story)
                            |> List.filter (fun question ->
                                match pages, question.Page with
                                | Some wanted, Some page -> List.contains page wanted
                                | Some _, None -> false // --pages: page pictures only
                                | None, _ -> true)))
                    |> Result.map List.concat

                return source, drawn, questions
            }

        match prepared with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(_, _, []) ->
            eprintfn "nothing to judge: no pictures matched"
            return 2
        | Ok(source, drawn, questions) ->
            use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
            let! model = Runner.loadedModel http
            let output = judgedFile source.Folder judgedName
            let images = questions |> List.map (fun question -> question.Story, question.Image) |> List.distinct

            printfn
                "images judge %s: %d questions on %d pictures x %d repeats; model %A"
                source.RunId
                questions.Length
                images.Length
                repeats
                model

            let! judged, stopped =
                Vision.judgeAll
                    (fun repeat question ->
                        Vision.ask
                            http
                            Llm.defaults
                            (Store.folder source.Root question.Story)
                            repeat
                            question
                            CancellationToken.None)
                    (fun index line ->
                        Jsonl.append output line

                        if (index + 1) % 100 = 0 || index + 1 = questions.Length then
                            printfn
                                "  repeat %d: %d/%d questions (last %.2f s, %s %s)"
                                line.Repeat
                                (index + 1)
                                questions.Length
                                line.Seconds
                                line.Question.Story
                                line.Question.Image)
                    repeats
                    questions

            match stopped with
            | Some why when judged.IsEmpty ->
                eprintfn "images judge stopped: %s" why
                return 2
            | _ ->
                stopped
                |> Option.iter (eprintfn "images judge STOPPED part-way (the answers so far are in %s): %s" output)

                let unansweredCount = judged |> List.filter (Vision.answerOf >> Vision.unanswered) |> List.length

                let modelInfo =
                    model
                    |> Option.map (fun (state, context) ->
                        {| Name = Llm.defaults.Model
                           State = state
                           Context = context |}
                        :> obj)
                    |> Option.defaultValue (Llm.defaults.Model :> obj)

                let summary = report repoRoot source judgedName judged drawn modelInfo

                File.WriteAllText(
                    reportFile source.Folder judgedName,
                    JsonSerializer.Serialize(summary, Runner.reportOptions)
                )

                printfn "%s" (String.Join("\n", summary.Readable))

                printfn
                    "unanswered %d of %d; seconds per question p50 %.2f"
                    unansweredCount
                    judged.Length
                    summary.SecondsPerQuestion.P50

                printfn
                    "questions left unanswered because a repeat was unanswered: %d (#246)"
                    (Vision.incompleteQuestions judged)

                match writeSheets source judgedName with
                | Ok index -> printfn "contact sheets: %s" index
                | Error error -> printfn "sheets: %s" error

                printfn "written: %s" (reportFile source.Folder judgedName)

                printfn "%s" (usableLine summary.Majority.Usable)
                return judgeExit summary.Majority.Usable stopped
    }

// ---------- Compare ----------

/// `images compare <base>[,<base>...] <new>`: passes gained and lost question by question, and the call per class.
let compare (repoRoot: string) (baseRuns: string) (newRun: string) (judgedName: string option) =
    let load (run: string) =
        readJudged (RunsRoot.resolve repoRoot run) judgedName |> Result.map (fun judged -> run, judged)

    let loaded =
        result {
            let! bases =
                baseRuns.Split(',', StringSplitOptions.RemoveEmptyEntries)
                |> List.ofArray
                |> List.traverseResultM load

            let! candidate = load newRun

            do!
                (bases @ [ candidate ])
                |> List.forall (snd >> List.isEmpty >> not)
                |> Result.requireTrue "a run has no judged answers"

            return bases, candidate
        }

    match loaded with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok(bases, (newName, newJudged)) ->
        // The judge's engine: the pictures themselves come from ComfyUI.
        (bases |> List.map fst) @ [ newName ]
        |> List.map (RunsRoot.resolve repoRoot)
        |> SameEngine.warn [ Path.GetFileName(reportFile "" judgedName) |> string ]

        let verdictsOf (judged: Vision.Judged list) = Vision.verdicts (Vision.majorities judged)
        let after = verdictsOf newJudged
        let against = bases |> List.map (fun (name, judged) -> name, Vision.pairs (verdictsOf judged) after)

        // Every pair of baseline draws (none with one baseline): the drawing noise is the largest net between them.
        let between =
            bases
            |> List.indexed
            |> List.collect (fun (index, (_, first)) ->
                bases
                |> List.skip (index + 1)
                |> List.map (fun (_, second) -> Vision.pairs (verdictsOf first) (verdictsOf second)))

        // The judge's flips are measured only on a run judged more than once; a run judged once shows none (#236).
        let repeated =
            (bases @ [ newName, newJudged ])
            |> List.map snd
            |> List.filter (fun judged -> (judged |> List.map _.Repeat |> List.distinct).Length > 1)
            |> List.map Vision.flipsByClass

        for cls in Vision.classes do
            let nets = against |> List.map (fun (_, pairs) -> pairs[cls].Gained - pairs[cls].Lost)

            let baselineNet =
                if between.IsEmpty then
                    None
                else
                    Some(between |> List.map (fun pairs -> abs (pairs[cls].Gained - pairs[cls].Lost)) |> List.max)

            let judgeFlips =
                if repeated.IsEmpty then
                    None
                else
                    Some(repeated |> List.map (fun flipped -> flipped.TryFind cls |> Option.defaultValue 0) |> List.max)

            let lines =
                against
                |> List.map (fun (name, pairs) ->
                    $"vs {name}: +{pairs[cls].Gained} -{pairs[cls].Lost} of {pairs[cls].Paired}")
                |> String.concat "; "

            let verdict =
                match Vision.call nets baselineNet judgeFlips with
                | Vision.Unmeasured -> "n/a"
                | other -> $"%A{other}"

            printfn
                "%A: %s; between baselines %s; judge flips %s -> %s"
                cls
                lines
                (baselineNet |> Option.map string |> Option.defaultValue "n/a (one baseline)")
                (judgeFlips |> Option.map string |> Option.defaultValue "n/a (no run judged twice)")
                verdict

        if between.IsEmpty then
            printfn
                "(one baseline: the drawing noise is unknown, so no call; docs/evals.md asks for two baseline draws)"

        if repeated.IsEmpty then
            printfn
                "(no run judged more than once: the judge's flips are unknown, so no call; judge a baseline with --repeats 3)"

        0

// ---------- Calibrate ----------

/// `images calibrate <run>`: 60 Shown questions for Ryan (evals/images/calibration.json, never overwritten) and a
/// page in the run folder showing each picture with its question (the judge's answer is not shown).
let calibrate (repoRoot: string) (run: string) (judgedName: string option) =
    let path = calibrationFile repoRoot

    let made =
        result {
            do!
                not (File.Exists path)
                |> Result.requireTrue $"{path} exists (it is frozen; remove it in a commit of its own to start again)"

            let! source = source (RunsRoot.resolve repoRoot run)
            let! judged = readJudged source.Folder judgedName
            do! (not judged.IsEmpty) |> Result.requireTrue "the run has not been judged"
            let items = Vision.calibrationSample source.RunId (Vision.majorities judged)
            File.WriteAllText(path, JsonSerializer.Serialize(items, Runner.reportOptions))

            let rows =
                items
                |> List.mapi (fun index item ->
                    let image = Path.Combine(Store.folder source.Root item.Story, item.Image).Replace('\\', '/')
                    let width = if item.Image.StartsWith "portraits/" then 240 else 512
                    $"<div style='margin:12px 0'><b>{index + 1}.</b> Is this shown on <b>{Net.WebUtility.HtmlEncode item.Name}</b>: {Net.WebUtility.HtmlEncode item.Attribute}?<br><img src='file:///{image}' width={width}></div>")
                |> String.concat ""

            let page = Path.Combine(source.Folder, "calibration.html")

            File.WriteAllText(
                page,
                $"<!doctype html><meta charset=utf-8><title>Calibration</title><body style='font:15px sans-serif;margin:16px'><p>Answer each in evals/images/calibration.json (Answer: yes, no or unsure), in the same order.</p>{rows}"
            )

            return items.Length, page
        }

    match made with
    | Ok(count, page) ->
        printfn "%d questions written to %s; to answer by eye: %s" count path page
        0
    | Error error ->
        eprintfn "%s" error
        2

/// `images calibrate <run> --sweep | --threshold <p>`: the judge's saved odds scored at other YES thresholds
/// against Ryan's frozen answers (docs/evals.md "A YES threshold in place of 0.5"). Read-only; no model.
let calibrationReport (repoRoot: string) (run: string) (judgedName: string option) (threshold: float option) =
    let report =
        result {
            let! source = source (RunsRoot.resolve repoRoot run)
            let! judged = readJudged source.Folder judgedName
            do! (not judged.IsEmpty) |> Result.requireTrue "the run has not been judged"
            let! all = readCalibration repoRoot

            do!
                (not all.IsEmpty)
                |> Result.requireTrue
                    $"no answers in {calibrationFile repoRoot} or {portraitLabelsFile repoRoot}; run `images calibrate <run>` or `images label <run>` first"

            let items = all |> List.filter (fun item -> item.Run = source.RunId)

            do!
                (not items.IsEmpty)
                |> Result.requireTrue $"the calibration answers are for another draw than {source.RunId}"

            return items, Vision.majorities judged
        }

    match report with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok(items, answers) ->
        let percent (ratio: Stats.Ratio) =
            if ratio.Of = 0 then "n/a" else sprintf "%.0f%% (%d/%d)" (100.0 * ratio.Rate) ratio.Hits ratio.Of

        let line (row: Vision.ThresholdRow) =
            printfn
                "t %.2f  agreement %-16s false no %-16s false yes %-12s control false yes %s"
                row.Threshold
                (percent row.Agreement)
                (percent row.FalseNo)
                (percent row.FalseYes)
                (percent row.ControlFalseYes)

        let worst (heading: string) (at: float) =
            printfn "\n%s (worst first, threshold %.2f):" heading at

            Vision.byAttribute at items answers
            |> List.truncate 12
            |> List.iter (fun row ->
                printfn
                    "  %-14s %-34s agreement %-14s false no %s"
                    row.Name
                    row.Attribute
                    (percent row.Agreement)
                    (percent row.FalseNo))

        let moved = Vision.movedItems items answers

        printfn
            "%d of %d calibration questions moved from a page to the portrait (portrait-only attributes); %d stay."
            moved.Length
            items.Length
            (items.Length - moved.Length)

        for item, portrait in moved do
            let said =
                match portrait |> Option.bind _.P with
                | Some p -> sprintf "judge on the portrait P(yes) %.3f" p
                | None -> "judge on the portrait: not asked or unanswered"

            printfn
                "  moved: %-14s %-34s Ryan on the page: %-7s %s"
                item.Name
                item.Attribute
                (if item.Answer = "" then "-" else item.Answer)
                said

        let controls = Vision.labellerFalseYes items

        if controls.Of > 0 then
            printfn
                "Ryan on the %d control questions answered yes or no (right answer NO; not scored against the judge): yes on %s."
                controls.Of
                (percent controls)

        printfn "Scored below: the questions still asked on the same picture (Ryan's yes and no answers only)."
        let always = Vision.alwaysYes items answers
        printfn "Always saying yes would score %s on Ryan's yes and no answers." (percent always)

        match threshold with
        | Some t ->
            line (Vision.thresholdRow t items answers)
            worst "Per attribute" t
        | None ->
            let rows = Vision.thresholdGrid |> List.map (fun t -> Vision.thresholdRow t items answers)
            rows |> List.iter line
            let pick = Vision.pickThreshold rows
            let noCount = Vision.noAnswers items answers

            match pick, Vision.verdict noCount always pick with
            | None, _
            | _, Vision.NoPick -> printfn "\nNo pick: no threshold keeps the control false yes at 5%% or less."
            | Some row, Vision.DoesNotWork why ->
                printfn "\nPick %.2f. The threshold alone does not work: %s." row.Threshold why
            | Some row, Vision.ReportOnly unmet ->
                printfn "\nPick %.2f, reported not adopted: %s." row.Threshold (String.concat "; " unmet)
            | Some row, Vision.Adopt -> printfn "\nPick %.2f meets the adoption conditions." row.Threshold

            worst "Per attribute at 0.50" 0.5
            pick |> Option.iter (fun row -> worst "Per attribute at the pick" row.Threshold)

        0
