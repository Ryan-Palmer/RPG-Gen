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
    {
        Scenario: string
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
        Answers: string list
    }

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
    {
        Repeat: int
        Question: Question
        P: float option
        Count: int option
        /// The odds per option order, as read (empty when none came back).
        Odds: Map<string, float> list
        /// Why an order got no odds (LM Studio's status and reply); empty when every order answered.
        Errors: string list
        Seconds: float
    }

let answerOf (judged: Judged) = { P = judged.P; Count = judged.Count }

let unanswered (answer: Answer) = answer.P.IsNone && answer.Count.IsNone

/// A question passes when P(yes) >= 0.5.
let passes (answer: Answer) = answer.P |> Option.exists (fun p -> p >= 0.5)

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
    | Figures ->
        { P = None
          Count = countOf (List.tryHead orders |> Option.flatten) }
    | Present
    | Shown -> { P = yesOf orders; Count = None }

// ---------- Questions ----------

let private characterId (character: Character) = Id.character character.Id

let private yesNo (texts: string list -> string) = QuestionPrompts.yesNoOrders |> List.map texts

/// Is a Shown question about this attribute asked on this kind of image? Portrait-only attributes (small and facial
/// details, docs/evals.md "Portrait-only attributes") are not asked on pages.
let askedOn (onPage: bool) (attribute: string) = not (onPage && Checklist.portraitOnly attribute)

/// Is this question part of today's checklist? The same rule as `askedOn`, for answers saved before it: a judged
/// run from before can be scored as if the dropped page questions had never been asked (nothing is rewritten).
let onChecklist (question: Question) =
    question.Kind <> Shown
    || question.Control
    || question.Attribute |> Option.forall (askedOn question.Page.IsSome)

/// Every Shown question of a character on one image, each describing the figure by the other attributes (the
/// attributes asked about on a page leave out the portrait-only ones; the others still list all of them).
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
    |> List.filter (askedOn page.IsSome)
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
          Asked = yesNo (EvalPrompts.shownQuestion character.Name others page.IsNone attribute)
          Answers = [ "YES"; "NO" ] })

let private presentOf
    (scenario: string)
    (story: string)
    (image: string)
    (page: int option)
    (control: bool)
    (character: Character)
    =
    { Scenario = scenario
      Story = story
      Image = image
      Page = page
      Character = Some(characterId character)
      Name = Some character.Name
      Attribute = None
      Control = control
      Kind = Present
      Asked = yesNo (EvalPrompts.presentQuestion character.Name (Illustrate.looks character))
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
      Asked = [ EvalPrompts.figuresQuestion ]
      Answers = EvalPrompts.figureDigits }

/// A name without numbers, case or extra spaces ("Grey Wolf 2" = "grey wolf").
let private plainName (name: string) =
    Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), @"[\d\s]+", " ").Trim()

let private attributeSet (character: Character) =
    Checklist.attributes (Illustrate.looks character) |> List.map _.ToLowerInvariant() |> Set.ofList

/// The control for the portrait of `portrayed[index]`: the next portrayed character (in order, wrapping round) with
/// a different name and no attribute in common, whose honest answer on this portrait is NO. None if there is none.
let controlFor (portrayed: Character list) (index: int) =
    let owner = portrayed[index]

    [ 1 .. portrayed.Length - 1 ]
    |> List.map (fun step -> portrayed[(index + step) % portrayed.Length])
    |> List.tryFind (fun other ->
        plainName other.Name <> plainName owner.Name
        && Set.intersect (attributeSet other) (attributeSet owner) |> Set.isEmpty)

