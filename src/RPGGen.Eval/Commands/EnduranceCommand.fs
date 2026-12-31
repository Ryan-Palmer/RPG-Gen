/// The endurance run (docs/design/endurance.md): the player-bot plays a long story on the real server, which is killed in the
/// middle of a turn between the pieces, and code checks every page.
module RPGGen.Eval.EnduranceCommand

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

// ---------- The check ----------

let private told (finding: Endurance.Finding) = $"  p{finding.Page} {finding.Weight}: {finding.Check}: {finding.What}"

/// Each story of a run: from its story folders, or from the run's pages.jsonl.
let private storiesOf (folder: string) : (string * Page list) list =
    let pages = Path.Combine(folder, "pages.jsonl")

    if File.Exists pages && not (File.Exists(Path.Combine(folder, "story.json"))) then
        RescoreCommand.savedPages folder
        |> Result.defaultWith failwith
        |> List.groupBy (fun line -> $"{line.Scenario}-s{line.Seed}")
        |> List.map (fun (story, lines) -> story, lines |> List.map _.Page)
    else
        let stories = Path.Combine(folder, "stories")
        let root = if Directory.Exists stories then stories else folder

        Store.list (Store.StoriesRoot root)
        |> List.choose (fun header ->
            Store.load (Store.StoriesRoot root) header.Id
            |> Result.map (fun story -> header.Id, story.Pages)
            |> Result.teeError (printfn "%s DOES NOT OPEN: %s" header.Id)
            |> Result.toOption)

/// One line of <story>.turns.jsonl: what was sent and what came of it. `Seconds` until the page could be read, `All` until
/// the server was done with the turn.
type TurnLine =
    { At: DateTimeOffset
      Page: int
      What: string
      Input: string
      Seconds: float
      All: float
      Outcome: string }

/// The bot's own requests are no part of the play.
let private botNames = set [ "playermove"; "followermove" ]

/// What the logs of an endurance run's story show: the server's own words of trouble, the requests, the turns.
let private readLogs (run: string) (story: string) =
    let file name = Path.Combine(run, $"{story}.{name}")

    let lines name = if File.Exists(file name) then File.ReadAllLines(file name) |> Array.toList else []

    printfn "\nLOGS of %s" story

    lines "server.log"
    |> List.filter (fun line ->
        not (line.StartsWith "info:" || line.StartsWith "      " || line.StartsWith "===" || line.Trim() = ""))
    |> List.countBy (fun line -> line.Substring(0, min 160 line.Length))
    |> List.iter (fun (line, count) -> printfn "  %dx %s" count line)

    lines "log.txt" |> List.filter _.Contains("BROKEN") |> List.iter (printfn "  %s")

    let read name = if File.Exists(file name) then Jsonl.read (file name) |> Result.defaultWith failwith else []

    let requests =
        read "requests.jsonl"
        |> List.filter (fun (request: Endurance.Request) -> not (botNames.Contains request.Name))

    Endurance.ofRequests requests
    |> List.countBy told
    |> List.iter (fun (line, count) -> printfn "%s (%dx)" line count)

    let sized = requests |> List.filter _.Prompt.IsSome

    for name, asked in
        sized
        |> List.groupBy _.Name
        |> List.sortByDescending (snd >> List.map _.Prompt >> List.max)
        |> List.truncate 8 do
        let largest from =
            asked
            |> List.filter (fun request -> request.Page / 15 = from)
            |> List.choose _.Prompt
            |> function
                | [] -> "-"
                | sizes -> string (List.max sizes)

        let row = [ 0 .. (asked |> List.map _.Page |> List.max) / 15 ] |> List.map largest |> String.concat "  "
        printfn "  largest %-22s %s" name row

    let turns: TurnLine list = read "turns.jsonl"

    for outcome, count in turns |> List.countBy _.Outcome |> List.filter (fst >> (<>) "page") do
        printfn "  %dx %s" count outcome

    for from, stretch in
        turns
        |> List.filter (fun turn -> turn.Outcome = "page" && turn.Page > 0)
        |> List.groupBy (fun turn -> (turn.Page - 1) / 15) do
        let seconds value = stretch |> List.map value |> List.sort
        let page, all = seconds _.Seconds, seconds _.All
        let middle (sorted: float list) = sorted[sorted.Length / 2]

        printfn
            "  pages %d-%d: page in %.1f s (longest %.1f), over in %.1f s (longest %.1f)"
            (from * 15 + 1)
            (from * 15 + 15)
            (middle page)
            (List.last page)
            (middle all)
            (List.last all)

