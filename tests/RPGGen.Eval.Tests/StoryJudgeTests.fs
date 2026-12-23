/// The story-quality judge without a model (#33; docs/evals.md "Story-quality judge"): the wording pinned to the doc,
/// the schema, the questions and prompts a story gets, replies to scores, the metrics, the model guard, and a whole
/// run against a fake LM Studio.
module RPGGen.Eval.Tests.StoryJudgeTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.StoryJudge

let private page number (input: string) (summary: string) (narration: string) : Page =
    { Number = number
      Input = input
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = summary
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening =
    lazy
        (Setup.opening Samples.compass
         |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
         |> fun events ->
             { page 0 "" "" "The tide hisses over cold sand below the cliffs." with
                 Events = events })

let private climb =
    Checked(
        CharacterId "mira",
        SkillCheck Athletics,
        12,
        { Faces = [ 15 ]
          Kept = 15
          Modifier = 2
          Total = 17
          Advantage = Normal },
        true
    )

/// Opening, four turn pages and a round page between the third and fourth.
let private story =
    lazy
        { Scenario = "compass-shore"
          Seed = 1
          Pages =
            [ opening.Value
              page 1 "We search the wreck." "The party searches the wreck." "Planks groan under Mira's boots."
              { page 2 "Mira climbs the cliff." "Mira climbs the cliff." "Mira hauls herself onto the ledge." with
                  Rolls = [ climb ] }
              page 3 "We light a fire." "They make camp." "Driftwood crackles into flame."
              { page 4 "" "Round one." "Steel rings on steel." with
                  Round = Some 1 }
              page 5 "We ask the hermit about the bell." "The hermit speaks." "The hermit's eyes narrow." ] }

let private doc () = Regex.Replace(File.ReadAllText(Path.Combine(Context.repoRoot, "docs", "evals.md")), @"\s+", " ")

let private reply (score: int) (odds: (string * float) list) =
    let head = $"{{\"Quote\":\"q\",\"Reason\":\"r\",\"Score\":"

    {| choices =
        [| {| message = {| content = $"{head}{score}}}" |}
              logprobs =
               {| content =
                   [| {| token = head
                         top_logprobs = [| {| token = head; logprob = 0.0 |} |] |}
                      {| token = string score
                         top_logprobs =
                          odds |> List.map (fun (token, p) -> {| token = token; logprob = log p |}) |> List.toArray |}
                      {| token = "}"
                         top_logprobs = [| {| token = "}"; logprob = 0.0 |} |] |} |] |} |} |]
       usage = {| completion_tokens = 12 |} |}
    |> JsonSerializer.Serialize

/// A fake LM Studio: records each request body and answers with `answer body`.
type private FakeJudge(answer: string -> string) =
    inherit HttpMessageHandler()
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request: HttpRequestMessage, ct: CancellationToken) =
        let body =
            match request.Content with
            | null -> ""
            | content -> content.ReadAsStringAsync(ct).Result

        bodies.Enqueue body

        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent(answer body, Encoding.UTF8, "application/json")
            )
        )

let private line repeat (item: Item) (score: int option) =
    { Repeat = repeat
      Item = item
      Score = score
      Expected = score |> Option.map float
      Quote = Some "q"
      QuoteOnPage = score |> Option.map (fun _ -> true)
      Reason = Some "r"
      Error = None
      Seconds = 1.0
      CompletionTokens = Some 10
      PromptChars = 100 }

let private item quality control number =
    { Scenario = "s"
      Seed = 1
      Page = number
      Quality = quality
      Control = control
      InputFrom = if control then Some(number + 1) else None
      NarrationSeed = None }

/// The same scenario played with another seed: the same page numbers, other narration.
let private twin =
    lazy
        { story.Value with
            Seed = 2
            Pages =
                story.Value.Pages
                |> List.map (fun page ->
                    if page.Number > 0 then
                        { page with
                            Narration = $"Seed two, page {page.Number}." }
                    else
                        page) }

