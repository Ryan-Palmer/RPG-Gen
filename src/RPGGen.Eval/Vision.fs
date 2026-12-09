/// The image judge (docs/evals.md § 3): which questions a drawn story gets, how Gemma 4 vision's odds become
/// answers, and the metrics, noise and paired comparison computed from the answers alone (no model).
module RPGGen.Eval.Vision

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Kind =
    | Present
    | Shown
    | Figures

/// One question about one picture. The texts are kept with it, so a run's judged.jsonl says exactly what was asked.
type Question =
    { Scenario: string
      /// The story folder (the scenario, or the scenario and a reseed tag).
      Story: string
      /// Relative to the story folder: pages/<n>.png or portraits/<id>.png.
      Image: string
      /// None on a portrait.
      Page: int option
      /// The character asked about (Present and Shown).
      Character: string option
      Name: string option
      Attribute: string option
      /// Asked about someone else's portrait: the right answer is NO (JudgeFalseYes).
      Control: bool
      Kind: Kind
      /// The question in each option order (one for Figures).
      Asked: string list
      Answers: string list }

/// What a question is about, without the story folder: the same on every draw of a frozen set.
type Key =
    { Scenario: string
      Image: string
      Character: string option
      Attribute: string option
      Control: bool
      Kind: Kind }

let keyOf (question: Question) : Key =
    { Scenario = question.Scenario
      Image = question.Image
      Character = question.Character
      Attribute = question.Attribute
      Control = question.Control
      Kind = question.Kind }

/// A question's answer: P(yes) for Present and Shown, the count for Figures; None for both when unanswered.
type Answer = { P: float option; Count: int option }

/// One line of judged.jsonl.
type Judged =
    { Repeat: int
      Question: Question
      P: float option
      Count: int option
      /// The odds per option order, as read (empty when none came back).
      Odds: Map<string, float> list
      Seconds: float }

let answerOf (judged: Judged) = { P = judged.P; Count = judged.Count }

let unanswered (answer: Answer) = answer.P.IsNone && answer.Count.IsNone

/// A question passes when P(yes) >= 0.5.
let passes (answer: Answer) =
    answer.P |> Option.exists (fun p -> p >= 0.5)

// ---------- Odds to answers ----------

/// Less than this share of the probability on the answers is no answer.
let minimumMass = 0.5

/// P(yes) from each option order's odds: YES / (YES + NO) per order, averaged; None when any order is missing or
/// gives the two words less than half the mass.
let yesOf (orders: Map<string, float> option list) =
    let perOrder =
        orders
        |> List.map (
            Option.bind (fun odds ->
                let yes = odds.TryFind "YES" |> Option.defaultValue 0.0
                let no = odds.TryFind "NO" |> Option.defaultValue 0.0
                if yes + no >= minimumMass then Some(yes / (yes + no)) else None)
        )

    if perOrder.IsEmpty || perOrder |> List.exists Option.isNone then
        None
    else
        Some(perOrder |> List.choose id |> List.average)

/// The figure count: the digit with the highest odds, or None when the digits hold less than half the mass.
let countOf (odds: Map<string, float> option) =
    odds
    |> Option.filter (fun digits -> (digits |> Map.toSeq |> Seq.sumBy snd) >= minimumMass)
    |> Option.map (fun digits -> digits |> Map.toList |> List.maxBy snd |> fst |> int)

let answerFromOdds (kind: Kind) (orders: Map<string, float> option list) =
    match kind with
    | Figures -> { P = None; Count = countOf (List.tryHead orders |> Option.flatten) }
    | Present
    | Shown -> { P = yesOf orders; Count = None }

// ---------- Questions ----------

let private characterId (character: Character) = Id.character character.Id

let private yesNo (texts: string list -> string) = Prompts.yesNoOrders |> List.map texts

/// Every Shown question of a character on one image, each describing the figure by the other attributes.
let private shownOf
    (scenario: string)
    (story: string)
    (image: string)
    (page: int option)
    (control: bool)
    (character: Character)
    =
    let attributes = Checklist.attributes (Illustrate.looks character)

    attributes
    |> List.map (fun attribute ->
        let others = attributes |> List.filter ((<>) attribute)

        { Scenario = scenario
          Story = story
          Image = image
          Page = page
          Character = Some(characterId character)
          Name = Some character.Name
          Attribute = Some attribute
          Control = control
          Kind = Shown
          Asked = yesNo (Prompts.shownQuestion character.Name others page.IsNone attribute)
          Answers = [ "YES"; "NO" ] })

