/// `judge-story <run>` (docs/evals.md "Story-quality judge", #33): Qwen scores every turn page of a saved story run on
/// coherence, responsiveness, agency and prose, 1 to 5, plus an input-swap control. Writes story-judged.jsonl and
/// story-judge.json in the run folder and adds the scores to its scorecard.json. The metrics come from the judged
/// lines alone (no model).
module RPGGen.Eval.StoryJudge

open System
open System.IO
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// The judge: a different model family from the writer (docs/PLAN.md "Story quality").
let judgeModel = "qwen/qwen3.8-27b"

/// The context the judge must be loaded with (the longest prompt is printed by every run, to check it).
let judgeContext = 8192

/// Output cap: a quote of at most 25 words, one sentence of reason and a digit fit easily; a thinking judge does not.
let maxTokens = 400

/// A judge run stops after this many unanswered calls in a row.
let maxSilent = 20

let settings = { Llm.defaults with Model = judgeModel }

/// A short hash of the judge's whole wording (rule and scales), recorded with every judging.
let rubricHash =
    let text =
        String.Join("\n", EvalPrompts.storyJudge :: (EvalPrompts.qualities |> List.collect EvalPrompts.qualityScale))

    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text)).Substring(0, 12).ToLowerInvariant()

// ---------- Questions ----------

/// One question: a page of a story on one quality. A control asks responsiveness with another page's input, or
/// coherence with another seed's narration of the same page number.
type Item =
    {
        Scenario: string
        Seed: int
        Page: int
        Quality: EvalPrompts.Quality
        Control: bool
        /// The responsiveness control's input comes from this page.
        InputFrom: int option
        /// The coherence control's narration comes from this seed's page of the same number. Missing = None.
        NarrationSeed: int option
    }

/// A story of a run, its pages in order.
type Story =
    { Scenario: string
      Seed: int
      Pages: Page list }

/// The run's stories from pages.jsonl, in the order they were played.
let readStories (folder: string) : Result<Story list, string> =
    let path = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists path) then
        Error $"{path} not found: judge-story reads a story run (RPGGen.Eval run)"
    else
        Jsonl.read<Scorecard.SavedPage> path
        |> Result.map (fun saved ->
            saved
            |> List.groupBy (fun line -> line.Scenario, line.Seed)
            |> List.map (fun ((scenario, seed), lines) ->
                { Scenario = scenario
                  Seed = seed
                  Pages = lines |> List.map _.Page |> List.sortBy _.Number }))

let private isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

/// Every question about a story, page by page: the four qualities, then the page's controls (docs/evals.md
/// "Controls"). Responsiveness: the input of the turn page half a story ahead (wrapping; none with one turn page or
/// the same input). Coherence: the narration of the same page number in the next seed of the scenario among `run`
/// (wrapping; none if no other seed has it as a turn page).
let items (run: Story list) (story: Story) =
    let turns = story.Pages |> List.filter isTurn

    let otherSeed =
        run
        |> List.filter (fun other -> other.Scenario = story.Scenario && other.Seed <> story.Seed)
        |> List.sortBy _.Seed
        |> fun others ->
            (others |> List.filter (fun other -> other.Seed > story.Seed))
            @ (others |> List.filter (fun other -> other.Seed < story.Seed))
        |> List.tryHead

    turns
    |> List.indexed
    |> List.collect (fun (index, page) ->
        let ask quality control =
            { Scenario = story.Scenario
              Seed = story.Seed
              Page = page.Number
              Quality = quality
              Control = control
              InputFrom = None
              NarrationSeed = None }

        let responsiveness =
            if turns.Length < 2 then
                []
            else
                let source = turns[(index + turns.Length / 2) % turns.Length]

                if source.Input.Trim().ToLowerInvariant() = page.Input.Trim().ToLowerInvariant() then
                    []
                else
                    [ { ask EvalPrompts.Responsiveness true with
                          InputFrom = Some source.Number } ]

        let coherence =
            otherSeed
            |> Option.filter (fun other ->
                other.Pages |> List.exists (fun twin -> twin.Number = page.Number && isTurn twin))
            |> Option.map (fun other ->
                { ask EvalPrompts.Coherence true with
                    NarrationSeed = Some other.Seed })
            |> Option.toList

        (EvalPrompts.qualities |> List.map (fun quality -> ask quality false)) @ responsiveness @ coherence)

