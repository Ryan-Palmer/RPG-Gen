/// Where a page's time goes (#34, part 1): joins a play-mode story run's spans (stories/*/calls.jsonl) and page timings with
/// LM Studio's server log, which has each call's prompt and answer tokens and how much of the prompt was cached. Offline.
/// dotnet fsi spikes/speed-34/calls.fsx <run folder> <from hh:mm:ss> <to hh:mm:ss> <server log>...
/// Prints counts, seconds and tokens only, never a prompt or an answer.
open System
open System.IO
open System.Text.Json

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let run, from, until, logs = arguments[0], arguments[1], arguments[2], arguments[3..]

// ---- LM Studio's log ----
type Logged = { At: string; Prompt: int; Answer: int; Cached: float; Kind: string }

type Reading = { Started: string; Progress: float list; Body: string list; InBody: bool; Streamed: bool }

let kindOf (content: string) =
    let text = content.TrimStart()
    if not (text.StartsWith "{") then "word"
    else
        match text.Split('"') |> Array.tryItem 1 with
        | Some key -> key
        | None -> "?"

let finish (reading: Reading) =
    // The marks are: the cached part, sometimes one split, a split a few tokens before the end, the end. `prompt` is 0 when unknown.
    let cachedOf (prompt: int) =
        reading.Progress
        |> List.filter (fun value -> value > 0.0 && value < (if prompt = 0 then 99.4 else 100.0 * (1.0 - 9.5 / float prompt)))
        |> List.tryLast
        |> Option.defaultValue 0.0
    if reading.Streamed then Some { At = reading.Started; Prompt = 0; Answer = 0; Cached = cachedOf 0; Kind = "stream" }
    else
        try
            use document = JsonDocument.Parse("{" + String.Join("\n", List.rev reading.Body))
            let usage = document.RootElement.GetProperty "usage"
            let message = document.RootElement.GetProperty("choices").[0].GetProperty "message"
            Some { At = reading.Started
                   Prompt = usage.GetProperty("prompt_tokens").GetInt32()
                   Answer = usage.GetProperty("completion_tokens").GetInt32()
                   Cached = cachedOf (usage.GetProperty("prompt_tokens").GetInt32())
                   Kind = kindOf (message.GetProperty("content").GetString()) }
        with _ -> None

let logged =
    let step (found: Logged list, current: Reading option) (line: string) =
        match current with
        | Some reading when reading.InBody ->
            let reading = { reading with Body = line :: reading.Body }
            if line = "}" || line.StartsWith "}[" then (Option.toList (finish { reading with Body = "}" :: reading.Body.Tail })) @ found, None
            else found, Some reading
        | _ ->
            if line.Contains "Running chat completion on" then
                found, Some { Started = line.Substring(12, 8); Progress = []; Body = []; InBody = false; Streamed = false }
            else
                match current with
                | None -> found, None
                | Some reading ->
                    if line.Contains "progress: " then
                        let text = line.Substring(line.IndexOf "progress: " + 10).TrimEnd('%')
                        found, Some { reading with Progress = Double.Parse text :: reading.Progress }
                    elif line.Contains "Generated prediction: {" then found, Some { reading with InBody = true }
                    elif line.Contains "Finished streaming" then Option.toList (finish { reading with Streamed = true }) @ found, None
                    else found, current
    logs |> Seq.collect File.ReadLines |> Seq.fold step ([], None) |> fst |> List.rev
    |> List.filter (fun call -> call.At >= from && call.At <= until)

// ---- the run's spans ----
type Called = { Story: string; Number: int; Stage: string; Started: DateTimeOffset; Seconds: float }

let spans =
    [ for folder in Directory.GetDirectories(Path.Combine(run, "stories")) do
          for line in File.ReadLines(Path.Combine(folder, "calls.jsonl")) do
              use document = JsonDocument.Parse line
              let root = document.RootElement
              { Story = Path.GetFileName folder
                Number = root.GetProperty("Number").GetInt32()
                Stage = root.GetProperty("Stage").GetString()
                Started = root.GetProperty("Started").GetDateTimeOffset()
                Seconds = root.GetProperty("Seconds").GetDouble() } ]
    |> List.sortBy _.Started

let wordStages = set [ "arccheck"; "magiccheck"; "hindercheck"; "scenecheck"; "rollcheck"; "cluecheck"; "castcheck"; "safecheck"; "beatcheck"; "restcheck"; "legalcheck"; "hostilecheck"; "movecheck"; "blowcheck"; "ownercheck"; "rulingcheck"; "slipcheck"; "questcheck"; "salecheck"; "gearcheck"; "personcheck"; "joincheck"; "companioncheck"; "dangercheck" ]

