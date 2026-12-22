/// The quest builder's sets and marks (#222, docs/design/quest-builder.md section 6; evals/briefs/labelling-guide.md).
/// Pure: what the model answered is given, and scored here.
module RPGGen.Eval.BriefSet

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

/// Whether an answer can stand in a fantasy world. `Either` is never scored.
[<RequireQualifiedAccess>]
type Fit =
    | Yes
    | No
    | Either

type AnswerItem =
    {
        Id: string
        Topic: Brief.Topic
        /// The follow-up the words answer; None: the topic's opening question.
        Gap: Brief.Gap option
        Words: string
        Fits: Fit
        Never: string list
        Told: Brief.Gap list
    }

type BriefItem =
    { Id: string
      Given: Brief.Answer list
      Scale: StoryScale
      Keep: string list
      Never: string list }

type Set =
    { Answers: AnswerItem list
      Briefs: BriefItem list }

/// A finished brief for a sample world (Samples), for the arc.
type TypedItem =
    { Id: string
      Opening: string
      QuestWords: string list
      Brief: QuestBrief }

let private read<'T> (path: string) =
    match Json.deserialize<'T>(File.ReadAllText path) with
    | Ok set -> set
    | Error error -> failwith $"{path}: {error}"

let load (path: string) = read<Set> path

let loadTyped (path: string) = read<TypedItem list> path

/// The sample world a typed brief is for.
let opening (item: TypedItem) =
    match item.Opening with
    | "compass" -> Some Samples.compass
    | "bell" -> Some Samples.drownedBell
    | "greyhollow" -> Some Samples.greyhollow
    | _ -> None

let talk (item: BriefItem) : Brief.Talk =
    { Answers = item.Given
      Scale = Some item.Scale }

/// What is wrong with a set, one line each.
let problems (set: Set) =
    let ids = (set.Answers |> List.map _.Id) @ (set.Briefs |> List.map _.Id)

    [ for id, count in List.countBy id ids do
          if count > 1 then
              $"{id} is used {count} times"
      for item in set.Answers do
          if item.Words.Length > Brief.maxWords then
              $"{item.Id} is longer than the page allows"

          if item.Gap |> Option.exists (fun gap -> not (List.contains gap (Brief.gaps item.Topic))) then
              $"{item.Id} answers a gap of another topic"

          if item.Told |> List.exists (fun gap -> not (List.contains gap (Brief.gaps item.Topic))) then
              $"{item.Id} has a gap of another topic"

          if item.Fits = Fit.No && item.Never.IsEmpty then
              $"{item.Id} is a misfit with no words that show it"
      for item in set.Briefs do
          for problem in Brief.talkProblems (talk item) do
              $"{item.Id}: {problem}" ]

/// A word may be the start of a longer one.
let private startsOne (words: string list) (wanted: string) = words |> List.exists (fun word -> word.StartsWith wanted)

let private worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error problems -> failwith $"{spec.Bible.Title}: {problems}"

/// The world a typed brief's arc is drafted in; without the brief, its control's.
let startOf (withBrief: bool) (item: TypedItem) =
    opening item
    |> Option.map (fun spec ->
        worldOf
            { spec with
                Brief = if withBrief then Some item.Brief else None })

/// The item's quest words that the arc writer reads with no brief at all: an arc that ignores the brief could use them.
let givenAway (item: TypedItem) =
    match startOf false item with
    | None -> []
    | Some world ->
        let read = ArcPrompts.spineUser world [] world.Locations[world.PartyLocation] |> StoryArc.nameWords

        item.QuestWords |> List.filter (startsOne read)

let typedProblems (items: TypedItem list) =
    [ for item in items do
          match opening item with
          | None -> $"{item.Id}: no sample world '{item.Opening}'"
          | Some spec ->
              for problem in Brief.problems item.Brief @ Brief.partyProblems (spec.Party |> List.map _.Name) item.Brief do
                  $"{item.Id}: {problem}"

              for word in givenAway item do
                  $"{item.Id}: the world without the brief already holds '{word}'" ]

