/// Latency per stage (#34; docs/evals.md "Latency"): p50 and p95 of each stage's seconds over the turn pages of saved
/// story runs (or story folders, whose pictures.jsonl and voice.jsonl carry the picture's and the voice's timings),
/// against one budget per stage in evals/latency-budgets.json. A report, never a gate: book quality comes first.
module RPGGen.Eval.Latency

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// A saved page's timings: the story it belongs to, its number, whether it was repaired, and its stage seconds.
type Timed =
    { Story: string
      Number: int
      Repaired: bool
      Timings: Map<string, float> }

/// The side questions asked on a turn (seconds, 0.0 when not asked); summed into one row: those of the counters' table
/// (`Nets`), but for three the row never held, left out so that new runs compare with old ones, and "setting" (#373),
/// which is asked after the page is written.
let sideQuestions =
    Nets.secondsKeys
    |> List.filter (fun name -> not (List.contains name [ "attacker"; "magiccheck"; "companioncheck"; "setting" ]))

/// Seconds from the turn's start to its first narrated text: everything before the narrate call, then the narrate
/// call's first token (Pipeline writes "narrate_first" from the start of that call; 0.0 when it was not measured).
/// "total" runs to after the cast question (#183) and the setting question (#373), which follow the text, so "cast" and
/// "setting" come off too (older runs have neither).
let firstText (page: Timed) =
    match page.Timings.TryFind "total", page.Timings.TryFind "narrate", page.Timings.TryFind "narrate_first" with
    | Some total, Some narrate, Some first when first > 0.0 ->
        let after =
            [ "cast"; "setting" ]
            |> List.sumBy (fun name -> page.Timings.TryFind name |> Option.defaultValue 0.0)

        Some(total - after - narrate + first)
    | _ -> None

/// A reported stage: its name, and its seconds on a page (None where the page has no reading).
type Stage =
    { Name: string
      Seconds: Timed -> float option }

let private key (name: string) (page: Timed) = page.Timings.TryFind name

/// The stages in report order. The Timings map also holds counts ("restadded", "resampled", ...), so only these
/// keys are read.
let stages: Stage list =
    [ { Name = "Interpret"
        Seconds = key "interpret" }
      { Name = "Resolve"
        Seconds = key "resolve" }
      { Name = "Side questions"
        Seconds =
          fun page ->
              match sideQuestions |> List.choose page.Timings.TryFind with
              | [] -> None
              | found -> Some(List.sum found) }
      { Name = "Repair"
        // 0.0 on a page with no repair: that is no reading (#153).
        Seconds = fun page -> if page.Repaired then key "repair" page else None }
      { Name = "Narrate"
        Seconds = key "narrate" }
      { Name = "First text"
        Seconds = firstText }
      { Name = "Whole page"
        Seconds = key "total" }
      { Name = "Chronicle"
        Seconds = key "chronicle" }
      { Name = "Notebook"
        Seconds = key "plot" }
      { Name = "Picture"
        Seconds = key "picture" }
      { Name = "Page then picture"
        Seconds = fun page -> Option.map2 (+) (key "total" page) (key "picture" page) }
      { Name = "Voice"
        Seconds = key "voice" }
      { Name = "First audio"
        Seconds = key "voice-first" } ]

/// One stage's line of the report.
type Row =
    { Stage: string
      Pages: int
      P50: float
      P95: float
      Budget: float option }

    /// Over budget: the stage's p95 is above its budget (a stage with no readings or no budget never is).
    member row.Over =
        match row.Budget with
        | Some budget when row.Pages > 0 -> row.P95 > budget
        | _ -> false

let rows (budgets: Map<string, float>) (pages: Timed list) =
    stages
    |> List.map (fun stage ->
        let seconds = pages |> List.choose stage.Seconds

        { Stage = stage.Name
          Pages = seconds.Length
          P50 = Stats.median seconds
          P95 = Stats.percentile 0.95 seconds
          Budget = budgets.TryFind stage.Name })