let private presentOf (scenario: string) (story: string) (image: string) (page: int option) (control: bool) (character: Character) =
    { Scenario = scenario
      Story = story
      Image = image
      Page = page
      Character = Some(characterId character)
      Name = Some character.Name
      Attribute = None
      Control = control
      Kind = Present
      Asked = yesNo (Prompts.presentQuestion character.Name (Illustrate.looks character))
      Answers = [ "YES"; "NO" ] }

let private figuresOf (scenario: string) (story: string) (image: string) (page: int) =
    { Scenario = scenario
      Story = story
      Image = image
      Page = Some page
      Character = None
      Name = None
      Attribute = None
      Control = false
      Kind = Figures
      Asked = [ Prompts.figuresQuestion ]
      Answers = Prompts.figureDigits }

/// A page's cast in reference order, as Illustrate.page chooses it (code, from the pages up to that one).
let castOf (pages: Page list) (number: int) =
    let world = Illustrate.worldAt pages number

    pages
    |> List.tryFind (fun page -> page.Number = number)
    |> Option.map (fun page -> Illustrate.cast world (Illustrate.shotOf page world).Shot)
    |> Option.defaultValue []

/// Every question about a drawn story, grouped by image (portraits in id order, then pages in order).
/// `drawnCast` gives a page's cast as drawn (drawn.jsonl), else it is recomputed; `hasImage` says whether a
/// picture (relative path) is on disk. Each portrait also gets the next character's questions as a control.
let questions
    (scenario: string)
    (story: string)
    (pages: Page list)
    (drawnCast: int -> string list option)
    (hasImage: string -> bool)
    =
    let world = Evolve.ofPages pages

    let portrayed =
        world.Characters.Values
        |> Seq.sortBy characterId
        |> Seq.filter (fun character -> hasImage (Illustrate.portraitPath character.Id))
        |> List.ofSeq

    let portraitQuestions =
        portrayed
        |> List.indexed
        |> List.collect (fun (index, character) ->
            let image = Illustrate.portraitPath character.Id
            let own = shownOf scenario story image None false character

            let control =
                match portrayed with
                | [] | [ _ ] -> []
                | _ ->
                    let other = portrayed[(index + 1) % portrayed.Length]
                    presentOf scenario story image None true other :: shownOf scenario story image None true other

            own @ control)

    let pageQuestions =
        pages
        |> List.filter (fun page -> hasImage (Illustrate.pagePath page.Number))
        |> List.collect (fun page ->
            let image = Illustrate.pagePath page.Number
            let atPage = Illustrate.worldAt pages page.Number

            let cast =
                match drawnCast page.Number with
                | Some ids -> ids |> List.choose (fun id -> World.tryCharacter (CharacterId id) atPage)
                | None -> castOf pages page.Number

            figuresOf scenario story image page.Number
            :: (cast
                |> List.collect (fun character ->
                    presentOf scenario story image (Some page.Number) false character
                    :: shownOf scenario story image (Some page.Number) false character)))

    portraitQuestions @ pageQuestions

// ---------- Asking ----------

/// Ask one question about a picture in the story folder: every option order, odds from the first token.
let ask (http: HttpClient) (settings: Llm.Settings) (storyFolder: string) (repeat: int) (question: Question) (ct: CancellationToken) =
    task {
        let png = File.ReadAllBytes(Path.Combine(storyFolder, question.Image.Replace('/', Path.DirectorySeparatorChar)))
        let stopwatch = Diagnostics.Stopwatch.StartNew()

        let! orders =
            question.Asked
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun text ->
                task {
                    let! odds, _ = Llm.firstWordOddsSeeing http settings "vision" Prompts.visionRule [ png ] text question.Answers ct
                    return odds
                })
            |> TaskSeq.toListAsync

        let answer = answerFromOdds question.Kind orders

        return
            { Repeat = repeat
              Question = question
              P = answer.P
              Count = answer.Count
              Odds = orders |> List.map (Option.defaultValue Map.empty)
              Seconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 3) }
    }

// ---------- Majority over repeats ----------

let private medianOf (values: float list) =
    match List.sort values with
    | [] -> None
    | sorted ->
        let middle = sorted.Length / 2
        Some(if sorted.Length % 2 = 1 then sorted[middle] else (sorted[middle - 1] + sorted[middle]) / 2.0)

/// A question's answer over its repeats: the median of the answered P(yes) (on the majority's side for an odd
/// number of repeats; a tie goes by the mean), the lower median of the counts. Unanswered when no repeat answered.
let majority (answers: Answer list) =
    { P = answers |> List.choose _.P |> medianOf
      Count =
        match answers |> List.choose _.Count |> List.sort with
        | [] -> None
        | counts -> Some counts[(counts.Length - 1) / 2] }