let private judgePage (page: Page) : EvalPrompts.JudgePage =
    { Number = page.Number
      Input = page.Input
      Summary = page.Summary
      Narration = page.Narration }

/// THE PAGE as the judge is shown it: a control's input or narration swapped in.
let shownPage (run: Story list) (story: Story) (item: Item) =
    let page = story.Pages |> List.find (fun page -> page.Number = item.Page)

    let input =
        item.InputFrom
        |> Option.bind (fun number -> story.Pages |> List.tryFind (fun other -> other.Number = number))
        |> Option.map _.Input
        |> Option.defaultValue page.Input

    let narration =
        item.NarrationSeed
        |> Option.bind (fun seed ->
            run |> List.tryFind (fun other -> other.Scenario = story.Scenario && other.Seed = seed))
        |> Option.bind (fun other -> other.Pages |> List.tryFind (fun twin -> twin.Number = item.Page))
        |> Option.map _.Narration
        |> Option.defaultValue page.Narration

    { judgePage page with
        Input = input
        Narration = narration }

/// The judge's user message for an item (EvalPrompts.storyJudgeUser). `run` is every story of the run (for the
/// coherence control's narration).
let prompt (run: Story list) (story: Story) (item: Item) =
    let opening =
        story.Pages
        |> List.tryFind (fun page -> page.Number = 0)
        |> Option.map _.Narration
        |> Option.defaultValue ""

    let earlier =
        story.Pages
        |> List.filter (fun page -> page.Number > 0 && page.Number < item.Page)
        |> List.map judgePage

    let page = story.Pages |> List.find (fun page -> page.Number = item.Page)
    let dice = Slice.rolls (Illustrate.worldAt story.Pages page.Number) page.Rolls
    EvalPrompts.storyJudgeUser opening earlier (shownPage run story item) dice item.Quality

// ---------- Answers ----------

/// One line of story-judged.jsonl.
type Judged =
    {
        Repeat: int
        Item: Item
        /// The written score, 1 to 5; None when unanswered.
        Score: int option
        /// The odds-weighted mean of the digits at the score's token, when they hold at least half the mass there.
        Expected: float option
        Quote: string option
        /// The quote is on the page the judge was shown (docs/evals.md `QuoteOnPage`); None when unanswered.
        QuoteOnPage: bool option
        Reason: string option
        /// Why the call is unanswered (LM Studio's reply, or what did not parse).
        Error: string option
        Seconds: float
        CompletionTokens: int option
        PromptChars: int
    }

let private digits = Schema.verdictScores |> List.map string

/// The odds-weighted score at the score's token: the last token of the reply that is one digit, which must be the
/// written score. None when there are no logprobs, the digits there hold less than half the mass, or the token is
/// not the score.
let expectedOf (written: int) (tokens: (string * Map<string, float>) list) =
    tokens
    |> List.filter (fun (token, _) -> token.Trim() |> fun text -> text.Length = 1 && Char.IsDigit text[0])
    |> List.tryLast
    |> Option.filter (fun (token, _) -> token.Trim() = string written)
    |> Option.bind (fun (_, tops) ->
        let odds = digits |> List.map (fun digit -> int digit, tops.TryFind digit |> Option.defaultValue 0.0)
        let mass = odds |> List.sumBy snd

        if mass >= 0.5 then
            Some(Math.Round((odds |> List.sumBy (fun (score, p) -> float score * p)) / mass, 3))
        else
            None)

/// Lower case, letters and digits, single spaces.
let private plain (text: string) =
    Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim()

/// The quote is on the page: every part of it (cut at an ellipsis) is in the narration, compared as plain text. An
/// empty quote is not.
let quoteOnPage (narration: string) (quote: string) =
    let page = $" {plain narration} "

    let parts =
        quote.Split([| "..."; "\u2026" |], StringSplitOptions.None)
        |> Array.map plain
        |> Array.filter ((<>) "")

    parts.Length > 0 && parts |> Array.forall (fun part -> page.Contains $" {part} ")

