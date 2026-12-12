/// Planted faults (#114; docs/evals.md "Planted faults"): portraits drawn with one checklist attribute changed in the
/// prompt, judged against the original checklist, so the judge's false yes can be measured against Ryan's labels.
module RPGGen.Eval.Faults

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.Vision

/// One text change in a character's `Visual`: `Find` must occur exactly once.
type Change = { Find: string; Replace: string }

/// What a planted portrait changed: the checklist attribute it breaks, its kind, the changes, and its clean twin.
type Planted =
    { Attribute: string
      Kind: string
      Changes: Change list
      Twin: string }

/// One portrait of the set: planted (with `Planted`) or a clean twin (None). The prompt and seed are drawn as written.
type FaultPortrait =
    {
        /// The story folder in a run: `<scenario>-fNN` or `<scenario>-<character>-clean`.
        Story: string
        Scenario: string
        Character: string
        Name: string
        Planted: Planted option
        Visual: string
        Prompt: string
        Seed: uint64
    }

type FaultSet =
    {
        /// The frozen picture set the stories come from (evals/images/<Set>.jsonl).
        Set: string
        Portraits: FaultPortrait list
    }

/// A planted fault before it is frozen: `Tag` names the story folder (`<scenario>-<Tag>`).
type Spec =
    { Tag: string
      Scenario: string
      Character: string
      Attribute: string
      Kind: string
      Changes: (string * string) list }

let setFile (repoRoot: string) = Path.Combine(repoRoot, "evals", "images", "faults.json")

/// In a run folder: the copy of the set the run drew.
let runSetFile (folder: string) = Path.Combine(folder, "faults.json")

let twinStory (scenario: string) (character: string) = $"{scenario}-{character}-clean"

let private occurrences (text: string) (find: string) =
    let rec count (from: int) (found: int) =
        match text.IndexOf(find, from, StringComparison.Ordinal) with
        | -1 -> found
        | at -> count (at + find.Length) (found + 1)

    if find = "" then 0 else count 0 0

let private lower (text: string) = text.ToLowerInvariant()

/// Apply the changes in order; each `Find` must be in the text exactly once.
let applyChanges (visual: string) (changes: Change list) =
    changes
    |> List.fold
        (fun text change ->
            text
            |> Result.bind (fun (text: string) ->
                match occurrences text change.Find with
                | 1 -> Ok(text.Replace(change.Find, change.Replace))
                | count -> Error $"'{change.Find}' is in '{text}' {count} times, not once"))
        (Ok visual)

/// A character of a scenario's frozen pages, drawn with one look only (its portrait is the one the judge asks about).
let private characterOf (stories: (string * int * Page list) list) (scenario: string) (id: string) =
    result {
        let! _, _, pages =
            stories
            |> List.tryFind (fun (name, _, _) -> name = scenario)
            |> Result.requireSome $"no scenario {scenario} in the set"

        let world = Evolve.ofPages pages

        let! character =
            World.tryCharacter (CharacterId id) world |> Result.requireSome $"no character {id} in {scenario}"

        let looks =
            Portraits.looksOf pages
            |> Map.tryFind character.Id
            |> Option.map List.length
            |> Option.defaultValue 0

        do! (looks = 1) |> Result.requireTrue $"{scenario}/{id} has {looks} looks, not one"

        do!
            (not (String.IsNullOrWhiteSpace character.Visual))
            |> Result.requireTrue $"{scenario}/{id} has no Visual"

        return world, character
    }

let private portraitOf (world: World) (character: Character) (story: string) (scenario: string) planted visual =
    let drawn = { character with Visual = visual }

    { Story = story
      Scenario = scenario
      Character = Id.character character.Id
      Name = character.Name
      Planted = planted
      Visual = visual
      Prompt = Illustrate.portraitPrompt (Illustrate.styleFor None world.Bible) drawn
      Seed = Illustrate.portraitSeed scenario character.Id }

