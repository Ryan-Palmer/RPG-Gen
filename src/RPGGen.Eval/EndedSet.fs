/// The ended-facts sets (#394, docs/design/facts-that-end.md): saved eval stories, each line of their record labelled with the
/// page after which it was no longer true. The question play asks (`EndedStep`) is replayed page by page, and what it takes
/// off stays off.
module RPGGen.Eval.EndedSet

open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// A line of a story's record: a fact with its key, or lore. `EndedFrom` to `EndedBy`: the pages the readers gave.
type Line =
    { Fact: string option
      Text: string
      Told: int
      Replaced: int option
      Scored: bool
      EndedFrom: int option
      EndedBy: int option }

    member line.Line =
        match line.Fact with
        | Some key -> Ended.FactLine(key, line.Text)
        | None -> Ended.LoreLine line.Text

type Story =
    { Story: string
      Run: string
      Scenario: string
      Seed: int
      Lines: Line list }

let load (repoRoot: string) (set: string) : Story list =
    let path = Path.Combine(repoRoot, "evals", "facts", $"{set}.json")

    match Json.deserialize<Story list>(File.ReadAllText path) with
    | Ok stories -> stories
    | Error error -> failwith $"{path}: {error}"

/// The saved pages of a story, up to its ending.
let pages (runs: string) (story: Story) : Page list =
    let pages =
        File.ReadAllLines(Path.Combine(runs, story.Run, "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> List.filter (fun saved -> saved.Scenario = story.Scenario && saved.Seed = story.Seed)
        |> List.map _.Page
        |> List.sortBy _.Number

    match Metrics.endOf pages with
    | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
    | None -> pages

/// One page of a replay: what was picked, what came off, how long it took, and the record's length in tokens (characters
/// / 4) after the page, with nothing taken off and as the question left it.
type Outcome =
    { Story: string
      Repeat: int
      Page: int
      Judged: EndedStep.Judged list
      Problem: string option
      Seconds: float
      Before: float
      After: float }

let private tokens (world: World) =
    [ for KeyValue(key, value) in world.Facts do
          $"- {key} = {value}\n"
      for text in world.Lore do
          $"- {text}\n" ]
    |> List.sumBy (fun line -> float line.Length / 4.0)

/// `judge` asks about the last of its pages.
let replay
    (judge: Page list -> Task<Result<EndedStep.Judged list, string>>)
    (story: string)
    (repeat: int)
    (pages: Page list)
    : Task<Outcome list> =
    task {
        let! _, outcomes =
            pages
            |> TaskSeq.ofList
            |> TaskSeq.foldAsync
                (fun (told: Page list, outcomes) page ->
                    task {
                        let now = told @ [ page ]
                        let clock = Stopwatch.StartNew()
                        // As in play, the opening ends nothing.
                        let! judged = if page.Number = 0 then Task.FromResult(Ok []) else judge now
                        let seconds = clock.Elapsed.TotalSeconds
                        let found = judged |> Result.defaultValue []

                        let page =
                            { page with
                                Arced = Some((page.Arced |> Option.defaultValue []) @ EndedStep.events found) }

                        let told = told @ [ page ]

                        let outcome =
                            { Story = story
                              Repeat = repeat
                              Page = page.Number
                              Judged = found
                              Problem =
                                match judged with
                                | Ok _ -> None
                                | Error problem -> Some problem
                              Seconds = seconds
                              Before =
                                tokens (
                                    Evolve.ofPages (pages |> List.takeWhile (fun other -> other.Number <= page.Number))
                                )
                              After = tokens (Evolve.ofPages told) }

                        return told, outcomes @ [ outcome ]
                    })
                ([], [])

        return outcomes
    }

/// How a line came out of one replay.
type Verdict =
    | InTime
    | Late
    | Missed
    | Kept
    | TakenTrue
    /// It did end, but later than the page that took it off.
    | TakenEarly
    | Unscored

let verdict (outcomes: Outcome list) (line: Line) : Verdict =
    let off =
        outcomes
        |> List.tryFind (fun outcome ->
            outcome.Judged |> List.exists (fun judged -> judged.Ended && judged.Line = line.Line))
        |> Option.map _.Page

    match line.Scored, line.EndedFrom, line.EndedBy, off with
    | false, _, _, _ -> Unscored
    | true, Some from, _, Some off when off < from -> TakenEarly
    | true, Some _, Some by, Some off when off <= by + 3 -> InTime
    | true, Some _, Some _, Some _ -> Late
    | true, Some _, Some _, None -> Missed
    | _, _, _, Some _ -> TakenTrue
    | _, _, _, None -> Kept

type Mark =
    { Name: string
      Value: float
      Limit: float
      Passed: bool }

let private at (share: float) (values: float list) =
    match List.sort values with
    | [] -> 0.0
    | sorted -> sorted[min (sorted.Length - 1) (int (ceil (share * float sorted.Length)) - 1 |> max 0)]

/// The design's marks. `verdicts`: every line of every story in every repeat.
let marks (verdicts: Verdict list) (outcomes: Outcome list) : Mark list =
    let count kind = verdicts |> List.filter ((=) kind) |> List.length |> float
    let ended = count InTime + count Late + count Missed + count TakenEarly
    let never = count Kept + count TakenTrue
    let share part whole = if whole = 0.0 then 0.0 else part / whole
    let late = outcomes |> List.filter (fun outcome -> outcome.Page >= 31)
    let seconds = outcomes |> List.filter (fun outcome -> outcome.Page > 0) |> List.map _.Seconds

    let least name limit value =
        { Name = name
          Value = value
          Limit = limit
          Passed = value >= limit }

    let most name limit value =
        { Name = name
          Value = value
          Limit = limit
          Passed = value <= limit }

    [ least "ended lines taken off within 3 pages" 0.5 (share (count InTime) ended)
      most "lines taken off while still true" 0.03 (share (count TakenTrue + count TakenEarly) never)
      least "fewer tokens from page 31 on" 0.15 (1.0 - share (late |> List.sumBy _.After) (late |> List.sumBy _.Before))
      most "median seconds" 0.6 (at 0.5 seconds)
      most "95% seconds" 1.5 (at 0.95 seconds) ]
