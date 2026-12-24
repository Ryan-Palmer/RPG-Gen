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
          test "parses the REST model list: the context without parallel, and a model that is not loaded" {
              let json (state: string) =
                  $"""{{"data":[{{"id":"other","state":"loaded","loaded_context_length":1}},{{"id":"google/gemma-4-26b-a4b-qat","state":"{state}","loaded_context_length":24576}}]}}"""

              Expect.equal (parseModelList (json "loaded")) (Loaded(24576, None)) "ours, not the other"
              Expect.equal (parseModelList (json "not-loaded")) NotLoaded "downloaded only"
              Expect.equal (parseModelList """{"data":[]}""") NotLoaded "not listed"

              // LM Studio's defaults after a crash (8192 / 4) stop a run in any mode by their context alone.
              for mode in modes do
                  check (settings mode) (Loaded(8192, None)) |> fails [ "context length is 8192" ]

              match parseModelList "nonsense" with
              | Unreadable _ -> ()
              | other -> failtestf "%A" other
          }
          test "every mode has its own context, so the context alone tells them apart" {
              Expect.hasLength (modes |> List.distinctBy (fun mode -> (settings mode).Context)) modes.Length "contexts"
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

let private reads (reading: Reading) () = Task.FromResult reading

[<Tests>]
let modeTests =
    testList
        "ModelGuard modes (#170)"
        [ test "play and eval are the only settings a run accepts" {
              Expect.equal (modeOf (Loaded(12288, Some 1))) (Ok Play) "play"
              Expect.equal (modeOf (Loaded(24576, Some 2))) (Ok Eval) "eval"

              for context, slots in [ 12288, 2; 24576, 1; 8192, 4; 49152, 4 ] do
                  match modeOf (Loaded(context, Some slots)) with
                  | Ok mode -> failtestf "%d / %d passed as %A" context slots mode
                  | Error message ->
                      Expect.stringContains message $"context {context}, parallel {slots}" "names what is loaded"
                      Expect.stringContains message "play (context 12288, parallel 1)" "names play"
                      Expect.stringContains message "eval (context 24576, parallel 2)" "names eval"
          }
          test "a reading without parallel is told by its context" {
              Expect.equal (modeOf (Loaded(12288, None))) (Ok Play) "play"
              Expect.equal (modeOf (Loaded(24576, None))) (Ok Eval) "eval"
              Expect.isError (modeOf (Loaded(16384, None))) "neither"
          }
          test "not loaded and unreadable are no mode" {
              Expect.isError (modeOf NotLoaded) "not loaded"
              Expect.isError (modeOf (Unreadable "boom")) "unreadable"
          }
          testTask "a run pinned to one mode stops when Gemma is reloaded in the other" {
              let! mode = start (reads (Loaded(24576, Some 2))) "before the run"
              Expect.equal mode Eval "started in eval mode"
              let! stillEval = pinned mode (reads (Loaded(24576, Some 2))) ()
              Expect.equal stillEval (Ok()) "same mode passes"
              let! nowPlay = pinned mode (reads (Loaded(12288, Some 1))) ()
              Expect.isError nowPlay "play settings fail an eval run"
              let! nowEval = pinned Play (reads (Loaded(24576, Some 2))) ()
              Expect.isError nowEval "eval settings fail a play run"
          }
          testTask "start stops a run when Gemma is in neither mode" {
              try
                  let! _ = start (reads (Loaded(12288, Some 2))) "before the run"
                  failtest "expected ModelChanged"
              with ModelChanged message ->
                  Expect.stringContains message "before the run" "says where"
                  Expect.stringContains message "dev.ps1 mode play" "says how to fix it"
          }
          test "the recorded settings name the mode and its pair" {
              Expect.equal
                  ({ recorded Eval with Runtime = None })
                  { Mode = "eval"
                    Context = 24576
                    Parallel = 2
                    Runtime = None }
                  "eval"

              Expect.equal
                  ({ recorded Play with Runtime = None })
                  { Mode = "play"
                    Context = 12288
                    Parallel = 1
                    Runtime = None }
                  "play"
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
          }

          test "the runtime is the default gguf format's selected version (#230)" {
              let json =
                  """{"formatDefaults":{"gguf":"llama.cpp-win-x86_64-nvidia-cuda13-avx2"},"versions":{"llama.cpp-win-x86_64-nvidia-cuda13-avx2":"2.87.1","other":"1.0"}}"""

              Expect.equal
                  (parseRuntime json)
                  (Some "llama.cpp-win-x86_64-nvidia-cuda13-avx2 2.87.1")
                  "name and version"
          }

          test "a preference file without a runtime, or not JSON, reads as None (#230)" {
              Expect.equal (parseRuntime """{"formatDefaults":{"gguf":"x"},"versions":{}}""") None "no version"
              Expect.equal (parseRuntime """{}""") None "no sections"
              Expect.equal (parseRuntime "not json") None "garbage"
              Expect.equal (readRuntime "no-such-file-230.json") None "missing file"
          }

          test "a recorded Settings omits an unknown runtime and carries a known one (#230)" {
              let options = Runner.reportOptions

              let known =
                  { ...(recorded Play)
                    Runtime = Some "llama.cpp-x 2.87.1" }

              let unknown = { ...(recorded Play); Runtime = None }

              Expect.stringContains
                  (System.Text.Json.JsonSerializer.Serialize(known, options))
                  "llama.cpp-x 2.87.1"
                  "known"

              Expect.isFalse
                  ((System.Text.Json.JsonSerializer.Serialize(unknown, options)).Contains "Runtime")
                  "unknown is omitted"
          } ]