/// One answer per question (by key) from every repeat of a run, in first-asked order.
let majorities (judged: Judged list) =
    judged
    |> List.groupBy (fun line -> keyOf line.Question)
    |> List.map (fun (_, lines) -> (List.head lines).Question, majority (lines |> List.map answerOf))

// ---------- Metrics ----------

type CharacterRow =
    { Story: string
      Character: string
      Name: string
      Attributes: string list
      Portrait: Stats.Ratio
      Pages: Stats.Ratio
      Recognisable: Stats.Ratio }

type ImageMetrics =
    { Questions: int
      PortraitChecklist: Stats.Ratio
      PageChecklist: Stats.Ratio
      Recognisable: Stats.Ratio
      CastExact: Stats.Ratio
      CastFewer: Stats.Ratio
      CastMore: Stats.Ratio
      CastAccurate: Stats.Ratio
      PortraitToPage: Stats.Ratio
      JudgeFalseYesPresent: Stats.Ratio
      JudgeFalseYesShown: Stats.Ratio
      Unanswered: Stats.Ratio
      /// Unanswered at most 5% and the Present control's false yes at most 10% (docs/evals.md).
      Usable: bool }

let private ratioOf (isHit: 'a -> bool) (items: 'a list) =
    Stats.ratio (items |> List.filter isHit |> List.length) items.Length

let private onPage (question: Question) = question.Page.IsSome
let private onPortrait (question: Question) = question.Page.IsNone && not question.Control

/// A (page, cast member) slot: is the member recognisable? Present passes and at least half of their attributes
/// (rounded up) pass Shown on that page.
let private recognisable (answers: (Question * Answer) list) =
    let present =
        answers |> List.exists (fun (question, answer) -> question.Kind = Present && passes answer)

    let shown = answers |> List.filter (fun (question, _) -> question.Kind = Shown)
    let passing = shown |> List.filter (snd >> passes) |> List.length
    present && passing >= (shown.Length + 1) / 2

/// (story, page, character) -> that slot's Present and Shown answers.
let private slots (answers: (Question * Answer) list) =
    answers
    |> List.filter (fun (question, _) -> onPage question && not question.Control && question.Kind <> Figures)
    |> List.groupBy (fun (question, _) -> question.Story, question.Page, question.Character)

/// The metrics of docs/evals.md § 3 from one answer per question (one repeat, or the majority).
let score (answers: (Question * Answer) list) : ImageMetrics =
    let shownOnPortraits =
        answers |> List.filter (fun (question, _) -> onPortrait question && question.Kind = Shown)

    let shownOnPages =
        answers |> List.filter (fun (question, _) -> onPage question && question.Kind = Shown)

    let slotResults =
        slots answers |> List.map (fun ((story, page, _), slot) -> (story, page), recognisable slot)

    let figures =
        answers
        |> List.filter (fun (question, _) -> question.Kind = Figures)
        |> List.map (fun (question, answer) -> (question.Story, question.Page), answer.Count)
        |> Map.ofList

    // Pages with a cast: (cast size, every member recognisable, figure count).
    let castPages =
        slotResults
        |> List.groupBy fst
        |> List.map (fun (page, members) ->
            members.Length, members |> List.forall snd, figures.TryFind page |> Option.flatten)

    let counted = castPages |> List.choose (fun (size, _, count) -> count |> Option.map (fun count -> size, count))

    let portraitPasses =
        shownOnPortraits
        |> List.filter (snd >> passes)
        |> List.map (fun (question, _) -> question.Story, question.Character, question.Attribute)
        |> Set.ofList

    let onBoth =
        shownOnPages
        |> List.filter (fun (question, _) -> portraitPasses.Contains(question.Story, question.Character, question.Attribute))

    let controls kind =
        answers |> List.filter (fun (question, _) -> question.Control && question.Kind = kind)

    let unansweredRate = ratioOf (snd >> unanswered) answers
    let falseYesPresent = ratioOf (snd >> passes) (controls Present)

    { Questions = answers.Length
      PortraitChecklist = ratioOf (snd >> passes) shownOnPortraits
      PageChecklist = ratioOf (snd >> passes) shownOnPages
      Recognisable = ratioOf snd slotResults
      CastExact = ratioOf (fun (size, count) -> count = size) counted
      CastFewer = ratioOf (fun (size, count) -> count < size) counted
      CastMore = ratioOf (fun (size, count) -> count > size) counted
      CastAccurate =
        castPages
        |> ratioOf (fun (size, everyone, count) -> everyone && count |> Option.exists (fun count -> count >= size))
      PortraitToPage = ratioOf (snd >> passes) onBoth
      JudgeFalseYesPresent = falseYesPresent
      JudgeFalseYesShown = ratioOf (snd >> passes) (controls Shown)
      Unanswered = unansweredRate
      Usable =
        (unansweredRate.Of = 0 || unansweredRate.Rate <= 0.05)
        && (falseYesPresent.Of = 0 || falseYesPresent.Rate <= 0.10) }