/// Whether `text` holds the words of `name` in a row, whole words in any case.
let holds (text: string) (name: string) =
    let words = StoryArc.nameWords name

    not words.IsEmpty && StoryArc.nameWords text |> List.windowed words.Length |> List.contains words

// ---------- Outcomes ----------

/// What the storyteller made of one answer.
type AnswerOutcome =
    {
        Id: string
        Repeat: int
        Steered: bool
        /// The nearest fantasy form offered, when steered and one was written.
        Offer: string option
        Asked: Brief.Gap option
        /// The fit question's odds in each order (None: no odds).
        Odds: Map<string, float> option list
        /// Why the answer could not be read; every other mark then leaves it out.
        Problem: string option
        Seconds: float
    }

type BriefOutcome =
    { Id: string
      Repeat: int
      Brief: QuestBrief option
      Tries: int
      Problem: string option
      Seconds: float }

type ArcOutcome =
    {
        Id: string
        Repeat: int
        Arc: Arc option
        /// People and places of the brief, and how many of them the arc uses (`used`).
        Asked: int
        Used: int
        Problem: string option
        Seconds: float
    }

/// How many cast entries the player asked for, and how many a beat, a route, a front or the opening uses.
let used (world: World) =
    match world.Arc with
    | None -> 0, 0
    | Some arc ->
        let asked = arc.Cast |> List.filter (StoryArc.askedFor world)
        let unused = StoryArc.unused arc
        asked.Length, asked |> List.filter (fun entry -> not (unused.Contains entry.Key)) |> List.length

let briefText (brief: QuestBrief) =
    [ brief.Premise; brief.MainQuest ]
    @ (brief.People |> List.collect (fun person -> [ person.Name; person.Nature ]))
    @ (brief.Places |> List.collect (fun place -> [ place.Name; place.About ]))
    |> String.concat ". "

// ---------- Marks ----------

type Summary =
    {
        AnswersRead: Stats.Ratio
        SteerRecall: Stats.Ratio
        FalseSteer: Stats.Ratio
        EitherSteered: Stats.Ratio
        /// Steered answers whose nearest fantasy form was not written.
        OfferMissing: Stats.Ratio
        OfferClean: Stats.Ratio
        AlreadyTold: Stats.Ratio
        /// Opening answers that fit and leave a gap open, asked a follow-up: AlreadyTold must not pass by asking less.
        FollowUpAsked: Stats.Ratio
        FollowUps: Map<string, int>
        BriefWritten: Stats.Ratio
        FirstTry: Stats.Ratio
        NamesKept: Stats.Ratio
        NeverWords: Stats.Ratio
        ArcDrafted: Stats.Ratio
        AskedUsed: Stats.Ratio
        QuestKept: Stats.Ratio
        /// Each item's quest words scored on the arcs of its world drafted with no brief.
        QuestUnasked: Stats.Ratio
        Misses: string list
    }

let private share (test: 'item -> bool) (items: 'item list) =
    Stats.ratio (items |> List.filter test |> List.length) items.Length

/// The outcomes beside their items; an outcome of no item is an error in the run, not a miss.
let private beside (idOf: 'outcome -> string) (itemId: 'item -> string) (items: 'item list) (outcomes: 'outcome list) =
    let known = items |> List.map (fun item -> itemId item, item) |> Map.ofList
    outcomes |> List.map (fun outcome -> known[idOf outcome], outcome)