/// Prints every finding of every story in the folder, and how many stories have each kind.
let check (folder: string) : int =
    let found =
        [ for story, pages in storiesOf folder do
              let findings = Endurance.ofStory pages
              printfn "%s: %d pages, ended %A" story pages.Length (Metrics.endOf pages)
              findings |> List.iter (told >> printfn "%s")

              for stage, medians in Endurance.stretches pages |> List.truncate 8 do
                  let row = medians |> List.map (fun seconds -> $"{seconds:F1}") |> String.concat "  "
                  printfn "  %-16s %s" stage row

              story, findings ]

    for file in Directory.GetFiles(folder, "*.start.json") do
        readLogs folder ((Path.GetFileName file |> string).Replace(".start.json", ""))

    printfn "\nALL: %d stories" found.Length

    found
    |> List.collect (fun (story, findings) ->
        findings |> List.map (fun finding -> (finding.Weight, finding.Check), story))
    |> List.groupBy fst
    |> List.sortBy (fun (kind, rows) -> fst kind, -rows.Length)
    |> List.iter (fun ((weight, check), rows) ->
        printfn "  %A %s: %d in %d stories" weight check rows.Length (rows |> List.distinct |> List.length))

    0

// ---------- The play ----------

type Play =
    { Run: string
      Story: string
      Minutes: int
      Pages: int
      Server: string
      Model: Uri }

/// Where a story stands between two pieces of its play.
type State =
    {
        Id: string
        /// Turns sent, with those that made no page.
        Turns: int
        /// Turns without a page, one after another.
        Stuck: int
        /// A hash of each page as the story held it when the last turn was over.
        Seen: string list
        /// The page at which each thing was done that is done once.
        Done: string list
        Over: string option
    }

let private address = "http://127.0.0.1:5590"

let private hash (page: Page) = Json.serialize page |> Encoding.UTF8.GetBytes |> SHA256.HashData |> Convert.ToHexString

/// Waits until the server answers, asking twice a second.
let rec private answering (http: HttpClient) (left: int) : Task =
    task {
        let! answers =
            task {
                try
                    use! response = http.GetAsync $"{address}/api/stories"
                    return response.IsSuccessStatusCode
                with _ ->
                    return false
            }

        if not answers then
            if left = 0 then
                failwith "the server did not start (see its log)"

            do! Task.Delay 500
            do! answering http (left - 1)
    }

/// The server, our own process, its words added to server.log.
let private startServer (play: Play) (http: HttpClient) =
    task {
        let start = ProcessStartInfo(play.Server, RedirectStandardOutput = true, RedirectStandardError = true)

        [ "--urls"
          address
          "--stories"
          Path.Combine(play.Run, "stories")
          "--characters"
          Path.Combine(play.Run, "characters")
          "--comfy"
          "off"
          "--voice"
          "off"
          "--model"
          string play.Model ]
        |> List.iter start.ArgumentList.Add

        let log = Path.Combine(play.Run, $"{play.Story}.server.log")
        let gate = obj ()

        let write (line: string | null) =
            match line with
            | null -> ()
            | line -> lock gate (fun () -> File.AppendAllText(log, line + "\n"))

        write $"=== started {DateTimeOffset.Now}"
        let server = new Process(StartInfo = start)
        server.OutputDataReceived.Add(fun args -> write args.Data)
        server.ErrorDataReceived.Add(fun args -> write args.Data)
        server.Start() |> ignore
        server.BeginOutputReadLine()
        server.BeginErrorReadLine()

        do! answering http 120
        return server
    }

