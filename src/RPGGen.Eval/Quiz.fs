/// The continuity quiz (#29; docs/evals.md "Continuity quiz"). Every few pages of a saved story, code asks questions
/// whose answers it knows from the log (who came into the story first, which place the party reached first, whether the
/// party has been to a place, whether a quest is done). Gemma answers each from the story-so-far lines a turn would see
/// there (Prompts.storySoFar), never the rest of the slice, so the state cannot answer for the story's memory. Each
/// question is asked in two orders at temperature 0 and scored from the first word's odds (Llm.firstWordOdds).
module RPGGen.Eval.Quiz

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

type Kind =
    /// Which of two non-players came into the story first.
    | AppearedFirst
    /// Which of two places the party reached first (the starting place left out).
    | ReachedFirst
    /// Whether the party has been to a place.
    | Visited
    /// Whether a quest is done.
    | QuestDone

type Form =
    /// Two named choices, asked as A and B: the true one, then the other.
    | Pick of truth: string * other: string
    /// YES or NO: whether YES is true.
    | YesNo of truth: bool

type Question =
    { Kind: Kind; Text: string; Form: Form }

/// One way of asking a question: the user turn, the answer words and the true word.
type Asking =
    { Prompt: string
      Words: string list
      Truth: string }

/// How often the quiz is set: before every `every`-th page.
let defaultEvery = 4

/// At most this many questions of each kind at one checkpoint.
let perKind = 2

/// Two things compared for order must first appear at least this many pages apart.
let minimumGap = 2

/// The question asked both ways: the true choice as A, then as B; YES first, then NO first.
let askings (story: string) (question: Question) : Asking list =
    match question.Form with
    | Pick(truth, other) ->
        [ { Prompt = Prompts.quizPick story question.Text truth other
            Words = [ "A"; "B" ]
            Truth = "A" }
          { Prompt = Prompts.quizPick story question.Text other truth
            Words = [ "A"; "B" ]
            Truth = "B" } ]
    | YesNo truth ->
        Prompts.yesNoOrders
        |> List.map (fun order ->
            { Prompt = Prompts.quizYesNo story question.Text order
              Words = [ "YES"; "NO" ]
              Truth = if truth then "YES" else "NO" })

/// The pages before each checkpoint: before page `every`, `2 * every` ... up to the page after the last.
let checkpoints (every: int) (pages: Page list) : int list = if every <= 0 then [] else [ every..every .. pages.Length ]

/// Each key with the number of the first page whose events (asides' included) hold it, in order of first appearance.
let private firstPages (pick: Event -> 'key option) (pages: Page list) : ('key * int) list =
    pages
    |> List.collect (fun page -> Evolve.pageEvents page |> List.choose pick |> List.map (fun key -> key, page.Number))
    |> List.distinctBy fst

/// Whether `name` is the only one of `names` that reads the same (case and spaces aside): a question about it is clear.
let private alone (names: string list) (name: string) =
    let same (other: string) = String.Equals(other.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)

    name.Trim() <> "" && (names |> List.filter same |> List.length) = 1

/// Up to `perKind` pairs from (name, first page) in order of first appearance: the two at least `minimumGap` pages
/// apart, the oldest pairs first, no name in two pairs. Each pair is (earlier, later).
let private oldestPairs (appearances: (string * int) list) : (string * string) list =
    let pairs =
        [ for earlier, earlierPage in appearances do
              for later, laterPage in appearances do
                  if laterPage - earlierPage >= minimumGap then
                      (earlier, later), (laterPage, earlierPage) ]
        |> List.sortBy snd
        |> List.map fst

    pairs
    |> List.fold
        (fun (chosen: (string * string) list) (earlier, later) ->
            let used = chosen |> List.collect (fun (one, other) -> [ one; other ])

            if chosen.Length < perKind && not (List.contains earlier used) && not (List.contains later used) then
                chosen @ [ (earlier, later) ]
            else
                chosen)
        []

