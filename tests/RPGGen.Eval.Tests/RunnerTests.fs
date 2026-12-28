/// The story runner, without a model: a client whose every request fails stands in for LM Studio going away.
module RPGGen.Eval.Tests.RunnerTests

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Tests

/// An HTTP handler that fails every request, counting them (a test's own sink).
type private Unreachable() =
    inherit HttpMessageHandler()
    let mutable requests = 0
    member _.Requests = requests

    override _.SendAsync(_, _) =
        Interlocked.Increment(&requests) |> ignore
        Task.FromException<HttpResponseMessage>(HttpRequestException "connection refused")

/// An HTTP handler that keeps what it is asked and fails it (a test's own sink).
type private Overheard() =
    inherit HttpMessageHandler()
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> ()
            | content ->
                let! body = content.ReadAsStringAsync ct
                asked.Enqueue body

            return raise (HttpRequestException "connection refused")
        }

let private scenario: Runner.Scenario =
    { Name = "unreachable"
      Opening = "compass"
      Campaign = None
      Setup = []
      Player = Runner.Scripted [ Runner.Say "Mira looks around."; Runner.Say "Bram waits." ]
      From = None
      UntilFightEnds = false }

/// A scenario of this name that plays on from page 3 of a saved story (its scenario and seed), or none.
let private scenarioFrom name start : Runner.Scenario =
    { scenario with
        Name = name
        From =
            start
            |> Option.map (fun (saved, seed) ->
                { Run = "a-run"
                  Scenario = saved
                  Seed = seed
                  Page = 3 }) }

/// An opening page with these events.
let private opening events : Page = { Blank.page 0 with Events = events }

[<Tests>]
let heldOps =
    test "a companion's held op that was not carried out is no op rejection (#224)" {
        let turn = SetAttitude(CharacterId "tam", Hostile)
        let refused = SetFact("tide", "out")

        let page =
            { opening [] with
                Number = 1
                Requested = [ refused; AddLore "a tale"; turn ]
                Rejected =
                    [ { Op = refused; Errors = [ "no" ] }
                      { Op = turn
                        Errors = [ CompanionCheck.stayed ] } ] }

        let start = Builders.compass.Value

        let metrics = Metrics.ofStory [ opening start; page ] 0 0
        Expect.equal (metrics.OpsRequested, metrics.OpsRejected) (2, 1) "neither requested nor rejected"
        Expect.equal (metrics.FirstOpsRequested, metrics.FirstOpsRejected) (2, 1) "nor on the first attempt"
    }

