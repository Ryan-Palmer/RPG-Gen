/// Net counters (#259; docs/evals.md "Nets"): each net's asked, fired and changed counts read from saved pages, None
/// where a run never recorded them, and the scorecard's nets block from a replayed story.
module RPGGen.Eval.Tests.NetMetricsTests

open System
open System.IO
open System.Text.Json
open System.Threading
open Expecto
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number (timings: (string * float) list) : Page =
    { Number = number
      Input = "We look around."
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
      Events = []
      Beat = ""
      Summary = ""
      Narration = "The tide hisses."
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.ofList timings }

let private net (name: string) (nets: NetMetrics.StoryNets) = nets.Nets |> List.find (fun count -> count.Net = name)

let private shadow (later: string) (nets: NetMetrics.StoryNets) =
    nets.Shadows |> List.find (fun count -> count.Later = later)

let private verdict guard asked fired : GuardVerdict =
    { Guard = guard
      Asked = asked
      Fired = fired }

/// The compass cassette replayed through the pipeline (as the Engine's PipelineTests do): a story played by this
/// build's code with no model.
let private replayedCompass () =
    task {
        let cassette =
            Path.Combine(
                RepoRoot.find (DirectoryInfo AppContext.BaseDirectory),
                "tests",
                "RPGGen.Engine.Tests",
                "cassettes",
                "compass"
            )

        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults
        let ignoreEvent (_: Shared.TurnEvent) = ()

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = "replay"
              Title = "replay"
              Seed = 42UL
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let! opening = Pipeline.opening engine Samples.compass ignoreEvent CancellationToken.None
        let first = Expect.wantOk opening "the opening replays"

        return!
            TaskSeq.ofList Samples.smokeScript
            |> TaskSeq.foldAsync
                (fun (pages: Page list) input ->
                    task {
                        let! turn = Pipeline.turn engine header pages input ignoreEvent CancellationToken.None
                        return pages @ [ Expect.wantOk turn $"the turn '{input}' replays" ]
                    })
                [ first ]
    }

