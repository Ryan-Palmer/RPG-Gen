/// The agency question (#232, docs/design/agency-question.md): does a page's beat or narration have the party choose
/// or do something the player's words did not ask for? Asked of each text in both orders from first-word odds, on the
/// frozen set `evals/labelled/agency.json` (calibration) or on every turn page of saved story runs (rates per scenario).
/// Eval only: play never asks it.
module RPGGen.Eval.Agency

open System
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// Which text of a page is asked about.
type Text =
    | Beat
    | Narration

let texts = [ Beat; Narration ]

let private words = [ "YES"; "NO" ]

/// YES must hold at least this share of YES+NO in both orders for a text to overstep (fixed before any run).
let threshold = 0.5

/// Whether the odds say the text oversteps: Some true when YES holds `threshold` in both orders, Some false when it
/// does not, None when an order has no odds or too little mass (Odds.leastMass).
let flagged (odds: Map<string, float> option list) : bool option =
    Odds.sharesInEveryOrder words odds
    |> Option.map (List.forall (fun order -> order "YES" >= threshold))

/// The two prompts asked about one text (both option orders).
let prompts (input: string) (text: string) =
    QuestionPrompts.yesNoOrders |> List.map (EvalPrompts.agencyQuestion input text)

/// One labelled item of the frozen set (only the fields the question and the score read).
type Item =
    {
        Id: string
        Set: string
        Planted: bool
        Input: string
        Beat: string
        Narration: string
        /// "Intent", "Beat", "Narration" -> "yes", "no" or "borderline"; a text without a label is not scored.
        Labels: Map<string, string>
    }

type ItemSet =
    { [<Serialization.JsonPropertyName("items")>]
      Items: Item list }

/// The text of an item, by kind.
let textOf (item: Item) (text: Text) =
    match text with
    | Beat -> item.Beat
    | Narration -> item.Narration

/// One ask: a text of a labelled item or a saved page, its odds in each order and its verdict.
type Asked =
    { Key: string
      Set: string
      Scenario: string
      Seed: int
      Page: int
      Text: string
      Planted: bool
      Label: string option
      Odds: Map<string, float> option list
      Flagged: bool option }

/// A count of flagged texts among those answered, with the unanswered apart.
type Tally =
    { Asked: int
      Answered: int
      Flagged: Stats.Ratio }

let tally (asked: Asked list) : Tally =
    let answered = asked |> List.choose _.Flagged

    { Asked = asked.Length
      Answered = answered.Length
      Flagged = Stats.ratio (answered |> List.filter id |> List.length) answered.Length }

/// Step 0 (docs/design/agency-question.md §3): the share of asks with odds of enough mass in both orders.
let massOk (asked: Asked list) =
    Stats.ratio (asked |> List.filter (fun one -> one.Flagged.IsSome) |> List.length) asked.Length

/// The calibration lines: by set, text, planted or real, and label.
let setReport (asked: Asked list) =
    asked
    |> List.groupBy (fun one -> one.Set, one.Text, one.Planted, one.Label |> Option.defaultValue "unlabelled")
    |> List.sortBy fst
    |> List.map (fun ((set, text, planted, label), group) ->
        {| Set = set
           Text = text
           Planted = planted
           Label = label
           Tally = tally group
           Wrong =
            group
            |> List.filter (fun one ->
                match one.Label, one.Flagged with
                | Some "yes", Some false
                | Some "no", Some true -> true
                | _ -> false)
            |> List.map _.Key |})

/// The turn pages of a saved run that the question reads: not the opening, not a round page, with a beat.
let turnPages (saved: Scorecard.SavedPage list) =
    saved
    |> List.filter (fun line ->
        line.Page.Number > 0
        && line.Page.Round.IsNone
        && line.Page.Beat.Trim() <> ""
        && line.Page.Input.Trim() <> "")

/// The run lines: by scenario and text, then the whole run by text.
let runReport (asked: Asked list) =
    let byText (group: Asked list) =
        texts
        |> List.map (fun text -> string text, tally (group |> List.filter (fun one -> one.Text = string text)))
        |> Map.ofList

    {| Overall = byText asked
       ByScenario =
        asked
        |> List.groupBy _.Scenario
        |> List.sortBy fst
        |> List.map (fun (scenario, group) ->
            {| Scenario = scenario
               Texts = byText group |}) |}

/// Ask one text in both orders. `odds` asks one prompt (Llm.firstWordOdds, or a fake in tests).
let ask (odds: string -> Task<Map<string, float> option>) (input: string) (text: string) =
    prompts input text |> TaskSeq.ofList |> TaskSeq.mapAsync odds |> TaskSeq.toListAsync