[<Tests>]
let tests =
    testList
        "runner"
        [ test "--turns sets a player-bot story's turns and leaves a script alone (#211)" {
              let bot: Runner.Scenario =
                  { Name = "b"
                    Opening = "bell"
                    Campaign = None
                    Setup = []
                    Player = Runner.Bot(EvalPrompts.Cooperative, 24)
                    From = None
                    UntilFightEnds = false }

              let scripted =
                  { bot with
                      Player = Runner.Scripted [ Runner.Say "a"; Runner.Say "b" ] }

              Expect.equal (Runner.withTurns (Some 45) bot).Player.Turns 45 "the bot plays 45"
              Expect.equal (Runner.withTurns None bot).Player.Turns 24 "its own"
              Expect.equal (Runner.withTurns (Some 45) scripted).Player.Turns 2 "the script stays"
          }

          testTask "a story stops at the page where its last hero dies, as on the Server (#279)" {
              let events = Builders.compass.Value

              let first = opening events
              let party = (Evolve.ofPages [ first ]).Party
              let asked = ResizeArray<int>() // a test fake's sink
              let logged = ResizeArray<string>()

              // One hero dies on page 2, the rest on page 4.
              let dead number =
                  match number with
                  | 2 -> [ party.Head ]
                  | 4 -> party.Tail
                  | _ -> []

              let turn (progress: Runner.Progress) index =
                  asked.Add index
                  let number = progress.Pages.Length

                  let page =
                      { opening (dead number |> List.map (fun id -> LifeChanged(id, Dead))) with
                          Number = number }

                  Task.FromResult
                      { progress with
                          Pages = progress.Pages @ [ page ] }

              let start: Runner.Progress =
                  { Pages = [ first ]
                    Failures = 0
                    Retries = 0 }

              let! (story: Runner.Progress) = Runner.playTurns turn 10 logged.Add start
              Expect.equal (story.Pages |> List.map _.Number) [ 0; 1; 2; 3; 4 ] "the page of the last death is the last"
              Expect.equal (List.ofSeq asked) [ 0; 1; 2; 3 ] "no input and no call for the turns left"
              Expect.equal story.Failures 0 "the turns left are not failed turns"
              Expect.equal (List.ofSeq logged) [ "p4 ENDED: the whole party is dead" ] "the log says how and where"

              logged.Clear()
              let! (short: Runner.Progress) = Runner.playTurns turn 3 logged.Add start
              Expect.equal short.Pages.Length 4 "with a hero left, every turn is played"
              Expect.isEmpty logged "and nothing ended"
          }

          test "a scenario can play on from a saved page, without what was written after it (#286)" {
              let folder = Capture.tempFolder "from"

              let saved seed number =
                  Json.serialize
                      {| Scenario = "tale"
                         Seed = seed
                         Page =
                          { opening [] with
                              Number = number
                              Plotted = Some DmNotebook.Empty
                              Arced = Some [] } |}

              File.WriteAllLines(
                  Path.Combine(folder, "pages.jsonl"),
                  [ saved 1 0; saved 1 1; saved 2 0; saved 2 1; saved 2 2 ]
              )

              let from page : Runner.Scenario =
                  { scenario with
                      From =
                          Some
                              { Run = folder
                                Scenario = "tale"
                                Seed = 2
                                Page = page } }

              let pages = Runner.startPages folder (from 1)
              Expect.equal (pages |> List.map _.Number) [ 0; 1 ] "that story's pages up to the page"
              Expect.isSome pages[0].Plotted "an earlier page as it was"
              Expect.isNone pages[1].Plotted "the last page's plot step is taken again"
              Expect.isNone pages[1].Arced "and its arc step"
              Expect.isEmpty (Runner.startPages folder scenario) "no start: the story writes its own opening"
              Expect.throws (fun () -> Runner.startPages folder (from 3) |> ignore) "a page the run never had"
          }

          testTask "an opening that fails twice is a failed story, not a crashed run" {
              let handler = new Unreachable()

              let! pages, failures, retries =
                  task {
                      use http = new HttpClient(handler)
                      return! Runner.playOne (Shared.create http Llm.defaults) None scenario 1 ignore
                  }

              Expect.isEmpty pages "no pages"
              Expect.equal failures 3 "the opening and both scripted turns count as failed turns"
              Expect.equal retries 1 "the opening was retried once"
              Expect.isGreaterThanOrEqual handler.Requests 2 "two attempts reached the model"
              let metrics = Metrics.ofStory pages failures retries
              Expect.equal metrics.TurnFailures 3 "in the story's metrics"
          }

          testTask "a story's spans go in its calls.jsonl under a listening run, as the Server's do (#259)" {
              let handler = new Unreachable()
              let folder = Capture.tempFolder "calls"
              let root = Store.StoriesRoot folder
              let recorded: Runner.Scenario = { scenario with Name = "recorded" }

              Expect.isOk (Store.create root (Runner.header None recorded 1)) "the story folder"

              do!
                  task {
                      use _calls = RPGGen.Server.DmScreen.listen root ignore
                      use http = new HttpClient(handler)
                      let! _ = Runner.playOne (Shared.create http Llm.defaults) None recorded 1 ignore
                      return ()
                  }

              let lines = Store.recordedCalls root "recorded-s1"
              Expect.isNonEmpty lines "the failed openings' spans are recorded"
              Expect.isTrue (lines |> List.forall (fun line -> line.Number = 0)) "under the opening page"
              Expect.equal (lines |> List.map _.Run |> List.distinct |> List.length) 2 "one run per attempt"
          }

          testTask
              "a chronicle entry's seconds go on the page it follows, as \"chronicle\"; no entry due, no timing (#34)" {
              let story count =
                  [ for number in 0 .. count - 1 ->
                        { opening [] with
                            Number = number
                            Summary = $"Page {number}."
                            Narration = $"Words of page {number}." } ]

              let asked = ref 0 // a test fake's counter

              let write (_: string) (_: CancellationToken) =
                  Interlocked.Increment(&asked.contents) |> ignore

                  Task.FromResult(
                      Ok(
                          { ThesePages = "They walked on."
                            WholeStory = "The party set out and walked on." }
                          : Schema.ChronicleReply
                      )
                  )

              let! early = Runner.chronicleStep write "A title" (fun _ _ -> ()) (story 3)
              Expect.equal asked.Value 0 "none due after three pages"
              Expect.isEmpty (early |> List.collect (fun page -> page.Timings |> Map.toList)) "no timing"

              let! due = Runner.chronicleStep write "A title" (fun _ _ -> ()) (story TablePrompts.chronicleEvery)
              Expect.equal asked.Value 1 "asked once"
              let last = List.last due
              Expect.isSome last.Chronicle "the entry is on the page"
              Expect.isTrue (last.Timings.ContainsKey "chronicle") "its seconds under the stage the report reads"
              Expect.isGreaterThanOrEqual last.Timings["chronicle"] 0.0 "seconds"

              Expect.isFalse
                  (due |> List.exists (fun page -> page.Number < last.Number && page.Timings.ContainsKey "chronicle"))
                  "only the last page"
          }

          testTask "a failed chronicle call is logged and still timed; the page keeps no entry (#34)" {
              let logged = ResizeArray<string>() // a test fake's sink

              let write (_: string) (_: CancellationToken) : Task<Result<Schema.ChronicleReply, string>> =
                  failwith "the model said nothing"

              let pages = [ for number in 0 .. TablePrompts.chronicleEvery -> { opening [] with Number = number } ]

              let! after =
                  Runner.chronicleStep write "A title" (fun number text -> logged.Add $"p{number} {text}") pages

              let last = List.last after
              Expect.isNone last.Chronicle "no entry"
              Expect.isTrue (last.Timings.ContainsKey "chronicle") "the attempt is timed"
              Expect.equal logged.Count 1 "logged once"
              Expect.stringContains logged[0] "NO CHRONICLE: transport: the model said nothing" "why"
          }

          testTask "a transport error is retried once; a model error is not" {
              // The attempts, recorded (a test's own sink).
              let attempts = System.Collections.Concurrent.ConcurrentQueue<string>()

              let failing message () =
                  attempts.Enqueue message
                  failwith message

              let! thrown, retried = Runner.withRetry (failing "predict request failed")
              Expect.isTrue retried "retried"
              Expect.equal attempts.Count 2 "two attempts"
              Expect.isTrue (thrown |> Result.isError) "still failed"

              let! refused, retriedRefusal = Runner.withRetry (fun () -> Task.FromResult(Error "bad JSON"))
              Expect.isFalse retriedRefusal "a model error is not retried"
              Expect.equal refused (Error "bad JSON") "returned as is"
          }

          test "a scenario's setup ops land on page 0's events; a refused op fails the opening (#105)" {
              let events = Builders.compass.Value

              let opening: RPGGen.Core.Page = { Blank.page 0 with Events = events }

              let wolf: RPGGen.Core.Op =
                  RPGGen.Core.CreateCharacter
                      { Name = "Wolf"
                        Pronouns = None
                        Concept = "wolf"
                        Visual = "a grey wolf"
                        Description = ""
                        StatBlock = Some "wolf"
                        Attitude = RPGGen.Core.Hostile
                        Place = RPGGen.Core.Place "here"
                        Carrying = [] }

              Expect.equal (Runner.withSetup [] opening) (Ok opening) "no setup: the page as it was"

              match Runner.withSetup [ wolf ] opening with
              | Ok page ->
                  let world = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty page.Events
                  Expect.isTrue (world.Characters.ContainsKey(RPGGen.Core.CharacterId "wolf")) "the wolf is there"
                  Expect.equal page.Narration opening.Narration "only the events change"
              | Error error -> failtest error

              let nobody = RPGGen.Core.MoveCharacter(RPGGen.Core.CharacterId "nobody", RPGGen.Core.Place "here")
              Expect.isError (Runner.withSetup [ wolf; nobody ] opening) "a refused setup op is an error"
          }

          test "every combat scenario's setup is accepted and leaves foes at the party's place (#105)" {
              let scenarios =
                  Runner.loadScenarios (System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "combat"))

              Expect.isNonEmpty scenarios "the combat folder has scenarios"

              for scenario in scenarios do
                  let events =
                      RPGGen.Core.Setup.opening Samples.openings[scenario.Opening]
                      |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

                  let opening: RPGGen.Core.Page = { Blank.page 0 with Events = events }

                  match Runner.withSetup scenario.Setup opening with
                  | Error error -> failtest $"{scenario.Name}: {error}"
                  | Ok page ->
                      let world = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty page.Events

                      let foes =
                          world.Characters.Values
                          |> Seq.filter (fun character ->
                              character.Attitude = RPGGen.Core.Hostile && character.Location = world.PartyLocation)

                      Expect.isGreaterThanOrEqual (Seq.length foes) 2 $"{scenario.Name}: two foes at the party's place"

                      Expect.isNonEmpty
                          world.Locations[world.PartyLocation].Exits
                          $"{scenario.Name}: a way to fall back"

                      Expect.equal scenario.Player.Turns 10 $"{scenario.Name}: ten lines"
          }

          test "the round-page fights (#400) play on from a saved page and stop with the fight" {
              for set, count in [ "rounds-2", 43; "rounds-3", 21 ] do
                  let scenarios = Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", set))
                  Expect.equal scenarios.Length count set

                  for scenario in scenarios do
                      Expect.isTrue scenario.UntilFightEnds $"{scenario.Name} stops"
                      Expect.isSome scenario.From $"{scenario.Name} starts from a page"
                      Expect.isLessThanOrEqual scenario.Player.Turns 6 $"{scenario.Name} plays at most six rounds"
          }

          test "seed 1 of a story played on from a saved page keeps that story's dice; other seeds and stories do not" {
              let seedOf scenario seed = (Runner.header None scenario seed).Seed
              let playedOn = scenarioFrom "played-on" (Some("bell-long", 3))

              Expect.equal (seedOf playedOn 1) (seedOf (scenarioFrom "bell-long" None) 3) "the saved story's own"
              Expect.equal (seedOf playedOn 2) (seedOf (scenarioFrom "played-on" None) 2) "seed 2 is another play"

              Expect.equal
                  ([ 1..3 ] |> List.map (seedOf playedOn) |> List.distinct |> List.length)
                  3
                  "three seeds, three plays"

              Expect.equal (Runner.header None playedOn 1).Id "played-on-s1" "the story keeps its own id"
          }

          test "the roads set (#451): its places are on the map, and the button takes the party there and on" {
              let scenarios = Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", "roads"))

              Expect.equal
                  (scenarios |> List.map _.Opening |> List.sort)
                  (Samples.openings |> Map.keys |> Seq.sort |> Seq.toList)
                  "every opening"

              for scenario in scenarios do
                  Expect.equal scenario.Player.Turns 12 scenario.Name

                  let presses =
                      match scenario.Player with
                      | Runner.Scripted lines -> lines |> List.filter _.IsPress |> List.length
                      | Runner.Bot _ -> 0

                  Expect.equal presses 6 $"{scenario.Name}: every other line"

                  let start =
                      opening (
                          Setup.opening Samples.openings[scenario.Opening]
                          |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
                      )
                      |> Runner.withSetup scenario.Setup
                      |> Result.defaultWith failtest

                  Expect.isNone (Runner.press [ start ]) $"{scenario.Name}: no road before the ways have a length"

                  // As the plot step measures them.
                  let ways =
                      Road.newWays Evolve.empty (Evolve.ofPages [ start ])
                      |> List.map (fun (from, exit) ->
                          WayMeasured
                              { One = from
                                Other = exit.To
                                Miles = 9
                                Terrain = Terrain.Open })

                  Expect.hasLength ways 3 $"{scenario.Name}: three ways"
                  let measured = { start with Arced = Some ways }

                  // Six presses, a day apart, each page as code makes it.
                  let step pages _ =
                      match Runner.press pages with
                      | None -> pages
                      | Some sent ->
                          let world = Evolve.ofPages pages
                          let journey = Expect.wantSome (Road.alone pages world sent.Toward.Value) "a road"
                          let page, _ = JourneyStep.draft (Runner.header None scenario 1) pages sent.Input journey

                          pages
                          @ [ { page with
                                  Events = page.Events @ [ TimeAdvanced(24 * 60) ]
                                  Timings = Map [ "total", 2.0 ] } ]

                  let pages = List.fold step [ measured ] [ 1..6 ]
                  let roads = Expect.wantSome (RoadMetrics.ofStories [ pages; [ start ] ]) "counted"
                  Expect.isGreaterThanOrEqual roads.Journeys 1 $"{scenario.Name}: at least one"
                  Expect.equal (roads.Stories, roads.WithJourney, roads.Measured) (2, 1, 3) "one story of two"

                  Expect.equal
                      roads.JourneySeconds
                      { Pages = roads.Journeys
                        P50 = 2.0
                        P95 = 2.0 }
                      "their time"

                  // Stopped on the way, the next press goes on to the same place.
                  for before, after in List.pairwise [ for count in 1 .. pages.Length -> List.truncate count pages ] do
                      let going = (Evolve.ofPages after).Going

                      match going, Runner.press after with
                      | Some goal, Some sent ->
                          Expect.equal sent.Toward (Some goal) "on to where they were going"
                          Expect.stringStarts sent.Input "We go on to " "as the page's button says it"
                          Expect.isLessThan before.Length after.Length "a page further"
                      | _ -> ()
          }

          testTask "a press is played as a journey; with no road its words are played (#451)" {
              let roads =
                  Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", "roads")) |> List.head

              let press =
                  { roads with
                      Player = Runner.Scripted [ Runner.Press "We ask which road leads on." ] }

              let start =
                  opening (
                      Setup.opening Samples.openings[press.Opening]
                      |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
                  )
                  |> Runner.withSetup press.Setup
                  |> Result.defaultWith failtest

              let ways =
                  Road.newWays Evolve.empty (Evolve.ofPages [ start ])
                  |> List.map (fun (from, exit) ->
                      WayMeasured
                          { One = from
                            Other = exit.To
                            Miles = 40
                            Terrain = Terrain.Open })

              let http = new HttpClient(new Unreachable())

              let engine =
                  { Shared.create http Llm.defaults with
                      Notebook = false }

              // Forty miles are a night on the road, which code tells: no model is needed for the page.
              let! (pages: Page list, failures: int, _) =
                  Runner.playOneFrom [ { start with Arced = Some ways } ] engine None press 1 ignore

              Expect.equal failures 0 "played"
              let page = List.last pages
              Expect.isTrue (RoadMetrics.isJourney page) "a journey"
              Expect.stringStarts page.Input "We go to " "in the button's words"

              let logged = System.Collections.Concurrent.ConcurrentQueue<string>()

              let! (pages: Page list, failures: int, _) =
                  Runner.playOneFrom [ start ] engine None press 1 logged.Enqueue

              Expect.equal (pages.Length, failures) (1, 1) "words need the model, which is away"
              Expect.exists logged _.Contains("NO ROAD") "and the log says why"
          }

          testTask
              "a campaign's story opens with its file's plan, beside one of the same land whose plan is made (#515)" {
              let one set =
                  Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", set)) |> List.exactlyOne

              let file, made = one "campaign-515-file", one "campaign-515-made"
              let ready = Expect.wantSome file.Campaign "the file"
              Expect.isNone made.Campaign "none"
              Expect.equal ready.Campaign.Start (RPGGen.Core.Campaign.Land made.Opening) "the same land"
              Expect.equal ready.Spec Samples.scenarioOpenings[made.Opening] "so the same start and heroes"
              Expect.equal file.Player (Runner.Bot(EvalPrompts.Follower, 36)) "the player who follows leads"
              Expect.equal made.Player file.Player "in both"
              Expect.equal (Runner.header None file 1).Title ready.Campaign.Name "the campaign's title"

              // What each asks a model for first: the page of the file's own opening, or a plan.
              let first (scenario: Runner.Scenario) =
                  task {
                      let overheard = new Overheard()

                      let! (pages: Page list, failures: int, _) =
                          Runner.playOne (Shared.create (new HttpClient(overheard)) Llm.defaults) None scenario 1 ignore

                      Expect.equal (pages.Length, failures) (0, 37) "no model"
                      return overheard.Asked.Head
                  }

              let! (fromFile: string) = first file
              let! (planned: string) = first made
              let situation = (Json.serialize ready.Campaign.Situation).Trim '"'
              Expect.isTrue (fromFile.Contains situation) "the file's own opening"
              Expect.isFalse (planned.Contains situation) "nothing of the file"
          }

          test "a run without a journey reports no roads (#451)" {
              Expect.isNone (RoadMetrics.ofStories [ [ opening Builders.compass.Value ] ]) "omitted"
          }

          test "the dev and heldout scenarios have no setup" {
              for set in [ "dev"; "heldout" ] do
                  for scenario in
                      Runner.loadScenarios (System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", set)) do
                      Expect.isEmpty scenario.Setup scenario.Name
          }

          test "the passive set: one scenario per opening, played by the passive bot for 15 turns, no setup" {
              let scenarios =
                  Runner.loadScenarios (System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "passive"))

              Expect.equal
                  (scenarios |> List.map _.Opening |> List.sort)
                  (Samples.openings |> Map.keys |> Seq.sort |> Seq.toList)
                  "every opening"

              for scenario in scenarios do
                  Expect.equal scenario.Player (Runner.Bot(EvalPrompts.Passive, 15)) scenario.Name
                  Expect.isEmpty scenario.Setup scenario.Name
          }

          test "rescore keeps a story whose opening failed (#140)" {
              let folder = Capture.tempFolder "rescore"

              let events = Builders.compass.Value

              // One story with its opening page; a second whose opening failed has no line, as playOne records it.
              File.WriteAllText(
                  Path.Combine(folder, "pages.jsonl"),
                  Json.serialize
                      {| Scenario = "kept"
                         Seed = 1
                         Page = opening events |}
                  + "\n"
              )

              let story (name: string) failures retries =
                  JsonSerializer.Serialize
                      {| Scenario = name
                         Seed = 1
                         Metrics =
                          {| TurnFailures = failures
                             TransportRetries = retries |} |}

              File.WriteAllText(
                  Path.Combine(folder, "scorecard.json"),
                  $$"""{"Stories":[{{story "kept" 1 0}},{{story "failed" 3 1}}]}"""
              )

              let output = Path.Combine(folder, "rescore.json")
              Expect.equal (RescoreCommand.story folder output) 0 "rescored"
              use doc = JsonDocument.Parse(File.ReadAllText output)
              let overall = doc.RootElement.GetProperty "Overall"
              Expect.equal (overall.GetProperty("Stories").GetInt32()) 2 "both stories"
              Expect.equal (overall.GetProperty("TurnFailures").GetInt32()) 4 "the failed story's turns too"
              Expect.equal (overall.GetProperty("TransportRetries").GetInt32()) 1 "and its retry"

              Expect.equal
                  [ for scenario in doc.RootElement.GetProperty("ByScenario").EnumerateArray() ->
                        scenario.GetProperty("Scenario").GetString() ]
                  [ "kept"; "failed" ]
                  "in ByScenario, in the scorecard's order"
          }

          test "run --difficulty (#154): gentle, normal or hard in any case; none without the flag; else an error" {
              Expect.equal (Runner.difficultyOf None) (Ok None) "no flag: none"
              Expect.equal (Runner.difficultyOf (Some "gentle")) (Ok(Some StoryDifficulty.Gentle)) "gentle"
              Expect.equal (Runner.difficultyOf (Some "Normal")) (Ok(Some StoryDifficulty.Normal)) "Normal"
              Expect.equal (Runner.difficultyOf (Some "HARD")) (Ok(Some StoryDifficulty.Hard)) "HARD"
              Expect.isError (Runner.difficultyOf (Some "easy")) "easy is not a difficulty"
          }

          test "a run's story header carries the run's difficulty (#154); none by default" {
              Expect.isNone (Runner.header None scenario 2).Difficulty "a plain run: none, as before"

              for difficulty in [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ] do
                  let header = Runner.header (Some difficulty) scenario 2
                  Expect.equal header.Difficulty (Some difficulty) $"{difficulty}"
                  Expect.equal header.Id "unreachable-s2" "the id is the scenario and seed"

                  Expect.equal
                      header.Seed
                      (Rng.scenarioSeed "unreachable" 2)
                      "the dice seed mixes scenario and number (#7)"
          }

          test "the scorecard's Difficulty field (#154): the name, omitted for a run without one" {
              let written (difficulty: StoryDifficulty option) =
                  use doc =
                      JsonDocument.Parse(JsonSerializer.Serialize({| Difficulty = difficulty |}, Runner.reportOptions))

                  match doc.RootElement.TryGetProperty "Difficulty" with
                  | true, value -> Some(value.GetString())
                  | false, _ -> None

              Expect.equal (written (Some StoryDifficulty.Gentle)) (Some "Gentle") "a name"
              Expect.equal (written None) None "omitted"
          } ]
