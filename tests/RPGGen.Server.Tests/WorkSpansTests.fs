/// The spans of the work around the model's (#463): a page's picture and reading, and what a player waits for.
module RPGGen.Server.Tests.WorkSpansTests

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// The work spans of `work`'s own trace, as they ended (other tests run beside this one).
let private spansOf (work: unit -> Task) =
    task {
        let ended = ConcurrentQueue<Activity>()

        use listener =
            new ActivityListener(
                ShouldListenTo = (fun source -> source.Name = Telemetry.workSourceName),
                Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
                ActivityStopped = Action<Activity> ended.Enqueue
            )

        ActivitySource.AddActivityListener listener
        use request = (new Activity("request")).Start()
        do! work ()
        return ended |> Seq.filter (fun span -> span.TraceId = request.TraceId) |> List.ofSeq
    }

let private named (name: string) (spans: Activity list) = spans |> List.filter (fun span -> span.OperationName = name)

let private tagOf (key: string) (span: Activity) = span.GetTagItem key |> Option.ofObj |> Option.map string

let private parentOf (span: Activity) = span.Parent |> Option.ofObj |> Option.map _.OperationName

[<Tests>]
let tests =
    testSequenced
    <| testList
        "work spans"
        [ testTask "a page's picture and its reading are spans, with no words of the story" {
              let! spans = spansOf (fun () -> VoiceTests.pageOf "a-secret-story")
              Expect.equal (spans |> named "picture").Length 1 "the picture"
              let wait = Expect.wantSome (spans |> named "wait" |> List.tryHead) "the wait for the graphics card"
              Expect.equal (parentOf wait) (Some "picture") "inside the picture"
              let reading = Expect.wantSome (spans |> named "reading" |> List.tryHead) "the reading"
              Expect.isSome (tagOf "rpggen.first_sound_seconds" reading) "the time to its first sound"
              let sentences = spans |> named "sentence"
              Expect.isGreaterThan sentences.Length 1 "each sentence"
              Expect.all sentences (fun span -> parentOf span = Some "reading") "inside the reading"

              Expect.equal
                  (spans |> List.collect (fun span -> [ for tag in span.TagObjects -> tag.Key ]) |> Set.ofList)
                  (set [ "rpggen.first_sound_seconds"; "rpggen.sentence"; "rpggen.voice"; "rpggen.waited_for" ])
                  "no tag that could hold a name or words"
          }

          testTask "a wait for the last page is a span that says what it waited for, and is linked to that page's run" {
              let release = TaskCompletionSource()
              let started = TaskCompletionSource()

              let slow: Pictures.Illustrator =
                  fun _ _ _ ->
                      task {
                          started.SetResult()
                          do! release.Task
                          return Error "no picture"
                      }

              let engraver = Pictures.engraver slow ignore

              let! none = spansOf (fun () -> Pictures.settled engraver)
              Expect.isEmpty none "nothing to wait for, no span"

              let run = new Activity("run")

              let drawing =
                  task {
                      use _run = run.Start()
                      do! VoiceTests.pageWith engraver
                  }

              do! started.Task

              let! spans =
                  spansOf (fun () ->
                      task {
                          let waiting = Pictures.settled engraver
                          release.SetResult()
                          do! waiting
                      })

              do! drawing
              let waiting = Expect.wantSome (spans |> named "waiting" |> List.tryHead) "the wait"
              Expect.equal (parentOf waiting) (Some "request") "in the trace of whoever waits"
              Expect.equal (tagOf "rpggen.waited_from" waiting) (Some "picture") "what it waited for"

              Expect.equal
                  (waiting.Links |> Seq.map _.Context.TraceId |> List.ofSeq)
                  [ run.TraceId ]
                  "linked to the page's run"
          } ]