/// A reply (or why there is none) as a judged line. `narration` is the narration the judge was shown.
let judged
    (repeat: int)
    (item: Item)
    (narration: string)
    (promptChars: int)
    (reply: Result<Llm.JsonReply, string>)
    (seconds: float)
    =
    let line =
        { Repeat = repeat
          Item = item
          Score = None
          Expected = None
          Quote = None
          QuoteOnPage = None
          Reason = None
          Error = None
          Seconds = Math.Round(seconds, 3)
          CompletionTokens = None
          PromptChars = promptChars }

    match reply with
    | Error error -> { line with Error = Some error }
    | Ok reply ->
        let line =
            { line with
                CompletionTokens = reply.CompletionTokens }

        match Json.deserialize<Schema.StoryVerdict> reply.Text with
        | Error error ->
            { line with
                Error = Some $"{error}: {reply.Text}" }
        | Ok verdict when not (List.contains verdict.Score Schema.verdictScores) ->
            { line with
                Error = Some $"score {verdict.Score} is not 1 to 5" }
        | Ok verdict ->
            { line with
                Score = Some verdict.Score
                Expected = expectedOf verdict.Score reply.Tokens
                Quote = Some verdict.Quote
                QuoteOnPage = Some(quoteOnPage narration verdict.Quote)
                Reason = Some verdict.Reason }

/// Ask one item through LM Studio.
let ask (http: HttpClient) (run: Story list) (story: Story) (repeat: int) (item: Item) (ct: CancellationToken) =
    task {
        let user = prompt run story item
        let narration = (shownPage run story item).Narration

        let! reply, seconds =
            Llm.jsonWithLogprobs
                http
                settings
                EvalPrompts.storyJudge
                user
                "story_verdict"
                Schema.storyVerdict
                maxTokens
                ct

        return judged repeat item narration user.Length reply seconds
    }

/// Ask every item of every story `repeats` times, handing each line to `record` as it comes. `verify` runs before
/// anything is asked and before each story (Error stops the run: ModelGuard.ModelChanged). The first item is asked
/// once first and not recorded: unanswered, nothing is asked (a judge that thinks, or no JSON). The run also stops
/// after `maxSilent` unanswered in a row. Returns the lines and, if it stopped, why.
let judgeAll
    (verify: string -> Task<unit>)
    (askOne: Story -> int -> Item -> Task<Judged>)
    (record: Judged -> unit)
    (repeats: int)
    (stories: (Story * Item list) list)
    =
    task {
        match
            stories
            |> List.tryPick (fun (story, items) -> List.tryHead items |> Option.map (fun item -> story, item))
        with
        | None -> return [], None
        | Some(story, first) ->
            do! verify "before the first call"
            let! probe = askOne story 0 first

            if probe.Score.IsNone then
                let why = probe.Error |> Option.defaultValue "no score"
                return [], Some $"the first call came back unanswered, so nothing was asked: {why}"
            else
                let! lines, _, stopped =
                    [ for repeat in 1..repeats do
                          for story, items in stories do
                              for index, item in List.indexed items -> repeat, story, index, item ]
                    |> TaskSeq.ofList
                    |> TaskSeq.foldAsync
                        (fun (lines: Judged list, silent: int, stopped: string option) (repeat, story, index, item) ->
                            task {
                                if stopped.IsSome then
                                    return lines, silent, stopped
                                else
                                    if index = 0 then
                                        do! verify $"before {story.Scenario} seed {story.Seed} (repeat {repeat})"

                                    let! line = askOne story repeat item
                                    record line
                                    let silent = if line.Score.IsNone then silent + 1 else 0

                                    let stopped =
                                        if silent >= maxSilent then
                                            let error = line.Error |> Option.defaultValue "no score"
                                            Some $"{maxSilent} calls in a row came back unanswered: {error}"
                                        else
                                            None

                                    return line :: lines, silent, stopped
                            })
                        ([], 0, None)

                return List.rev lines, stopped
    }

// ---------- Metrics ----------

/// A page's score over its repeats: the median, only when every repeat answered (#236). With one unanswered the
/// answered ones may be an even count, whose lower middle would bias scores down; the page is then unscored.
let majority (scores: int option list) =
    match scores with
    | [] -> None
    | _ when scores |> List.exists _.IsNone -> None
    | _ ->
        let sorted = scores |> List.choose id |> List.sort
        Some sorted[(sorted.Length - 1) / 2]

