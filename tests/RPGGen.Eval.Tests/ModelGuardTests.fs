module RPGGen.Eval.Tests.ModelGuardTests

open System.Threading.Tasks
open Expecto
open RPGGen.Eval
open RPGGen.Eval.ModelGuard

let private wanted = { Context = 12288; Parallel = 1 }

let private fails (needles: string list) result =
    match result with
    | Ok() -> failtest "expected an error"
    | Error(message: string) ->
        for needle in needles do
            Expect.stringContains message needle "names the change"

[<Tests>]
let tests =
    testList
        "ModelGuard"
        [ test "the expected settings pass" { Expect.equal (check wanted (Loaded(12288, Some 1))) (Ok()) "ok" }
          test "an unknown parallel checks the context only" {
              Expect.equal (check wanted (Loaded(12288, None))) (Ok()) "ok"
          }
          test "defaults after a crash name both changes" {
              check wanted (Loaded(8192, Some 4))
              |> fails [ "context length is 8192, expected 12288"; "parallel is 4, expected 1" ]
          }
          test "a smaller context alone is named" { check wanted (Loaded(4096, Some 1)) |> fails [ "4096" ] }
          test "not loaded and unreadable are errors" {
              check wanted NotLoaded |> fails [ "not loaded" ]
              check wanted (Unreadable "boom") |> fails [ "boom" ]
          }
          test "parses lms ps output" {
              let json =
                  """[{"identifier":"other","contextLength":1,"parallel":9},{"identifier":"google/gemma-4-26b-a4b-qat","contextLength":12288,"parallel":1}]"""

              Expect.equal (parseLmsPs json) (Loaded(12288, Some 1)) "ours, not the other"
              Expect.equal (parseLmsPs "[]") NotLoaded "empty"

              match parseLmsPs "nonsense" with
              | Unreadable _ -> ()
              | other -> failtestf "%A" other
          }
          testTask "ensure passes while the fake reading is right, then stops when it changes" {
              let readings =
                  System.Collections.Generic.Queue
                      [ Loaded(12288, Some 1); Loaded(12288, Some 1); Loaded(8192, Some 4) ]

              let verify = guard wanted (fun () -> Task.FromResult(readings.Dequeue()))
              do! ensure verify "before the run"
              do! ensure verify "before item 1"

              try
                  do! ensure verify "before item 2"
                  failtest "expected ModelChanged"
              with ModelChanged message ->
                  Expect.stringContains message "before item 2" "says where"
                  Expect.stringContains message "context length is 8192" "says what"
          } ]

[<Tests>]
let running =
    testList
        "running a program (#153)"
        [ testTask "a failed run's reason carries what the program said on its error stream" {
              // `dotnet` is on every machine that runs these tests; an unknown command exits 1 with a message on stderr.
              let! result = ModelGuard.runProgram "dotnet" "no-such-command-153"
              let reason = Expect.wantError result "exits non-zero"
              Expect.stringContains reason "exited 1: " "the exit code, then what it said"
              Expect.isFalse (reason.EndsWith ": ") "something follows the colon"
          }

          testTask "a program that is not there is an Error, not an exception" {
              let! result = ModelGuard.runProgram "no-such-program-153" ""
              Expect.isError result "did not start"
          }

          testTask "a program's output comes back whole" {
              let! result = ModelGuard.runProgram "dotnet" "--version"
              let output: string = Expect.wantOk result "ran"
              Expect.isNotEmpty (output.Trim()) "a version"
          } ]