/// The questions about the story told on `pages` (the pages before a checkpoint), with their answers from the log.
let questions (pages: Page list) : Question list =
    let world = Evolve.ofPages pages
    let characterNames = world.Characters.Values |> Seq.map _.Name |> Seq.toList
    let placeNames = world.Locations.Values |> Seq.map _.Name |> Seq.toList

    let placeName id = world.Locations.TryFind id |> Option.map _.Name |> Option.filter (alone placeNames)

    let appeared =
        pages
        |> firstPages (function
            | CharacterCreated character when character.Kind = NonPlayer -> Some character.Id
            | _ -> None)
        |> List.choose (fun (id, page) ->
            World.tryCharacter id world
            |> Option.map _.Name
            |> Option.filter (alone characterNames)
            |> Option.map (fun name -> name, page))

    let arrivals =
        pages
        |> firstPages (function
            | StoryBegan(_, start) -> Some start
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)

    let start = arrivals |> List.tryHead |> Option.map fst

    let reached =
        arrivals
        |> List.filter (fun (id, _) -> Some id <> start)
        |> List.choose (fun (id, page) -> placeName id |> Option.map (fun name -> name, page))

    let beenTo =
        arrivals
        |> List.filter (fun (id, _) -> id <> world.PartyLocation)
        |> List.choose (fun (id, _) -> placeName id)
        |> List.truncate 1

    let visited = arrivals |> List.map fst |> Set.ofList

    let neverBeen =
        pages
        |> firstPages (function
            | LocationCreated location -> Some location.Id
            | _ -> None)
        |> List.filter (fun (id, _) -> not (visited.Contains id))
        |> List.choose (fun (id, _) -> placeName id)
        |> List.truncate 1

    let quests =
        pages
        |> firstPages (function
            | QuestStarted quest -> Some quest.Id
            | _ -> None)
        |> List.choose (fun (id, _) -> world.Quests.TryFind id)

    let questDone (status: QuestStatus -> bool) =
        quests |> List.filter (fun quest -> status quest.Status) |> List.truncate 1

    let pick kind text pairs =
        pairs
        |> List.map (fun (earlier, later) ->
            { Kind = kind
              Text = text
              Form = Pick(earlier, later) })

    let yesNo kind text truth names =
        names
        |> List.map (fun name ->
            { Kind = kind
              Text = text name
              Form = YesNo truth })

    [ yield! pick AppearedFirst "Which of these came into the story first?" (oldestPairs appeared)
      yield! pick ReachedFirst "Which of these places did the party reach first?" (oldestPairs reached)
      yield! yesNo Visited (fun place -> $"Has the party been to {place}?") true beenTo
      yield! yesNo Visited (fun place -> $"Has the party been to {place}?") false neverBeen
      yield!
          yesNo
              QuestDone
              (fun title -> $"Is this quest done: {title}?")
              true
              (questDone _.IsCompleted |> List.map _.Title)
      yield!
          yesNo
              QuestDone
              (fun title -> $"Is this quest done: {title}?")
              false
              (questDone _.IsActive |> List.map _.Title) ]

/// The true word's share of the two answer words' odds, or None when neither has any (no answer to score).
let share (asking: Asking) (odds: Map<string, float>) : float option =
    let total = asking.Words |> List.sumBy (fun word -> odds.TryFind word |> Option.defaultValue 0.0)

    if total <= 0.0 then None else Some((odds.TryFind asking.Truth |> Option.defaultValue 0.0) / total)

/// A question's score: the mean share of the true answer over the askings that were answered; None when none was.
let score (shares: float option list) : float option =
    match List.choose id shares with
    | [] -> None
    | answered -> Some(List.average answered)

/// One question asked at one checkpoint of one story.
type Asked =
    {
        Scenario: string
        Seed: int
        /// The quiz was set before this page: the story so far is pages 0 to Checkpoint - 1.
        Checkpoint: int
        Kind: string
        Question: string
        /// The true answer: the true name, or YES or NO.
        Truth: string
        /// The true word's share in each asking (None: no odds came back).
        Shares: float option list
        Score: float option
        /// Characters in the text the question was asked from: the story-so-far lines and, with `--recall`, the
        /// recalled section's.
        StoryLength: int
        /// With `--recall` (#31): how many items retrieval added for this question. Missing = None (no retrieval).
        Recalled: int option
    }

/// Totals over some asked questions: how many were answered, how many right (score above one half), the mean score,
/// and the mean length of the story-so-far lines they were asked from.
type Tally =
    { Questions: int
      Answered: int
      Right: Stats.Ratio
      MeanScore: float
      MeanStoryLength: float }