/// A quality's numbers are not used above these (docs/evals.md "Story-quality judge").
let maxUnanswered = 0.05

let maxControlHigh = 0.10

/// The qualities `items` builds a control for (docs/evals.md "Controls"). Such a quality is not usable without an
/// answered control, whether its controls came back unanswered or none could be built (one seed: no Coherence
/// control): an unscored control is no evidence the judge reads the page (#236).
let controlled = [ EvalPrompts.Responsiveness; EvalPrompts.Coherence ]

type QualityScore =
    {
        Quality: EvalPrompts.Quality
        Pages: int
        Mean: float
        /// Pages scoring 2 or less.
        Low: Stats.Ratio
        /// Pages at each score, 1 to 5.
        Counts: int list
        ExpectedMean: float
        /// Answered calls with odds at the score's token.
        ExpectedShare: Stats.Ratio
        /// Unanswered calls / calls (controls apart).
        Unanswered: Stats.Ratio
        /// Pages left with no score (any repeat unanswered) / pages asked (#236).
        Unscored: Stats.Ratio
        /// Answered calls whose quote is on the page.
        QuoteOnPage: Stats.Ratio
        /// Unanswered calls and unscored pages each at most 5% and, for a controlled quality, an answered control with
        /// ControlHigh at most 10%.
        Usable: bool
    }

/// A control on one quality.
type ControlScore =
    {
        Quality: EvalPrompts.Quality
        /// Controls scored 3 or more / controls answered.
        High: Stats.Ratio
        Mean: float
        /// Pages with a real and a control score whose real score is above the control's.
        Gap: Stats.Ratio
    }

type QualityNoise =
    {
        Quality: EvalPrompts.Quality
        /// Pages answered in two or more repeats whose scores differ.
        Differ: Stats.Ratio
        /// Mean |score in a later repeat - score in repeat 1| over pages answered in both.
        MeanAbsDiff: float
        /// The quality's Mean in each repeat.
        MeanByRepeat: float list
    }

type LowPage =
    {
        Scenario: string
        Seed: int
        Page: int
        Quality: EvalPrompts.Quality
        Score: int
        Quote: string
        Reason: string
        /// The Resolver's beat for the page: Responsiveness, Agency and dice outcomes come mostly from it.
        Beat: string
    }

type StoryScores =
    { Calls: int
      Unanswered: Stats.Ratio
      Qualities: QualityScore list
      Controls: ControlScore list
      Noise: QualityNoise list
      LowPages: LowPage list }

/// What an item is about, whatever its repeat.
let private keyOf (line: Judged) = line.Item

/// The real (not control) item of the same page and quality.
let private realOf (item: Item) =
    { item with
        Control = false
        InputFrom = None
        NarrationSeed = None }

/// Each item's score over its repeats (None when no repeat answered).
let private majorities (lines: Judged list) =
    lines
    |> List.groupBy keyOf
    |> List.map (fun (item, repeats) -> item, majority (repeats |> List.map _.Score))

let private controlOf (quality: EvalPrompts.Quality) (lines: Judged list) =
    let all = majorities lines |> Map.ofList

    let controls =
        all
        |> Map.toList
        |> List.filter (fun (item, _) -> item.Control && item.Quality = quality)
        |> List.choose (fun (item, score) -> score |> Option.map (fun score -> item, score))

    if controls.IsEmpty then
        None
    else
        let pairs =
            controls
            |> List.choose (fun (item, control) ->
                all.TryFind(realOf item) |> Option.flatten |> Option.map (fun real -> real, control))

        Some
            { Quality = quality
              High = Stats.ratio (controls |> List.filter (fun (_, score) -> score >= 3) |> List.length) controls.Length
              Mean = controls |> List.map (snd >> float) |> Stats.mean
              Gap =
                Stats.ratio (pairs |> List.filter (fun (real, control) -> real > control) |> List.length) pairs.Length }

