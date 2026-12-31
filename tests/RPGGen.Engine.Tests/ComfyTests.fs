/// The ComfyUI client without ComfyUI: reply readers on canned JSON, and the HTTP flows against a fake handler.
module RPGGen.Engine.Tests.ComfyTests

open System
open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Engine
open RPGGen.Engine.Comfy

/// One request the fake saw.
type Seen =
    { Method: string
      Path: string
      Query: string
      Body: string }

/// A fake ComfyUI: `respond` gets the request and the ones before it, and gives a status and body.
type FakeComfy(respond: Seen -> Seen list -> int * byte array) =
    inherit HttpMessageHandler()
    let seen = ConcurrentQueue<Seen>()

    member _.Seen = List.ofSeq seen

    override _.SendAsync(request: HttpRequestMessage, ct: CancellationToken) =
        let body =
            match request.Content with
            | null -> ""
            | content -> content.ReadAsStringAsync(ct).Result

        let uri = request.RequestUri |> Option.ofObj

        let entry =
            { Method = request.Method.Method
              Path = uri |> Option.map _.AbsolutePath |> Option.defaultValue ""
              Query = uri |> Option.map _.Query |> Option.defaultValue ""
              Body = body }

        let earlier = List.ofSeq seen
        seen.Enqueue entry
        let status, bytes = respond entry earlier
        Task.FromResult(new HttpResponseMessage(enum<HttpStatusCode> status, Content = new ByteArrayContent(bytes)))

let utf8 (text: string) = Encoding.UTF8.GetBytes text

/// Polls fast. An image has long enough on the busiest machine (#361). Where one never comes, use `hasty`.
let quick =
    { defaults with
        Poll = TimeSpan.FromMilliseconds 5.0
        ImageTimeout = TimeSpan.FromSeconds 30.0
        FreeTimeout = TimeSpan.FromSeconds 30.0 }

/// Its waits for the GPU's memory are on a clock of its own, and take no real time (#512).
let clientOf (fake: FakeComfy) = client (new HttpClient(fake)) { quick with Clock = WaitedClock() }

/// `clientOf` for a ComfyUI that never finishes an image: the wait is over in seconds, and still long enough for the
/// images that do come.
let hasty (fake: FakeComfy) =
    let comfy = clientOf fake

    { comfy with
        Settings =
            { comfy.Settings with
                ImageTimeout = TimeSpan.FromSeconds 3.0 } }

/// `clientOf` with a wait for the image that is soon over.
let private impatient (fake: FakeComfy) =
    { clientOf fake with
        Settings =
            { quick with
                ImageTimeout = TimeSpan.FromMilliseconds 300.0 } }

let count path (requests: Seen list) = requests |> List.filter (fun request -> request.Path = path) |> List.length

/// The prompt id the client chose, from its /prompt body.
let promptIdIn (requests: Seen list) =
    requests
    |> List.find (fun request -> request.Path = "/prompt")
    |> fun request -> Json.deserialize<{| prompt_id: string |}> request.Body
    |> Result.map _.prompt_id
    |> Result.defaultValue ""

let succeeded (promptId: string) =
    $"""{{"{promptId}":{{"outputs":{{"9":{{"images":[{{"filename":"rpggen_00001_.png","subfolder":"","type":"output"}}]}}}},"status":{{"status_str":"success","completed":true,"messages":[]}}}}}}"""

/// Queue ok, history pending twice then done, view gives "PNG".
let happy (request: Seen) (earlier: Seen list) =
    match request.Path with
    | "/prompt" -> 200, utf8 """{"prompt_id":"ignored","number":1,"node_errors":{}}"""
    | path when path.StartsWith "/history/" ->
        if count path earlier < 2 then 200, utf8 "{}" else 200, utf8 (succeeded (path.Substring 9))
    | "/view" -> 200, utf8 "PNG"
    | _ -> 404, [||]

let tinyGraph = [ node "a" "Thing" [ "text", Text "hi" ] ]