let private numbers (element: JsonElement) =
    element.EnumerateObject()
    |> Seq.choose (fun property ->
        if property.Value.ValueKind = JsonValueKind.Number then
            Some(property.Name, property.Value.GetDouble())
        else
            None)
    |> Map.ofSeq

let private property (name: string) (element: JsonElement) =
    match element.ValueKind, element with
    | JsonValueKind.Object, _ ->
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    | _ -> None

/// One JSON line: a run's pages.jsonl line ({ Scenario, Seed, Page }), a story's page, or a pictures.jsonl or
/// voice.jsonl line ({ Number, Timings }). Only the number, the repair flag and the timings are read, so runs saved
/// before the Page type last changed still read. `source` names the story for a story folder's lines.
let parseLine (source: string) (line: string) : Timed option =
    if String.IsNullOrWhiteSpace line then
        None
    else
        use document = JsonDocument.Parse line
        let root = document.RootElement

        let story, page =
            match property "Page" root with
            | Some page ->
                let scenario =
                    property "Scenario" root
                    |> Option.bind (fun value -> Option.ofObj (value.GetString()))
                    |> Option.defaultValue ""

                let seed =
                    property "Seed" root
                    |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Number)
                    |> Option.map _.GetInt32()
                    |> Option.defaultValue 0

                $"{source}/{scenario}/s{seed}", page
            | None -> source, root

        match property "Number" page with
        | Some number when number.ValueKind = JsonValueKind.Number ->
            Some
                { Story = story
                  Number = number.GetInt32()
                  Repaired =
                    property "Repaired" page |> Option.exists (fun value -> value.ValueKind = JsonValueKind.True)
                  Timings =
                    property "Timings" page
                    |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Object)
                    |> Option.map numbers
                    |> Option.defaultValue Map.empty }
        | _ -> None

/// The pages with each extra line's timings (a picture's, a voice's) added to the page of the same story and number;
/// the last line for a page wins, as Store.load does.
let merge (extras: Timed list) (pages: Timed list) =
    let byPage = extras |> List.map (fun extra -> (extra.Story, extra.Number), extra.Timings) |> Map.ofList

    pages
    |> List.map (fun page ->
        match byPage.TryFind(page.Story, page.Number) with
        | Some timings ->
            { page with
                Timings = timings |> Map.fold (fun merged stage seconds -> Map.add stage seconds merged) page.Timings }
        | None -> page)

/// The turn pages (the opening has only narrate and total) of a run folder or a story folder.
let load (folder: string) =
    let source = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

    let read (name: string) =
        let path = Path.Combine(folder, name)

        if File.Exists path then
            File.ReadAllLines path |> Array.toList |> List.choose (parseLine source)
        else
            []

    read "pages.jsonl"
    |> merge (read "pictures.jsonl")
    |> merge (read "voice.jsonl")
    |> List.filter (fun page -> page.Number > 0)

/// The budgets file: { "<stage>": <p95 seconds>, ... }; other values (a note) are skipped. Empty if missing.
let budgets (path: string) =
    if File.Exists path then
        use document = JsonDocument.Parse(File.ReadAllText path)
        numbers document.RootElement
    else
        Map.empty

/// The report as a Markdown table (it goes into issue comments as it is).
let table (runs: string list) (rows: Row list) =
    let seconds value = if Double.IsNaN value then "-" else sprintf "%.1f" value

    [ yield $"""Latency over {String.Join(", ", runs)}: turn pages, seconds. A report, never a gate."""
      yield ""
      yield "| Stage | Pages | p50 | p95 | Budget (p95) | |"
      yield "|---|---:|---:|---:|---:|---|"
      for row in rows do
          let budget = row.Budget |> Option.map (sprintf "%.1f") |> Option.defaultValue "-"

          let mark =
              if row.Pages = 0 then "no data"
              elif row.Over then "**over budget**"
              else ""

          yield $"| {row.Stage} | {row.Pages} | {seconds row.P50} | {seconds row.P95} | {budget} | {mark} |" ]
    |> String.concat "\n"

