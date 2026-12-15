/// The downed-acting set (#115; docs/evals.md "Downed acting"): the downed question ("does <name> act?", both
/// orders, odds) asked of frozen round-page narrations, each labelled by hand `acts`, `still` or `borderline`.
module RPGGen.Eval.DownedSet

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Engine

type Item =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Name: string
      Label: string
      Text: string }

/// One question asked: the item's place in the set, the repeat, and the mean YES share (None when odds were missing).
type Outcome =
    { Index: int
      Repeat: int
      Label: string
      Share: float option }

/// One threshold in one repeat: YES counts by label. A missing share counts as no YES.
type Line =
    { Threshold: float
      Repeat: int
      ActsYes: int
      Acts: int
      StillYes: int
      Still: int
      BorderlineYes: int
      Borderline: int
      Missing: int
      Passes: bool }

/// The thresholds the summary reports.
let thresholds = [ 0.3; 0.4; 0.5; 0.6; 0.7; 0.8; 0.9 ]

/// The pass mark (docs/evals.md, written before any question): YES on at least 9 of the 10 acts and at most 9 of the
/// 175 still.
let private passes actsYes stillYes = actsYes >= 9 && stillYes <= 9

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for item in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Run = item.GetProperty("Run").GetString() |> string
            Scenario = item.GetProperty("Scenario").GetString() |> string
            Seed = item.GetProperty("Seed").GetInt32()
            Page = item.GetProperty("Page").GetInt32()
            Name = item.GetProperty("Name").GetString() |> string
            Label = item.GetProperty("Label").GetString() |> string
            Text = item.GetProperty("Text").GetString() |> string } ]

/// Every item asked `repeats` times, in set order within each repeat.
let run odds (items: Item list) (repeats: int) =
    [ for repeat in 1..repeats do
          for index, item in List.indexed items -> repeat, index, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, index, item) ->
        task {
            let! shares = Pipeline.downedShares odds item.Text [ item.Name ] CancellationToken.None

            return
                { Index = index
                  Repeat = repeat
                  Label = item.Label
                  Share = shares |> List.tryHead |> Option.bind snd }
        })
    |> TaskSeq.toListAsync

/// For each repeat and threshold, the YES counts by label.
let summarise (outcomes: Outcome list) =
    [ for repeat, inRepeat in outcomes |> List.groupBy _.Repeat do
          for threshold in thresholds ->
              let labelled label = inRepeat |> List.filter (fun outcome -> outcome.Label = label)

              let yes label =
                  labelled label
                  |> List.filter (fun outcome -> outcome.Share |> Option.exists (fun share -> share >= threshold))
                  |> List.length

              { Threshold = threshold
                Repeat = repeat
                ActsYes = yes "acts"
                Acts = (labelled "acts").Length
                StillYes = yes "still"
                Still = (labelled "still").Length
                BorderlineYes = yes "borderline"
                Borderline = (labelled "borderline").Length
                Missing = inRepeat |> List.filter _.Share.IsNone |> List.length
                Passes = passes (yes "acts") (yes "still") } ]

/// The run's outcomes (outcomes.jsonl) and summary (summary.json) in `folder`; the summary is returned.
let write (folder: string) (runId: string) (settings: 'settings) (model: 'model) (outcomes: Outcome list) =
    Directory.CreateDirectory folder |> ignore

    File.WriteAllLines(
        Path.Combine(folder, "outcomes.jsonl"),
        outcomes |> List.map (fun outcome -> JsonSerializer.Serialize(outcome, Runner.reportOptions))
    )

    let lines = summarise outcomes

    let summary =
        {| RunId = runId
           GitCommit = BuildStamp.current.Commit
           GitDirty = BuildStamp.current.Dirty
           Settings = settings
           Model = model
           Lines = lines |}

    File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(summary, Runner.reportOptions))

    for line in lines do
        printfn
            "repeat %d, threshold %.1f: acts %d/%d, still %d/%d, borderline %d/%d, missing %d%s"
            line.Repeat
            line.Threshold
            line.ActsYes
            line.Acts
            line.StillYes
            line.Still
            line.BorderlineYes
            line.Borderline
            line.Missing
            (if line.Passes then "  PASS" else "")

    summary
