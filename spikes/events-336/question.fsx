// #336: the "was it told" question, today's wording against one asking for the main happening
// (docs/design/player-paced.md §12). `count`: the tune items only, no model. `tune`: pages two readers have marked already (the first experiment's arrival pages
// and the second run's); pages the readers differ on are left out. `gate <rows.jsonl>...`: the note test's pages, once,
// with the wording frozen; it prints nothing about the marks, only writes the odds. Needs Gemma in eval mode.
//   dotnet fsi --lib:.run/note-a -r:<each dll> spikes/events-336/question.fsx <out.jsonl> tune
//   dotnet fsi --lib:.run/note-a -r:<each dll> spikes/events-336/question.fsx <out.jsonl> gate .run/ab.jsonl

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let mainRule =
    "You help run a D&D storybook game. An event has happened when the story plainly shows its main happening: the person or thing it is about, doing what it says, here on the page. A detail of it may differ or be missing. A sign of it, plans, hints or talk about it are not enough."

let mainQuestion (event: string) (input: string) (told: string) (order: string list) =
    let options =
        Map
            [ "YES", "the page shows the main happening of this event"
              "NO", "only a sign or hint of it, talk about it, something else, or not yet" ]

    String.concat
        "\n"
        [ yield $"Event: {event}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield "Did this page show this event happening?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          let words = String.Join(", ", order)
          yield $"Answer with one word: {words}." ]

type Item =
    { Name: string
      Event: string
      Input: string
      Told: string
      Label: bool option }

let args = fsi.CommandLineArgs |> Array.skip 1
let out = args[0]
let runs = "I:/Repos/RPGGen/evals/runs"
let parse (text: string) = JsonDocument.Parse(text).RootElement
let rows (path: string) = [ for line in File.ReadLines path -> parse line ]
let string (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
    | _ -> ""

let read (name: string) =
    parse (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name)))

/// The first experiment's arrival pages: yes where both readers saw the event, no where neither did.
let experiment () =
    let folder = $"{runs}/20261223-161000-288-arrivals"
    let local (name: string) = parse (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "player-paced", name)))
    let key = local "turn-key.json"

    let seen =
        [ for file in [ "turn-read-1.json"; "turn-read-2.json" ] ->
              (local file).EnumerateArray()
              |> Seq.map (fun cell ->
                  let case = cell.GetProperty("case").GetInt32()
                  let version = string cell "version"
                  let arm = key.GetProperty($"{case}").GetProperty(version).GetString()
                  (case, arm), cell.GetProperty("seen").ValueKind = JsonValueKind.True)
              |> Map.ofSeq ]

    let starts =
        parse (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "player-paced", "set.json")))

    [ for row in rows $"{folder}/turn-0.jsonl" @ rows $"{folder}/turn-1.jsonl" do
          match row.TryGetProperty "Page" with
          | true, page when row.GetProperty("Turn").GetInt32() = 1 ->
              let case = row.GetProperty("Start").GetInt32()
              let arm = string row "Arm"
              let first, second = seen[0][case, arm], seen[1][case, arm]

              if first = second then
                  yield
                      { Name = $"arrival-{case}-{arm}"
                        Event = string starts[case] "Event"
                        Input = string row "Input"
                        Told = string page "Beat"
                        Label = Some first }
          | _ -> () ]

/// The second run's pages: the page both readers name as the first telling is a yes, every page before it a no; after it,
/// and between two readers' different pages, nothing.
let second () =
    let lines = rows $"{runs}/20261224-033201-336-events-2/ev.jsonl"
    let reads = [ read "arrival-read-2-1.json"; read "arrival-read-2-2.json" ]

    let firstOf (kind: string) (matches: JsonElement -> bool) =
        [ for reader in reads do
              let cell = reader.GetProperty(kind).EnumerateArray() |> Seq.find matches

              match cell.TryGetProperty "first" with
              | true, value when value.ValueKind = JsonValueKind.Number -> yield value.GetInt32()
              | _ -> yield Int32.MaxValue ]

    [ for draft in lines |> List.filter (fun row -> fst (row.TryGetProperty "Drafted")) do
          let story = draft.GetProperty("Start").GetInt32()

          let pages =
              [ for row in lines do
                    match row.TryGetProperty "Page" with
                    | true, page when row.GetProperty("Start").GetInt32() = story && row.GetProperty("Turn").GetInt32() > 0 ->
                        yield row.GetProperty("Turn").GetInt32(), page
                    | _ -> () ]

          let same (cell: JsonElement) = cell.GetProperty("case").GetInt32() = story

          let targets =
              [ yield "turn", string draft "TurningPoint", "turns", same
                for number, event in Seq.indexed (draft.GetProperty("Drafted").EnumerateArray()) do
                    let ofEvent (cell: JsonElement) =
                        same cell && cell.GetProperty("event").GetInt32() = number + 1

                    yield $"event{number + 1}", string event "What", "events", ofEvent ]

          if not pages.IsEmpty then
              for name, what, kind, matches in targets do
                  let firsts = firstOf kind matches
                  let low, high = List.min firsts, List.max firsts

                  for number, page in pages do
                      let label =
                          if number < low then Some false
                          elif number = low && low = high then Some true
                          else None

                      match label with
                      | Some label ->
                          yield
                              { Name = $"run2-{story}-{name}-p{number}"
                                Event = what
                                Input = string page "Input"
                                Told = string page "Beat"
                                Label = Some label }
                      | None -> () ]

let gate () =
    [ for file in args |> Array.skip 2 do
          for row in rows file do
              match row.TryGetProperty "Page" with
              | true, page ->
                  let start = row.GetProperty("Start").GetInt32()
                  let arm = string row "Arm"

                  yield
                      { Name = $"ab-{start}-{arm}"
                        Event = string row "Event"
                        Input = string row "Input"
                        Told = string page "Beat"
                        Label = None }
              | _ -> () ]

let items =
    match args[1] with
    | "tune"
    | "count" -> experiment () @ second ()
    | _ -> gate ()

printfn
    "%d items (%d yes, %d no)"
    items.Length
    (items |> List.filter (fun item -> item.Label = Some true)).Length
    (items |> List.filter (fun item -> item.Label = Some false)).Length

if args[1] = "count" then
    exit 0

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
let none = CancellationToken.None

(task {
    do! ModelGuard.ensure (ModelGuard.live mode) "before the questions"

    for item in items do
        let! today =
            Shared.yesNoOdds engine "beatcheck" ArcPrompts.beatRule (ArcPrompts.beatQuestion item.Event item.Input item.Told) none

        let! main = Shared.yesNoOdds engine "beatcheck" mainRule (mainQuestion item.Event item.Input item.Told) none

        File.AppendAllText(
            out,
            Json.serialize
                {| Name = item.Name
                   Label = item.Label
                   Today = Notebook.yes today
                   Main = Notebook.yes main
                   TodayOdds = today
                   MainOdds = main |}
            + "\n"
        )

    if args[1] = "tune" then
        let lines = rows out

        for wording in [ "Today"; "Main" ] do
            let wrong (label: bool) =
                lines
                |> List.filter (fun row ->
                    row.GetProperty("Label").ValueKind = (if label then JsonValueKind.True else JsonValueKind.False)
                    && row.GetProperty(wording).ValueKind <> (if label then JsonValueKind.True else JsonValueKind.False))
                |> List.map (fun row -> string row "Name")

            printfn "%s: wrong yes %d %A" wording (wrong false).Length (wrong false)
            printfn "%s: wrong no %d %A" wording (wrong true).Length (wrong true)
})
    .GetAwaiter()
    .GetResult()