/// A whole number at `names` inside a JSON document; None when the document does not parse or lacks it.
let private numberAt (names: string list) (json: string) =
    try
        use document = JsonDocument.Parse json

        names
        |> List.fold (fun found name -> found |> Option.bind (property name)) (Some document.RootElement)
        |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Number)
        |> Option.map _.GetInt32()
    with _ ->
        None

/// The parallel a run's scorecard records as `Settings.Parallel` (#170). 1 when there is no scorecard or it predates
/// the field (every run before 11 Dec) or does not read.
let parallelOf (scorecard: string option) =
    scorecard |> Option.bind (numberAt [ "Settings"; "Parallel" ]) |> Option.defaultValue 1

/// What a folder holds that tells the mode it ran in (#173).
type ModeFiles =
    {
        /// `settings.json`, written by a story run when it starts (`ModelGuard.Recorded`), so an unfinished run has it.
        Settings: string option
        /// `scorecard.json`, written when a story run ends.
        Scorecard: string option
        /// `log.txt`: the folder is an eval story run (a story folder from the Server has none).
        RunLog: bool
    }

/// The parallel a folder ran at, or why it is not known. `settings.json` first; then the scorecard (an old finished
/// run without the field ran at parallel 1); an eval run with neither (unfinished, from before settings.json) is not
/// known, since from 11 Dec it may have run in eval mode; a story folder from the Server plays at parallel 1.
let parallelOfFiles (files: ModeFiles) : Result<int, string> =
    match files.Settings, files.Scorecard with
    | Some settings, _ ->
        numberAt [ "Parallel" ] settings
        |> Option.map Ok
        |> Option.defaultValue (Error "its settings.json has no Parallel")
    | None, Some scorecard -> Ok(parallelOf (Some scorecard))
    | None, None when files.RunLog ->
        Error "it has no settings.json or scorecard.json (unfinished), so its mode is not known"
    | None, None -> Ok 1

let private modeFilesOf (folder: string) =
    let text name =
        let path = Path.Combine(folder, name)
        if File.Exists path then Some(File.ReadAllText path) else None

    { Settings = text "settings.json"
      Scorecard = text "scorecard.json"
      RunLog = File.Exists(Path.Combine(folder, "log.txt")) }

/// The runs whose pages may feed latency (parallel 1, play mode) and the rest with the reason: a page's seconds at
/// parallel 2 include waiting on the other run's requests, so budgets come only from play mode.
let split (parallelOfFolder: string -> Result<int, string>) (folders: string list) =
    let kept, skipped =
        folders
        |> List.map (fun folder -> folder, parallelOfFolder folder)
        |> List.partition (fun (_, slots) -> slots = Ok 1)

    kept |> List.map fst,
    skipped
    |> List.map (fun (folder, slots) ->
        match slots with
        | Ok slots -> folder, $"it ran at parallel {slots} (eval mode)"
        | Error reason -> folder, reason)

/// `latency <run>[,<run>...] [--budgets <file>]`: each a path (a story folder too) or a run's name, found as
/// `RunsRoot.resolve` finds it (the shared runs folder, then the local one).
let run (repoRoot: string) (budgetsPath: string) (runs: string) =
    let folders =
        runs.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
        |> Array.toList
        |> List.map (RunsRoot.resolve repoRoot)

    match folders |> List.filter (Directory.Exists >> not) with
    | [] ->
        let nameOf (folder: string) = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

        let kept, skipped = split (modeFilesOf >> parallelOfFiles) folders

        for folder, reason in skipped do
            eprintfn "latency: skipped %s: %s; latency comes only from play mode (parallel 1)" (nameOf folder) reason

        match kept with
        | [] ->
            eprintfn "latency: no run left at parallel 1"
            2
        | _ ->
            SameEngine.warn SameEngine.runFiles kept
            let pages = kept |> List.collect load
            printfn "%s" (table (kept |> List.map nameOf) (rows (budgets budgetsPath) pages))
            0
    | missing ->
        eprintfn "latency: no such run: %s" (String.Join(", ", missing))
        2
