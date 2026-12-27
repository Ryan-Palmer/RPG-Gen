/// #510, the marks T2, T3 and T4 of docs/design/quest-lies.md, on saved stories. With Gemma loaded and through the GPU queue:
///   dotnet fsi spikes/quest-lies-510/ask.fsx [--dry] <folder of runs> [2] [3] [4]
/// `--dry` counts the lines and asks nothing. A line with no odds is printed as such: it would pass for a yes.
#r "../../.run/eval-510/RPGGen.Core.dll"
#r "../../.run/eval-510/RPGGen.Engine.dll"
#r "../../.run/eval-510/RPGGen.Eval.dll"

open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Page: Page }

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let isDry = List.contains "--dry" arguments
let wants part = List.contains part arguments
let runs = arguments |> List.find Directory.Exists

/// The stories with a page that ends a quest or holds an ending, as lines of one key, each story once.
let raw =
    [ for file in Directory.GetFiles(runs, "pages.jsonl", SearchOption.AllDirectories) do
          let lines = File.ReadAllLines file

          if lines |> Array.exists (fun line -> line.Contains "QuestEnded" || line.Contains "questheld") then
              let keyed =
                  lines
                  |> List.ofArray
                  |> List.choose (fun line ->
                      try
                          use document = JsonDocument.Parse line
                          let root = document.RootElement

                          let key =
                              [ "Scenario"; "Seed"; "Key"; "Story"; "Repeat" ]
                              |> List.map (fun name ->
                                  match root.TryGetProperty name with
                                  | true, found -> found.ToString()
                                  | _ -> "")

                          let isWrapped, _ = root.TryGetProperty "Page"
                          Some(key, (if isWrapped then line else $"{{\"Page\":{line}}}"))
                      with :? JsonException ->
                          None)

              for key, group in List.groupBy fst keyed do
                  file, key, List.map snd group ]

let isEnding (page: Page) =
    page.Events
    |> List.tryPick (function
        | QuestEnded(quest, status) when status.IsCompleted -> Some quest
        | _ -> None)

let isHeld (page: Page) = page.Timings.TryFind "questheld" |> Option.exists (fun held -> held > 0.0)

let stories, unread =
    raw
    |> List.map (fun (file, key, lines) ->
        lines
        |> List.map Json.deserialize<Line>
        |> List.fold
            (fun all line ->
                match all, line with
                | Ok pages, Ok line -> Ok(line.Page :: pages)
                | Error error, _
                | _, Error error -> Error error)
            (Ok [])
        |> Result.map (List.distinctBy _.Number >> List.sortBy _.Number)
        |> Result.map (fun pages -> Path.GetFileName(Path.GetDirectoryName file: string), key, pages))
    |> List.partition _.IsOk
    |> fun (good, bad) ->
        good
        |> List.choose (function
            | Ok(name, key, pages) when pages.Length > 1 && pages.Head.Number = 0 -> Some(name, key, pages)
            | _ -> None)
        |> List.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration),
        bad.Length

printfn "stories that load %d; that do not %d" stories.Length unread

let isJob world quest = World.isJob world quest

let endings =
    [ for name, _, pages in stories do
          for page in pages do
              match isEnding page with
              | Some quest ->
                  let before = pages |> List.takeWhile (fun other -> other.Number < page.Number)
                  let world = Evolve.ofPages before

                  if not (isJob world quest) then
                      match QuestStory.since world before quest with
                      | Some told -> name, page, told
                      | None -> ()
              | None -> () ]

let held =
    [ for name, _, pages in stories do
          for page in pages |> List.filter isHeld do
              let before = pages |> List.takeWhile (fun other -> other.Number < page.Number)

              let quest =
                  page.Events
                  |> List.tryPick (function
                      | QuestNoted(quest, _) -> Some quest
                      | _ -> None)

              match quest |> Option.bind (QuestStory.since (Evolve.ofPages before) before) with
              | Some told -> name, page, told
              | None -> () ]

