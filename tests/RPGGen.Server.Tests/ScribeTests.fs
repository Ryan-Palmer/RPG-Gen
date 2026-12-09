/// The scribe: one turn at a time per story, and a tear-out never lands in the middle of a turn.
module RPGGen.Server.Tests.ScribeTests

open System
open System.Threading.Tasks
open Expecto
open RPGGen.Server

/// A story id no other test uses: the scribes live in one process-wide dictionary.
let private freshId () = "scribe-test-" + Guid.NewGuid().ToString("N")

let private freshScribe () = Scribe.forStory (freshId ())

let private isBusy outcome =
    match outcome with
    | Error Scribe.Busy -> true
    | _ -> false

[<Tests>]
let tests =
    testList
        "scribe"
        [ testTask "the first claim is granted" {
              let! outcome = Scribe.claim (freshScribe ())
              Expect.isOk outcome "an idle scribe hands out the pen"
          }

          testTask "a second claim while a turn is being written is refused as Busy" {
              let scribe = freshScribe ()
              let! first = Scribe.claim scribe
              Expect.isOk first "the first claim"
              let! second = Scribe.claim scribe
              Expect.isTrue (isBusy second) $"the second claim is Busy, got %A{second}"
          }

          testTask "a tear-out while a turn is being written is refused as Busy and does not run" {
              let scribe = freshScribe ()
              let! first = Scribe.claim scribe
              Expect.isOk first "the claim"
              let ran = TaskCompletionSource<unit>()

              let! outcome =
                  Scribe.tearOut scribe (fun () ->
                      ran.TrySetResult() |> ignore
                      Ok())

              Expect.isTrue (isBusy outcome) $"the tear-out is Busy, got %A{outcome}"
              Expect.isFalse ran.Task.IsCompleted "the work did not run"
          }

          testTask "another story's scribe is independent" {
              let busy = freshScribe ()
              let other = freshScribe ()
              let! first = Scribe.claim busy
              Expect.isOk first "the first story's claim"
              let! second = Scribe.claim other
              Expect.isOk second "the other story is not held up"
          }

          testTask "releasing with someone else's claim does not free the pen" {
              let scribe = freshScribe ()
              let other = freshScribe ()
              let! held = Scribe.claim scribe
              Expect.isOk held "the claim that holds the pen"
              let! foreign = Scribe.claim other
              let foreignClaim = Expect.wantOk foreign "a claim from another scribe"
              Scribe.release scribe foreignClaim
              let! after = Scribe.claim scribe
              Expect.isTrue (isBusy after) $"still Busy after a foreign release, got %A{after}"
          }

          testTask "after the real release a claim is granted" {
              let scribe = freshScribe ()
              let! first = Scribe.claim scribe
              let claim = Expect.wantOk first "the first claim"
              Scribe.release scribe claim
              let! second = Scribe.claim scribe
              Expect.isOk second "the pen is free again"
          }

          testTask "a tear-out when idle runs the work" {
              let scribe = freshScribe ()
              let ran = TaskCompletionSource<unit>()

              let! outcome =
                  Scribe.tearOut scribe (fun () ->
                      ran.TrySetResult() |> ignore
                      Ok())

              Expect.equal outcome (Ok()) "the tear-out succeeds"
              Expect.isTrue ran.Task.IsCompleted "the work ran"
              let! claim = Scribe.claim scribe
              Expect.isOk claim "the scribe is idle afterwards"
          }

          testTask "a tear-out whose work returns Error is reported as Failed" {
              let scribe = freshScribe ()
              let! outcome = Scribe.tearOut scribe (fun () -> Error "nothing to tear out")
              Expect.equal outcome (Error(Scribe.Failed "nothing to tear out")) "the work's error"
          }

          testTask "a throwing tear-out returns Failed and the scribe keeps serving" {
              let scribe = freshScribe ()
              let! outcome = Scribe.tearOut scribe (fun () -> failwith "boom")
              // Its message stays in the server log; the reader gets a fixed sentence (#78).
              Expect.equal
                  outcome
                  (Error(Scribe.Failed "the server hit an unexpected error (the details are in its log)"))
                  "the exception becomes Failed"
              let! claim = Scribe.claim scribe
              Expect.isOk claim "the scribe still answers"
          }

          testTask "forStory returns the same scribe for the same id" {
              let id = freshId ()
              let first = Scribe.forStory id
              let second = Scribe.forStory id
              Expect.isTrue (obj.ReferenceEquals(first, second)) "the same scribe"
              let! held = Scribe.claim first
              Expect.isOk held "claim through the first handle"
              let! other = Scribe.claim second
              Expect.isTrue (isBusy other) $"the second handle sees the claim, got %A{other}"
          }

          testTask "a tear-out that timed out never runs later" {
              let scribe = freshScribe ()
              let gate = TaskCompletionSource<unit>()

              // The first tear-out holds the scribe (its work runs inside the mailbox) until the gate opens.
              let blocking =
                  Scribe.tearOut scribe (fun () ->
                      gate.Task.Wait()
                      Ok())

              let ranLate = TaskCompletionSource<unit>()

              let! timedOut =
                  Scribe.tearOutWithin (TimeSpan.FromMilliseconds 200.0) scribe (fun () ->
                      ranLate.TrySetResult() |> ignore
                      Ok())

              Expect.equal timedOut (Error Scribe.NotAnswering) "the second tear-out gave up waiting"
              gate.SetResult()
              let! first = blocking
              Expect.equal first (Ok()) "the first tear-out finished"
              // The mailbox is first in, first out: once this claim is answered, the timed-out message was handled.
              let! claim = Scribe.claim scribe
              Expect.isOk claim "the scribe is idle"
              Expect.isFalse ranLate.Task.IsCompleted "the timed-out tear-out did not run"
          }

          testTask "20 racing claims on a fresh scribe grant exactly one" {
              let scribe = freshScribe ()

              let race () =
                  Task.Run<Result<Scribe.Claim, Scribe.Refusal>>(fun () -> Scribe.claim scribe)

              let! outcomes = Task.WhenAll [ for _ in 1..20 -> race () ]

              let granted = outcomes |> Array.filter Result.isOk
              let refused = outcomes |> Array.filter isBusy
              Expect.equal granted.Length 1 "exactly one claim is granted"
              Expect.equal refused.Length 19 "every other claim is Busy"
          } ]