let private kill (server: Process) =
    if not server.HasExited then
        server.Kill true
        server.WaitForExit()

/// The names of a stream's events with their data (narration left out), and the seconds until the page and until the end.
type private Streamed =
    { StoryId: string option
      Events: (string * string) list
      PageAt: float option
      All: float }

let rec private readEvents
    (reader: StreamReader)
    (clock: Stopwatch)
    (events: (string * string) list)
    (pageAt: float option)
    =
    task {
        match! reader.ReadLineAsync() with
        | null -> return List.rev events, pageAt
        | line when line.StartsWith "event: " && line <> "event: NarrationDelta" ->
            let name = line.Substring 7
            let! data = reader.ReadLineAsync()
            let data = data |> Option.ofObj |> Option.defaultValue ""
            let at = if name = "PageReady" then Some clock.Elapsed.TotalSeconds else pageAt
            return! readEvents reader clock ((name, data) :: events) at
        | _ -> return! readEvents reader clock events pageAt
    }

let private post (http: HttpClient) (path: string) (body: string) =
    task {
        let clock = Stopwatch.StartNew()
        use request = new HttpRequestMessage(HttpMethod.Post, address + path)
        request.Content <- new StringContent(body, Encoding.UTF8, "application/json")
        use! response = http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead)

        let id =
            match response.Headers.TryGetValues "x-story-id" with
            | true, values -> values |> Option.ofObj |> Option.bind Seq.tryHead
            | _ -> None

        if not response.IsSuccessStatusCode then
            let! words = response.Content.ReadAsStringAsync()

            return
                { StoryId = id
                  Events = [ $"HTTP {int response.StatusCode}", words ]
                  PageAt = None
                  All = clock.Elapsed.TotalSeconds }
        else
            use! stream = response.Content.ReadAsStreamAsync()
            use reader = new StreamReader(stream)

            let! events, pageAt = readEvents reader clock [] None

            return
                { StoryId = id
                  Events = events
                  PageAt = pageAt
                  All = clock.Elapsed.TotalSeconds }
    }

let private outcomeOf (streamed: Streamed) =
    streamed.Events
    |> List.tryPick (fun (name, data) ->
        if name = "Failed" || name.StartsWith "HTTP" then
            Some $"{name}: {data.Substring(0, min 300 data.Length)}"
        else
            None)
    |> Option.defaultValue (if streamed.PageAt.IsSome then "page" else "no page")

let rec private playOn (timeIsUp: unit -> bool) (takeTurn: State -> Task<State>) (state: State) : Task<State> =
    task {
        if state.Over.IsSome || timeIsUp () then
            return state
        else
            let! next = takeTurn state
            return! playOn timeIsUp takeTurn next
    }

/// What the player does now and then besides playing on: each once, at the first turn from its page on.
let private chores =
    [ 10, "ask", "How much gold do we have, and who are we looking for?"
      15, "rest", "We find a safe place, make camp and take a long rest."
      20, "undo", ""
      32, "ask", "Where are we now, and what do we carry?"
      38, "rest", "We find a safe place, make camp and take a long rest."
      45, "undo", "" ]

/// What the book reads of a story.
let private views = [ ""; "/book"; "/screen"; "/screen/notebook"; "/screen/arc"; "/commands" ]