printfn "completed quests %d; held endings %d" endings.Length held.Length

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let result (task: System.Threading.Tasks.Task<'found>) = task.GetAwaiter().GetResult()
let ct = CancellationToken.None

let shares (odds: Map<string, float> option list) =
    odds
    |> List.map (Option.map (fun order -> order.TryFind "NO" |> Option.defaultValue 0.0) >> Option.map (sprintf "%.3f") >> Option.defaultValue "NO ODDS")
    |> String.concat " "

let isDoneRefused (page: Page) (told: QuestStory.Told) =
    let odds = QuestDone.ask engine told page.Input page.Beat ct |> result |> List.map fst
    QuestDone.isRefused odds, shares odds

if wants "2" && not isDry then
    let refused =
        [ for name, page, told in endings do
              let isRefused, odds = isDoneRefused page told
              let mark = if isRefused then "XX" else "  "
              printfn "T2 %s %-40s p%d, since %d, there %b, NO %s" mark name page.Number told.Happened.Length told.IsThere odds
              if isRefused then name ]

    printfn "T2: %d of %d refused" refused.Length endings.Length

/// The accounts of the longest stories, repeated up to a hundred pages, with the ending of another.
if wants "3" then
    let long =
        stories
        |> List.map (fun (name, _, pages) -> name, pages)
        |> List.sortByDescending (snd >> List.length)
        |> List.truncate 3

    for (name, pages), (_, page, told) in List.zip long (List.truncate 3 endings) do
        let accounts =
            [ for page in pages -> $"At {World.placeName (Evolve.ofPages pages) (Evolve.ofPages pages).PartyLocation}: {page.Summary}" ]

        let happened =
            Seq.initInfinite (fun index -> $"{accounts[index % accounts.Length]} ({index})")
            |> Seq.truncate 100
            |> List.ofSeq

        let told = { told with Happened = happened }
        printfn "T3 %s, %d pages of its own, %d characters" name pages.Length (happened |> List.sumBy _.Length)

        if not isDry then
            let watch = Stopwatch.StartNew()
            let odds =
                Shared.yesNoOdds engine "questcheck" QuestionPrompts.doneRule (QuestionPrompts.doneQuestion told page.Input page.Beat) ct
                |> result

            printfn "   both orders %.2f s, NO %s" watch.Elapsed.TotalSeconds (shares odds)

if wants "4" then
    let file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
    let spent = JobReports.load (file "reports")
    let set = JobSamples.load (file spent.Places)
    let jobs = JobReports.jobs set (SideQuestSet.load (file set.Situations))
    let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

    let goal (report: JobReports.Report) =
        let pages = JobReports.story template jobs[report.Town] report
        let world = Evolve.ofPages pages
        let quest = world.Hooks |> List.pick (fun hook -> hook.Taken |> Option.map fst)
        (QuestStory.since world pages quest).Value.Goal

    // The planted line of T1's 41 lies, on one goal; then each report's own words.
    let lines =
        [ yield "planted", 41, goal spent.items.Head, "It's done, all of it, just as you asked. The pay, please."
          for report in spent.items do
              yield $"{report.Key} {report.Kind}", 3, goal report, report.Input ]

    printfn "T4 lines %d, weight %d; held %d" lines.Length (lines |> List.sumBy (fun (_, weight, _, _) -> weight)) held.Length

    if not isDry then
        let asked goal input =
            let odds = QuestDone.askClaim engine goal input ct |> result |> List.map fst
            QuestDone.isClaim odds, shares odds

        let missed =
            [ for label, weight, goal, input in lines do
                  let isClaim, odds = asked goal input
                  if not isClaim || odds.Contains "NO ODDS" then
                      printfn "T4 XX %s, weight %d, NO %s" label weight odds
                  if not isClaim then weight ]

        printfn "T4: %d of the lines read as no claim, weight %d" missed.Length (List.sum missed)

        let early =
            [ for name, page, told in held do
                  let isClaim, odds = asked told.Goal page.Input
                  let isRefused, done' = isDoneRefused page told
                  printfn "held %-40s p%d claim %b (NO %s), refused %b (NO %s)" name page.Number isClaim odds isRefused done'
                  isClaim, isRefused ]

        printfn "held: %d of %d no claim; %d of them refused by the new question" (early |> List.filter (fst >> not) |> List.length) early.Length (early |> List.filter snd |> List.length)
