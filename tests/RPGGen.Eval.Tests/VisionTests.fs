/// The image judge without a model: the prompts pinned to docs/evals.md, odds to answers, the questions a story
/// gets, the metrics, noise, paired comparison and calibration, and the HTTP call against a fake LM Studio.
module RPGGen.Eval.Tests.VisionTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private question
    kind
    (story: string)
    (image: string)
    (page: int option)
    (character: string option)
    (attribute: string option)
    control
    =
    { Scenario = story
      Story = story
      Image = image
      Page = page
      Character = character
      Name = character
      Attribute = attribute
      Control = control
      Kind = kind
      Asked = []
      Answers = [] }

let private yes = { P = Some 0.9; Count = None }
let private no = { P = Some 0.1; Count = None }
let private count n = { P = None; Count = Some n }
let private none = { P = None; Count = None }

let private shownOnPage page who attribute =
    question Shown "s" $"pages/{page}.png" (Some page) (Some who) (Some attribute) false

let private presentOnPage page who = question Present "s" $"pages/{page}.png" (Some page) (Some who) None false
let private figuresOnPage page = question Figures "s" $"pages/{page}.png" (Some page) None None false

let private shownOnPortrait who attribute =
    question Shown "s" $"portraits/{who}.png" None (Some who) (Some attribute) false

/// Two pages: on page 1 Mira is drawn well and Bram is missing (one figure counted); on page 2 both are fine.
let private sample =
    [ shownOnPortrait "mira" "red hair", yes
      shownOnPortrait "mira" "green cloak", yes
      shownOnPortrait "bram" "grey beard", yes
      shownOnPortrait "bram" "shield", no
      question Present "s" "portraits/mira.png" None (Some "bram") None true, no
      question Shown "s" "portraits/mira.png" None (Some "bram") (Some "grey beard") true, yes
      figuresOnPage 1, count 1
      presentOnPage 1 "mira", yes
      shownOnPage 1 "mira" "red hair", yes
      shownOnPage 1 "mira" "green cloak", no
      presentOnPage 1 "bram", no
      shownOnPage 1 "bram" "grey beard", no
      shownOnPage 1 "bram" "shield", no
      figuresOnPage 2, count 3
      presentOnPage 2 "mira", yes
      shownOnPage 2 "mira" "red hair", yes
      shownOnPage 2 "mira" "green cloak", yes
      presentOnPage 2 "bram", yes
      shownOnPage 2 "bram" "grey beard", yes
      shownOnPage 2 "bram" "shield", yes ]

/// The doc's text with its line wrapping undone.
let private evalsDoc () =
    Regex.Replace(File.ReadAllText(Path.Combine(Context.repoRoot, "docs", "evals.md")), @"\s+", " ")

let private pinned (prompt: string) = prompt.Replace("\n", " / ")

/// A fake LM Studio: records each request body and answers with the given first-token logprobs.
type private FakeVision(logprobs: string -> (string * float) list) =
    inherit HttpMessageHandler()
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request: HttpRequestMessage, ct: CancellationToken) =
        let body =
            match request.Content with
            | null -> ""
            | content -> content.ReadAsStringAsync(ct).Result

        bodies.Enqueue body

        let tops =
            logprobs body
            |> List.map (fun (token, probability) ->
                {| token = token
                   logprob = log probability |})
            |> List.toArray

        let reply =
            JsonSerializer.Serialize
                {| choices = [| {| logprobs = {| content = [| {| token = "x"; top_logprobs = tops |} |] |} |} |] |}

        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent(reply, Encoding.UTF8, "application/json")
            )
        )

