// What the closed questions cost before the player sees a page's text, from saved story runs: no model, no GPU.
//   dotnet build src/RPGGen.Engine
//   dotnet fsi spikes/question-cost/count.fsx <run folder> [<run folder> ...]
// Reads each run's pages.jsonl (timings, events) and stories/<scenario>-s<seed>/calls.jsonl (one line per span).
#r "../../src/RPGGen.Engine/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Engine/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

type Call =
    { Stage: string
      Run: string
      Started: DateTimeOffset
      Seconds: float
      /// A closed question: its answer came with odds.
      IsClosed: bool }

type Page =
    { Kind: string
      Timings: Map<string, float>
      Calls: Call list }

let property (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value -> Some value
    | _ -> None

let text name element =
    property name element
    |> Option.bind (fun value -> Option.ofObj (value.GetString()))
    |> Option.defaultValue ""

let kindOf (page: JsonElement) =
    let events =
        [ for event in page.GetProperty("Events").EnumerateArray() do
              if event.ValueKind = JsonValueKind.String then
                  event.GetString() |> Option.ofObj |> Option.defaultValue ""
              else
                  (Seq.head (event.EnumerateObject())).Name ]
        |> Set.ofList

    let has name = events.Contains name

    if property "Round" page |> Option.exists (fun round -> round.ValueKind <> JsonValueKind.Null) then "fight round"
    elif has "QuestEnded" || has "SideQuestEnded" then "quest end"
    elif has "GoldChanged" && (has "ItemTransferred" || has "ItemCreated") then "trade or pay"
    elif has "PartyMoved" || has "RoadTaken" then "walk"
    else "talk or act"

let callsOf (path: string) =
    if not (File.Exists path) then
        Map.empty
    else
        File.ReadAllLines path
        |> Array.choose (fun line ->
            try
                use document = JsonDocument.Parse line
                let root = document.RootElement

                Some(
                    root.GetProperty("Number").GetInt32(),
                    { Stage = text "Stage" root
                      Run = text "Run" root
                      Started = root.GetProperty("Started").GetDateTimeOffset()
                      Seconds = property "Seconds" root |> Option.map _.GetDouble() |> Option.defaultValue 0.0
                      IsClosed = text "Odds" root <> "" }
                )
            with _ ->
                None)
        |> Array.groupBy fst
        |> Array.map (fun (number, calls) -> number, calls |> Array.map snd |> List.ofArray)
        |> Map.ofArray

let pagesOf (run: string) =
    let entries =
        [ for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              use document = JsonDocument.Parse line
              let root = document.RootElement
              let page = root.GetProperty "Page"
              let story = $"""{text "Scenario" root}-s{root.GetProperty("Seed").GetInt32()}"""

              let timings =
                  property "Timings" page
                  |> Option.map (fun timings ->
                      Map.ofList [ for entry in timings.EnumerateObject() -> entry.Name, entry.Value.GetDouble() ])
                  |> Option.defaultValue Map.empty

              story, page.GetProperty("Number").GetInt32(), kindOf page, timings ]

    entries
    |> List.groupBy (fun (story, _, _, _) -> story)
    |> List.collect (fun (story, found) ->
        let calls = callsOf (Path.Combine(run, "stories", story, "calls.jsonl"))

        found
        |> List.choose (fun (_, number, kind, timings) ->
            calls.TryFind number
            // A story played on from a saved one holds old pages whose number has only the calls behind them.
            |> Option.filter (fun calls -> number > 0 && calls |> List.exists (fun call -> call.Stage = "turn"))
            |> Option.map (fun calls ->
                { Kind = kind
                  Timings = timings
                  Calls = calls })))

let percentile (share: float) (values: float list) =
    match List.sort values with
    | [] -> 0.0
    | sorted -> sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]

/// The calls of the page's turn that began before the first text came, but for the spans that hold others and the
/// three large calls every page has.
let before (page: Page) =
    match
        page.Calls |> List.tryFind (fun call -> call.Stage = "narrate"),
        page.Timings.TryFind "narrate_first"
    with
    | Some narrate, Some first ->
        let shown = narrate.Started.AddSeconds first

        page.Calls
        |> List.filter (fun call ->
            call.Run = narrate.Run
            && call.Started < shown
            && not (List.contains call.Stage [ "turn"; "mechanics"; "narrate"; "interpret"; "resolve"; "repair" ]))
    | _ ->
        // Code told the page: the text comes when the turn ends.
        match page.Calls |> List.tryFind (fun call -> call.Stage = "turn") with
        | Some turn ->
            page.Calls
            |> List.filter (fun call ->
                call.Run = turn.Run
                && not (List.contains call.Stage [ "turn"; "mechanics"; "narrate"; "interpret"; "resolve"; "repair" ]))
        | None -> []

/// The seconds that these calls took as they ran: overlapping ones counted once.
let wall (calls: Call list) =
    calls
    |> List.sortBy _.Started
    |> List.fold
        (fun (total, until: DateTimeOffset) call ->
            let ends = call.Started.AddSeconds call.Seconds

            if ends <= until then
                total, until
            else
                total + (ends - max call.Started until).TotalSeconds, ends)
        (0.0, DateTimeOffset.MinValue)
    |> fst

let firstText (page: Page) =
    match page.Timings.TryFind "total", page.Timings.TryFind "narrate", page.Timings.TryFind "narrate_first" with
    | Some total, Some narrate, Some first when first > 0.0 ->
        Some(total - (page.Timings.TryFind "cast" |> Option.defaultValue 0.0) - narrate + first)
    | _ -> None