[<Tests>]
let tests =
    testList
        "nets (#259)"
        [ test "a net's counts are summed over the pages that recorded them" {
              let pages =
                  [ page 1 [ "attackasked", 2.0; "attackchanged", 1.0; "attacker", 0.4; "legalshadow", 1.0 ]
                    page 2 [ "attackasked", 1.0; "attackchanged", 0.0; "attacker", 0.0; "legalshadow", 2.0 ] ]

              let nets = NetMetrics.ofPages pages

              Expect.equal
                  (net "attack" nets)
                  { Net = "attack"
                    Asked = Some 3
                    AskedPages = Some 1
                    Fired = Some 1
                    Changed = Some 1 }
                  "asked 3 times on 1 page, changed once"

              Expect.equal (shadow "legality" nets).Count (Some 3) "denials hid 3 legality questions"
          }

          test "a run saved before a net's key leaves its counts None, never 0" {
              let old = [ page 1 [ "rollcheck", 0.3; "falldropped", 1.0 ] ]
              let nets = NetMetrics.ofPages old
              let roll = net "roll" nets
              Expect.isNone roll.Asked "no rollasked key"
              Expect.equal roll.AskedPages (Some 1) "but the question took time on one page"
              Expect.isNone roll.Changed "no rollsettled key"
              Expect.equal (net "fallDamage" nets).Fired (Some 1) "a count old runs kept"
              Expect.isNone (shadow "attack" nets).Count "no absentshadow key"

              Expect.isFalse
                  (nets.Nets |> List.exists (fun count -> count.Net = "refuseAbsent"))
                  "no trace, so no Interpreter check"
          }

          test "the Interpreter's checks are summed from the pages' traces, in the order they ran" {
              let traced guards : InterpreterTrace =
                  { Answer = []
                    Guards = guards
                    Links = None }

              let pages =
                  [ { page 1 [] with
                        Interpreted = Some(traced [ verdict "dropUnasked" 2 0; verdict "refuseAbsent" 2 1 ]) }
                    { page 2 [] with
                        Interpreted = Some(traced [ verdict "dropUnasked" 1 1; verdict "refuseAbsent" 0 0 ]) }
                    page 3 [] ]

              let nets = NetMetrics.ofPages pages
              Expect.equal (nets.Nets |> List.take 2 |> List.map _.Net) [ "dropUnasked"; "refuseAbsent" ] "in order"

              Expect.equal
                  (net "dropUnasked" nets)
                  { Net = "dropUnasked"
                    Asked = Some 3
                    AskedPages = None
                    Fired = Some 1
                    Changed = Some 1 }
                  "summed"
          }

          test
              "denials fire on the first answer's rejections, read from their reasons; the question's own are not theirs" {
              let coin = ChangeGold(CharacterId "mira", 500)
              let denial = "no coin is gained for words that acted for a non-player; leave the ChangeGold out"

              let asked =
                  $"{Legality.questionWords} Mira 5 gp: only the player's words claim it; leave the ChangeGold out"

              // `Legality.echoed` keeps the question's words before its own ending.
              let echoed =
                  $"{Legality.questionWords} Mira 5 gp: only the player's words claim it; the same gain in another form is refused too; leave the TransferItem out"

              let pages =
                  [ { page 1 [] with
                        Repaired = true
                        FirstRejected =
                            Some
                                [ { Op = coin; Errors = [ denial ] }
                                  { Op = coin; Errors = [ asked ] }
                                  { Op = coin; Errors = [ echoed ] }
                                  { Op = coin
                                    Errors = [ "no character 'mira'" ] } ]
                        Rejected = [ { Op = coin; Errors = [ denial ] } ] }
                    { page 2 [] with
                        Rejected = [ { Op = coin; Errors = [ denial ] } ] } ]

              Expect.equal (net "denials" (NetMetrics.ofPages pages)).Fired (Some 2) "one on each first answer"
          }

          test "labelled and fight-orders outcomes saved before the trace read back with it None" {
              let labelled =
                  """{"Item":{"Fixture":"beach","Input":"Mira waits.","Label":"no-roll"},"Repeat":1,"Actions":[],"Rolls":[],"Correct":true,"Seconds":1.0}"""

              match Json.deserialize<Labelled.Outcome> labelled with
              | Ok outcome -> Expect.isNone outcome.Interpreted "a labelled outcome"
              | Error error -> failtest error

              let orders =
                  """{"Item":{"Fixture":"wolves","Input":"Mira attacks.","Labels":[]},"Repeat":1,"Answers":[],"Results":[]}"""

              match Json.deserialize<FightOrders.Outcome> orders with
              | Ok outcome -> Expect.isNone outcome.Interpreted "a fight-orders outcome"
              | Error error -> failtest error
          }

          test "stories pool: a count is None only when no story recorded it" {
              let recorded = NetMetrics.ofPages [ page 1 [ "attackasked", 2.0 ] ]
              let older = NetMetrics.ofPages [ page 1 [] ]
              let pooled = NetMetrics.overall [ recorded; older ]
              Expect.equal (net "attack" pooled).Asked (Some 2) "the recorded story's count"
              Expect.isNone (net "attack" pooled).Changed "neither story recorded it"
          }

          testTask "a replayed story's scorecard shows the nets block, Interpreter checks and shadows included" {
              let! pages = replayedCompass ()

              let story: Scorecard.StoryRun =
                  { Scenario = "compass"
                    Seed = 1
                    Metrics = Metrics.ofStory pages 0 0 }

              let overall = Scorecard.overall [ story ]
              let nets = overall.Nets
              Expect.isTrue (pages |> List.skip 1 |> List.forall _.Interpreted.IsSome) "every turn page has a trace"

              Expect.equal
                  (net "partyOnly" nets).Asked
                  (Some(pages |> List.skip 1 |> List.sumBy _.Actions.Length))
                  "every action"

              Expect.isSome (net "attack" nets).Asked "the attack question's count"
              Expect.isSome (net "noMagic" nets).Asked "the no-magic question's count"
              Expect.isSome (net "cast" nets).Asked "the cast question's count"
              Expect.isTrue (nets.Shadows |> List.forall _.Count.IsSome) "both shadow counts"

              let json = JsonSerializer.Serialize(overall, Runner.reportOptions)
              Expect.stringContains json "\"Nets\"" "in the scorecard's JSON"
              Expect.stringContains json "\"Shadows\"" "with the shadows"
          } ]