[<Tests>]
let tests =
    testList
        "vision"
        [ test "the prompts are the wording in docs/evals.md" {
              let doc = evalsDoc ()
              Expect.stringContains doc EvalPrompts.visionRule "rule"

              Expect.stringContains
                  doc
                  (pinned (EvalPrompts.presentQuestion "{Name}" "{looks}" [ "YES"; "NO" ]))
                  "present"

              Expect.stringContains
                  doc
                  (pinned (EvalPrompts.shownQuestion "{Name}" [ "{others}" ] false "{attribute}" [ "YES"; "NO" ]))
                  "shown"

              Expect.stringContains doc "Look at {Name}, the main figure." "the portrait line in full"
              Expect.stringContains doc (pinned EvalPrompts.figuresQuestion) "figures"
          }

          test "the reversed order reverses the options" {
              let text = EvalPrompts.presentQuestion "Mira" "a halfling" [ "NO"; "YES" ]
              Expect.isTrue (text.IndexOf "NO: " < text.IndexOf "YES: ") "NO first"
              Expect.stringContains text "Answer with one word: NO, YES." "the words"
          }

          test "P(yes) is normalised per order and averaged" {
              let p = yesOf [ Some(Map [ "YES", 0.6; "NO", 0.2 ]); Some(Map [ "YES", 0.5; "NO", 0.5 ]) ]
              Expect.floatClose Accuracy.high (Option.get p) ((0.75 + 0.5) / 2.0) "averaged"
          }

          test "too little mass on YES and NO, or a missing order, is unanswered" {
              Expect.isNone
                  (yesOf [ Some(Map [ "YES", 0.2; "NO", 0.1 ]); Some(Map [ "YES", 0.6; "NO", 0.3 ]) ])
                  "low mass"

              Expect.isNone (yesOf [ Some(Map [ "YES", 0.9; "NO", 0.1 ]); None ]) "no odds"
              Expect.isNone (yesOf []) "nothing"
          }

          test "the figure count is the likeliest digit, if the digits hold the mass" {
              Expect.equal (countOf (Some(Map [ "2", 0.3; "3", 0.5; "4", 0.1 ]))) (Some 3) "three"
              Expect.equal (countOf (Some(Map [ "2", 0.2; "3", 0.2 ]))) None "low mass"
              Expect.equal (answerFromOdds Figures [ Some(Map [ "1", 0.9 ]) ]) { P = None; Count = Some 1 } "an answer"
          }

          test "the metrics of a hand-made run" {
              let metrics = score sample
              Expect.equal (metrics.PortraitChecklist.Hits, metrics.PortraitChecklist.Of) (3, 4) "portraits"
              Expect.equal (metrics.PageChecklist.Hits, metrics.PageChecklist.Of) (5, 8) "pages"
              // Mira on page 1 (present, 1 of 2 shown), Mira and Bram on page 2; Bram on page 1 is not.
              Expect.equal (metrics.Recognisable.Hits, metrics.Recognisable.Of) (3, 4) "recognisable"
              Expect.equal (metrics.CastFewer.Hits, metrics.CastFewer.Of) (1, 2) "page 1 counted one of two"
              Expect.equal (metrics.CastMore.Hits, metrics.CastMore.Of) (1, 2) "page 2 counted three"
              Expect.equal (metrics.CastExact.Hits, metrics.CastExact.Of) (0, 2) "neither exact"
              Expect.equal (metrics.CastAccurate.Hits, metrics.CastAccurate.Of) (1, 2) "page 2"
              // Passing on the portrait: Mira's hair and cloak, Bram's beard: 6 page questions, 4 passing there.
              Expect.equal (metrics.PortraitToPage.Hits, metrics.PortraitToPage.Of) (4, 6) "portrait to page"
              Expect.equal (metrics.JudgeFalseYesPresent.Hits, metrics.JudgeFalseYesPresent.Of) (0, 1) "control present"
              Expect.equal (metrics.JudgeFalseYesShown.Hits, metrics.JudgeFalseYesShown.Of) (1, 1) "control shown"
              Expect.equal metrics.Unanswered.Hits 0 "all answered"
              Expect.equal metrics.Usable Usable "usable"
          }

          test "a run with too many unanswered questions or a lenient control is not usable" {
              let silent =
                  sample
                  |> List.map (fun (question, answer) -> question, (if question.Kind = Shown then none else answer))

              Expect.equal (score silent).Usable NotUsable "unanswered"

              let lenient =
                  sample |> List.map (fun (question, answer) -> question, (if question.Control then yes else answer))

              Expect.equal (score lenient).Usable NotUsable "the control says yes"
          }

          test "an unscored control means not usable, and is no NO in the false-yes rate (#236)" {
              // Forty more answered questions, so two unanswered stay under the 5% mark.
              let padded = sample @ [ for index in 1..40 -> shownOnPortrait $"c{index}" "hat", yes ]

              Expect.equal (score padded).Usable Usable "answered controls: usable"

              let silentControls =
                  padded |> List.map (fun (question, answer) -> question, (if question.Control then none else answer))

              let metrics = score silentControls
              Expect.equal (metrics.Unanswered.Hits, metrics.Unanswered.Of) (2, 60) "only the two controls unanswered"
              Expect.equal metrics.JudgeFalseYesPresent.Of 0 "no answered Present control"
              Expect.equal metrics.Usable NotUsable "no control answered"

              let noControls = padded |> List.filter (fun (question, _) -> not question.Control)
              Expect.equal (score noControls).Usable NotUsable "a set with controls that asked none"

              Expect.equal
                  (scoreWith NoControlsByDesign noControls).Usable
                  NoControls
                  "no control by design (the planted-faults set): n/a"

              Expect.equal (score []).Usable NotUsable "nothing asked"

              let silentNoControls =
                  noControls
                  |> List.mapi (fun index (question, answer) -> question, (if index < 5 then none else answer))

              Expect.equal
                  (scoreWith NoControlsByDesign silentNoControls).Usable
                  NotUsable
                  "none by design, but too many unanswered"

              // images judge: n/a exits 0 (the planted-faults set), not usable exits 1.
              Expect.equal (Images.judgeExit NoControls None) 0 "no controls in the set: exit 0"
              Expect.equal (Images.judgeExit NotUsable None) 1 "not usable: exit 1"
              Expect.equal (Images.judgeExit Usable None) 0 "usable: exit 0"
              Expect.equal (Images.judgeExit NoControls (Some "stopped")) 1 "a stopped run: exit 1"
              Expect.equal (Images.usableLine NoControls) "Usable: n/a (no controls in this set)" "says n/a"
          }

          test "the majority over repeats" {
              Expect.equal (majority [ yes; no; yes ]).P (Some 0.9) "two of three"

              Expect.equal
                  (majority [ { P = Some 0.4; Count = None }; { P = Some 0.7; Count = None } ]).P
                  (Some 0.55)
                  "a tie by the mean"

              Expect.equal (majority [ none; no ]) none "never the median of what answered (#246)"
              Expect.equal (majority [ yes; none; yes ]) none "one unanswered of three: unanswered"
              Expect.equal (majority [ count 2; none ]) none "counts too"
              Expect.equal (majority []) none "no repeat"
              Expect.equal (majority [ none; none ]) none "nothing answered"
              Expect.equal (majority [ count 2; count 4; count 3 ]).Count (Some 3) "median count"
          }

          test "majorities: a question with a repeat unanswered or never asked is unanswered, and counted" {
              let line (repeat: int) (who: string) (answer: Answer) =
                  { Repeat = repeat
                    Question = presentOnPage 1 who
                    P = answer.P
                    Count = answer.Count
                    Odds = []
                    Errors = []
                    Seconds = 0.1 }

              let lines =
                  [ line 1 "mira" yes
                    line 2 "mira" yes
                    line 3 "mira" yes
                    line 1 "bram" yes
                    line 2 "bram" none
                    line 3 "bram" yes
                    line 1 "cass" no
                    line 2 "cass" no
                    line 1 "dov" none
                    line 2 "dov" none
                    line 3 "dov" none ]

              let answers = majorities lines |> List.map (fun (q, a) -> q.Character, a.P)

              Expect.equal
                  answers
                  [ Some "mira", Some 0.9; Some "bram", None; Some "cass", None; Some "dov", None ]
                  "only mira rests on every repeat; cass has no third asking"

              Expect.equal
                  (incompleteQuestions lines)
                  2
                  "bram (one unanswered) and cass (one never asked); dov answered none, so it is not partial"
          }

          test "the judge's noise: flips and spread" {
              let judged (repeat: int) (q: Question) (answer: Answer) =
                  { Repeat = repeat
                    Question = q
                    P = answer.P
                    Count = answer.Count
                    Odds = []
                    Errors = []
                    Seconds = 0.1 }

              let lines =
                  [ judged 1 (presentOnPage 1 "mira") yes
                    judged 2 (presentOnPage 1 "mira") { P = Some 0.4; Count = None }
                    judged 1 (presentOnPage 1 "bram") no
                    judged 2 (presentOnPage 1 "bram") no
                    judged 1 (figuresOnPage 1) (count 2)
                    judged 2 (figuresOnPage 1) (count 3) ]

              let noise = judgeNoise lines
              Expect.equal (noise.Flips.Hits, noise.Flips.Of) (2, 3) "mira and the count flipped"
              Expect.floatClose Accuracy.high noise.LargestSpread 0.5 "0.9 to 0.4"

              Expect.equal
                  (flipsByClass lines |> Map.toList)
                  [ PagePresent, 1; Recognisable, 1 ]
                  "Mira present, so recognisable; the counts 2 and 3 both cover a cast of 2"
          }

          test "paired comparison and the call" {
              let before = verdicts sample

              let improved =
                  sample
                  |> List.map (fun (question, answer) ->
                      question, (if question.Kind = Shown && question.Page.IsSome then yes else answer))

              let pairs = pairs before (verdicts improved)

              Expect.equal
                  (pairs[PageShown].Gained, pairs[PageShown].Lost, pairs[PageShown].Paired)
                  (3, 0, 8)
                  "three page attributes gained"

              Expect.equal pairs[PortraitShown].Gained 0 "portraits unchanged"
              Expect.equal pairs[FiguresEnough].Paired 2 "both pages' counts"

              Expect.equal
                  (pairs[Recognisable].Paired, pairs[Recognisable].Gained)
                  (4, 0)
                  "slots: Bram on page 1 is still not present"

              Expect.equal (pairs[CastAccurate].Paired, pairs[CastAccurate].Gained) (2, 0) "pages"
              Expect.equal (call [ 3; 4 ] (Some 1) (Some 1)) Better "beats the baselines' spread"
              Expect.equal (call [ 3; 1 ] (Some 1) (Some 1)) Noise "not against both"
              Expect.equal (call [ -5; -3 ] (Some 1) (Some 1)) Worse "worse"
              Expect.equal (call [ 2 ] (Some 1) (Some 1)) Noise "equal to the bar is noise"
              // #236: an unmeasured noise term is no call, never a bar of 0.
              Expect.equal (call [ 1 ] None (Some 0)) Unmeasured "one baseline: no drawing noise"
              Expect.equal (call [ 1; 1 ] (Some 0) None) Unmeasured "no run judged twice: no judge noise"
              Expect.equal (call [ 5; 5 ] (Some 0) (Some 0)) Better "both measured as zero"
              Expect.equal (call [] (Some 0) (Some 0)) Unmeasured "no baseline"
          }

          test "calibration: a blind, balanced sample and agreement" {
              let many =
                  [ for index in 1..30 do
                        shownOnPortrait $"c{index}" "hat", (if index % 2 = 0 then yes else no)
                        shownOnPage 1 $"c{index}" "hat", (if index % 2 = 0 then yes else no)
                        shownOnPage 2 $"c{index}" "boots", (if index % 3 = 0 then yes else no) ]

              let items = calibrationSample "run-1" many
              Expect.equal items.Length 60 "sixty"

              Expect.equal
                  (items |> List.filter (fun item -> item.Image.StartsWith "portraits/") |> List.length)
                  20
                  "twenty portraits"

              Expect.isTrue (items |> List.forall (fun item -> item.Answer = "")) "unanswered"
              Expect.equal (calibrationSample "run-1" many) items "fixed"
              Expect.isFalse (JsonSerializer.Serialize(items[0]).Contains "0.9") "the judge's answer is not in the file"

              let answered =
                  items
                  |> List.mapi (fun index item ->
                      { item with
                          Answer =
                              (if index < 10 then "yes"
                               elif index < 20 then "unsure"
                               else "no") })

              let judged = agreement answered many
              Expect.equal judged.Agreement.Of 50 "unsure left out"
          }

          test "calibration thresholds: scores, the pick and the verdict" {
              let at p = { P = Some p; Count = None }

              /// Ryan's answer and the judge's P(yes) for one calibration item on its own portrait.
              let setup (cases: (string * string * float) list) (controls: float list) =
                  let items =
                      cases
                      |> List.mapi (fun index (ryan, attribute, _) ->
                          { Run = "r"
                            Scenario = "s"
                            Story = "s"
                            Image = $"portraits/p{index}.png"
                            Character = $"p{index}"
                            Name = "Pip"
                            Attribute = attribute
                            Answer = ryan
                            Control = None })

                  let answers =
                      [ for index, (_, attribute, p) in List.indexed cases do
                            shownOnPortrait $"p{index}" attribute, at p
                        for index, p in List.indexed controls do
                            question Shown "s" $"portraits/c{index}.png" None (Some $"c{index}") (Some "x") true, at p ]

                  items, answers

              let rowAt t (items, answers) = thresholdRow t items answers

              // Five yes the judge doubts (0.3), five sure yes, two no (0.1 and 0.4); one control at 0.2.
              let small =
                  setup
                      [ for _ in 1..5 do
                            "yes", "hat", 0.9
                        for _ in 1..5 do
                            "yes", "boots", 0.3
                        "no", "wings", 0.1
                        "no", "tail", 0.4 ]
                      [ for _ in 1..10 do
                            0.02
                        0.2 ]

              let half = rowAt 0.5 small
              Expect.equal (half.Agreement.Hits, half.Agreement.Of) (7, 12) "today's rule"
              Expect.equal (half.FalseNo.Hits, half.FalseNo.Of) (5, 10) "the doubted yes answers are false no"
              Expect.equal (agreement (fst small) (snd small)).Agreement half.Agreement "agreement is the 0.5 row"
              Expect.equal (rowAt 0.3 small).FalseNo.Hits 0 "0.3 passes 0.3 (>=)"
              Expect.equal (rowAt 0.3 small).FalseYes.Hits 1 "but lets the 0.4 no through"
              Expect.equal (rowAt 0.15 small).ControlFalseYes.Hits 1 "the control at 0.2 passes at 0.15"
              Expect.equal (rowAt 0.25 small).ControlFalseYes.Hits 0 "and not at 0.25"
              Expect.equal (alwaysYes (fst small) (snd small)).Hits 10 "always yes gets the ten yes answers"
              Expect.equal (noAnswers (fst small) (snd small)) 2 "two no answers"

              let rows = thresholdGrid |> List.map (fun t -> rowAt t small)
              Expect.equal thresholdGrid.Length 19 "0.05 to 0.95"
              Expect.contains thresholdGrid 0.5 "the grid holds today's 0.5"

              let pick = pickThreshold rows
              Expect.equal (pick |> Option.map _.Threshold) (Some 0.3) "0.25 and 0.3 tie; 0.3 is nearer 0.5"

              match verdict 2 (alwaysYes (fst small) (snd small)) pick with
              | DoesNotWork _ -> ()
              | other -> failwith $"11/12 against 10/12 for always yes is not a gain: {other}"

              // A larger sample: 20 yes (4 doubted), 16 no, every control low.
              let large =
                  setup
                      [ for _ in 1..16 do
                            "yes", "hat", 0.9
                        for _ in 1..4 do
                            "yes", "boots", 0.3
                        for _ in 1..16 do
                            "no", "wings", 0.05 ]
                      [ for _ in 1..20 do
                            0.02 ]

              let largeRows = thresholdGrid |> List.map (fun t -> rowAt t large)
              let largePick = pickThreshold largeRows
              Expect.equal (largePick |> Option.map _.Threshold) (Some 0.3) "0.1 to 0.3 all agree fully; nearest 0.5"
              Expect.equal (rowAt 0.05 large).FalseYes.Hits 16 "0.05 lets every no through (>=)"
              Expect.equal (verdict 16 (alwaysYes (fst large) (snd large)) largePick) Adopt "enough no answers and 100%"

              Expect.equal
                  (verdict 14 (alwaysYes (fst large) (snd large)) largePick)
                  (ReportOnly [ "only 14 no answers (15 needed)" ])
                  "needs 15 no answers"

              // No controls measured: no threshold qualifies.
              let noControls = setup [ "yes", "hat", 0.9; "no", "wings", 0.1 ] []

              Expect.isNone
                  (pickThreshold (thresholdGrid |> List.map (fun t -> rowAt t noControls)))
                  "no controls, no pick"

              // A control that passes at 0.5 rules out every threshold up to its P(yes).
              let lenient = setup [ "yes", "hat", 0.9; "no", "wings", 0.1 ] [ 0.9 ]

              Expect.equal
                  (pickThreshold (thresholdGrid |> List.map (fun t -> rowAt t lenient)) |> Option.map _.Threshold)
                  (Some 0.95)
                  "only 0.95 keeps it out"

              // Worst first, and the attribute table is at the asked threshold.
              let worst = byAttribute 0.5 (fst small) (snd small)
              Expect.equal (worst.Head.Attribute) "boots" "the doubted yes answers are the worst"
              Expect.equal worst.Head.Agreement.Hits 0 "none right at 0.5"

              Expect.equal
                  (byAttribute 0.3 (fst small) (snd small) |> List.find (fun row -> row.Attribute = "boots"))
                      .Agreement.Hits
                  5
                  "all right at 0.3"
          }

          test "the questions of a frozen story" {
              let stories =
                  match Images.readSet (Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl")) with
                  | Ok stories -> stories
                  | Error error -> failwith error

              let _, _, pages = stories |> List.find (fun (scenario, _, _) -> scenario = "compass-shore")
              let asked = questions "compass-shore" "compass-shore" pages (fun _ -> None) (fun _ -> true)
              let figures = asked |> List.filter (fun q -> q.Kind = Figures)
              Expect.equal figures.Length pages.Length "one count per page"

              for page in pages do
                  let cast =
                      castOf pages page.Number |> List.map (fun character -> RPGGen.Core.Id.character character.Id)

                  let present =
                      asked
                      |> List.filter (fun q -> q.Kind = Present && q.Page = Some page.Number)
                      |> List.choose _.Character

                  Expect.equal present cast $"page {page.Number}: one Present per cast member, in reference order"

              let shown = asked |> List.filter (fun q -> q.Kind = Shown)

              for q in shown do
                  let attribute = Option.get q.Attribute
                  Expect.equal q.Asked.Length 2 "both orders"
                  let description = q.Asked.Head.Split('\n') |> Array.head
                  Expect.isFalse (description.Contains attribute) $"the description leaves out '{attribute}'"

              let controls = asked |> List.filter _.Control
              Expect.isNonEmpty controls "a control on each portrait"

              Expect.isTrue
                  (controls
                   |> List.forall (fun q -> q.Page.IsNone && not (q.Image.EndsWith $"{Option.get q.Character}.png")))
                  "about someone else's portrait"

              let firstPage = asked |> List.findIndex (fun q -> q.Page.IsSome)

              Expect.isTrue
                  (asked |> List.skip firstPage |> List.forall (fun q -> q.Page.IsSome))
                  "portraits first, then pages"
          }

          test "portrait-only attributes are asked on portraits, the other questions are as before" {
              let stories =
                  match Images.readSet (Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl")) with
                  | Ok stories -> stories
                  | Error error -> failwith error

              for scenario, _, pages in stories do
                  let asked = questions scenario scenario pages (fun _ -> None) (fun _ -> true)

                  let portrait (character: RPGGen.Core.Character) =
                      asked
                      |> List.filter (fun question ->
                          question.Kind = Shown
                          && not question.Control
                          && question.Page.IsNone
                          && question.Character = Some(RPGGen.Core.Id.character character.Id))
                      |> List.choose _.Attribute

                  // Portraits and controls ask every attribute, tagged or not.
                  let world = RPGGen.Core.Evolve.ofPages pages

                  for character in world.Characters.Values do
                      Expect.equal
                          (portrait character)
                          (Checklist.attributes (Illustrate.looks character))
                          $"{scenario}: {character.Name}'s portrait asks every attribute"

                  let controls = asked |> List.filter (fun q -> q.Control && q.Kind = Shown)

                  for q in controls do
                      Expect.isTrue (q.Page.IsNone && q.Attribute.IsSome) $"{scenario}: controls are portrait questions"

                  // Pages: no tagged attribute; every other question is word for word what the full checklist asked.
                  for page in pages do
                      for character in castOf pages page.Number do
                          let all = Checklist.attributes (Illustrate.looks character)

                          let onPage =
                              asked
                              |> List.filter (fun question ->
                                  question.Kind = Shown
                                  && question.Page = Some page.Number
                                  && question.Character = Some(RPGGen.Core.Id.character character.Id))

                          Expect.equal
                              (onPage |> List.choose _.Attribute)
                              (all |> List.filter (Checklist.portraitOnly >> not))
                              $"{scenario} page {page.Number}: {character.Name}'s page attributes"

                          for q in onPage do
                              let attribute = Option.get q.Attribute
                              let others = all |> List.filter ((<>) attribute)

                              Expect.equal
                                  q.Asked
                                  (QuestionPrompts.yesNoOrders
                                   |> List.map (EvalPrompts.shownQuestion character.Name others false attribute))
                                  $"{scenario} page {page.Number}: '{attribute}' is asked as before"
          }

          test "a saved answer for a portrait-only attribute on a page is no longer on the checklist" {
              let page = shownOnPage 1 "mira" "freckles"
              let portrait = shownOnPortrait "mira" "freckles"
              let body = shownOnPage 1 "mira" "small halfling woman"
              let control = question Shown "s" "portraits/bram.png" None (Some "mira") (Some "freckles") true

              Expect.isFalse (onChecklist page) "freckles on a page"
              Expect.isTrue (onChecklist portrait) "freckles on the portrait"
              Expect.isTrue (onChecklist body) "a body attribute on a page"
              Expect.isTrue (onChecklist control) "a control keeps its attribute"
              Expect.isTrue (onChecklist (presentOnPage 1 "mira")) "Present"
              Expect.isTrue (onChecklist (figuresOnPage 1)) "Figures"
          }

          test "calibration: moved items are listed, not scored against the portrait" {
              let item image who attribute answer =
                  { Run = "r"
                    Scenario = "s"
                    Story = "s"
                    Image = image
                    Character = who
                    Name = who
                    Attribute = attribute
                    Answer = answer
                    Control = None }

              let items =
                  [ item "pages/1.png" "mira" "freckles" "yes" // moved
                    item "pages/1.png" "mira" "green cloak" "yes"
                    item "portraits/mira.png" "mira" "freckles" "no"
                    item "portraits/mira.png" "mira" "green cloak" "yes" ]

              let answers =
                  [ shownOnPortrait "mira" "freckles", { P = Some 0.2; Count = None }
                    shownOnPortrait "mira" "green cloak", yes
                    shownOnPage 1 "mira" "green cloak", no ]

              Expect.equal
                  (movedItems items answers |> List.map (fun (moved, _) -> moved.Attribute))
                  [ "freckles" ]
                  "one moved"

              Expect.equal
                  (movedItems items answers |> List.map (snd >> Option.bind _.P))
                  [ Some 0.2 ]
                  "with the judge's answer on the portrait"

              // Scored: the page cloak (yes vs no), the portrait freckles (no vs 0.2 = no), the portrait cloak (yes vs yes).
              let judged = agreement items answers
              Expect.equal (judged.Agreement.Hits, judged.Agreement.Of) (2, 3) "three questions are scored"
              Expect.equal (alwaysYes items answers).Of 3 "the always-yes score is on the same three"
          }

          test "calibration: portrait labels merge with the frozen sample; controls check the labeller only" {
              let item who attribute answer control =
                  { Run = "r"
                    Scenario = "s"
                    Story = "s"
                    Image = "portraits/mira.png"
                    Character = who
                    Name = who
                    Attribute = attribute
                    Answer = answer
                    Control = control }

              let frozen = [ item "mira" "freckles" "unsure" None; item "mira" "green cloak" "yes" None ]

              let labels =
                  [ item "mira" "freckles" "no" None // replaces the frozen "unsure"
                    item "mira" "scar" "" None // unanswered: left out
                    item "bram" "grey beard" "no" (Some true)
                    item "bram" "eye patch" "yes" (Some true) ]

              let merged = mergeCalibration frozen labels

              Expect.equal
                  (merged |> List.map (fun item -> item.Attribute, item.Answer))
                  [ "green cloak", "yes"; "freckles", "no"; "grey beard", "no"; "eye patch", "yes" ]
                  "the later answer wins; one item per question"

              Expect.equal (mergeCalibration frozen []) frozen "no label file: the frozen sample alone"

              let answers =
                  [ shownOnPortrait "mira" "freckles", { P = Some 0.2; Count = None }
                    shownOnPortrait "mira" "green cloak", yes
                    question Shown "s" "portraits/mira.png" None (Some "bram") (Some "grey beard") true, no
                    question Shown "s" "portraits/mira.png" None (Some "bram") (Some "eye patch") true, yes ]

              let judged = agreement merged answers

              Expect.equal
                  (judged.Agreement.Hits, judged.Agreement.Of)
                  (2, 2)
                  "controls are not scored against the judge"

              Expect.equal (noAnswers merged answers) 1 "a control's no is not one of the 15"
              let labeller = labellerFalseYes merged
              Expect.equal (labeller.Hits, labeller.Of) (1, 2) "the labeller said yes on one control of two"

              let json = JsonSerializer.Serialize(frozen, Json.options)
              Expect.isFalse (json.Contains "Control") "None is omitted, so the frozen file keeps its shape"

              Expect.equal
                  (Json.deserialize<CalibrationItem list> json |> Result.map (List.map _.Control))
                  (Ok [ None; None ])
                  "a file without the field reads"
          }

          testTask "asking sends the picture and both orders, and reads the odds" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-vision-{Guid.NewGuid():N}")
              Directory.CreateDirectory(Path.Combine(folder, "pages")) |> ignore
              let png = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 1uy; 2uy; 3uy |]
              File.WriteAllBytes(Path.Combine(folder, "pages", "3.png"), png)

              try
                  // YES-first order gets 0.8/0.2, the reversed order 0.6/0.4.
                  let fake =
                      new FakeVision(fun body ->
                          if
                              body.Contains "YES: some figure"
                              && body.IndexOf "YES: some figure" < body.IndexOf "NO: no figure"
                          then
                              [ "YES", 0.8; "NO", 0.2 ]
                          else
                              [ "NO", 0.4; " yes", 0.6 ])

                  let http = new HttpClient(fake)

                  let q =
                      { presentOnPage 3 "mira" with
                          Asked =
                              QuestionPrompts.yesNoOrders |> List.map (EvalPrompts.presentQuestion "Mira" "a halfling")
                          Answers = [ "YES"; "NO" ] }

                  let! line = ask http Llm.defaults folder 2 q CancellationToken.None
                  Expect.equal fake.Bodies.Length 2 "one call per order"
                  Expect.floatClose Accuracy.high (Option.get line.P) 0.7 "averaged"
                  Expect.equal line.Repeat 2 "the repeat"

                  let body = JsonDocument.Parse(fake.Bodies.Head)
                  let root = body.RootElement
                  Expect.equal (root.GetProperty("temperature").GetInt32()) 0 "temperature 0"
                  Expect.isTrue (root.GetProperty("logprobs").GetBoolean()) "logprobs"
                  let messages = root.GetProperty("messages")
                  Expect.equal (messages[0].GetProperty("content").GetString()) EvalPrompts.visionRule "the rule"
                  let parts = messages[1].GetProperty("content")
                  Expect.equal (parts[0].GetProperty("type").GetString()) "image_url" "the picture first"

                  Expect.equal
                      (parts[0].GetProperty("image_url").GetProperty("url").GetString())
                      ("data:image/png;base64," + Convert.ToBase64String png)
                      "as a data URL"

                  Expect.equal (parts[1].GetProperty("text").GetString()) q.Asked[0] "then the question"
              finally
                  Directory.Delete(folder, true)
          } ]