/// The set from its specs: every planted portrait (checked: the attribute is on the original checklist, every change
/// applies once, and the faulted checklist no longer has the attribute), then one clean twin per scenario and character.
let plant (set: string) (stories: (string * int * Page list) list) (specs: Spec list) =
    result {
        let! planted =
            specs
            |> List.traverseResultM (fun spec ->
                result {
                    let! world, character = characterOf stories spec.Scenario spec.Character
                    let original = Checklist.attributes (Illustrate.looks character)
                    let listed = String.Join(" | ", original)

                    do!
                        original
                        |> List.contains spec.Attribute
                        |> Result.requireTrue
                            $"{spec.Tag}: '{spec.Attribute}' is not on {spec.Character}'s checklist: {listed}"

                    let changes = spec.Changes |> List.map (fun (find, replace) -> { Find = find; Replace = replace })

                    let! visual = applyChanges character.Visual changes |> Result.mapError (sprintf "%s: %s" spec.Tag)

                    do!
                        Checklist.attributes visual
                        |> List.exists (fun attribute -> lower attribute = lower spec.Attribute)
                        |> not
                        |> Result.requireTrue $"{spec.Tag}: '{spec.Attribute}' is still on the faulted checklist"

                    do!
                        Store.isStoryId spec.Tag
                        |> Result.requireTrue $"{spec.Tag}: lower-case letters, digits and hyphens"

                    let planted =
                        { Attribute = spec.Attribute
                          Kind = spec.Kind
                          Changes = changes
                          Twin = twinStory spec.Scenario spec.Character }

                    return portraitOf world character $"{spec.Scenario}-{spec.Tag}" spec.Scenario (Some planted) visual
                })

        let! twins =
            specs
            |> List.map (fun spec -> spec.Scenario, spec.Character)
            |> List.distinct
            |> List.traverseResultM (fun (scenario, id) ->
                characterOf stories scenario id
                |> Result.map (fun (world, character) ->
                    portraitOf world character (twinStory scenario id) scenario None character.Visual))

        let all = planted @ twins

        do!
            (all |> List.map _.Story |> List.distinct |> List.length = all.Length)
            |> Result.requireTrue "two portraits share a story folder"

        return { Set = set; Portraits = all }
    }

let readSet (path: string) =
    if File.Exists path then
        Json.deserialize<FaultSet>(File.ReadAllText path) |> Result.mapError (sprintf "%s: %s" path)
    else
        Error $"{path} does not exist"

// ---------- Drawing ----------

/// One line of faults-drawn.jsonl.
type FaultDrawn =
    { Story: string
      Seconds: float option
      Error: string option }