let private scoreOf (control: ControlScore option) (quality: EvalPrompts.Quality) (lines: Judged list) =
    let ofQuality = lines |> List.filter (fun line -> line.Item.Quality = quality && not line.Item.Control)
    let perPage = majorities ofQuality
    let pages = perPage |> List.choose snd
    let unscored = Stats.ratio (perPage |> List.filter (snd >> Option.isNone) |> List.length) perPage.Length
    let answered = ofQuality |> List.filter _.Score.IsSome
    let expected = answered |> List.choose _.Expected
    let unanswered = Stats.ratio (ofQuality.Length - answered.Length) ofQuality.Length

    { Quality = quality
      Pages = pages.Length
      Mean = pages |> List.map float |> Stats.mean
      Low = Stats.ratio (pages |> List.filter (fun score -> score <= 2) |> List.length) pages.Length
      Counts = Schema.verdictScores |> List.map (fun score -> pages |> List.filter ((=) score) |> List.length)
      ExpectedMean = Stats.mean expected
      ExpectedShare = Stats.ratio expected.Length answered.Length
      Unanswered = unanswered
      Unscored = unscored
      QuoteOnPage =
        Stats.ratio (answered |> List.filter (fun line -> line.QuoteOnPage = Some true) |> List.length) answered.Length
      Usable =
        not ofQuality.IsEmpty
        && unanswered.Rate <= maxUnanswered
        && unscored.Rate <= maxUnanswered
        && (not (List.contains quality controlled)
            || control |> Option.exists (fun control -> control.High.Of > 0 && control.High.Rate <= maxControlHigh)) }

let private noiseOf (quality: EvalPrompts.Quality) (lines: Judged list) =
    let ofQuality = lines |> List.filter (fun line -> line.Item.Quality = quality && not line.Item.Control)
    let repeats = ofQuality |> List.map _.Repeat |> List.distinct |> List.sort

    let byPage =
        ofQuality
        |> List.groupBy keyOf
        |> List.map (fun (_, lines) ->
            lines |> List.choose (fun line -> line.Score |> Option.map (fun s -> line.Repeat, s)))

    let several = byPage |> List.filter (fun scores -> scores.Length >= 2)
    let differ = several |> List.filter (fun scores -> (scores |> List.map snd |> List.distinct).Length > 1)

    let diffs =
        byPage
        |> List.collect (fun scores ->
            match scores |> List.tryFind (fun (repeat, _) -> repeat = List.head repeats) with
            | None -> []
            | Some(first, firstScore) ->
                scores
                |> List.filter (fun (repeat, _) -> repeat <> first)
                |> List.map (fun (_, score) -> float (abs (score - firstScore))))

    { Quality = quality
      Differ = Stats.ratio differ.Length several.Length
      MeanAbsDiff = Stats.mean diffs
      MeanByRepeat =
        repeats
        |> List.map (fun repeat ->
            ofQuality
            |> List.filter (fun line -> line.Repeat = repeat)
            |> List.choose _.Score
            |> List.map float
            |> Stats.mean) }

/// The metrics of judged lines (every repeat). `beatOf` gives an item's page beat (for LowPages).
let score (beatOf: Item -> string) (lines: Judged list) =
    let controls = EvalPrompts.qualities |> List.choose (fun quality -> controlOf quality lines)

    let lowPages =
        lines
        |> List.filter (fun line -> not line.Item.Control)
        |> List.groupBy keyOf
        |> List.choose (fun (item, repeats) ->
            majority (repeats |> List.map _.Score)
            |> Option.filter (fun score -> score <= 2)
            |> Option.bind (fun score ->
                repeats
                |> List.tryFind (fun line -> line.Score = Some score)
                |> Option.map (fun line ->
                    { Scenario = item.Scenario
                      Seed = item.Seed
                      Page = item.Page
                      Quality = item.Quality
                      Score = score
                      Quote = line.Quote |> Option.defaultValue ""
                      Reason = line.Reason |> Option.defaultValue ""
                      Beat = beatOf item })))

    { Calls = lines.Length
      Unanswered = Stats.ratio (lines |> List.filter _.Score.IsNone |> List.length) lines.Length
      Qualities =
        EvalPrompts.qualities
        |> List.map (fun quality ->
            scoreOf (controls |> List.tryFind (fun control -> control.Quality = quality)) quality lines)
      Controls = controls
      Noise = EvalPrompts.qualities |> List.map (fun quality -> noiseOf quality lines)
      LowPages = lowPages }