/// Per character: portrait checklist, page checklist and recognisable slots.
let characters (answers: (Question * Answer) list) =
    let shown = answers |> List.filter (fun (question, _) -> question.Kind = Shown && not question.Control)

    let recognised =
        slots answers |> List.map (fun ((story, _, character), slot) -> (story, character), recognisable slot)

    shown
    |> List.groupBy (fun (question, _) -> question.Story, question.Character)
    |> List.map (fun ((story, character), rows) ->
        let first = fst (List.head rows)

        { Story = story
          Character = character |> Option.defaultValue ""
          Name = first.Name |> Option.defaultValue ""
          Attributes = rows |> List.choose (fun (question, _) -> question.Attribute) |> List.distinct
          Portrait = rows |> List.filter (fst >> onPortrait) |> ratioOf (snd >> passes)
          Pages = rows |> List.filter (fst >> onPage) |> ratioOf (snd >> passes)
          Recognisable = recognised |> List.filter (fun (slot, _) -> slot = (story, character)) |> ratioOf snd })
    |> List.sortBy (fun row -> row.Story, row.Character)

/// The page attributes that fail most often: (name, attribute, failed, asked).
let missedAttributes (answers: (Question * Answer) list) =
    answers
    |> List.filter (fun (question, _) -> onPage question && question.Kind = Shown && not question.Control)
    |> List.groupBy (fun (question, _) -> question.Name |> Option.defaultValue "", question.Attribute |> Option.defaultValue "")
    |> List.map (fun ((name, attribute), rows) ->
        {| Name = name
           Attribute = attribute
           Failed = rows |> List.filter (snd >> passes >> not) |> List.length
           Asked = rows.Length |})
    |> List.filter (fun row -> row.Failed > 0)
    |> List.sortByDescending (fun row -> row.Failed, row.Asked)
    |> List.truncate 20

// ---------- The judge's noise ----------

/// Over questions answered in at least two repeats: those whose pass/fail differs between repeats, and the largest
/// spread of P(yes).
let judgeNoise (judged: Judged list) =
    let repeated =
        judged
        |> List.groupBy (fun line -> keyOf line.Question)
        |> List.map (fun (key, lines) -> key, lines |> List.map answerOf |> List.filter (unanswered >> not))
        |> List.filter (fun (_, answers) -> answers.Length >= 2)

    let flipped (answers: Answer list) =
        let verdicts = answers |> List.map passes |> List.distinct
        verdicts.Length > 1 || (answers |> List.choose _.Count |> List.distinct |> List.length) > 1

    {| Flips = repeated |> ratioOf (snd >> flipped)
       FlippedKeys = repeated |> List.filter (snd >> flipped) |> List.map fst
       LargestSpread =
        repeated
        |> List.map (fun (_, answers) ->
            match answers |> List.choose _.P with
            | [] -> 0.0
            | ps -> List.max ps - List.min ps)
        |> List.fold max 0.0 |}

// ---------- Paired comparison ----------

/// The classes of questions compared pass for pass between draws.
type Class =
    | PagePresent
    | PageShown
    | PortraitShown
    /// The figure count is at least the cast size.
    | FiguresEnough

let classes = [ PagePresent; PageShown; PortraitShown; FiguresEnough ]

/// The pass/fail of every comparable question, by class and key, from one side's majority answers.
let verdicts (answers: (Question * Answer) list) : Map<Class * Key, bool> =
    let castSizes =
        answers
        |> List.filter (fun (question, _) -> onPage question && question.Kind = Present && not question.Control)
        |> List.countBy (fun (question, _) -> question.Story, question.Page)
        |> Map.ofList

    answers
    |> List.filter (snd >> unanswered >> not)
    |> List.choose (fun (question, answer) ->
        match question.Kind, question.Page, question.Control with
        | _, _, true -> None
        | Present, Some _, _ -> Some((PagePresent, keyOf question), passes answer)
        | Shown, Some _, _ -> Some((PageShown, keyOf question), passes answer)
        | Shown, None, _ -> Some((PortraitShown, keyOf question), passes answer)
        | Figures, page, _ ->
            castSizes.TryFind(question.Story, page)
            |> Option.map (fun size -> (FiguresEnough, keyOf question), answer.Count |> Option.exists (fun count -> count >= size))
        | Present, None, _ -> None)
    |> Map.ofList