let play (play: Play) : Task<int> =
    task {
        let root = Store.StoriesRoot(Path.Combine(play.Run, "stories"))
        let file name = Path.Combine(play.Run, $"{play.Story}.{name}")
        use http = new HttpClient(Timeout = TimeSpan.FromMinutes 15.0)
        let clock = Stopwatch.StartNew()
        let timeIsUp () = clock.Elapsed.TotalMinutes >= float play.Minutes

        let log (line: string) =
            printfn "%s" line
            File.AppendAllText(file "log.txt", line + "\n")

        let engine =
            { Shared.create
                  http
                  { Llm.defaults with
                      Endpoint = string play.Model } with
                Notebook = true }

        use start = JsonDocument.Parse(File.ReadAllText(file "start.json"))

        let persona =
            start.RootElement.GetProperty("Persona").GetString()
            |> string
            |> EvalPrompts.persona
            |> Result.defaultWith failwith

        let move = Runner.botMove engine persona (fun page line -> log $"  p{page} {line}")

        let save (state: State) =
            File.WriteAllText(file "state.json", Json.serialize state)
            state

        let record page what input (streamed: Streamed) =
            let outcome = outcomeOf streamed

            Jsonl.append
                (file "turns.jsonl")
                { At = DateTimeOffset.Now
                  Page = page
                  What = what
                  Input = input
                  Seconds = streamed.PageAt |> Option.defaultValue 0.0
                  All = streamed.All
                  Outcome = outcome }

            log $"p{page} {what} {streamed.All:F1}s {outcome}"
            outcome

        /// The page that the requests from now on are for, when a recorder listens.
        let mark (page: int) =
            task {
                try
                    use! _response = http.GetAsync(Uri(play.Model, $"/page/{page}"))
                    ()
                with _ ->
                    ()
            }

        let pagesOf (id: string) =
            Store.load root id
            |> Result.map _.Pages
            |> Result.defaultWith (fun error -> failwith $"the story does not open: {error}")

        let! server = startServer play http
        // Also when a fault of ours ends the piece.
        use _ =
            { new IDisposable with
                member _.Dispose() = kill server }

        let shown (page: Page) =
            {| Number = page.Number
               Narration = page.Narration |}

        /// Each view of the story, timed.
        let look (id: string) (page: int) =
            task {
                for view in views do
                    let clock = Stopwatch.StartNew()
                    use! response = http.GetAsync $"{address}/api/stories/{id}{view}"
                    let! body = response.Content.ReadAsByteArrayAsync()

                    if not response.IsSuccessStatusCode then
                        log $"BROKEN p{page} view {view}: {int response.StatusCode}"

                    Jsonl.append
                        (file "views.jsonl")
                        {| Page = page
                           View = view
                           Status = int response.StatusCode
                           Bytes = body.Length
                           Milliseconds = clock.ElapsedMilliseconds |}
            }

        /// The story as it was before the server was killed: every page then seen reads the same.
        let sameAsBefore (state: State) =
            let now = pagesOf state.Id |> List.map hash
            let kept = List.truncate state.Seen.Length now

            if kept = state.Seen then
                log $"opened again: {state.Seen.Length} pages as they were, {now.Length} now"
            else
                let first =
                    List.zip (List.truncate kept.Length state.Seen) kept
                    |> List.tryFindIndex (fun (was, is) -> was <> is)

                log $"BROKEN opened again: {state.Seen.Length} pages then, {now.Length} now, first other page {first}"

        let begin' () =
            task {
                do! mark 0
                let! streamed = post http "/api/stories" (start.RootElement.GetProperty("Begin").GetRawText())
                let outcome = record 0 "begin" "" streamed

                match streamed.StoryId with
                | Some id when outcome = "page" ->
                    return
                        save
                            { Id = id
                              Turns = 0
                              Stuck = 0
                              Seen = pagesOf id |> List.map hash
                              Done = []
                              Over = None }
                | _ -> return failwith $"the story did not begin: {outcome}"
            }

        let turnBody (last: Page) (sent: Shared.PlayerTurn) =
            Json.serialize
                {| Input = sent.Input
                   Answering = sent.Answering
                   Toward = sent.Toward
                   LastPage = shown last |}

        let send (state: State) (pages: Page list) what (sent: Shared.PlayerTurn) =
            task {
                do! mark pages.Length
                let last = List.last pages
                let path = $"/api/stories/{state.Id}/turns"
                let! streamed = post http path (turnBody last sent)
                let outcome = record pages.Length what sent.Input streamed

                // The DM asks first (#224): the player goes on with their words.
                if streamed.Events |> List.exists (fst >> (=) "Questioned") then
                    let! streamed = post http path (turnBody last { sent with Answering = true })
                    return record pages.Length "answered" sent.Input streamed
                else
                    return outcome
            }

        let after (state: State) (did: string option) outcome =
            let pages = pagesOf state.Id
            let stuck = if outcome = "page" then 0 else state.Stuck + 1

            save
                { state with
                    Turns = state.Turns + 1
                    Stuck = stuck
                    Seen = pages |> List.map hash
                    Done = state.Done @ Option.toList did
                    Over =
                        match Metrics.endOf pages with
                        | Some ended -> Some $"{ended.Cause} on page {ended.Page}"
                        | None when stuck >= 4 -> Some "BROKEN: four turns in a row made no page"
                        | None when pages.Length > play.Pages -> Some "played to its length"
                        | None when state.Turns > 2 * play.Pages -> Some "BROKEN: too many turns for its pages"
                        | None -> None }

        let takeTurn (state: State) =
            task {
                let pages = pagesOf state.Id
                let page = pages.Length

                let chore =
                    chores
                    |> List.tryFind (fun (from, what, _) ->
                        page >= from
                        && not (List.contains $"{what}{from}" state.Done)
                        // No camp is made in a fight.
                        && (what <> "rest" || (Evolve.ofPages pages).Combat.IsNone))

                if page % 10 = 0 then
                    do! look state.Id page

                match chore with
                | Some(from, "ask", words) ->
                    let! streamed = post http $"/api/stories/{state.Id}/ask" (Json.serialize {| Question = words |})
                    let refused = streamed.Events |> List.exists (fun (name, _) -> name.StartsWith "HTTP")
                    record page "ask" words streamed |> ignore

                    if refused then
                        log $"BROKEN p{page} ask"

                    return after { state with Stuck = 0 } (Some $"ask{from}") "page"
                | Some(from, "undo", _) ->
                    let body = Json.serialize {| LastPage = shown (List.last pages) |}
                    let! streamed = post http $"/api/stories/{state.Id}/undo" body
                    let left = pagesOf state.Id
                    record page "undo" "" streamed |> ignore
                    let same = List.truncate left.Length state.Seen = List.map hash left

                    if left.Length <> page - 1 || not same then
                        log $"BROKEN p{page} undo: {left.Length} pages left, the same as before: {same}"

                    return after state (Some $"undo{from}") "page"
                | Some(from, what, words) ->
                    let! outcome = send state pages what (Shared.PlayerTurn.first words)
                    return after state (Some $"{what}{from}") outcome
                | None ->
                    match! move pages with
                    | Error error ->
                        log $"PLAYER-BOT: {error.Split('\n')[0]}"
                        return after state None "the player-bot gave no move"
                    | Ok sent ->
                        let! outcome = send state pages "turn" sent
                        return after state None outcome
            }

        /// A turn begun, and the server killed a few seconds into it.
        let killInTurn (state: State) =
            task {
                let pages = pagesOf state.Id
                let wait = 1000 + 1700 * (pages.Length % 7)
                let sending = send state pages "killed" (Shared.PlayerTurn.first "We look round here and talk it over.")
                let! _ = Task.WhenAny(sending, Task.Delay wait)
                kill server
                log $"p{pages.Length} the server was killed {wait} ms into a turn"

                try
                    let! _ = sending
                    ()
                with error ->
                    log $"  its stream: {error.Message.Split('\n')[0]}"
            }

        let! state =
            task {
                if File.Exists(file "state.json") then
                    let state =
                        Json.deserialize<State>(File.ReadAllText(file "state.json")) |> Result.defaultWith failwith

                    sameAsBefore state
                    do! look state.Id state.Seen.Length
                    return state
                else
                    return! begin' ()
            }

        let! state = playOn timeIsUp takeTurn state

        match state.Over with
        | None ->
            do! killInTurn state
            return 10
        | Some over ->
            kill server
            log $"OVER: {over}"
            let! server = startServer play http

            use _ =
                { new IDisposable with
                    member _.Dispose() = kill server }

            sameAsBefore state
            do! look state.Id state.Seen.Length
            return 0
    }
