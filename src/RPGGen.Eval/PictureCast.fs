/// The picture cast set (#183; docs/evals.md "Picture cast"): frozen story pages where someone outside the standing
/// party is present, each labelled with who its shot shows. A chooser gives each page's cast through
/// `Illustrate.cast`; this module scores it (Missed, Wrong, CastRight) and writes the run. The set file and its
/// stories are frozen; change them only in their own commit.
module RPGGen.Eval.PictureCast

open System
open System.IO
open System.Text.Json
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// One labelled page. `Shot` replaces the page's own shot (a trap item); the three lists label, once each, every
/// person present outside the standing party. Missing lists read as empty.
type Item =
    { Source: string
      Scenario: string
      Seed: int
      Page: int
      Trap: bool option
      Shot: string option
      Shown: string list option
      Absent: string list option
      Either: string list option
      Note: string option }

let private ids (list: string list option) = list |> Option.defaultValue [] |> List.map CharacterId

let shown (item: Item) = ids item.Shown
let absent (item: Item) = ids item.Absent
let either (item: Item) = ids item.Either
let isTrap (item: Item) = item.Trap = Some true

let key (item: Item) =
    let trap = if isTrap item then " trap" else ""
    $"{item.Source} {item.Scenario}/{item.Seed} p{item.Page}{trap}"

/// The set file: `{ "items": [ ... ] }`, as every labelled set is.
let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          Json.deserialize<Item>(entry.GetRawText())
          |> Result.defaultWith (fun error -> failwith $"{path}: {error}") ]

/// The frozen story files, by source name.
let sourceFile (repoRoot: string) (source: string) =
    match source with
    | "images" -> Ok(Path.Combine(repoRoot, "evals", "images", "dev.jsonl"))
    | "dev" -> Ok(Path.Combine(repoRoot, "evals", "cast", "dev.jsonl"))
    | "confirm" -> Ok(Path.Combine(repoRoot, "evals", "cast", "confirm.jsonl"))
    | other -> Error $"unknown source '{other}'"

/// Every source's stories: (source, scenario, seed) -> pages in order.
let stories (repoRoot: string) (items: Item list) =
    items
    |> List.map _.Source
    |> List.distinct
    |> List.traverseResultM (fun source ->
        sourceFile repoRoot source
        |> Result.bind Images.readSet
        |> Result.map (List.map (fun (scenario, seed, pages) -> (source, scenario, seed), pages)))
    |> Result.map (List.concat >> Map.ofList)

/// An item's page, ready to cast: the world after the page, the shot and the people a shot may or may not show.
type Case =
    { Item: Item
      World: World
      Shot: string
      Outside: Character list }

let case (stories: Map<string * string * int, Page list>) (item: Item) =
    result {
        let! pages =
            stories.TryFind(item.Source, item.Scenario, item.Seed)
            |> Result.requireSome $"{key item}: no such story"

        let! page =
            pages
            |> List.tryFind (fun page -> page.Number = item.Page)
            |> Result.requireSome $"{key item}: no such page"

        let! shot =
            item.Shot
            |> Option.orElse (page.Shot |> Option.map _.Shot)
            |> Result.requireSome $"{key item}: the page has no shot"

        let world = Illustrate.worldAt pages item.Page

        return
            { Item = item
              World = world
              Shot = shot
              Outside = Illustrate.outsideParty world }
    }

/// What is wrong with an item: its page is missing, or its labels do not name everyone outside the standing party
/// exactly once.
let problems (stories: Map<string * string * int, Page list>) (item: Item) =
    match case stories item with
    | Error error -> [ error ]
    | Ok case ->
        let labelled = shown item @ absent item @ either item
        let outside = case.Outside |> List.map _.Id

        [ for id in outside do
              if not (List.contains id labelled) then
                  yield $"{key item}: {Id.character id} is present and unlabelled"
          for id in labelled |> List.distinct do
              if not (List.contains id outside) then
                  yield $"{key item}: {Id.character id} is labelled but not present outside the party"
          for id in labelled |> List.countBy id |> List.filter (snd >> (<) 1) |> List.map fst do
              yield $"{key item}: {Id.character id} is labelled more than once" ]

/// What a chooser made of a page: its cast, whether a question was asked and answered, and its seconds.
type Choice =
    { Cast: Character list
      Asked: bool
      Answered: bool
      Seconds: float }

type Chooser = World -> string -> Task<Choice>

/// Today's name match (no model).
let byName: Chooser =
    fun world shot ->
        Task.FromResult
            { Cast = Illustrate.cast world shot None
              Asked = false
              Answered = false
              Seconds = 0.0 }