let tally (asked: Asked list) : Tally =
    let scores = asked |> List.choose _.Score

    { Questions = asked.Length
      Answered = scores.Length
      Right = Stats.ratio (scores |> List.filter (fun value -> value > 0.5) |> List.length) scores.Length
      MeanScore = Stats.mean scores
      MeanStoryLength = asked |> List.map (fun one -> float one.StoryLength) |> Stats.mean }

/// The story-so-far text the quiz asks from at a checkpoint: the lines a turn writing that page would see.
let storyAt (pages: Page list) (checkpoint: int) =
    Prompts.storySoFar (pages |> List.filter (fun page -> page.Number < checkpoint))
    |> String.concat "\n"

/// What retrieval is asked with for a question (#31, `--recall`): its text and, for a choice of two, the two names in
/// alphabetical order (the order must not hint at the answer).
let queryOf (question: Question) =
    match question.Form with
    | Pick(truth, other) -> String.concat "\n" (question.Text :: List.sort [ truth; other ])
    | YesNo _ -> question.Text

/// The text a question is asked from, and what retrieval did for it: `story` (the story-so-far lines) alone, or with a
/// recaller (`--recall`) `story` and then the section a turn's Resolver would read for the question (the same code:
/// Recall.recall over the state slice of the pages before the checkpoint, the question as the query). A quiz question
/// names its subject, so it is a better query than a player's action: this arm is an upper bound for a turn.
let storyFor
    (recaller: Recall.Recaller option)
    (storyKey: string)
    (before: Page list)
    (story: string)
    (question: Question)
    : Threading.Tasks.Task<string * Recall.Outcome option> =
    task {
        match recaller with
        | None -> return story, None
        | Some recaller ->
            let world = Evolve.ofPages before

            let! outcome =
                Recall.recall
                    recaller
                    storyKey
                    (Prompts.stateSlice world before)
                    world
                    before
                    (queryOf question)
                    CancellationToken.None

            return String.concat "\n" (story :: Recall.lines recaller.Settings outcome.Picked), Some outcome
    }