/// One line per quality, for the console and the report.
let readable (scores: StoryScores) =
    [ for quality in scores.Qualities do
          let counts = String.Join(" ", quality.Counts)
          let usable = if quality.Usable then "" else " NOT USABLE;"
          $"{quality.Quality}:{usable} mean {quality.Mean:F2} over {quality.Pages} pages; low {Stats.format quality.Low}; 1-5 [{counts}]; unanswered {Stats.format quality.Unanswered}; unscored pages {Stats.format quality.Unscored}; quote on page {Stats.format quality.QuoteOnPage}; expected {quality.ExpectedMean:F2} ({Stats.format quality.ExpectedShare} with odds)"
      for control in scores.Controls do
          $"control {control.Quality}: high {Stats.format control.High}; gap {Stats.format control.Gap}; mean {control.Mean:F2}"
      $"Unanswered {Stats.format scores.Unanswered}"
      for noise in scores.Noise do
          if noise.MeanByRepeat.Length > 1 then
              let means = String.Join(", ", noise.MeanByRepeat |> List.map (sprintf "%.2f"))
              $"noise {noise.Quality}: differ {Stats.format noise.Differ}; mean |diff| {noise.MeanAbsDiff:F2}; means by repeat {means}" ]

// ---------- Files ----------

/// story-judged.jsonl and story-judge.json, or story-judged-<name>.jsonl and story-judge-<name>.json.
let judgedFile (folder: string) (name: string option) =
    Path.Combine(
        folder,
        name |> Option.map (sprintf "story-judged-%s.jsonl") |> Option.defaultValue "story-judged.jsonl"
    )

let reportFile (folder: string) (name: string option) =
    Path.Combine(folder, name |> Option.map (sprintf "story-judge-%s.json") |> Option.defaultValue "story-judge.json")

/// The judging's name in the scorecard: "judged", or the --as name.
let judgingName (name: string option) = name |> Option.defaultValue "judged"

/// scorecard.json with `StoryJudge.<name>` set to `scores` (every other field kept). Error when there is no
/// scorecard or it does not parse.
let addToScorecard (scorecardJson: string) (name: string) (scores: JsonNode) =
    try
        match JsonNode.Parse scorecardJson with
        | :? JsonObject as root ->
            let judges =
                match root["StoryJudge"] with
                | :? JsonObject as judges -> judges
                | _ ->
                    let judges = JsonObject()
                    root["StoryJudge"] <- judges
                    judges

            judges[name] <- scores
            Ok(root.ToJsonString(Runner.reportOptions))
        | _ -> Error "scorecard.json is not a JSON object"
    with error ->
        Error error.Message

let private stats (values: float list) =
    {| P50 = Stats.median values
       P95 = Stats.percentile 0.95 values
       Max = if values.IsEmpty then nan else List.max values |}

// ---------- The command ----------