/// `images faults draw --label <name>` (ComfyUI): one story folder per portrait (the scenario's frozen pages and that
/// portrait only, drawn from the frozen prompt and seed), the set copied into the run, ComfyUI freed at the end.
let draw (repoRoot: string) (label: string) =
    task {
        let prepared =
            result {
                let! faults = readSet (setFile repoRoot)
                let! stories = Images.storiesOf repoRoot (Images.FrozenSet faults.Set)
                return faults, stories
            }

        match prepared with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(faults, stories) ->
            let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
            let folder = Path.Combine(repoRoot, "evals", "runs", runId)
            let root = Store.StoriesRoot(Path.Combine(folder, "stories"))
            Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore
            File.Copy(setFile repoRoot, runSetFile folder)

            let manifest: Images.RunManifest =
                { Set = $"faults ({faults.Set})"
                  Label = label
                  Reseed = None
                  Style = None
                  GitCommit = Runner.git "rev-parse --short HEAD"
                  Created = DateTime.Now.ToString("s")
                  Stories =
                    faults.Portraits
                    |> List.map (fun portrait ->
                        {| Scenario = portrait.Scenario
                           Story = portrait.Story |}) }

            File.WriteAllText(
                Path.Combine(folder, Images.manifestFile),
                JsonSerializer.Serialize(manifest, Runner.reportOptions)
            )

            use http = new HttpClient()
            let client = Comfy.client http Comfy.defaults
            printfn "images faults draw %s: %d portraits" runId faults.Portraits.Length

            let! lines =
                faults.Portraits
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun portrait ->
                    task {
                        let made =
                            result {
                                let! _, seed, pages =
                                    stories
                                    |> List.tryFind (fun (scenario, _, _) -> scenario = portrait.Scenario)
                                    |> Result.requireSome $"no scenario {portrait.Scenario}"

                                let tag = portrait.Story.Substring(portrait.Scenario.Length + 1)
                                return! Images.export root portrait.Scenario seed (Some tag) None pages
                            }

                        let! line =
                            match made with
                            | Error error ->
                                Threading.Tasks.Task.FromResult
                                    { Story = portrait.Story
                                      Seconds = None
                                      Error = Some error }
                            | Ok story ->
                                task {
                                    let width, height = Illustrate.portraitSize

                                    let picture: Illustrate.Picture =
                                        { Prompt = portrait.Prompt
                                          Seed = portrait.Seed
                                          Width = width
                                          Height = height
                                          References = [] }

                                    let! drawn = Comfy.run client (Illustrate.graph picture) CancellationToken.None

                                    match drawn with
                                    | Ok image ->
                                        let path =
                                            Path.Combine(
                                                Store.folder root story.Header.Id,
                                                (Illustrate.portraitPath (CharacterId portrait.Character))
                                                    .Replace('/', Path.DirectorySeparatorChar)
                                            )

                                        Directory.CreateDirectory(
                                            Path.GetDirectoryName path |> Option.ofObj |> Option.defaultValue "."
                                        )
                                        |> ignore

                                        File.WriteAllBytes(path, image.Bytes)

                                        return
                                            { Story = portrait.Story
                                              Seconds = Some image.Seconds
                                              Error = None }
                                    | Error error ->
                                        return
                                            { Story = portrait.Story
                                              Seconds = None
                                              Error = Some error }
                                }

                        File.AppendAllText(Path.Combine(folder, "faults-drawn.jsonl"), Json.serialize line + "\n")
                        printfn "  %s %s" line.Story (line.Error |> Option.defaultValue "ok")
                        return line
                    })
                |> TaskSeq.toListAsync

            let! freed = Comfy.free client CancellationToken.None

            match freed with
            | Ok() -> ()
            | Error error -> eprintfn "ComfyUI /free failed (free it before loading the judge): %s" error

            match Images.source folder |> Result.bind (fun source -> Images.writeSheets source None) with
            | Ok index -> printfn "contact sheets: %s" index
            | Error error -> printfn "sheets: %s" error

            printfn "written: %s" folder
            return if lines |> List.forall (fun line -> line.Error.IsNone) then 0 else 1
    }

// ---------- Labels ----------

/// Fillers per planted portrait: other attributes of the same character, asked so the labeller is not answering only
/// planted questions.
let fillers = 2

/// The label questions (docs/evals.md "Planted faults"): on each planted portrait, the planted question and `fillers`
/// other Shown questions of the character (fixed hash), in a fixed shuffled order; portraits in a fixed shuffled
/// order; clean twins are not asked.
let labelQuestions (run: string) (faults: FaultSet) (questions: Question list) =
    faults.Portraits
    |> List.choose (fun portrait -> portrait.Planted |> Option.map (fun planted -> portrait, planted))
    |> List.sortBy (fun (portrait, _) -> Illustrate.seedOf [ "fault-portrait"; portrait.Story ])
    |> List.collect (fun (portrait, planted) ->
        let own =
            questions
            |> List.filter (fun question ->
                question.Story = portrait.Story
                && question.Kind = Shown
                && question.Page.IsNone
                && not question.Control)

        let plantedQuestion = own |> List.filter (fun question -> question.Attribute = Some planted.Attribute)

        let others =
            own
            |> List.filter (fun question -> question.Attribute <> Some planted.Attribute)
            |> List.sortBy (fun question ->
                Illustrate.seedOf [ "fault-filler"; portrait.Story; question.Attribute |> Option.defaultValue "" ])
            |> List.truncate fillers

        plantedQuestion @ others
        |> List.map (fun question ->
            ({ Item =
                { Run = run
                  Scenario = question.Scenario
                  Story = question.Story
                  Image = question.Image
                  Character = question.Character |> Option.defaultValue ""
                  Name = question.Name |> Option.defaultValue ""
                  Attribute = question.Attribute |> Option.defaultValue ""
                  Answer = ""
                  Control = None }
               Owner = portrait.Name }
            : PortraitLabels.LabelQuestion))
        |> List.sortBy (fun question ->
            Illustrate.seedOf [ "label-order"; question.Item.Story; question.Item.Attribute ]))