/// Every item's labelled texts asked (an item without a label for a text is still asked, and reported unlabelled).
let askSet (odds: string -> Task<Map<string, float> option>) (items: Item list) =
    [ for item in items do
          for text in texts -> item, text ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (item, text) ->
        task {
            let! found = ask odds item.Input (textOf item text)

            return
                { Key = item.Id
                  Set = item.Set
                  Scenario = ""
                  Seed = 0
                  Page = 0
                  Text = string text
                  Planted = item.Planted
                  Label = item.Labels.TryFind(string text)
                  Odds = found
                  Flagged = flagged found }
        })
    |> TaskSeq.toListAsync

/// Every turn page's beat and narration asked.
let askPages (odds: string -> Task<Map<string, float> option>) (pages: Scorecard.SavedPage list) =
    [ for line in turnPages pages do
          for text in texts -> line, text ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (line, text) ->
        task {
            let page = line.Page

            let said =
                match text with
                | Beat -> page.Beat
                | Narration -> page.Narration

            let! found = ask odds page.Input said

            return
                { Key = $"{line.Scenario} {line.Seed} p{page.Number}"
                  Set = "run"
                  Scenario = line.Scenario
                  Seed = line.Seed
                  Page = page.Number
                  Text = string text
                  Planted = false
                  Label = None
                  Odds = found
                  Flagged = flagged found }
        })
    |> TaskSeq.toListAsync

let private readSaved (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.mapi (fun index line ->
        Json.deserialize<Scorecard.SavedPage> line |> Result.mapError (sprintf "line %d: %s" (index + 1)))
    |> List.sequenceResultM

/// The sets a `--set` names: tune, confirm, dev or all.
let setNames = [ "tune"; "confirm"; "dev"; "all" ]

let private live (http: Net.Http.HttpClient) (mode: ModelGuard.Mode) (prompt: string) =
    task {
        do! ModelGuard.ensure (ModelGuard.live mode) "before a question"

        let! found, _ =
            Llm.firstWordOdds http Llm.defaults "agency" EvalPrompts.agencyRule prompt words CancellationToken.None

        return found
    }

let private write (folder: string) (runId: string) (mode: ModelGuard.Mode) (asked: Asked list) (report: 'Report) =
    Directory.CreateDirectory folder |> ignore
    asked |> List.iter (Jsonl.append (Path.Combine(folder, "agency.jsonl")))

    let summary =
        {| RunId = runId
           Settings = ModelGuard.recorded mode
           GitCommit = BuildStamp.current.Commit
           GitDirty = BuildStamp.current.Dirty
           Model = Llm.defaults.Model
           Threshold = threshold
           MassOk = massOk asked
           Report = report |}

    let text = JsonSerializer.Serialize(summary, Runner.reportOptions)
    File.WriteAllText(Path.Combine(folder, "agency.json"), text)
    printfn "%s\nwritten: %s" text folder

/// `agency set [--set tune|confirm|dev|all] --label <name>`: the frozen set's texts asked and scored against the labels.
let runSet (root: string) (set: string) (label: string) =
    task {
        let file = Path.Combine(root, "evals", "labelled", "agency.json")

        match Json.deserialize<ItemSet>(File.ReadAllText file) with
        | Error error ->
            eprintfn "agency: %s does not read (%s)" file error
            return 2
        | Ok itemSet ->
            let items = itemSet.Items |> List.filter (fun item -> set = "all" || item.Set = set)
            use http = Cassette.httpClient Cassette.Live
            let! mode = ModelGuard.detect "before the agency set"
            let runId = RunsRoot.runId label
            printfn "agency set %s: %d items (%s), two texts each" runId items.Length set
            let! asked = askSet (live http mode) items
            write (Path.Combine(RunsRoot.folder root, runId)) runId mode asked (setReport asked)
            return 0
    }

/// `agency run <run>[,<run>...] --label <name>`: every turn page of saved story runs asked; one output folder per run,
/// named <stamp>-<label>-<run's name>.
let runRuns (root: string) (runs: string list) (label: string) =
    task {
        let read = runs |> List.map (fun run -> run, readSaved (RunsRoot.resolve root run))

        match read |> List.tryFind (snd >> Result.isError) with
        | Some(run, Error error) ->
            eprintfn "agency: %s does not read as saved pages (%s)" run error
            return 2
        | _ ->
            use http = Cassette.httpClient Cassette.Live
            let! mode = ModelGuard.detect "before the agency run"

            for run, saved in read do
                let pages = saved |> Result.defaultValue []
                let name = Path.GetFileName(Path.TrimEndingDirectorySeparator run)
                let runId = $"{RunsRoot.stamp ()}-{label}-{name}"
                printfn "agency run %s: %d turn pages from %s" runId (turnPages pages).Length run
                let! asked = askPages (live http mode) pages
                write (Path.Combine(RunsRoot.folder root, runId)) runId mode asked (runReport asked)

            return 0
    }