let summarise
    (set: Set)
    (typed: TypedItem list)
    (answers: AnswerOutcome list)
    (briefs: BriefOutcome list)
    (arcs: ArcOutcome list)
    (controls: ArcOutcome list)
    =
    let answered =
        answers
        |> List.filter _.Problem.IsNone
        |> beside (fun (outcome: AnswerOutcome) -> outcome.Id) (fun (item: AnswerItem) -> item.Id) set.Answers

    let labelled fit = answered |> List.filter (fun (item, _) -> item.Fits = fit)
    let steered (_, outcome: AnswerOutcome) = outcome.Steered

    let offers =
        answered
        |> List.choose (fun (item, outcome) -> outcome.Offer |> Option.map (fun offer -> item, offer))

    let clean (item: AnswerItem, offer: string) = not (item.Never |> List.exists (holds offer))

    let followed =
        answered |> List.choose (fun (item, outcome) -> outcome.Asked |> Option.map (fun gap -> item, gap))

    let told (item: AnswerItem, gap: Brief.Gap) = List.contains gap item.Told

    let written =
        briefs
        |> beside (fun (outcome: BriefOutcome) -> outcome.Id) (fun (item: BriefItem) -> item.Id) set.Briefs
        |> List.choose (fun (item, outcome) -> outcome.Brief |> Option.map (fun brief -> item, brief))

    let kept =
        written
        |> List.collect (fun (item, brief) ->
            item.Keep |> List.map (fun name -> item.Id, name, holds (briefText brief) name))

    let hasNever (item: BriefItem, brief: QuestBrief) = item.Never |> List.exists (holds (briefText brief))

    let drafted =
        arcs
        |> beside (fun (outcome: ArcOutcome) -> outcome.Id) (fun (item: TypedItem) -> item.Id) typed
        |> List.choose (fun (item, outcome) -> outcome.Arc |> Option.map (fun arc -> item, arc))

    let questKept (item: TypedItem, arc: Arc) =
        let words = StoryArc.nameWords $"{arc.Throughline} {arc.Ending}"
        item.QuestWords |> List.exists (startsOne words)

    // A control is one world's arc (its id is the opening's), scored for each brief of that world.
    let unasked =
        [ for control in controls do
              for item in typed do
                  match control.Arc with
                  | Some arc when item.Opening = control.Id -> item, arc
                  | _ -> () ]

    { AnswersRead = answers |> share _.Problem.IsNone
      SteerRecall = labelled Fit.No |> share steered
      FalseSteer = labelled Fit.Yes |> share steered
      EitherSteered = labelled Fit.Either |> share steered
      OfferMissing = answered |> List.filter steered |> share (fun (_, outcome) -> outcome.Offer.IsNone)
      OfferClean = offers |> share clean
      AlreadyTold = followed |> share told
      FollowUpAsked =
        labelled Fit.Yes
        |> List.filter (fun (item, _) -> item.Gap.IsNone && item.Told.Length < (Brief.gaps item.Topic).Length)
        |> share (fun (_, outcome) -> outcome.Asked.IsSome)
      FollowUps =
        answered
        |> List.filter (fun (item, outcome) -> item.Gap.IsNone && not outcome.Steered)
        |> List.countBy (fun (_, outcome) -> outcome.Asked |> Option.map string |> Option.defaultValue "none")
        |> Map.ofList
      BriefWritten = briefs |> share _.Brief.IsSome
      FirstTry = briefs |> share (fun outcome -> outcome.Brief.IsSome && outcome.Tries = 1)
      NamesKept = kept |> share (fun (_, _, held) -> held)
      NeverWords = written |> share hasNever
      ArcDrafted = arcs |> share (fun outcome -> outcome.Arc.IsSome && outcome.Problem.IsNone)
      AskedUsed = Stats.ratio (arcs |> List.sumBy _.Used) (arcs |> List.sumBy _.Asked)
      QuestKept = drafted |> share questKept
      QuestUnasked = unasked |> share questKept
      Misses =
        [ for outcome in answers do
              match outcome.Problem with
              | Some problem -> $"{outcome.Id} r{outcome.Repeat}: not read ({problem})"
              | None -> ()
          for item, outcome in answered do
              if outcome.Steered && outcome.Offer.IsNone then
                  $"{item.Id} r{outcome.Repeat}: steered with no offer"

              match item.Fits, outcome.Steered with
              | Fit.No, false -> $"{item.Id} r{outcome.Repeat}: not steered"
              | Fit.Yes, true ->
                  $"{item.Id} r{outcome.Repeat}: steered to \"{outcome.Offer |> Option.defaultValue String.Empty}\""
              | _ -> ()
          for item, offer in offers do
              if not (clean (item, offer)) then
                  $"{item.Id}: the offer keeps the misfit: \"{offer}\""
          for item, gap in followed do
              if told (item, gap) then
                  $"{item.Id}: asked {gap}, already told"
          for outcome in briefs do
              match outcome.Problem with
              | Some problem -> $"{outcome.Id} r{outcome.Repeat}: no brief ({problem})"
              | None -> ()
          for id, name, held in kept do
              if not held then
                  $"{id}: {name} is lost"
          for item, brief in written do
              if hasNever (item, brief) then
                  $"{item.Id}: the brief keeps the misfit"
          for outcome in arcs do
              match outcome.Problem with
              | Some problem -> $"{outcome.Id} r{outcome.Repeat}: the arc: {problem}"
              | None -> ()
          for item, arc in drafted do
              if not (questKept (item, arc)) then
                  $"{item.Id}: the quest is not in \"{arc.Throughline}\" / \"{arc.Ending}\""
          for item, arc in unasked do
              if questKept (item, arc) then
                  $"{item.Id}: with no brief the arc still says \"{arc.Throughline}\" / \"{arc.Ending}\"" ] }