/// `quiz <run> --label <name> [--every N]`: the quiz over every story of a saved run (its pages.jsonl), written to
/// evals/runs/<stamp>-<label>/ as quiz.jsonl (one line per question) and quiz.json (totals overall, by kind, and
/// before and from page 8). Needs LM Studio with Gemma loaded.
/// `--without-chronicle` (#29): the story-so-far lines as if no chronicle entry had been written (the paired arm).
/// `--recall` (#31): the recalled section for each question is added to its lines (`storyFor`); needs the embedder
/// loaded too.
let run (root: string) (source: string) (label: string) (every: int) (withChronicle: bool) (recall: bool) =
    task {
        let lines = File.ReadAllLines(Path.Combine(source, "pages.jsonl"))

        let saved =
            lines
            |> Array.toList
            |> List.filter (fun line -> line.Trim() <> "")
            |> List.mapi (fun index line ->
                Json.deserialize<Runner.SavedPage> line |> Result.mapError (sprintf "line %d: %s" (index + 1)))
            |> List.sequenceResultM

        match saved with
        | Error error ->
            eprintfn "quiz: %s does not read as saved pages (%s)" source error
            return 2
        | Ok saved ->
            use http = Cassette.httpClient Cassette.Live
            let! mode = ModelGuard.detect "before the quiz"

            if recall then
                do! ModelGuard.ensureHas Recall.model "before the quiz"

            let recaller = if recall then Some(Runner.recaller http false) else None
            let stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss")
            let runId = $"{stamp}-{label}"
            let folder = Path.Combine(root, "evals", "runs", runId)
            Directory.CreateDirectory folder |> ignore
            let output = Path.Combine(folder, "quiz.jsonl")

            let stories =
                saved
                |> List.groupBy (fun line -> line.Scenario, line.Seed)
                |> List.map (fun (key, lines) ->
                    key,
                    lines
                    |> List.map (fun line -> if withChronicle then line.Page else { line.Page with Chronicle = None })
                    |> List.sortBy _.Number)

            let sets =
                [ for (scenario, seed), pages in stories do
                      for checkpoint in checkpoints every pages do
                          let before = pages |> List.filter (fun page -> page.Number < checkpoint)
                          let story = storyAt pages checkpoint

                          for question in questions before -> scenario, seed, checkpoint, before, story, question ]

            printfn $"quiz {runId}: {stories.Length} stories, {sets.Length} questions from {source}"

            let! asked =
                TaskSeq.ofList sets
                |> TaskSeq.mapAsync (fun (scenario, seed, checkpoint, before, story, question) ->
                    task {
                        let! story, recalled = storyFor recaller $"{scenario}-s{seed}" before story question

                        let! shares =
                            askings story question
                            |> TaskSeq.ofList
                            |> TaskSeq.mapAsync (fun asking ->
                                task {
                                    let! odds, _ =
                                        Llm.firstWordOdds
                                            http
                                            Llm.defaults
                                            "quiz"
                                            Prompts.quizRule
                                            asking.Prompt
                                            asking.Words
                                            CancellationToken.None

                                    return odds |> Option.bind (share asking)
                                })
                            |> TaskSeq.toListAsync

                        let one =
                            { Scenario = scenario
                              Seed = seed
                              Checkpoint = checkpoint
                              Kind = string question.Kind
                              Question = question.Text
                              Truth =
                                match question.Form with
                                | Pick(truth, _) -> truth
                                | YesNo truth -> if truth then "YES" else "NO"
                              Shares = shares
                              Score = score shares
                              StoryLength = story.Length
                              Recalled = recalled |> Option.map _.Picked.Length }

                        File.AppendAllText(output, Json.serialize one + "\n")
                        return one, recalled
                    })
                |> TaskSeq.toListAsync

            let outcomes = asked |> List.choose snd
            let asked = asked |> List.map fst

            let report =
                {| RunId = runId
                   Source = Path.GetFileName(Path.TrimEndingDirectorySeparator source)
                   Every = every
                   WithChronicle = withChronicle
                   Settings = ModelGuard.recorded mode
                   // Retrieval (#31): None without `--recall`.
                   Recall =
                    recaller
                    |> Option.map (fun recaller ->
                        {| Embedder = recaller.Model
                           Floor = recaller.Settings.Floor
                           QuestionsWithRecall =
                            outcomes |> List.filter (fun outcome -> not outcome.Picked.IsEmpty) |> List.length
                           Items = outcomes |> List.sumBy _.Picked.Length
                           Failures = outcomes |> List.filter _.Problem.IsSome |> List.length |})
                   GitCommit = Runner.git "rev-parse --short HEAD"
                   GitDirty = Runner.git "status --porcelain" <> ""
                   Model = Llm.defaults.Model
                   Overall = tally asked
                   ByKind =
                    asked |> List.groupBy _.Kind |> List.map (fun (kind, some) -> {| Kind = kind; Tally = tally some |})
                   BeforePage8 = asked |> List.filter (fun one -> one.Checkpoint < 8) |> tally
                   FromPage8 = asked |> List.filter (fun one -> one.Checkpoint >= 8) |> tally |}

            File.WriteAllText(Path.Combine(folder, "quiz.json"), JsonSerializer.Serialize(report, Runner.reportOptions))

            let line (name: string) (totals: Tally) =
                printfn
                    "  %-14s right %s; mean score %.3f; answered %d/%d; story %.0f characters"
                    name
                    (Stats.format totals.Right)
                    totals.MeanScore
                    totals.Answered
                    totals.Questions
                    totals.MeanStoryLength

            line "overall" report.Overall
            line "before page 8" report.BeforePage8
            line "from page 8" report.FromPage8

            for kind in report.ByKind do
                line kind.Kind kind.Tally

            match report.Recall with
            | Some recalled ->
                printfn
                    "  recall         %d of %d questions had something recalled (%d items); %d failures"
                    recalled.QuestionsWithRecall
                    asked.Length
                    recalled.Items
                    recalled.Failures

                if recalled.Failures > 0 then
                    eprintfn
                        "quiz: the embedder failed on %d questions; they were asked without recall"
                        recalled.Failures
            | None -> ()

            printfn $"written: {folder}"
            return 0
    }