/// A run folder with the story's pages and a scorecard.
let private runFolder () =
    let folder = Path.Combine(Path.GetTempPath(), "rpggen-judge-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory folder |> ignore

    let lines =
        story.Value.Pages
        |> List.map (fun page ->
            Json.serialize (
                ({ Scenario = story.Value.Scenario
                   Seed = 1
                   Page = page }
                : Scorecard.SavedPage)
            ))

    File.WriteAllLines(Path.Combine(folder, "pages.jsonl"), lines)
    File.WriteAllText(Path.Combine(folder, "scorecard.json"), """{"RunId":"x","Overall":{"Pages":6}}""")
    folder

let private ok () = Task.FromResult(Ok())

[<Tests>]
let tests =
    testList
        "story judge"
        [ test "the wording is the rubric in docs/evals.md" {
              let text = doc ()
              Expect.stringContains text EvalPrompts.storyJudge "rule"

              for quality in EvalPrompts.qualities do
                  for scaleLine in EvalPrompts.qualityScale quality do
                      Expect.stringContains text scaleLine $"{quality}"
          }

          test "every scale runs 5 down to 1 after its question" {
              for quality in EvalPrompts.qualities do
                  let lines = EvalPrompts.qualityScale quality
                  Expect.stringStarts lines[0] "Quality: " "question first"

                  Expect.equal
                      (lines[1..5] |> List.map (fun scaleLine -> scaleLine.Substring(0, 2)))
                      [ "5:"; "4:"; "3:"; "2:"; "1:" ]
                      $"{quality} anchors"
          }

          test "the schema asks quote, reason, then a score of 1 to 5" {
              let schema = JsonNode.Parse Schema.storyVerdict |> nonNull
              let properties = (nonNull schema["properties"]).AsObject()
              Expect.equal [ for property in properties -> property.Key ] [ "Quote"; "Reason"; "Score" ] "order"
              let score = nonNull properties["Score"]
              Expect.equal (score["type"] |> nonNull |> _.GetValue<string>()) "integer" "integer"

              Expect.equal
                  [ for value in (nonNull score["enum"]).AsArray() -> (nonNull value).GetValue<int>() ]
                  [ 1..5 ]
                  "1 to 5"
          }

          test "a story asks four qualities per turn page and a control from half a story ahead" {
              let asked = items [ story.Value ] story.Value
              let pages = asked |> List.map _.Page |> List.distinct
              Expect.equal pages [ 1; 2; 3; 5 ] "turn pages only: no opening, no round page"
              Expect.equal asked.Length (4 * 5) "four qualities and a control each"

              let controls = asked |> List.filter _.Control

              Expect.equal
                  (controls |> List.map (fun item -> item.Page, item.InputFrom))
                  [ 1, Some 3; 2, Some 5; 3, Some 1; 5, Some 2 ]
                  "two turn pages ahead (4 turn pages / 2), wrapping"

              Expect.isTrue
                  (controls |> List.forall (fun item -> item.Quality = EvalPrompts.Responsiveness))
                  "responsiveness: no coherence control with one seed"
          }

          test "a coherence control takes the same page from the next seed of the scenario" {
              let run = [ story.Value; twin.Value ]

              let controls =
                  items run story.Value
                  |> List.filter (fun item -> item.Quality = EvalPrompts.Coherence && item.Control)

              Expect.equal
                  (controls |> List.map (fun item -> item.Page, item.NarrationSeed))
                  [ 1, Some 2; 2, Some 2; 3, Some 2; 5, Some 2 ]
                  "every turn page, from seed 2"

              let back =
                  items run twin.Value
                  |> List.filter (fun item -> item.Quality = EvalPrompts.Coherence && item.Control)

              Expect.isTrue (back |> List.forall (fun item -> item.NarrationSeed = Some 1)) "seed 2 wraps to seed 1"

              let item = controls.Head

              let real =
                  prompt
                      run
                      story.Value
                      { item with
                          Control = false
                          NarrationSeed = None }

              let shown = prompt run story.Value item

              Expect.stringContains
                  shown
                  "THE PAGE (page 1)\nThe player wrote: We search the wreck.\nDICE: none\nSeed two, page 1."
                  "the other seed's narration"

              Expect.equal
                  (shown.Replace("Seed two, page 1.", "Planks groan under Mira's boots."))
                  real
                  "nothing else changes"
          }

          test "no control with one turn page, or when the next input is the same" {
              let one =
                  { story.Value with
                      Pages = story.Value.Pages |> List.take 2 }

              Expect.isEmpty (items [ one ] one |> List.filter _.Control) "one turn page"

              let same =
                  { story.Value with
                      Pages =
                          story.Value.Pages
                          |> List.map (fun page -> if page.Number > 0 then { page with Input = "Wait." } else page) }

              Expect.isEmpty (items [ same ] same |> List.filter _.Control) "same input"
          }

          test "the prompt: the opening, summaries, the last two pages in full, then the page and its dice" {
              let text =
                  prompt
                      [ story.Value ]
                      story.Value
                      (item EvalPrompts.Coherence false 5 |> fun item -> { item with Scenario = "compass-shore" })

              Expect.stringStarts text "THE STORY SO FAR\nThe tide hisses" "opening first"

              Expect.stringContains
                  text
                  "Page 1 (the player wrote: We search the wreck.): The party searches the wreck."
                  "page 1 as a summary"

              Expect.stringContains
                  text
                  "Page 2 (the player wrote: Mira climbs the cliff.): Mira climbs the cliff."
                  "page 2 as a summary"

              Expect.stringContains
                  text
                  "Page 3. The player wrote: We light a fire.\nDriftwood crackles into flame."
                  "page 3 in full"

              Expect.stringContains
                  text
                  "Page 4. The player wrote: (nothing)\nSteel rings on steel."
                  "the round page in full"

              Expect.stringContains
                  text
                  "THE PAGE (page 5)\nThe player wrote: We ask the hermit about the bell.\nDICE: none\nThe hermit's eyes narrow."
                  "the page"

              Expect.stringEnds
                  text
                  (String.Join("\n", EvalPrompts.qualityScale EvalPrompts.Coherence))
                  "the scale last"

              let climbing =
                  prompt
                      [ story.Value ]
                      story.Value
                      { item EvalPrompts.Prose false 2 with
                          Scenario = "compass-shore" }

              Expect.stringContains climbing "DICE:\n- Mira" "the roll by name"
              Expect.stringContains climbing "SUCCESS" "its outcome"
          }

          test "the four qualities share the prompt up to the scale; the control swaps only the input" {
              let ask quality =
                  prompt
                      [ story.Value ]
                      story.Value
                      { item quality false 3 with
                          Scenario = "compass-shore" }

              let prefix (text: string) = text.Substring(0, text.IndexOf "Quality: ")
              let prefixes = EvalPrompts.qualities |> List.map (ask >> prefix) |> List.distinct
              Expect.equal prefixes.Length 1 "one prefix"

              let control =
                  prompt
                      [ story.Value ]
                      story.Value
                      { item EvalPrompts.Responsiveness true 3 with
                          Scenario = "compass-shore"
                          InputFrom = Some 5 }

              let real = ask EvalPrompts.Responsiveness

              Expect.stringContains
                  control
                  "THE PAGE (page 3)\nThe player wrote: We ask the hermit about the bell."
                  "the next page's input"

              Expect.equal
                  (control.Replace("We ask the hermit about the bell.\nDICE", "We light a fire.\nDICE"))
                  real
                  "nothing else changes"
          }

          test "a reply becomes a score, with the odds at the score's token" {
              let parsed =
                  Llm.parseJsonReply (reply 4 [ "4", 0.6; "3", 0.3; "5", 0.1 ]) |> Result.defaultWith failtest

              Expect.equal parsed.CompletionTokens (Some 12) "usage"
              let line = judged 1 (item EvalPrompts.Prose false 1) "A q at the door." 50 (Ok parsed) 2.0
              Expect.equal line.Score (Some 4) "written"
              Expect.equal line.Expected (Some 3.8) "0.6*4 + 0.3*3 + 0.1*5"
              Expect.equal line.Quote (Some "q") "quote"
              Expect.equal line.QuoteOnPage (Some true) "on the page"
          }

          test "a quote is on the page as plain text, in parts around an ellipsis" {
              let page = "Mira's lantern swung; the bell rang twice. Bram laughed."
              Expect.isTrue (quoteOnPage page "the bell rang twice") "verbatim"
              Expect.isTrue (quoteOnPage page "MIRA'S LANTERN SWUNG — the bell") "case and punctuation ignored"
              Expect.isTrue (quoteOnPage page "lantern swung ... Bram laughed") "parts around an ellipsis"
              Expect.isFalse (quoteOnPage page "the bell rang three times") "not on the page"
              Expect.isFalse (quoteOnPage page "ram laughed") "whole words only"
              Expect.isFalse (quoteOnPage page "...") "empty"
          }

          test "no odds when the digits hold under half the mass, or the token is not the score" {
              Expect.isNone (expectedOf 4 [ "4", Map [ "4", 0.2; "x", 0.8 ] ]) "low mass"
              Expect.isNone (expectedOf 4 [ "3", Map [ "3", 0.9 ] ]) "a different digit"
              Expect.isNone (expectedOf 4 []) "no logprobs"
              Expect.equal (expectedOf 2 [ "{", Map.empty; " 2", Map [ "2", 1.0 ] ]) (Some 2.0) "spacing trimmed"
          }

          test "a reply that is not the verdict, or an error, is unanswered" {
              let thinking =
                  ({ Text = "<think>Let me see"
                     Tokens = []
                     CompletionTokens = Some 400 }
                  : Llm.JsonReply)

              let line = judged 1 (item EvalPrompts.Prose false 1) "" 50 (Ok thinking) 2.0
              Expect.isNone line.Score "unanswered"
              Expect.stringContains (line.Error |> Option.defaultValue "") "<think>" "the reply is kept"
              Expect.equal line.CompletionTokens (Some 400) "tokens kept: a thinking judge shows"

              let outOfRange =
                  judged
                      1
                      (item EvalPrompts.Prose false 1)
                      ""
                      50
                      (Ok
                          { thinking with
                              Text = """{"Quote":"q","Reason":"r","Score":7}""" })
                      2.0

              Expect.isNone outOfRange.Score "7 is not a score"

              let failed = judged 1 (item EvalPrompts.Prose false 1) "" 50 (Error "HTTP 500") 2.0
              Expect.equal failed.Error (Some "HTTP 500") "why"
          }

          test "metrics: majority, low pages, counts, the control and the noise" {
              let lines =
                  [ // Page 1 prose: 2, 3, 2 -> 2 (low). Page 2 prose: 4, 4, 5 -> 4.
                    line 1 (item EvalPrompts.Prose false 1) (Some 2)
                    line 2 (item EvalPrompts.Prose false 1) (Some 3)
                    line 3 (item EvalPrompts.Prose false 1) (Some 2)
                    line 1 (item EvalPrompts.Prose false 2) (Some 4)
                    line 2 (item EvalPrompts.Prose false 2) (Some 4)
                    line 3 (item EvalPrompts.Prose false 2) (Some 5)
                    // Controls: one answered 1, one 4 (a judge saying yes to a mismatched input).
                    line 1 (item EvalPrompts.Responsiveness true 1) (Some 1)
                    line 1 (item EvalPrompts.Responsiveness true 2) (Some 4)
                    // The real pages: page 1 above its control, page 2 level with it.
                    line 1 (item EvalPrompts.Responsiveness false 1) (Some 3)
                    line 1 (item EvalPrompts.Responsiveness false 2) (Some 4)
                    line 1 (item EvalPrompts.Coherence false 1) None ]

              let scores = score (fun item -> $"beat of page {item.Page}") lines
              let prose = scores.Qualities |> List.find (fun quality -> quality.Quality = EvalPrompts.Prose)
              Expect.equal prose.Pages 2 "two pages"
              Expect.equal prose.Mean 3.0 "(2 + 4) / 2"
              Expect.equal (prose.Low.Hits, prose.Low.Of) (1, 2) "page 1 is low"
              Expect.equal prose.Counts [ 0; 1; 0; 1; 0 ] "a 2 and a 4"
              let control = scores.Controls |> List.exactlyOne
              Expect.equal control.Quality EvalPrompts.Responsiveness "responsiveness"
              Expect.equal (control.High.Hits, control.High.Of) (1, 2) "one control scored 3 or more"
              Expect.equal (control.Gap.Hits, control.Gap.Of) (1, 2) "page 1 above its control, page 2 not"
              Expect.equal (scores.Unanswered.Hits, scores.Unanswered.Of) (1, 11) "one unanswered"

              let usable quality = (scores.Qualities |> List.find (fun score -> score.Quality = quality)).Usable

              Expect.isTrue (usable EvalPrompts.Prose) "prose: no control, all answered"
              Expect.isFalse (usable EvalPrompts.Responsiveness) "responsiveness: its control is high 50% > 10%"
              Expect.isFalse (usable EvalPrompts.Coherence) "coherence: unanswered"
              Expect.isFalse (usable EvalPrompts.Agency) "agency: never asked"
              Expect.equal prose.QuoteOnPage.Rate 1.0 "quotes on the page"

              let coherence = scores.Qualities |> List.find (fun quality -> quality.Quality = EvalPrompts.Coherence)
              Expect.equal coherence.Pages 0 "an unanswered page has no score"

              let noise = scores.Noise |> List.find (fun quality -> quality.Quality = EvalPrompts.Prose)
              Expect.equal (noise.Differ.Hits, noise.Differ.Of) (2, 2) "both pages changed between repeats"
              Expect.equal noise.MeanAbsDiff 0.5 "|3-2| |2-2| |4-4| |5-4| over 4"
              Expect.equal noise.MeanByRepeat [ 3.0; 3.5; 3.5 ] "per repeat"

              Expect.equal
                  (scores.LowPages |> List.map (fun low -> low.Page, low.Quality, low.Score, low.Beat))
                  [ 1, EvalPrompts.Prose, 2, "beat of page 1" ]
                  "the low page, never a control"
          }

          test "a page's score is the median of its repeats, and unscored when any repeat is unanswered (#236)" {
              Expect.equal (majority [ Some 2; Some 4; Some 3 ]) (Some 3) "the median"
              Expect.equal (majority [ Some 4 ]) (Some 4) "one repeat"
              Expect.equal (majority [ Some 2; None; Some 4 ]) None "never the lower middle of what answered"
              Expect.equal (majority []) None "no repeat"
          }

          test "pages left unscored are counted, and gate Usable apart from unanswered calls (#236)" {
              // 25 prose pages judged 3 times: one call unanswered of 75 (1.3%), but its page is unscored (4%).
              // Two such pages: 2.7% of calls, 8% of pages: not usable.
              let pages silentPages =
                  [ for page in 1..25 do
                        for repeat in 1..3 ->
                            line
                                repeat
                                (item EvalPrompts.Prose false page)
                                (if repeat = 2 && page <= silentPages then None else Some 4) ]

              let prose lines =
                  (score (fun _ -> "") lines).Qualities
                  |> List.find (fun quality -> quality.Quality = EvalPrompts.Prose)

              let one = prose (pages 1)
              Expect.equal (one.Unanswered.Hits, one.Unanswered.Of) (1, 75) "one call"
              Expect.equal (one.Unscored.Hits, one.Unscored.Of) (1, 25) "one page"
              Expect.isTrue one.Usable "4% of pages"

              let two = prose (pages 2)
              Expect.isTrue (two.Unanswered.Rate <= maxUnanswered) "calls under 5%"
              Expect.equal (two.Unscored.Hits, two.Unscored.Of) (2, 25) "two pages, 8%"
              Expect.isFalse two.Usable "the page rate gates it"

              Expect.stringContains
                  (readable (score (fun _ -> "") (pages 2)) |> String.concat "\n")
                  "unscored pages 8% (2/25"
                  "reported"
          }

          test "a controlled quality is not usable without an answered control (#236)" {
              let real page = line 1 (item EvalPrompts.Responsiveness false page) (Some 4)

              let usable lines =
                  (score (fun _ -> "") lines).Qualities
                  |> List.find (fun quality -> quality.Quality = EvalPrompts.Responsiveness)
                  |> _.Usable

              Expect.isTrue
                  (usable [ real 1; real 2; line 1 (item EvalPrompts.Responsiveness true 1) (Some 1) ])
                  "an answered, low control"

              Expect.isFalse
                  (usable [ real 1; real 2; line 1 (item EvalPrompts.Responsiveness true 1) None ])
                  "its control came back unanswered"

              Expect.isFalse (usable [ real 1; real 2 ]) "no control was built"

              let prose = [ line 1 (item EvalPrompts.Prose false 1) (Some 4) ]

              Expect.isTrue
                  ((score (fun _ -> "") prose).Qualities
                   |> List.find (fun quality -> quality.Quality = EvalPrompts.Prose))
                      .Usable
                  "prose has no control by design"
          }

          test "the guard wants Qwen alone, with enough context" {
              let loaded models = Ok models
              Expect.equal (ModelGuard.alone judgeModel 8192 (loaded [ judgeModel, 8192 ])) (Ok()) "alone"

              match
                  ModelGuard.alone judgeModel 8192 (loaded [ judgeModel, 8192; "google/gemma-4-26b-a4b-qat", 12288 ])
              with
              | Error message ->
                  Expect.stringContains message "lms unload google/gemma-4-26b-a4b-qat" "names the writer"
              | Ok() -> failtest "Gemma beside Qwen"

              match ModelGuard.alone judgeModel 8192 (loaded []) with
              | Error message -> Expect.stringContains message $"lms load {judgeModel}" "says how to load"
              | Ok() -> failtest "nothing loaded"

              match ModelGuard.alone judgeModel 8192 (loaded [ judgeModel, 4096 ]) with
              | Error message -> Expect.stringContains message "4096" "too small"
              | Ok() -> failtest "small context"

              Expect.equal
                  (ModelGuard.parseLoaded """[{"identifier":"a","contextLength":10},{"identifier":"b"}]""")
                  (Ok [ "a", 10; "b", 0 ])
                  "parsed"
          }

          testTask "a whole run writes the judged lines and the report, and adds the scores to the scorecard" {
              let folder = runFolder ()
              let fake = new FakeJudge(fun _ -> reply 4 [ "4", 0.5; "5", 0.5 ])
              let http = new HttpClient(fake)
              let! even = run folder 2 None None None http ok
              Expect.equal even 2 "an even number of repeats is refused"
              Expect.isEmpty fake.Bodies "before any call"
              let! code = run folder 3 None None None http ok
              Expect.equal code 0 "ok"
              Expect.equal fake.Bodies.Length (1 + 3 * 20) "the probe, then 20 items x 3 repeats"

              let first = JsonNode.Parse(fake.Bodies.Head) |> nonNull
              Expect.equal (first["model"] |> nonNull |> _.GetValue<string>()) judgeModel "Qwen"
              Expect.equal (first["temperature"] |> nonNull |> _.GetValue<int>()) 0 "temperature 0"

              Expect.equal
                  (first["response_format"]
                   |> nonNull
                   |> fun format -> format["type"] |> nonNull |> _.GetValue<string>())
                  "json_schema"
                  "structured"

              let judgedLines = File.ReadAllLines(judgedFile folder None)
              Expect.equal judgedLines.Length 60 "every line"

              let scorecard = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "scorecard.json"))) |> nonNull

              Expect.equal
                  (scorecard["Overall"] |> nonNull |> fun overall -> overall["Pages"] |> nonNull |> _.GetValue<int>())
                  6
                  "kept"

              let judge = scorecard["StoryJudge"] |> nonNull |> fun judges -> judges["judged"] |> nonNull
              Expect.equal (judge["RubricHash"] |> nonNull |> _.GetValue<string>()) rubricHash "the rubric's hash"
              Expect.isTrue (File.Exists(reportFile folder None)) "story-judge.json"

              let! again = run folder 1 None None None http ok
              Expect.equal again 2 "never appends to a judged file"
              let! named = run folder 1 (Some "second") (Some "compass-shore") (Some "1") http ok
              Expect.equal named 0 "a second judging under a name"

              let scorecard = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "scorecard.json"))) |> nonNull
              let judges = (scorecard["StoryJudge"] |> nonNull).AsObject()
              Expect.equal [ for judge in judges -> judge.Key ] [ "judged"; "second" ] "both judgings"
              Directory.Delete(folder, true)
          }

          testTask "a judge that does not answer the first call writes nothing" {
              let folder = runFolder ()

              let thinking =
                  JsonSerializer.Serialize {| choices = [| {| message = {| content = "<think>Hmm" |} |} |] |}

              let fake = new FakeJudge(fun _ -> thinking)
              let http = new HttpClient(fake)
              let! code = run folder 1 None None None http ok
              Expect.equal code 2 "stopped"
              Expect.equal fake.Bodies.Length 1 "only the probe"
              Expect.isFalse (File.Exists(judgedFile folder None)) "nothing written"
              Directory.Delete(folder, true)
          }

          testTask "the guard runs before any call" {
              let folder = runFolder ()
              let fake = new FakeJudge(fun _ -> reply 4 [])
              let http = new HttpClient(fake)
              let refuse () = Task.FromResult(Error "google/gemma-4-26b-a4b-qat is also loaded")

              let! raised =
                  task {
                      try
                          let! _ = run folder 1 None None None http refuse
                          return None
                      with ModelGuard.ModelChanged message ->
                          return Some message
                  }

              Expect.stringContains (raised |> Option.defaultValue "") "also loaded" "stopped by the guard"
              Expect.isEmpty fake.Bodies "no request reached LM Studio"
              Directory.Delete(folder, true)
          } ]