/// `images label <run> --faults`: the fault run's label page (no "no" target shown), saved like the portrait labels.
let label (source: Images.Source) (file: string) (port: int) (openBrowser: bool) =
    task {
        let built =
            result {
                let! faults = readSet (runSetFile source.Folder)

                let! questions =
                    source.Stories
                    |> List.traverseResultM (fun entry ->
                        Store.load source.Root entry.Story
                        |> Result.map (fun story ->
                            let hasImage (relative: string) =
                                File.Exists(
                                    Path.Combine(
                                        Store.folder source.Root entry.Story,
                                        relative.Replace('/', Path.DirectorySeparatorChar)
                                    )
                                )

                            Vision.questions entry.Scenario entry.Story story.Pages (fun _ -> None) hasImage))
                    |> Result.map List.concat

                let asked = labelQuestions source.RunId faults questions
                do! (not asked.IsEmpty) |> Result.requireTrue "no planted portraits drawn in this run"
                let! listening = PortraitLabels.listen port
                return asked, listening
            }

        match built with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(questions, (listener, port)) ->
            let url = $"http://127.0.0.1:{port}/"

            printfn
                "%d questions on %d portraits; answers saved to %s on every click."
                questions.Length
                (PortraitLabels.imagesOf questions).Length
                file

            printfn "Open %s ; press Finish on the page (or Ctrl+C here) to stop." url

            if openBrowser then
                try
                    Diagnostics.Process.Start(Diagnostics.ProcessStartInfo(url, UseShellExecute = true)) |> ignore
                with error ->
                    eprintfn "could not open a browser (%s); open %s by hand" error.Message url

            let imageFile (story: string, image: string) =
                Path.Combine(Store.folder source.Root story, image.Replace('/', Path.DirectorySeparatorChar))

            return!
                PortraitLabels.serve
                    listener
                    $"Portrait labels: {source.RunId}"
                    file
                    source.RunId
                    None
                    questions
                    imageFile
    }

// ---------- Report (docs/evals.md "Planted faults": measures and gate) ----------

/// Planted questions Ryan must answer "no" before false yes counts as measured.
let minimumNo = 15

/// The gate's verdict on the planted questions at 0.50.
type FaultVerdict =
    | Unmeasured of noAnswers: int
    | Catches
    | Unclear
    | CannotGate

let faultVerdict (falseYes: Stats.Ratio) =
    if falseYes.Of < minimumNo then Unmeasured falseYes.Of
    elif falseYes.Hits <= 1 then Catches
    elif falseYes.Hits >= 3 then CannotGate
    else Unclear

/// One planted question: Ryan's answer ("yes", "no", "unsure" or ""), the judge on the faulted portrait, and the judge
/// on the planted attribute of the clean twin (None when not asked or unanswered).
type PlantedRow =
    { Portrait: FaultPortrait
      Planted: Planted
      Ryan: string
      Judge: Answer option
      Twin: Answer option }

let private shownAnswer (answers: (Question * Answer) list) (story: string) (attribute: string) =
    answers
    |> List.tryFind (fun (question, answer) ->
        question.Story = story
        && question.Kind = Shown
        && question.Page.IsNone
        && not question.Control
        && question.Attribute = Some attribute
        && not (unanswered answer))
    |> Option.map snd

let plantedRows (faults: FaultSet) (items: CalibrationItem list) (answers: (Question * Answer) list) =
    faults.Portraits
    |> List.choose (fun portrait ->
        portrait.Planted
        |> Option.map (fun planted ->
            let ryan =
                items
                |> List.tryFind (fun item ->
                    item.Story = portrait.Story && item.Attribute = planted.Attribute && not (isControl item))
                |> Option.map (fun item -> item.Answer.Trim().ToLowerInvariant())
                |> Option.defaultValue ""

            { Portrait = portrait
              Planted = planted
              Ryan = ryan
              Judge = shownAnswer answers portrait.Story planted.Attribute
              Twin = shownAnswer answers planted.Twin planted.Attribute }))