/// A page's cast in reference order, as Illustrate.page chooses it (code, from the pages up to that one).
let castOf (pages: Page list) (number: int) =
    let world = Illustrate.worldAt pages number

    pages
    |> List.tryFind (fun page -> page.Number = number)
    |> Option.map (fun page ->
        Illustrate.cast world (Illustrate.shotOf page world).Shot page.Cast |> Illustrate.seated number)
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
                match controlFor portrayed index with
                | Some other ->
                    presentOf scenario story image None true other :: shownOf scenario story image None true other
                | None -> []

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
let ask
    (http: HttpClient)
    (settings: Llm.Settings)
    (storyFolder: string)
    (repeat: int)
    (question: Question)
    (ct: CancellationToken)
    =
    task {
        let png =
            File.ReadAllBytes(Path.Combine(storyFolder, question.Image.Replace('/', Path.DirectorySeparatorChar)))

        let stopwatch = Diagnostics.Stopwatch.StartNew()

        let! orders =
            question.Asked
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun text ->
                task {
                    let! odds, _ =
                        Llm.firstWordOddsSeeing
                            http
                            settings
                            "vision"
                            EvalPrompts.visionRule
                            [ png ]
                            text
                            question.Answers
                            ct

                    return odds
                })
            |> TaskSeq.toListAsync

        let odds = orders |> List.map Result.toOption
        let answer = answerFromOdds question.Kind odds

        return
            { Repeat = repeat
              Question = question
              P = answer.P
              Count = answer.Count
              Odds = odds |> List.map (Option.defaultValue Map.empty)
              Errors =
                orders
                |> List.choose (function
                    | Error error -> Some error
                    | Ok _ -> None)
                |> List.distinct
              Seconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 3) }
    }


// ---------- A whole judge run ----------

/// A judge run stops after this many unanswered questions in a row (docs/evals.md, Noise).
let maxSilent = 20

/// Ask every question `repeats` times, in order, handing each answer to `record` as it comes (with its index in
/// `questions`). First the first question is asked once and not recorded: if it is unanswered nothing is asked
/// or recorded (a judge that cannot see, or LM Studio refusing logprobs with a picture). The run also stops after
/// `maxSilent` unanswered in a row. Returns the answers and, if it stopped, why.
let judgeAll
    (askOne: int -> Question -> Threading.Tasks.Task<Judged>)
    (record: int -> Judged -> unit)
    (repeats: int)
    (questions: Question list)
    =
    task {
        match questions with
        | [] -> return [], None
        | first :: _ ->
            let! probe = askOne 0 first

            if unanswered (answerOf probe) then
                let why =
                    if probe.Errors.IsEmpty then
                        "the odds were not on the answer words"
                    else
                        String.Join(" | ", probe.Errors)

                return [], Some $"the first question came back unanswered, so nothing was asked: {why}"
            else
                let! lines, _, stopped =
                    [ for repeat in 1..repeats do
                          for index, question in List.indexed questions -> repeat, index, question ]
                    |> TaskSeq.ofList
                    |> TaskSeq.foldAsync
                        (fun (lines: Judged list, silent: int, stopped: string option) (repeat, index, question) ->
                            task {
                                if stopped.IsSome then
                                    return lines, silent, stopped
                                else
                                    let! line = askOne repeat question
                                    record index line
                                    let silent = if unanswered (answerOf line) then silent + 1 else 0

                                    let stopped =
                                        if silent >= maxSilent then
                                            let errors = String.Join(" | ", line.Errors)
                                            Some $"{maxSilent} questions in a row came back unanswered: {errors}"
                                        else
                                            None

                                    return line :: lines, silent, stopped
                            })
                        ([], 0, None)

                return List.rev lines, stopped
    }

// ---------- Majority over repeats ----------

let private medianOf (values: float list) = if values.IsEmpty then None else Some(Stats.median values)

/// A question's answer over its repeats: the median of the P(yes) (on the majority's side for an odd number of
/// repeats; a tie goes by the mean), the lower median of the counts. Only when every repeat answered (#246, as the
/// story judge and the quiz since #236): with one unanswered, the answered ones may be an even count whose lower
/// middle would bias the verdict, and it would rest on fewer repeats than were asked. Otherwise unanswered.
let majority (answers: Answer list) =
    if answers.IsEmpty || answers |> List.exists unanswered then
        { P = None; Count = None }
    else
        { P = answers |> List.choose _.P |> medianOf
          Count =
            match answers |> List.choose _.Count |> List.sort with
            | [] -> None
            | counts -> Some counts[(counts.Length - 1) / 2] }

let private repeatsOf (judged: Judged list) = judged |> List.map _.Repeat |> List.distinct |> List.length

