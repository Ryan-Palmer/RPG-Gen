/// The speaker set (#46; docs/evals.md "Who speaks each quote"): frozen story pages with quoted lines, each line
/// labelled with who says it. The speaker question (SideQuestions.askSpeakers) is asked of each page as play asks it;
/// this module scores it (WrongVoice, RightVoice) and writes the run. The set changes only in a commit of its own.
module RPGGen.Eval.SpeakerSet

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// One page: everyone the players could see (asked about as play does, Speakers.talkers), and for each quotation, in order (Speakers.quotations: a word
/// quoted for its own sake too), a person's id, "narrator" (nobody outside the
/// party, or nobody known) or "either" (not judged).
type Item =
    { Source: string
      Party: CharacterId list
      People: Character list
      Narration: string
      Speakers: string list }

let narrator = "narrator"
let private either = "either"

let load (path: string) =
    File.ReadAllLines path
    |> List.ofArray
    |> List.map (Json.deserialize<Item> >> Result.defaultWith (fun error -> failwith $"{path}: {error}"))

/// What is wrong with an item: its labels do not match its quotes, or name nobody who could have spoken.
let problems (item: Item) =
    let quotes = (Speakers.quotations item.Narration).Length
    let known = narrator :: either :: (item.People |> List.map (_.Id >> Id.character))

    [ if quotes <> item.Speakers.Length then
          $"{item.Source}: {quotes} quotes, {item.Speakers.Length} labels"
      for label in item.Speakers do
          if not (List.contains label known) then
              $"{item.Source}: {label} is not one of its people" ]

/// One quote of one repeat: its label, whose voice it got, and the question's odds in each order (empty: not asked).
type Outcome =
    { Repeat: int
      Source: string
      Quote: string
      Label: string
      Given: string
      Odds: Map<string, float> option list }

let wrongVoice (outcome: Outcome) =
    outcome.Label <> either && outcome.Given <> narrator && outcome.Given <> outcome.Label

let private isTheirs (outcome: Outcome) = outcome.Label <> either && outcome.Label <> narrator

let run
    (odds:
        string -> string -> string list -> CancellationToken -> Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    items
    repeats
    =
    TaskSeq.ofList (List.allPairs [ 1..repeats ] items)
    |> TaskSeq.mapAsync (fun (repeat, item: Item) ->
        task {
            let! asked =
                SideQuestions.askSpeakers
                    odds
                    item.Party
                    (Speakers.talkers item.People)
                    item.Narration
                    CancellationToken.None

            return
                List.zip (Speakers.quotations item.Narration) item.Speakers
                |> List.map (fun (quote, label) ->
                    let odds, person =
                        asked
                        |> List.tryPick (fun (spoken, odds, person) ->
                            if spoken = quote then Some(odds, person) else None)
                        |> Option.defaultValue ([], None)

                    { Repeat = repeat
                      Source = item.Source
                      Quote = Speakers.text item.Narration quote
                      Label = label
                      Given = person |> Option.map (_.Id >> Id.character) |> Option.defaultValue narrator
                      Odds = odds })
        })
    |> TaskSeq.toListAsync
    |> fun outcomes ->
        task {
            let! outcomes = outcomes
            return List.concat outcomes
        }

/// One repeat's numbers. WrongVoice is out of Judged (mark 1, the gate); RightVoice out of Theirs (mark 2). Asked: the
/// judged quotes the question was asked about, the only ones that can be given a wrong voice (reported beside mark 1).
type Tally =
    { Repeat: int
      Judged: int
      Asked: int
      WrongVoice: int
      Theirs: int
      RightVoice: int
      Unanswered: int }

let tallies (outcomes: Outcome list) =
    outcomes
    |> List.groupBy _.Repeat
    |> List.map (fun (repeat, outcomes) ->
        let theirs = outcomes |> List.filter isTheirs
        let judged = outcomes |> List.filter (fun outcome -> outcome.Label <> either)

        { Repeat = repeat
          Judged = judged.Length
          Asked = judged |> List.filter (_.Odds >> List.isEmpty >> not) |> List.length
          WrongVoice = outcomes |> List.filter wrongVoice |> List.length
          Theirs = theirs.Length
          RightVoice = theirs |> List.filter (fun outcome -> outcome.Given = outcome.Label) |> List.length
          Unanswered = outcomes |> List.filter (_.Odds >> List.exists Option.isNone) |> List.length })

/// The run's files in `folder`: outcomes.jsonl (one per quote and repeat) and summary.json. Returns the tallies.
let write
    (folder: string)
    (runId: string)
    (set: string)
    (settings: 'settings)
    (model: 'model)
    (outcomes: Outcome list)
    =
    Directory.CreateDirectory folder |> ignore

    File.WriteAllLines(Path.Combine(folder, "outcomes.jsonl"), outcomes |> List.map Json.serialize)

    let tallies = tallies outcomes

    let report =
        {| RunId = runId
           Set = set
           Settings = settings
           Model = model
           Repeats = tallies |}

    File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
    tallies