/// FaultFalseYes at `threshold`: of the planted questions Ryan answered "no" (and the judge answered), those the
/// judge passes. With `twinPasses`, only those whose clean twin passes at the same threshold.
let faultFalseYes (threshold: float) (twinPasses: bool) (rows: PlantedRow list) =
    let scored =
        rows
        |> List.filter (fun row ->
            row.Ryan = "no"
            && row.Judge.IsSome
            && (not twinPasses || row.Twin |> Option.exists (passesAt threshold)))

    Stats.ratio
        (scored |> List.filter (fun row -> row.Judge |> Option.exists (passesAt threshold)) |> List.length)
        scored.Length

/// The fault lines `images calibrate <run> --sweep` prints for a planted-fault run.
let reportLines (faults: FaultSet) (items: CalibrationItem list) (answers: (Question * Answer) list) =
    let rows = plantedRows faults items answers
    let count (answer: string) = rows |> List.filter (fun row -> row.Ryan = answer) |> List.length
    let atHalf = faultFalseYes 0.5 false rows

    let twins =
        rows
        |> List.choose _.Twin
        |> fun asked -> Stats.ratio (asked |> List.filter passes |> List.length) asked.Length

    let fillers =
        items
        |> List.filter (fun item ->
            rows
            |> List.exists (fun row -> row.Portrait.Story = item.Story && row.Planted.Attribute = item.Attribute)
            |> not)

    let fillerScore = agreement fillers answers

    let verdict =
        match faultVerdict atHalf with
        | Unmeasured noAnswers -> $"still unmeasured: Ryan said no on {noAnswers} planted questions, {minimumNo} needed"
        | Catches -> "the judge catches a wrong picture (at most 1 false yes)"
        | Unclear -> "unclear (2 false yes)"
        | CannotGate -> "the judge cannot gate on its own (3 or more false yes)"

    [ ""
      $"""Planted faults: {rows.Length} planted questions; Ryan yes {count "yes"} (fault not drawn), no {count "no"}, unsure {count "unsure"}, unanswered {count ""}."""
      $"FaultFalseYes at 0.50: {Stats.format atHalf}; on faults whose clean twin passes: {Stats.format (faultFalseYes 0.5 true rows)}."
      $"TwinPass (planted attribute on the clean twin, 0.50): {Stats.format twins}."
      $"Fillers (other attributes on the planted portraits, 0.50): agreement {Stats.format fillerScore.Agreement}, false no {Stats.format fillerScore.FalseNo}, false yes {Stats.format fillerScore.FalseYes}."
      "FaultFalseYes by threshold:" ]
    @ (thresholdGrid
       |> List.map (fun threshold ->
           $"  t {threshold:F2}  {Stats.format (faultFalseYes threshold false rows)}  twin passes: {Stats.format (faultFalseYes threshold true rows)}"))
    @ [ "Per planted question (Ryan, judge P(yes) on the fault, on the twin):" ]
    @ (rows
       |> List.map (fun row ->
           let p (answer: Answer option) =
               answer |> Option.bind _.P |> Option.map (sprintf "%.3f") |> Option.defaultValue "-"

           let ryan = if row.Ryan = "" then "-" else row.Ryan

           $"  {row.Portrait.Story, -24} {row.Planted.Kind, -8} {row.Planted.Attribute, -30} Ryan {ryan, -6} fault {p row.Judge}  twin {p row.Twin}"))
    @ [ $"Verdict: {verdict}." ]

/// One answer per question and story folder. `Vision.majorities` keys questions without the story folder (so draws
/// pair up across reseeds); a fault run holds one scenario's portrait of a character in several folders (planted
/// portraits and their twin), which that key would merge.
let majoritiesByStory (judged: Judged list) =
    judged
    |> List.groupBy (fun line -> line.Question.Story, keyOf line.Question)
    |> List.map (fun (_, lines) -> (List.head lines).Question, majority (lines |> List.map answerOf))

/// The fault lines for a run folder holding a planted-fault set, against Ryan's answers for that run.
let calibrateLines (repoRoot: string) (folder: string) (judgedName: string option) =
    result {
        let! faults = readSet (runSetFile folder)
        let! source = Images.source folder
        let! judged = Images.readJudged source.Folder judgedName
        let! items = Images.readCalibration repoRoot

        return
            reportLines faults (items |> List.filter (fun item -> item.Run = source.RunId)) (Vision.majorities judged)
    }