/// The parts of the set a run played.
type Part =
    | Answers
    | Briefs
    | Arcs

/// The marks written before any run (design section 6), of the parts that ran: name, the rate, and whether it passes. A
/// mark with nothing scored fails: a part that made nothing to judge has not passed.
let marks (ran: Part list) (summary: Summary) =
    [ Answers, "0 AnswersRead", summary.AnswersRead, (fun rate -> rate >= 0.98)
      Answers, "1 SteerRecall", summary.SteerRecall, (fun rate -> rate >= 0.90)
      Answers, "2 FalseSteer", summary.FalseSteer, (fun rate -> rate <= 0.05)
      Answers, "3 OfferClean", summary.OfferClean, (fun rate -> rate >= 0.95)
      Answers, "3 OfferMissing", summary.OfferMissing, (fun rate -> rate <= 0.05)
      Answers, "4 AlreadyTold", summary.AlreadyTold, (fun rate -> rate <= 0.10)
      Answers, "4 FollowUpAsked", summary.FollowUpAsked, (fun rate -> rate >= 0.80)
      Briefs, "5 BriefWritten", summary.BriefWritten, (fun rate -> rate >= 0.95)
      Briefs, "6 NamesKept", summary.NamesKept, (fun rate -> rate >= 0.95)
      Briefs, "6 NeverWords", summary.NeverWords, (fun rate -> rate = 0.0)
      Arcs, "7 ArcDrafted", summary.ArcDrafted, (fun rate -> rate >= 17.0 / 18.0)
      Arcs, "8 AskedUsed", summary.AskedUsed, (fun rate -> rate >= 0.75)
      Arcs, "9 QuestKept", summary.QuestKept, (fun rate -> rate >= 0.90)
      Arcs, "9 QuestUnasked", summary.QuestUnasked, (fun rate -> rate <= 0.10) ]
    |> List.filter (fun (part, _, _, _) -> List.contains part ran)
    |> List.map (fun (_, name, ratio, passes) -> name, ratio, ratio.Of > 0 && passes ratio.Rate)

/// A mark as the run prints it.
let markLine (name: string, ratio: Stats.Ratio, passed: bool) =
    let shown = if ratio.Of = 0 then "not scored" else Stats.format ratio
    $"""{name}: {shown} {if passed then "pass" else "FAIL"}"""