let runs = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let pages = runs |> List.collect pagesOf
printfn "%d turn pages with call records, of %d runs\n" pages.Length runs.Length
printfn "| Page | Pages | questions before text p50 / p95 | their seconds p50 / p95 | Interpret p50 / p95 | Resolve p50 / p95 | First text p50 / p95 (budget 9.5) |"
printfn "|---|---:|---:|---:|---:|---:|---:|"

for kind, found in ("all", pages) :: (pages |> List.groupBy _.Kind |> List.sortByDescending (snd >> List.length)) do
    let both (values: float list) = sprintf "%.1f / %.1f" (percentile 0.5 values) (percentile 0.95 values)
    let timing name = found |> List.choose (fun page -> page.Timings.TryFind name)

    printfn
        "| %s | %d | %s | %s | %s | %s | %s |"
        kind
        found.Length
        (both (found |> List.map (fun page -> float (before page).Length)))
        (both (found |> List.map (fun page -> wall (before page))))
        (both (timing "interpret"))
        (both (timing "resolve"))
        (both (found |> List.choose firstText))

// Each call made before the text: how often, how long, how often one ran while it ran.
let beforeAll = pages |> List.map before

printfn "\n| Stage before the text | per 100 pages | mean s | s per page | closed | beside another |"
printfn "|---|---:|---:|---:|---|---:|"

beforeAll
|> List.collect (fun calls ->
    calls
    |> List.map (fun call ->
        let ends (one: Call) = one.Started.AddSeconds one.Seconds

        let beside =
            calls
            |> List.exists (fun other ->
                not (Object.ReferenceEquals(other, call)) && other.Started < ends call && call.Started < ends other)

        call, beside))
|> List.groupBy (fun (call, _) -> call.Stage)
|> List.sortByDescending (fun (_, found) -> found |> List.sumBy (fun (call, _) -> call.Seconds))
|> List.iter (fun (stage, found) ->
    let total = found |> List.sumBy (fun (call, _) -> call.Seconds)

    printfn
        "| %s | %.0f | %.2f | %.3f | %s | %.0f%% |"
        stage
        (100.0 * float found.Length / float pages.Length)
        (total / float found.Length)
        (total / float pages.Length)
        (if found |> List.forall (fun (call, _) -> call.IsClosed) then "yes" else "no")
        (100.0 * float (found |> List.filter snd |> List.length) / float found.Length))

// The closed questions that run after the text has begun, or in the work behind the page: the next turn waits for them.
let after =
    pages
    |> List.collect (fun page ->
        let shown = before page |> Set.ofList
        page.Calls |> List.filter (fun call -> call.IsClosed && not (shown.Contains call)))

printfn "\n| Closed question after the text | per 100 pages | s per page |"
printfn "|---|---:|---:|"

after
|> List.groupBy _.Stage
|> List.sortByDescending (snd >> List.sumBy _.Seconds)
|> List.iter (fun (stage, found) ->
    printfn
        "| %s | %.0f | %.3f |"
        stage
        (100.0 * float found.Length / float pages.Length)
        (List.sumBy _.Seconds found / float pages.Length))

// How long after the narration ends the picture's "setting" question starts, which `latency` counts in First text.
let settingAfter =
    pages
    |> List.collect (fun page ->
        page.Calls
        |> List.filter (fun call -> call.Stage = "narrate")
        |> List.collect (fun narrate ->
            page.Calls
            |> List.filter (fun call -> call.Run = narrate.Run && call.Stage = "settingcheck")
            |> List.map (fun call -> (call.Started - narrate.Started).TotalSeconds - narrate.Seconds)))

printfn "settingcheck starts after the narration ends, p50 %.2f s, p10 %.2f" (percentile 0.5 settingAfter) (percentile 0.1 settingAfter)

printfn
    "pages with no narrate span (code told them): %d"
    (pages |> List.filter (fun page -> page.Calls |> List.forall (fun call -> call.Stage <> "narrate"))).Length

let sideSeconds =
    pages
    |> List.map (fun page ->
        Nets.secondsKeys
        |> List.except [ "attacker"; "magiccheck"; "companioncheck" ]
        |> List.sumBy (fun name -> page.Timings.TryFind name |> Option.defaultValue 0.0))

printfn "Side questions as latency sums them, p50 %.2f, p95 %.2f (budget 1.5)" (percentile 0.5 sideSeconds) (percentile 0.95 sideSeconds)

for name in [ "dckept"; "dcchanged"; "objectrefused"; "setting" ] do
    printfn "%s, all pages: %.1f" name (pages |> List.sumBy (fun page -> page.Timings.TryFind name |> Option.defaultValue 0.0))

// The counters that play keeps on each page (Nets): asked, and how often the page came out otherwise for it.
let sum (key: Nets.Key option) =
    key |> Option.map (fun key -> pages |> List.sumBy (fun page -> page.Timings.TryFind key.Name |> Option.defaultValue 0.0))

printfn "\n| Net | asked | seconds | fired | changed the page |"
printfn "|---|---:|---:|---:|---:|"

for net in Nets.all |> List.sortByDescending (fun net -> sum net.Seconds |> Option.defaultValue 0.0) do
    let show (digits: string) (value: float option) =
        value |> Option.map (fun value -> value.ToString digits) |> Option.defaultValue "-"

    let asked, seconds = sum net.Asked, sum net.Seconds

    if (asked |> Option.defaultValue 0.0) > 0.0 || (seconds |> Option.defaultValue 0.0) > 0.0 then
        printfn
            "| %s | %s | %s | %s | %s |"
            net.Name
            (show "F0" asked)
            (show "F0" seconds)
            (show "F0" (sum net.Fired))
            (show "F0" (sum net.Changed))