/// The questions of a run with at least one but not every repeat answered (a repeat never asked counts as not
/// answered, as in a run that stopped part-way): `majorities` leaves them unanswered (#246).
let incompleteQuestions (judged: Judged list) =
    let repeats = repeatsOf judged

    judged
    |> List.groupBy (fun line -> keyOf line.Question)
    |> List.filter (fun (_, lines) ->
        let answered = lines |> List.filter (answerOf >> unanswered >> not) |> List.length
        answered > 0 && answered < repeats)
    |> List.length

/// One answer per question (by key) from every repeat of a run, in first-asked order. A question missing from a
/// repeat is unanswered, like one that came back without an answer.
let majorities (judged: Judged list) =
    let repeats = repeatsOf judged

    judged
    |> List.groupBy (fun line -> keyOf line.Question)
    |> List.map (fun (_, lines) ->
        let answers = lines |> List.map answerOf

        (List.head lines).Question, if answers.Length < repeats then { P = None; Count = None } else majority answers)

// ---------- Metrics ----------

type CharacterRow =
    { Story: string
      Character: string
      Name: string
      Attributes: string list
      Portrait: Stats.Ratio
      Pages: Stats.Ratio
      Recognisable: Stats.Ratio }

/// Whether a run's checklist numbers are used (docs/evals.md; #236).
type Usability =
    | Usable
    /// Too many unanswered, the control says yes too often, or no Present control asked was answered.
    | NotUsable
    /// The set asks no Present control by design (the planted-faults set): the control cannot be read, so n/a.
    | NoControls

/// Whether a run's set asks controls (every set but the planted faults) or none by design.
type ControlDesign =
    | WithControls
    | NoControlsByDesign

type ImageMetrics =
    {
        Questions: int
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
        /// Unanswered at most 5%, and the Present control answered at least once with false yes at most 10% (docs/evals.md).
        /// NoControls for a set that asks no Present control (the planted-faults set).
        Usable: Usability
    }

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

/// The metrics of docs/evals.md § 3 from one answer per question (one repeat, or the majority), for a set of this
/// design: a set with controls that asks none (a subset with no portrait, a one-character story) is not usable; only a
/// set without controls by design reads n/a (#236).
let scoreWith (design: ControlDesign) (answers: (Question * Answer) list) : ImageMetrics =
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

    let counted =
        castPages |> List.choose (fun (size, _, count) -> count |> Option.map (fun count -> size, count))

    let portraitPasses =
        shownOnPortraits
        |> List.filter (snd >> passes)
        |> List.map (fun (question, _) -> question.Story, question.Character, question.Attribute)
        |> Set.ofList

    let onBoth =
        shownOnPages
        |> List.filter (fun (question, _) ->
            portraitPasses.Contains(question.Story, question.Character, question.Attribute))

    // Answered controls only: an unanswered control is no evidence, not an honest NO (#236).
    let controls kind =
        answers
        |> List.filter (fun (question, answer) -> question.Control && question.Kind = kind && not (unanswered answer))

    let presentControlsAsked =
        answers
        |> List.filter (fun (question, _) -> question.Control && question.Kind = Present)
        |> List.length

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
        if unansweredRate.Of = 0 || unansweredRate.Rate > 0.05 then NotUsable
        elif presentControlsAsked = 0 && design = NoControlsByDesign then NoControls
        elif falseYesPresent.Of > 0 && falseYesPresent.Rate <= 0.10 then Usable
        else NotUsable }

/// The metrics of a set with controls (every set but the planted faults).
let score (answers: (Question * Answer) list) : ImageMetrics = scoreWith WithControls answers

/// Per character: portrait checklist, page checklist and recognisable slots.
let characters (answers: (Question * Answer) list) =
    let shown = answers |> List.filter (fun (question, _) -> question.Kind = Shown && not question.Control)

    let recognised =
        slots answers
        |> List.map (fun ((story, _, character), slot) -> (story, character), recognisable slot)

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
    |> List.groupBy (fun (question, _) ->
        question.Name |> Option.defaultValue "", question.Attribute |> Option.defaultValue "")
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

/// The classes compared pass for pass between draws.
type Class =
    | PagePresent
    | PageShown
    | PortraitShown
    /// The figure count is at least the cast size (per page).
    | FiguresEnough
    /// Present and at least half the attributes shown (per page and cast member; keyed by its Present question).
    | Recognisable
    /// Every cast member recognisable and enough figures (per page; keyed by its Figures question).
    | CastAccurate