/// `judge-story <run> [--repeats N] [--as NAME] [--scenarios a,b] [--seeds 1,2]`. Never loads a model: it stops unless
/// LM Studio has Qwen loaded alone (docs/evals.md, "Swapping Gemma and Qwen").
let run
    (folder: string)
    (repeats: int)
    (name: string option)
    (scenarios: string option)
    (seeds: string option)
    (http: HttpClient)
    (verify: unit -> Task<Result<unit, string>>)
    =
    task {
        let wanted (filter: string option) (value: string) =
            filter
            |> Option.forall (fun list -> list.Split(',') |> Array.exists (fun one -> one.Trim() = value))

        let prepared =
            result {
                let! stories = readStories folder
                let! seedList = seeds |> Option.map Illustrations.parsePages |> Option.sequenceResult
                let output = judgedFile folder name

                do! not (File.Exists output) |> Result.requireTrue $"{output} exists: judge again with --as <name>"

                do!
                    repeats % 2 = 1
                    |> Result.requireTrue
                        $"--repeats must be odd (got {repeats}): with an even number the lower middle score would be taken"

                return
                    stories,
                    stories
                    |> List.filter (fun story ->
                        wanted scenarios story.Scenario && seedList |> Option.forall (List.contains story.Seed))
                    |> List.map (fun story -> story, items stories story)
                    |> List.filter (snd >> List.isEmpty >> not)
            }

        match prepared with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(_, []) ->
            eprintfn "nothing to judge: no turn pages matched"
            return 2
        | Ok(all, stories) ->
            let beatOf (item: Item) =
                all
                |> List.tryFind (fun story -> story.Scenario = item.Scenario && story.Seed = item.Seed)
                |> Option.bind (fun story -> story.Pages |> List.tryFind (fun page -> page.Number = item.Page))
                |> Option.map _.Beat
                |> Option.defaultValue ""

            let runId = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)
            let output = judgedFile folder name
            let calls = stories |> List.sumBy (snd >> List.length)

            let longest =
                stories
                |> List.collect (fun (story, items) -> items |> List.map (prompt all story >> _.Length))
                |> List.max

            printfn
                "judge-story %s: %d stories, %d calls x %d repeats; judge %s; rubric %s; longest prompt %d characters"
                runId
                stories.Length
                calls
                repeats
                judgeModel
                rubricHash
                longest

            let ensure (where: string) =
                task {
                    match! verify () with
                    | Ok() -> ()
                    | Error message -> raise (ModelGuard.ModelChanged $"judge-story stopped {where}: {message}")
                }

            let! lines, stopped =
                judgeAll
                    ensure
                    (fun story repeat item -> ask http all story repeat item CancellationToken.None)
                    (fun line ->
                        Jsonl.append output line

                        if line.Item.Quality = EvalPrompts.Prose && not line.Item.Control then
                            printfn
                                "  repeat %d: %s seed %d page %d (last %.2f s, %s tokens)"
                                line.Repeat
                                line.Item.Scenario
                                line.Item.Seed
                                line.Item.Page
                                line.Seconds
                                (line.CompletionTokens |> Option.map string |> Option.defaultValue "?"))
                    repeats
                    stories

            match stopped with
            | Some why when lines.IsEmpty ->
                eprintfn "judge-story stopped: %s" why
                return 2
            | _ ->
                stopped
                |> Option.iter (eprintfn "judge-story STOPPED part-way (the answers so far are in %s): %s" output)

                let scores = score beatOf lines

                let report =
                    {| RunId = runId
                       Judging = judgingName name
                       Judged = RunsRoot.stamp ()
                       GitCommit = BuildStamp.current.Commit
                       Model = judgeModel
                       RubricHash = rubricHash
                       Repeats = repeats
                       Stopped = stopped
                       Scores = scores
                       ByScenario =
                        lines
                        |> List.groupBy _.Item.Scenario
                        |> List.map (fun (scenario, lines) ->
                            {| Scenario = scenario
                               Qualities =
                                (score beatOf lines).Qualities
                                |> List.map (fun quality ->
                                    {| Quality = quality.Quality
                                       Mean = quality.Mean
                                       Low = quality.Low |}) |})
                       Seconds = stats (lines |> List.map _.Seconds)
                       CompletionTokens = stats (lines |> List.choose _.CompletionTokens |> List.map float)
                       LongestPromptChars = longest
                       Readable = readable scores |}

                File.WriteAllText(reportFile folder name, JsonSerializer.Serialize(report, Runner.reportOptions))

                let summary =
                    JsonSerializer.SerializeToNode(
                        {| File = Path.GetFileName(reportFile folder name)
                           Model = judgeModel
                           RubricHash = rubricHash
                           Repeats = repeats
                           Qualities =
                            scores.Qualities
                            |> List.map (fun quality ->
                                {| Quality = quality.Quality
                                   Mean = quality.Mean
                                   Low = quality.Low
                                   Unanswered = quality.Unanswered
                                   Unscored = quality.Unscored
                                   Usable = quality.Usable |})
                           Controls =
                            scores.Controls
                            |> List.map (fun control ->
                                {| Quality = control.Quality
                                   ControlHigh = control.High
                                   ControlGap = control.Gap |})
                           Unanswered = scores.Unanswered |},
                        Runner.reportOptions
                    )

                let scorecard = Path.Combine(folder, "scorecard.json")

                if File.Exists scorecard then
                    match addToScorecard (File.ReadAllText scorecard) (judgingName name) (nonNull summary) with
                    | Ok json -> File.WriteAllText(scorecard, json)
                    | Error error -> eprintfn "scorecard.json not updated: %s" error
                else
                    eprintfn "no scorecard.json in %s: the scores are only in %s" folder (reportFile folder name)

                printfn "%s" (String.Join("\n", report.Readable))
                printfn "written: %s, %s" output (reportFile folder name)
                return if stopped.IsSome then 1 else 0
    }