/// Passes gained and lost going from `before` to `after`, per class, over questions both sides answered.
let pairs (before: Map<Class * Key, bool>) (after: Map<Class * Key, bool>) =
    classes
    |> List.map (fun cls ->
        let both =
            before
            |> Map.toList
            |> List.choose (fun ((c, key), was) ->
                if c = cls then after.TryFind(c, key) |> Option.map (fun now -> was, now) else None)

        cls,
        {| Gained = both |> List.filter (fun (was, now) -> not was && now) |> List.length
           Lost = both |> List.filter (fun (was, now) -> was && not now) |> List.length
           Paired = both.Length |})
    |> Map.ofList

type Call =
    | Better
    | Worse
    | Noise

/// docs/evals.md "Decisions": a change counts on a class only if its net gain against each baseline draw is larger
/// (in the same direction) than the absolute net gain between the baseline draws plus the judge's flips there.
let call (againstEach: int list) (betweenBaselines: int) (judgeFlips: int) =
    let bar = abs betweenBaselines + judgeFlips

    if not againstEach.IsEmpty && againstEach |> List.forall (fun net -> net > bar) then Better
    elif not againstEach.IsEmpty && againstEach |> List.forall (fun net -> net < -bar) then Worse
    else Noise

/// Flips between a run's repeats, per class (questions whose verdict differs between repeats).
let flipsByClass (judged: Judged list) =
    let flipped = (judgeNoise judged).FlippedKeys |> Set.ofList

    judged
    |> List.map (fun line -> line.Question, answerOf line)
    |> verdicts
    |> Map.toList
    |> List.filter (fun ((_, key), _) -> flipped.Contains key)
    |> List.countBy (fst >> fst)
    |> Map.ofList

// ---------- Calibration ----------

/// One question for Ryan to answer by eye (docs/evals.md "Calibration"). The judge's answer is not written here.
type CalibrationItem =
    { Run: string
      Scenario: string
      Story: string
      Image: string
      Character: string
      Name: string
      Attribute: string
      /// "yes", "no" or "unsure"; empty until answered.
      Answer: string }

/// 60 Shown questions from a judged run, chosen by a fixed hash: 20 on portraits and 40 on pages, half passing
/// and half failing by the judge's majority.
let calibrationSample (run: string) (answers: (Question * Answer) list) =
    let candidates =
        answers
        |> List.filter (fun (question, answer) -> question.Kind = Shown && not question.Control && not (unanswered answer))
        |> List.sortBy (fun (question, _) ->
            Illustrate.seedOf
                [ "calibration"
                  question.Scenario
                  question.Image
                  question.Character |> Option.defaultValue ""
                  question.Attribute |> Option.defaultValue "" ])

    let take (where: Question -> bool) (passing: bool) (count: int) =
        candidates
        |> List.filter (fun (question, answer) -> where question && passes answer = passing)
        |> List.truncate count

    [ take onPortrait true 10; take onPortrait false 10; take onPage true 20; take onPage false 20 ]
    |> List.concat
    |> List.map (fun (question, _) ->
        { Run = run
          Scenario = question.Scenario
          Story = question.Story
          Image = question.Image
          Character = question.Character |> Option.defaultValue ""
          Name = question.Name |> Option.defaultValue ""
          Attribute = question.Attribute |> Option.defaultValue ""
          Answer = "" })
    |> List.sortBy (fun item -> Illustrate.seedOf [ "order"; item.Scenario; item.Image; item.Character; item.Attribute ])

/// The judge against Ryan's answers, on the same images (unsure and unanswered left out).
let agreement (items: CalibrationItem list) (answers: (Question * Answer) list) =
    let judge =
        answers
        |> List.filter (fun (question, _) -> question.Kind = Shown && not question.Control)
        |> List.map (fun (question, answer) ->
            (question.Story, question.Image, question.Character |> Option.defaultValue "", question.Attribute |> Option.defaultValue ""),
            answer)
        |> Map.ofList

    let compared =
        items
        |> List.choose (fun item ->
            let ryan = item.Answer.Trim().ToLowerInvariant()

            match ryan, judge.TryFind(item.Story, item.Image, item.Character, item.Attribute) with
            | ("yes" | "no"), Some answer when not (unanswered answer) -> Some((ryan = "yes"), passes answer)
            | _ -> None)

    {| Agreement = compared |> ratioOf (fun (ryan, judged) -> ryan = judged)
       FalseYes = compared |> List.filter (fst >> not) |> ratioOf snd
       FalseNo = compared |> List.filter fst |> ratioOf (snd >> not) |}