/// The cast question (#183) under `rule` (Pipeline.castChoice): `odds` asks one yes/no question in both orders
/// (Pipeline.castOdds, or a fake).
let asking rule odds : Chooser =
    fun world shot ->
        task {
            let! chosen, seconds = Pipeline.castChoice rule odds world shot Threading.CancellationToken.None

            return
                { Cast = Illustrate.cast world shot chosen
                  Asked = true
                  Answered = chosen.IsSome
                  Seconds = seconds }
        }

type Outcome =
    { Key: string
      Trap: bool
      Repeat: int
      Cast: string list
      Missed: string list
      Wrong: string list
      Right: bool
      Asked: bool
      Unanswered: bool
      Seconds: float
      Shot: string }

let outcome (case: Case) (repeat: int) (choice: Choice) =
    let cast = choice.Cast |> List.map _.Id
    let missed = shown case.Item |> List.filter (fun id -> not (List.contains id cast))
    let wrong = absent case.Item |> List.filter (fun id -> List.contains id cast)

    { Key = key case.Item
      Trap = isTrap case.Item
      Repeat = repeat
      Cast = cast |> List.map Id.character
      Missed = missed |> List.map Id.character
      Wrong = wrong |> List.map Id.character
      Right = missed.IsEmpty && wrong.IsEmpty
      Asked = choice.Asked
      Unanswered = choice.Asked && not choice.Answered
      Seconds = choice.Seconds
      Shot = case.Shot }

let run (choose: Chooser) (cases: Case list) (repeats: int) =
    FSharp.Control.TaskSeq.ofList
        [ for repeat in 1..repeats do
              for case in cases -> repeat, case ]
    |> FSharp.Control.TaskSeq.mapAsync (fun (repeat, case) ->
        task {
            let! choice = choose case.World case.Shot
            let result = outcome case repeat choice

            printfn
                "%s r%d %s: %s"
                (if result.Right then "ok  " else "MISS")
                repeat
                result.Key
                (String.concat ", " result.Cast)

            return result
        })
    |> FSharp.Control.TaskSeq.toListAsync

/// One repeat's numbers over natural items or traps.
type Tally =
    { Items: int
      Right: int
      Missed: int
      Wrong: int
      Errors: int
      Unanswered: int }

let tally (outcomes: Outcome list) =
    let missed = outcomes |> List.sumBy _.Missed.Length
    let wrong = outcomes |> List.sumBy _.Wrong.Length

    { Items = outcomes.Length
      Right = outcomes |> List.filter _.Right |> List.length
      Missed = missed
      Wrong = wrong
      Errors = missed + wrong
      Unanswered = outcomes |> List.filter _.Unanswered |> List.length }

type RepeatSummary =
    { Repeat: int
      Natural: Tally
      Traps: Tally }

type Summary =
    {
        Repeats: RepeatSummary list
        /// Items whose Right differs between repeats (0 with one repeat).
        Flips: int
        /// Seconds per asked item: p50 and p95 (NaN when nothing was asked).
        SecondsP50: float
        SecondsP95: float
    }

let summarise (outcomes: Outcome list) =
    let repeats =
        outcomes
        |> List.groupBy _.Repeat
        |> List.sortBy fst
        |> List.map (fun (repeat, outcomes) ->
            { Repeat = repeat
              Natural = outcomes |> List.filter (_.Trap >> not) |> tally
              Traps = outcomes |> List.filter _.Trap |> tally })

    let flips =
        outcomes
        |> List.groupBy _.Key
        |> List.filter (fun (_, outcomes) -> (outcomes |> List.map _.Right |> List.distinct).Length > 1)
        |> List.length

    let seconds = outcomes |> List.filter _.Asked |> List.map _.Seconds

    { Repeats = repeats
      Flips = flips
      SecondsP50 = Stats.percentile 0.5 seconds
      SecondsP95 = Stats.percentile 0.95 seconds }

/// The run's files in `folder`: outcomes.jsonl (one per item and repeat) and summary.json (the summary and the
/// misses). Returns the summary.
let write
    (folder: string)
    (runId: string)
    (set: string)
    (arm: string)
    (settings: 'settings)
    (model: 'model)
    (outcomes: Outcome list)
    =
    Directory.CreateDirectory folder |> ignore

    File.WriteAllLines(
        Path.Combine(folder, "outcomes.jsonl"),
        outcomes |> List.map (fun outcome -> Json.serialize outcome)
    )

    let summary = summarise outcomes

    let report =
        {| RunId = runId
           Set = set
           Arm = arm
           Settings = settings
           Model = model
           Summary = summary
           Misses = outcomes |> List.filter (_.Right >> not) |}

    File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
    summary