let classes = [ PagePresent; PageShown; PortraitShown; FiguresEnough; Recognisable; CastAccurate ]

/// The pass/fail of every comparable question, slot and page, by class and key, from one answer per question.
let verdicts (answers: (Question * Answer) list) : Map<Class * Key, bool> =
    let slotResults =
        slots answers
        |> List.choose (fun ((story, page, _), slot) ->
            slot
            |> List.tryFind (fun (question, _) -> question.Kind = Present)
            |> Option.map (fun (present, _) -> (story, page), present, recognisable slot))

    let castSizes = slotResults |> List.countBy (fun (page, _, _) -> page) |> Map.ofList

    let everyoneRecognisable =
        slotResults
        |> List.groupBy (fun (page, _, _) -> page)
        |> List.map (fun (page, members) -> page, members |> List.forall (fun (_, _, recognised) -> recognised))
        |> Map.ofList

    let perQuestion =
        answers
        |> List.filter (snd >> unanswered >> not)
        |> List.collect (fun (question, answer) ->
            match question.Kind, question.Page, question.Control with
            | _, _, true -> []
            | Present, Some _, _ -> [ (PagePresent, keyOf question), passes answer ]
            | Shown, Some _, _ -> [ (PageShown, keyOf question), passes answer ]
            | Shown, None, _ -> [ (PortraitShown, keyOf question), passes answer ]
            | Figures, page, _ ->
                match castSizes.TryFind(question.Story, page), answer.Count with
                | Some size, Some count ->
                    [ (FiguresEnough, keyOf question), count >= size
                      (CastAccurate, keyOf question), count >= size && everyoneRecognisable[(question.Story, page)] ]
                | _ -> []
            | Present, None, _ -> [])

    let perSlot =
        slotResults |> List.map (fun (_, present, recognised) -> (Recognisable, keyOf present), recognised)

    perQuestion @ perSlot |> Map.ofList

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
    /// A noise term was not measured (one baseline draw, or no run judged more than once): no call (#236).
    | Unmeasured

/// docs/evals.md "Decisions": a change counts on a class only if its net gain against each baseline draw is larger
/// (in the same direction) than the absolute net gain between the baseline draws plus the judge's flips there.
/// Either term None (not measured) gives no call: a bar of 0 would call a single gained question Better (#236).
let call (againstEach: int list) (betweenBaselines: int option) (judgeFlips: int option) =
    match betweenBaselines, judgeFlips with
    | Some between, Some flips when not againstEach.IsEmpty ->
        let bar = abs between + flips

        if againstEach |> List.forall (fun net -> net > bar) then Better
        elif againstEach |> List.forall (fun net -> net < -bar) then Worse
        else Noise
    | _ -> Unmeasured

/// Flips between a run's repeats, per class (questions whose verdict differs between repeats).
let flipsByClass (judged: Judged list) =
    judged
    |> List.groupBy _.Repeat
    |> List.collect (fun (_, lines) ->
        lines |> List.map (fun line -> line.Question, answerOf line) |> verdicts |> Map.toList)
    |> List.groupBy fst
    |> List.filter (fun (_, verdicts) -> (verdicts |> List.map snd |> List.distinct).Length > 1)
    |> List.countBy (fst >> fst)
    |> Map.ofList

// ---------- Calibration ----------

/// One question for Ryan to answer by eye (docs/evals.md "Calibration"). The judge's answer is not written here.
type CalibrationItem =
    {
        Run: string
        Scenario: string
        Story: string
        Image: string
        Character: string
        Name: string
        Attribute: string
        /// "yes", "no" or "unsure"; empty until answered.
        Answer: string
        /// A control (another character's attribute asked on this portrait; the honest answer is NO): it checks the
        /// labeller and is never scored against the judge. None in the first sample.
        Control: bool option
    }

/// A control question for the labeller (`images label`), not a question about the judge.
let isControl (item: CalibrationItem) = item.Control = Some true

/// What a calibration item asks, on which picture.
let calibrationKey (item: CalibrationItem) = item.Story, item.Image, item.Character, item.Attribute