let percentile (share: float) (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted -> sorted[min (sorted.Length - 1) (int (Math.Ceiling(share * float sorted.Length)) - 1 |> max 0)]

let median = percentile 0.5
let mean (values: float list) = if values.IsEmpty then nan else List.average values

printfn "log calls %d: %A" logged.Length (logged |> List.countBy _.Kind |> List.sortByDescending snd)
let words = logged |> List.filter (fun call -> call.Kind = "word")
let asked = spans |> List.filter (fun span -> wordStages.Contains span.Stage && span.Seconds > 0.0)
printfn "one-word calls: log %d, spans %d" words.Length asked.Length
let showCalls (name: string) (calls: Logged list) (seconds: float list) =
    let cached = calls |> List.map (fun call -> call.Cached / 100.0 * float call.Prompt)
    printfn "| %s | %d | %.2f | %.2f | %.0f | %.0f | %.0f |" name calls.Length (median seconds) (percentile 0.95 seconds)
        (calls |> List.map (_.Prompt >> float) |> mean) (mean cached) (calls |> List.map (_.Answer >> float) |> mean)

printfn "\n| Call | Calls | p50 s | p95 s | Prompt tokens | of them cached | Answer tokens |\n|---|---:|---:|---:|---:|---:|---:|"
for kind, calls in logged |> List.filter (fun call -> call.Kind <> "word") |> List.groupBy _.Kind |> List.sortByDescending (snd >> List.length) do
    showCalls kind calls []

let joined = if words.Length = asked.Length then List.zip asked words else []
for stage, pairs in joined |> List.groupBy (fst >> _.Stage) |> List.sortByDescending (snd >> List.length) do
    showCalls stage (pairs |> List.map snd) (pairs |> List.map (fst >> _.Seconds))

// Seconds of a one-word call against the prompt tokens it had to read: the reading speed.
let fit (points: (float * float) list) =
    let meanX, meanY = points |> List.averageBy fst, points |> List.averageBy snd
    let slope = (points |> List.sumBy (fun (x, y) -> (x - meanX) * (y - meanY))) / (points |> List.sumBy (fun (x, _) -> (x - meanX) ** 2.0))
    slope, meanY - slope * meanX

if not joined.IsEmpty then
    let points = joined |> List.map (fun (span, call) -> float call.Prompt * (1.0 - call.Cached / 100.0), span.Seconds) |> List.filter (fun (_, seconds) -> seconds < 0.6)
    let slope, start = fit points
    printfn "\nreading: %.3f s + %.3f s per 1,000 tokens (%.0f tokens a second), %d calls" start (slope * 1000.0) (1.0 / slope) points.Length

// ---- the pages: which logged call is whose ----
type Timed = { Story: string; Number: int; Repaired: bool; Round: bool; Times: Map<string, float> }

let pages =
    [ for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          use document = JsonDocument.Parse line
          let root = document.RootElement
          let page = root.GetProperty "Page"
          let has (name: string) = match page.TryGetProperty name with | true, value -> value.ValueKind <> JsonValueKind.Null | _ -> false
          { Story = $"""{root.GetProperty("Scenario").GetString()}-s{root.GetProperty("Seed").GetInt32()}"""
            Number = page.GetProperty("Number").GetInt32()
            Repaired = page.GetProperty("Repaired").GetBoolean()
            Round = has "Round"
            Times = page.GetProperty("Timings").EnumerateObject() |> Seq.map (fun timing -> timing.Name, timing.Value.GetDouble()) |> Map.ofSeq } ]

let time name (page: Timed) = page.Times.TryFind name |> Option.defaultValue 0.0
let started = spans |> List.filter (fun span -> span.Stage = "turn") |> List.map (fun span -> (span.Story, span.Number), span.Started) |> Map.ofList
let turns = pages |> List.filter (fun page -> page.Number > 0) |> List.sortBy (fun page -> started[page.Story, page.Number])

let pair (name: string) (kinds: string list) (seconds: float list) =
    let calls = logged |> List.filter (fun call -> List.contains call.Kind kinds)
    if calls.Length = seconds.Length then showCalls name calls seconds; List.zip calls seconds
    else printfn "%s: log %d, pages %d, not joined" name calls.Length seconds.Length; []

printfn "\n| Call | Calls | p50 s | p95 s | Prompt tokens | of them cached | Answer tokens |\n|---|---:|---:|---:|---:|---:|---:|"
let structured =
    pair "interpreter and orders" [ "Actions"; "Orders" ] (turns |> List.map (time "interpret"))
    @ pair "resolver and repair" [ "Beat"; "Turns" ] (turns |> List.collect (fun page -> time "resolve" page :: (if page.Repaired then [ time "repair" page ] else [])))
let spansOf stage = spans |> List.filter (fun span -> span.Stage = stage) |> List.map _.Seconds
let small = pair "targets and attacker" [ "Target" ] (spans |> List.filter (fun span -> span.Stage = "targets" || span.Stage = "attacker") |> List.map _.Seconds)
            @ pair "asked (reader and person's look)" [ "Person" ] (spansOf "asked") @ pair "objects" [ "Objects" ] (spansOf "objects")
            @ pair "scene plan" [ "Scene"; "Secrets"; "Rewords" ] (spansOf "plot")

// seconds = start + reading x uncached tokens + writing x answer tokens, by least squares
let solve (rows: (float list * float) list) =
    let size = (fst rows.Head).Length
    let matrix = Array.init size (fun i -> Array.init (size + 1) (fun j -> rows |> List.sumBy (fun (x, y) -> x[i] * (if j = size then y else x[j]))))
    for pivot in 0 .. size - 1 do
        for row in 0 .. size - 1 do
            if row <> pivot then
                let factor = matrix[row][pivot] / matrix[pivot][pivot]
                for column in 0 .. size do matrix[row][column] <- matrix[row][column] - factor * matrix[pivot][column]
    [ for i in 0 .. size - 1 -> matrix[i][size] / matrix[i][i] ]

let rows = [ for call, seconds in structured @ small -> [ 1.0; float call.Prompt * (1.0 - call.Cached / 100.0) / 1000.0; float call.Prompt * call.Cached / 100.0 / 1000.0; float call.Answer / 100.0 ], seconds ]
           |> List.filter (fun (_, seconds) -> seconds < 8.0)
match solve rows with
| [ start; reading; cachedReading; writing ] ->
    printfn "\nstructured calls (%d): %.3f s + %.3f s per 1,000 uncached tokens + %.3f s per 1,000 'cached' + %.3f s per 100 answer tokens" rows.Length start reading cachedReading writing
| _ -> ()