[<Tests>]
let tests =
    testList
        "comfy"
        [ test "a graph is numbered in order and links become [id, output]" {
              let graph =
                  [ node "loader" "CLIPLoader" [ "clip_name", Text "x.safetensors"; "device", Text "cpu" ]
                    node "encode" "CLIPTextEncode" [ "clip", link "loader"; "text", Text "Mira in <ref_image_0>" ]
                    node
                        "sample"
                        "KSampler"
                        [ "positive", Link("encode", 1)
                          "seed", Seed 9007199254740991UL
                          "cfg", Number 1.0
                          "steps", Whole 16L ] ]

              Expect.equal
                  (toApi graph)
                  """{"1":{"class_type":"CLIPLoader","inputs":{"clip_name":"x.safetensors","device":"cpu"}},"2":{"class_type":"CLIPTextEncode","inputs":{"clip":["1",0],"text":"Mira in <ref_image_0>"}},"3":{"class_type":"KSampler","inputs":{"positive":["2",1],"seed":9007199254740991,"cfg":1,"steps":16}}}"""
                  "API format"
          }

          test "/prompt: the id, or the validation error with node errors" {
              Expect.equal (readQueued 200 """{"prompt_id":"abc","number":3,"node_errors":{}}""") (Ok "abc") "queued"

              let rejected =
                  readQueued
                      400
                      """{"error":{"type":"prompt_outputs_failed_validation","message":"Prompt outputs failed validation"},"node_errors":{"4":{"errors":[{"message":"Value not in list"}]}}}"""

              let error = Expect.wantError rejected "rejected"
              Expect.stringContains error "Prompt outputs failed validation" "message"
              Expect.stringContains error "Value not in list" "node errors"
              Expect.isError (readQueued 502 "<html>bad gateway</html>") "not JSON"
          }

          test "/history: pending, done, failed" {
              Expect.equal (readHistory "p" "{}") (Ok Pending) "not there yet"
              Expect.equal (readHistory "p" """{"p":{"outputs":{}}}""") (Ok Pending) "no status yet"

              Expect.equal
                  (readHistory "p" (succeeded "p"))
                  (Ok(
                      Succeeded
                          [ { FileName = "rpggen_00001_.png"
                              Subfolder = ""
                              Kind = "output" } ]
                  ))
                  "done"

              Expect.equal
                  (readHistory
                      "p"
                      """{"p":{"outputs":{},"status":{"status_str":"success","completed":true,"messages":[]}}}""")
                  (Ok(Succeeded []))
                  "success with no image: words were saved, or `run` says so"

              Expect.equal
                  (readHistory
                      "p"
                      """{"p":{"outputs":{},"status":{"status_str":"error","completed":false,"messages":[["execution_start",{}],["execution_error",{"node_type":"KSampler","exception_message":"CUDA out of memory\n"}]]}}}""")
                  (Ok(Failed "KSampler: CUDA out of memory"))
                  "the node's error"

              Expect.isError (readHistory "p" "not json") "garbage"
          }

          test "/upload/image replies" {
              Expect.equal
                  (readUploaded """{"name":"s-mira.png","subfolder":"rpggen","type":"input"}""")
                  (Ok "rpggen/s-mira.png")
                  "subfolder"

              Expect.equal (readUploaded """{"name":"a.png","subfolder":"","type":"input"}""") (Ok "a.png") "top level"
              Expect.isError (readUploaded """{"error":"no image"}""") "no name"
          }

          testTask "run: queue, poll until done, fetch the image" {
              let fake = new FakeComfy(happy)
              let comfy = clientOf fake
              let! made = run comfy tinyGraph CancellationToken.None
              let made = Expect.wantOk made "made"
              Expect.equal (Encoding.UTF8.GetString made.Bytes) "PNG" "the viewed bytes"
              let seen = fake.Seen

              Expect.equal
                  (seen |> List.map _.Path |> List.distinct)
                  [ "/prompt"; $"/history/{promptIdIn seen}"; "/view" ]
                  "flow"

              Expect.equal (count $"/history/{promptIdIn seen}" seen) 3 "polled until done"
              let body = seen.Head.Body
              Expect.stringContains body $"\"client_id\":\"{comfy.ClientId}\"" "client id"
              Expect.stringContains body "\"prompt\":{\"1\":{\"class_type\":\"Thing\"" "graph"
              Expect.isTrue (Guid.TryParse(promptIdIn seen) |> fst) "our own prompt id is a UUID"

              Expect.equal
                  (seen |> List.last |> _.Query)
                  "?filename=rpggen_00001_.png&subfolder=&type=output"
                  "view query"
          }

          testTask "a node error comes back as an Error" {
              let failing (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" ->
                      let id = path.Substring 9

                      200,
                      utf8
                          $"""{{"{id}":{{"status":{{"status_str":"error","messages":[["execution_error",{{"node_type":"LoadImage","exception_message":"Invalid image file"}}]]}}}}}}"""
                  | _ -> 404, [||]

              let fake = new FakeComfy(failing)
              let! made = run (clientOf fake) tinyGraph CancellationToken.None
              Expect.equal made (Error "LoadImage: Invalid image file") "error"
              // ComfyUI's own failure: the prompt has ended, so nothing is dropped or interrupted (#79).
              Expect.equal (count "/queue" fake.Seen + count "/interrupt" fake.Seen) 0 "not abandoned"
          }

          testTask "failed /history reads are waited out: the image still comes, and nothing is abandoned (#79)" {
              let flaky (request: Seen) (earlier: Seen list) =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" ->
                      match earlier |> List.filter (fun seen -> seen.Path = path) |> List.length with
                      | 0 -> 500, utf8 "Internal Server Error"
                      | 1 -> raise (HttpRequestException "connection reset")
                      | 2 -> 200, utf8 "not json"
                      | 3 -> 200, utf8 "{}"
                      | _ -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" -> 200, utf8 "PNG"
                  | _ -> 404, [||]

              let fake = new FakeComfy(flaky)
              // Room for the five reads on a loaded machine; it returns as soon as the image is done.
              let comfy =
                  { clientOf fake with
                      Settings =
                          { quick with
                              ImageTimeout = TimeSpan.FromSeconds 10.0 } }

              let! made = run comfy tinyGraph CancellationToken.None
              Expect.equal (Expect.wantOk made "made").Bytes (utf8 "PNG") "the image"

              Expect.equal
                  (count $"/history/{promptIdIn fake.Seen}" fake.Seen)
                  5
                  "three failed reads, one pending, then done"

              Expect.equal (count "/queue" fake.Seen + count "/interrupt" fake.Seen) 0 "not abandoned"
          }

          testTask "a ComfyUI that stops while it draws is not waited for (#594)" {
              let stopping (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | _ -> raise (HttpRequestException(HttpRequestError.ConnectionError, "refused"))

              let fake = new FakeComfy(stopping)
              let! made = run (impatient fake) tinyGraph CancellationToken.None
              Expect.stringStarts (Expect.wantError made "no image") notRunning "why"
              Expect.equal (count $"/history/{promptIdIn fake.Seen}" fake.Seen) 1 "found out at the first look"
          }

          testTask "a ComfyUI that answers with an error is not asked for a picture (#594)" {
              let! ill = answers (clientOf (new FakeComfy(fun _ _ -> 500, [||]))) CancellationToken.None
              Expect.isError ill "ill"
              let! well = answers (clientOf (new FakeComfy(fun _ _ -> 200, utf8 "{}"))) CancellationToken.None
              Expect.equal well (Ok()) "well"
          }

          testTask
              "/history failing until the timeout: the prompt is dropped and interrupted, and the last error named (#79)" {
              let broken (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 500, utf8 "boom"
                  | _ -> 200, [||]

              let fake = new FakeComfy(broken)
              let! made = run (impatient fake) tinyGraph CancellationToken.None
              let error = Expect.wantError made "timed out"
              Expect.stringStarts error "no image after 0.3 s" "the timeout"
              Expect.stringContains error "(last /history error: /history 500: boom)" "and why"
              let id = promptIdIn fake.Seen

              Expect.equal
                  (fake.Seen |> List.find (fun request -> request.Path = "/queue")).Body
                  $"""{{"delete":["{id}"]}}"""
                  "dropped"

              Expect.equal
                  (fake.Seen |> List.find (fun request -> request.Path = "/interrupt")).Body
                  $"""{{"prompt_id":"{id}"}}"""
                  "interrupted"
              // One read per poll interval (5 ms over 300 ms), not a busy loop.
              Expect.isLessThanOrEqual (count $"/history/{id}" fake.Seen) 70 "paced by the poll interval"
          }

          testTask "a rejected graph reports ComfyUI's reason" {
              let rejecting _ _ =
                  400, utf8 """{"error":{"message":"Prompt outputs failed validation"},"node_errors":{"1":"x"}}"""

              let! made = run (clientOf (new FakeComfy(rejecting))) tinyGraph CancellationToken.None
              let error = Expect.wantError made "rejected"
              Expect.stringStarts error "/prompt 400: Prompt outputs failed validation" "reason"
          }

          testTask "a prompt that never finishes times out, and is dropped and interrupted" {
              let stuck (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | _ -> 200, utf8 "{}"

              let fake = new FakeComfy(stuck)
              let! made = run (impatient fake) tinyGraph CancellationToken.None
              Expect.stringStarts (Expect.wantError made "timed out") "no image after 0.3 s" "timeout"
              let id = promptIdIn fake.Seen
              let queue = fake.Seen |> List.find (fun request -> request.Path = "/queue")
              Expect.equal queue.Body $"""{{"delete":["{id}"]}}""" "dropped from the queue"
              let interrupt = fake.Seen |> List.find (fun request -> request.Path = "/interrupt")
              Expect.equal interrupt.Body $"""{{"prompt_id":"{id}"}}""" "interrupted, only this prompt"
          }

          testTask "the caller's cancellation is reported as cancelled" {
              let stuck (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | _ -> 200, utf8 "{}"

              let comfy =
                  { clientOf (new FakeComfy(stuck)) with
                      Settings =
                          { quick with
                              ImageTimeout = TimeSpan.FromSeconds 30.0 } }

              let cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds 100.0)
              let! made = run comfy tinyGraph cancel.Token
              Expect.equal made (Error "cancelled") "cancelled"
          }

          testTask "a cancel while the prompt is being queued still reaches ComfyUI, and is over once it has let go" {
              let cancel = new CancellationTokenSource()

              let slowToStop (request: Seen) (earlier: Seen list) =
                  match request.Path, request.Method with
                  | "/prompt", _ ->
                      cancel.Cancel()
                      200, utf8 """{"prompt_id":"x"}"""
                  | "/queue", "GET" when count "/queue" earlier < 3 ->
                      200, utf8 $"""{{"queue_running":[[1,"{promptIdIn earlier}"]],"queue_pending":[]}}"""
                  | "/queue", "GET" -> 200, utf8 """{"queue_running":[],"queue_pending":[]}"""
                  | _ -> 200, utf8 "{}"

              let fake = new FakeComfy(slowToStop)
              let! made = run (clientOf fake) tinyGraph cancel.Token
              Expect.equal made (Error "cancelled") "cancelled"
              Expect.equal (count "/interrupt" fake.Seen) 3 "interrupted each time, in case one was lost"
              Expect.equal (count "/queue" fake.Seen) 4 "dropped, then asked until it had gone"
              let! made = run (clientOf fake) tinyGraph cancel.Token
              Expect.equal made (Error "cancelled") "cancelled before it began"
              Expect.equal (count "/prompt" fake.Seen) 1 "and never queued"
          }

          testTask "ComfyUI not running is an Error, not an exception" {
              let refused _ _ : int * byte array = raise (HttpRequestException "connection refused")
              let! made = run (clientOf (new FakeComfy(refused))) tinyGraph CancellationToken.None

              Expect.stringStarts
                  (Expect.wantError made "unreachable")
                  "ComfyUI not reachable at http://127.0.0.1:8188/"
                  "reason"
          }

          testTask "free: unload models and free memory" {
              let fake = new FakeComfy(fun _ _ -> 200, [||])
              let! freed = free (clientOf fake) CancellationToken.None
              Expect.equal freed (Ok()) "freed"
              let request = fake.Seen |> List.exactlyOne
              Expect.equal (request.Method, request.Path) ("POST", "/free") "POST /free"
              Expect.equal request.Body """{"unload_models":true,"free_memory":true}""" "unload and free"
          }

          test "nvidia-smi's reading" {
              Expect.equal (Gpu.readUsed "18311\r\n") (Ok 18311) "MiB"
              Expect.isError (Gpu.readUsed "[N/A]\n") "not a number"
              Expect.isError (Gpu.readUsed "") "nothing"
          }

          testTask "wait for GPU memory: until a reading is at or below the limit" {
              // Readings handed out in order (a shared sink: the fake reader's only state).
              let readings = ConcurrentQueue [ 25000; 24000; 19000; 30000 ]

              let read _ =
                  Task.FromResult(
                      match readings.TryDequeue() with
                      | true, megabytes -> Ok megabytes
                      | _ -> Error "no more readings"
                  )

              let! settled =
                  Gpu.waitUntilAtMost
                      (WaitedClock())
                      read
                      19500
                      (TimeSpan.FromMilliseconds 1.0)
                      (TimeSpan.FromSeconds 5.0)
                      CancellationToken.None

              Expect.equal settled (Ok 19000) "the first reading under the limit"
              Expect.equal readings.Count 1 "stopped reading there"
          }

          testTask "wait for GPU memory: still high at the deadline is an Error" {
              let high _ = Task.FromResult(Ok 25000)

              let! settled =
                  Gpu.waitUntilAtMost
                      (WaitedClock())
                      high
                      19500
                      (TimeSpan.FromMilliseconds 5.0)
                      (TimeSpan.FromMilliseconds 100.0)
                      CancellationToken.None

              Expect.stringStarts (Expect.wantError settled "high") "GPU memory still 25000 MiB" "reason"
          }

          testTask "wait for GPU memory: a read cut short by the deadline keeps the last reading (#153)" {
              let readings = ConcurrentQueue [ 25000 ]

              // The second read is still running when the deadline lands.
              let read (ct: CancellationToken) =
                  task {
                      match readings.TryDequeue() with
                      | true, megabytes -> return Ok megabytes
                      | _ ->
                          try
                              do! Task.Delay(Timeout.Infinite, ct)
                              return Error "unreachable"
                          with :? OperationCanceledException ->
                              return Error "cancelled"
                  }

              let! settled =
                  Gpu.waitUntilAtMost
                      (WaitedClock())
                      read
                      19500
                      (TimeSpan.FromMilliseconds 5.0)
                      (TimeSpan.FromMilliseconds 100.0)
                      CancellationToken.None

              Expect.stringStarts
                  (Expect.wantError settled "high")
                  "GPU memory still 25000 MiB"
                  "the reading it had, not none"
          }

          testTask "wait for GPU memory: a failed reading is an Error" {
              let broken _ = Task.FromResult(Error "nvidia-smi failed: not found")

              let! settled =
                  Gpu.waitUntilAtMost
                      (WaitedClock())
                      broken
                      19500
                      (TimeSpan.FromMilliseconds 5.0)
                      (TimeSpan.FromSeconds 5.0)
                      CancellationToken.None

              Expect.equal settled (Error "nvidia-smi failed: not found") "reason"
          } ]