/// The frozen sample and a later label file (`images label`) as one list: where the later file has an answer to the
/// same question, it replaces the earlier item, so no question is scored twice (the later file's unanswered items
/// carry nothing and are left out).
let mergeCalibration (frozen: CalibrationItem list) (later: CalibrationItem list) =
    let answered = later |> List.filter (fun item -> item.Answer.Trim() <> "")
    let replaced = answered |> List.map calibrationKey |> Set.ofList
    (frozen |> List.filter (calibrationKey >> replaced.Contains >> not)) @ answered

/// 60 Shown questions from a judged run, chosen by a fixed hash: 20 on portraits and 40 on pages, half passing
/// and half failing by the judge's majority.
let calibrationSample (run: string) (answers: (Question * Answer) list) =
    let candidates =
        answers
        |> List.filter (fun (question, answer) ->
            question.Kind = Shown && not question.Control && not (unanswered answer))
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
          Answer = ""
          Control = None })
    |> List.sortBy (fun item ->
        Illustrate.seedOf [ "order"; item.Scenario; item.Image; item.Character; item.Attribute ])

/// A pass at a YES threshold (docs/evals.md "A YES threshold in place of 0.5"); `passes` is the 0.5 case and is
/// what every metric uses.
let passesAt (threshold: float) (answer: Answer) = answer.P |> Option.exists (fun p -> p >= threshold)

/// A calibration item on a page about a portrait-only attribute: that question is now asked on the portrait, a
/// different picture, so Ryan's page answer does not apply (docs/evals.md "Portrait-only attributes").
let isMoved (item: CalibrationItem) = item.Image.StartsWith "pages/" && not (askedOn true item.Attribute)

/// The calibration items that moved from a page to a portrait, each with Ryan's page answer and the judge's answer
/// to the same attribute on the character's portrait (for information; the two are not compared).
let movedItems (items: CalibrationItem list) (answers: (Question * Answer) list) =
    let onPortrait =
        answers
        |> List.filter (fun (question, _) -> question.Kind = Shown && question.Page.IsNone && not question.Control)
        |> List.map (fun (question, answer) ->
            (question.Story, question.Character |> Option.defaultValue "", question.Attribute |> Option.defaultValue ""),
            answer)
        |> Map.ofList

    items
    |> List.filter isMoved
    |> List.map (fun item -> item, onPortrait.TryFind(item.Story, item.Character, item.Attribute))

/// Ryan's yes or no on each calibration item with the judge's answer to the same question (unsure and
/// unanswered left out; items whose question moved to the portrait left out; the labeller's controls left out).
let private compare (items: CalibrationItem list) (answers: (Question * Answer) list) =
    let items = items |> List.filter (fun item -> not (isMoved item || isControl item))

    let judge =
        answers
        |> List.filter (fun (question, _) -> question.Kind = Shown && not question.Control)
        |> List.map (fun (question, answer) ->
            (question.Story,
             question.Image,
             question.Character |> Option.defaultValue "",
             question.Attribute |> Option.defaultValue ""),
            answer)
        |> Map.ofList

    items
    |> List.choose (fun item ->
        let ryan = item.Answer.Trim().ToLowerInvariant()

        match ryan, judge.TryFind(item.Story, item.Image, item.Character, item.Attribute) with
        | ("yes" | "no"), Some answer when not (unanswered answer) -> Some(item, (ryan = "yes"), answer)
        | _ -> None)

let private scoreAt (threshold: float) (compared: (CalibrationItem * bool * Answer) list) =
    let judged = compared |> List.map (fun (_, ryan, answer) -> ryan, passesAt threshold answer)

    {| Agreement = judged |> ratioOf (fun (ryan, said) -> ryan = said)
       FalseYes = judged |> List.filter (fst >> not) |> ratioOf snd
       FalseNo = judged |> List.filter fst |> ratioOf (snd >> not) |}

/// The judge against Ryan's answers, on the same images (unsure and unanswered left out).
let agreement (items: CalibrationItem list) (answers: (Question * Answer) list) = compare items answers |> scoreAt 0.5

/// The thresholds tried: 0.05, 0.10, ... 0.95.
let thresholdGrid = [ 1..19 ] |> List.map (fun step -> float step / 20.0)

