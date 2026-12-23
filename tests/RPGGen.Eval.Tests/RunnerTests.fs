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

/// An HTTP handler that fails every request, counting them (a test's own sink).
type private Unreachable() =
    inherit HttpMessageHandler()
    let mutable requests = 0
    member _.Requests = requests

    override _.SendAsync(_, _) =
        Interlocked.Increment(&requests) |> ignore
        Task.FromException<HttpResponseMessage>(HttpRequestException "connection refused")

let private scenario: Runner.Scenario =
    { Name = "unreachable"
      Opening = "compass"
      Setup = []
      Player = Runner.Scripted [ "Mira looks around."; "Bram waits." ]
      From = None }

/// An opening page with these events.
let private opening events : Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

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

        let start = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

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
                    Setup = []
                    Player = Runner.Bot(EvalPrompts.Cooperative, 24)
                    From = None }

              let scripted =
                  { bot with
                      Player = Runner.Scripted [ "a"; "b" ] }

              Expect.equal (Runner.withTurns (Some 45) bot).Player.Turns 45 "the bot plays 45"
              Expect.equal (Runner.withTurns None bot).Player.Turns 24 "its own"
              Expect.equal (Runner.withTurns (Some 45) scripted).Player.Turns 2 "the script stays"
          }

          testTask "a story stops at the page where its last hero dies, as on the Server (#279)" {
              let events = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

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
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-from-{Guid.NewGuid():N}")
              Directory.CreateDirectory folder |> ignore

              let clock name filled : ProgressClock =
                  { Name = name
                    Owner = None
                    Steps = [ "a"; "b" ]
                    Comes = None
                    Filled = filled
                    Every = 1
                    Waited = 0
                    Stopped = false }

              let notebook =
                  { DmNotebook.Empty with
                      Clocks = [ clock "new" 0; clock "ending" 1 ] }

              try
                  let saved seed number =
                      Json.serialize
                          {| Scenario = "tale"
                             Seed = seed
                             Page =
                              { opening [] with
                                  Number = number
                                  Plotted = Some notebook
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
                                    Page = page
                                    Comes = None } }

                  let pages = Runner.startPages folder (from 1)
                  Expect.equal (pages |> List.map _.Number) [ 0; 1 ] "that story's pages up to the page"
                  Expect.equal pages[0].Plotted (Some notebook) "an earlier page as it was"
                  Expect.isNone pages[1].Plotted "the last page's plot step is taken again"
                  Expect.isNone pages[1].Arced "and its arc step"

                  let comes = Some(Arrival.Nobody NoFoe.Hazard)

                  let told =
                      { from 1 with
                          From = (from 1).From |> Option.map (fun start -> { start with Comes = comes }) }

                  Expect.equal
                      ((List.head (Runner.startPages folder told)).Plotted.Value.Clocks |> List.map _.Comes)
                      [ None; comes ]
                      "only the clock one step from full is told who comes (#315)"

                  Expect.isEmpty (Runner.startPages folder scenario) "no start: the story writes its own opening"
                  Expect.throws (fun () -> Runner.startPages folder (from 3) |> ignore) "a page the run never had"
              finally
                  Directory.Delete(folder, true)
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
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-calls-{Guid.NewGuid():N}")
              let root = Store.StoriesRoot folder
              let recorded: Runner.Scenario = { scenario with Name = "recorded" }

              try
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
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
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
              let events =
                  RPGGen.Core.Setup.opening Samples.compass
                  |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

              let opening: RPGGen.Core.Page =
                  { Number = 0
                    Input = ""
                    Actions = []
                    Rolls = []
                    Round = None
                    Defaulted = None
                    Requested = []
                    Rejected = []
                    Repaired = false
                    Asides = None
                    ChapterTitle = None
                    Chronicle = None
                    Plotted = None
                    Arced = None
                    Interpreted = None
                    Cast = None
                    FirstOps = None
                    FirstRejected = None
                    Events = events
                    Beat = ""
                    Summary = ""
                    Narration = ""
                    Shot = None
                    ImagePrompt = None
                    Image = None
                    Audio = None
                    Timings = Map.empty }

              let wolf: RPGGen.Core.Op =
                  RPGGen.Core.CreateCharacter
                      { Name = "Wolf"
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

                  let opening: RPGGen.Core.Page =
                      { Number = 0
                        Input = ""
                        Actions = []
                        Rolls = []
                        Round = None
                        Defaulted = None
                        Requested = []
                        Rejected = []
                        Repaired = false
                        Asides = None
                        ChapterTitle = None
                        Chronicle = None
                        Plotted = None
                        Arced = None
                        Interpreted = None
                        Cast = None
                        FirstOps = None
                        FirstRejected = None
                        Events = events
                        Beat = ""
                        Summary = ""
                        Narration = ""
                        Shot = None
                        ImagePrompt = None
                        Image = None
                        Audio = None
                        Timings = Map.empty }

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
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-rescore-{Guid.NewGuid():N}")
              Directory.CreateDirectory folder |> ignore

              try
                  let events =
                      Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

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
              finally
                  Directory.Delete(folder, true)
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