/// One threshold scored against Ryan's answers and the control questions (right answer NO).
type ThresholdRow =
    {
        Threshold: float
        Agreement: Stats.Ratio
        /// Ryan said no, the judge said yes.
        FalseYes: Stats.Ratio
        /// Ryan said yes, the judge said no.
        FalseNo: Stats.Ratio
        /// Shown control questions that pass / asked.
        ControlFalseYes: Stats.Ratio
    }

let thresholdRow (threshold: float) (items: CalibrationItem list) (answers: (Question * Answer) list) =
    let score = compare items answers |> scoreAt threshold

    let controls =
        answers
        |> List.filter (fun (question, answer) -> question.Kind = Shown && question.Control && not (unanswered answer))

    { Threshold = threshold
      Agreement = score.Agreement
      FalseYes = score.FalseYes
      FalseNo = score.FalseNo
      ControlFalseYes = controls |> ratioOf (snd >> passesAt threshold) }

/// What a judge that never says no would score on Ryan's answers: the share of them that are yes.
let alwaysYes (items: CalibrationItem list) (answers: (Question * Answer) list) =
    compare items answers |> ratioOf (fun (_, ryan, _) -> ryan)

/// Ryan's "no" answers that the judge also answered (the calibration's false-yes denominator).
let noAnswers (items: CalibrationItem list) (answers: (Question * Answer) list) =
    compare items answers |> List.filter (fun (_, ryan, _) -> not ryan) |> List.length

/// The labeller on the control questions (right answer NO): yes answers / yes and no answers.
let labellerFalseYes (items: CalibrationItem list) =
    items
    |> List.filter isControl
    |> List.map _.Answer.Trim().ToLowerInvariant()
    |> List.filter (fun answer -> answer = "yes" || answer = "no")
    |> ratioOf ((=) "yes")

/// The rule of docs/evals.md: thresholds whose control false yes is 5% or less (and measured), then the highest
/// agreement, then the nearest 0.50, then the higher.
let pickThreshold (rows: ThresholdRow list) =
    rows
    |> List.filter (fun row -> row.Agreement.Of > 0 && row.ControlFalseYes.Of > 0 && row.ControlFalseYes.Rate <= 0.05)
    |> List.sortBy (fun row -> -row.Agreement.Rate, abs (row.Threshold - 0.5), -row.Threshold)
    |> List.tryHead

type Verdict =
    | NoPick
    /// The gain is the threshold falling to the floor or to the always-yes score, not a better judge.
    | DoesNotWork of string
    /// Reported, not used: the unmet conditions.
    | ReportOnly of string list
    | Adopt

/// docs/evals.md: the pick is adopted only with at least 15 "no" answers and, on the whole sample, agreement of 80%
/// or more with false yes of 5% or less.
let verdict (noCount: int) (always: Stats.Ratio) (pick: ThresholdRow option) =
    match pick with
    | None -> NoPick
    | Some row when row.Threshold <= List.head thresholdGrid -> DoesNotWork "the pick is the lowest threshold tried"
    | Some row when row.Agreement.Hits <= always.Hits + 1 ->
        DoesNotWork "the pick is within one question of a judge that always says yes"
    | Some row ->
        let unmet =
            [ if noCount < 15 then
                  $"only {noCount} no answers (15 needed)"
              if row.Agreement.Rate < 0.8 then
                  "agreement below 80%"
              if row.FalseYes.Of > 0 && row.FalseYes.Rate > 0.05 then
                  "false yes above 5%" ]

        if unmet.IsEmpty then Adopt else ReportOnly unmet

/// Agreement per character and attribute at a threshold, worst first (more questions first on a tie).
let byAttribute (threshold: float) (items: CalibrationItem list) (answers: (Question * Answer) list) =
    compare items answers
    |> List.groupBy (fun (item, _, _) -> item.Name, item.Attribute)
    |> List.map (fun ((name, attribute), group) ->
        let score = scoreAt threshold (group)

        {| Name = name
           Attribute = attribute
           Agreement = score.Agreement
           FalseNo = score.FalseNo
           FalseYes = score.FalseYes |})
    |> List.sortBy (fun row -> row.Agreement.Rate, -row.Agreement.Of, row.Name, row.Attribute)
