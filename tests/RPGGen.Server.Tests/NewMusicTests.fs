/// New music between turns (#320): when a clip is made, and how it gives way. No ComfyUI, no GPU.
module RPGGen.Server.Tests.NewMusicTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open RPGGen.Core.MusicMoods
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Server.NewMusic

/// A composer the test drives: each try is announced, and ends when the test says how or when it is stopped (then `idle`
/// is called, and the memory is back once `freed` is done).
type private Studio() =
    let tries = Channels.Channel.CreateUnbounded<MusicMood * TaskCompletionSource<Outcome>>()

    member val Freed = TaskCompletionSource() with get, set
    member _.Begun = tries.Reader.Count

    member _.Next() : Task<MusicMood * TaskCompletionSource<Outcome>> =
        tries.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds 10.0)

    member this.Compose: Composer =
        fun mood idle ct ->
            task {
                let ending = TaskCompletionSource<Outcome>()
                tries.Writer.TryWrite((mood, ending)) |> ignore

                try
                    return! ending.Task.WaitAsync ct
                with :? OperationCanceledException ->
                    idle ()
                    do! this.Freed.Task
                    return Failed "cancelled"
            }

let private wait (work: Task) = work.WaitAsync(TimeSpan.FromSeconds 10.0)

/// A request that is under way until `over` is done.
let private request (maker: Maker) : Task * TaskCompletionSource * Task =
    let begun, over = TaskCompletionSource(), TaskCompletionSource()

    let served =
        during maker (fun () ->
            begun.SetResult()
            over.Task)

    begun.Task, over, served

/// ComfyUI that makes every clip at once, and keeps what it was asked.
type private QuickComfy() =
    inherit HttpMessageHandler()
    let seen = ConcurrentQueue<string>()
    member _.Seen = List.ofSeq seen

    override _.SendAsync(request, _) =
        let path = request.RequestUri |> Option.ofObj |> Option.map _.AbsolutePath |> Option.defaultValue ""

        seen.Enqueue path

        let body =
            if path.StartsWith "/history/" then
                """{"ID":{"outputs":{"10":{"audio":[{"filename":"a.mp3","subfolder":"","type":"output"}]}},"status":{"status_str":"success","completed":true,"messages":[]}}}"""
                    .Replace("ID", path.Substring "/history/".Length)
            else
                """{"prompt_id":"p"}"""

        Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK, Content = new ByteArrayContent(Encoding.UTF8.GetBytes body))
        )

let private speaker (park: Result<unit, string>) : Voice.Voice =
    let speaker =
        { Voice.fake 0.0 with
            Park = fun _ -> Task.FromResult park }

    Voice.start speaker (Voice.fakeWho (fun _ -> false)) (Store.StoriesRoot(Path.GetTempPath())) ignore

[<Tests>]
let tests =
    testList
        "New music between turns (#320)"
        [ testTask "a press makes one clip; more presses add nothing, and the next press after it makes another" {
              let studio = Studio()
              let maker = maker studio.Compose ignore
              want Calm maker
              let! mood, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.equal mood Calm "the mood asked for"
              want Battle maker
              want Calm maker
              ending.SetResult Made

              // The state settles a moment after the clip: press until one begins.
              while studio.Begun = 0 do
                  do! Task.Delay 5
                  want Peril maker

              let! mood, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.equal mood Peril "a new press"
              ending.SetResult Made
          }

          testTask "nothing begins while a request may use the GPU" {
              let studio = Studio()
              let maker = maker studio.Compose ignore
              let _, firstOver, first = request maker
              let _, secondOver, second = request maker
              want Calm maker
              firstOver.SetResult()
              do! wait first
              do! Task.Delay 50
              Expect.equal studio.Begun 0 "the other request is still under way"
              secondOver.SetResult()
              do! wait second
              let! mood, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.equal mood Calm "made in the quiet time"
              ending.SetResult Made
          }

          testTask "a request stops the clip, goes on before its memory is back, and the clip is made afterwards" {
              let studio = Studio()
              let maker = maker studio.Compose ignore
              want Calm maker
              let! _ = studio.Next()
              let begun, over, served = request maker
              do! wait begun
              // The request may be over before the memory is back: still only one at a time.
              over.SetResult()
              do! wait served
              do! Task.Delay 50
              Expect.equal studio.Begun 0 "not beside the one that is stopping"
              studio.Freed.SetResult()
              let! mood, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.equal mood Calm "still wanted"
              ending.SetResult Made
          }

          testTask "a press before the clip is begun changes its mood" {
              let studio = Studio()
              let maker = maker studio.Compose ignore
              let _, over, served = request maker
              want Calm maker
              want Battle maker
              over.SetResult()
              do! wait served
              let! mood, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.equal mood Battle "the newest"
              ending.SetResult Made
          }

          testTask "a request goes on after six seconds beside a clip that does not stop" {
              let begun = TaskCompletionSource()

              let deaf: Composer =
                  fun _ _ _ ->
                      begun.SetResult()
                      TaskCompletionSource<Outcome>().Task

              let maker = maker deaf ignore
              want Calm maker
              do! wait begun.Task
              do! wait (during maker (fun () -> Task.CompletedTask))
          }

          testTask "in the server's pipeline a turn stops the clip and a vote does not" {
              let studio = Studio()
              studio.Freed.SetResult()
              let maker = maker studio.Compose ignore
              let app = ApplicationBuilder(ServiceCollection().BuildServiceProvider())
              giveWay maker app |> ignore
              let served = ConcurrentQueue<int>()
              app.Run(fun _ -> task { served.Enqueue studio.Begun } :> Task)
              let pipeline = app.Build()

              let post (path: string) =
                  let context = DefaultHttpContext()
                  context.Request.Method <- "POST"
                  context.Request.Path <- PathString path
                  wait (pipeline.Invoke context)

              want Calm maker
              let! _, (first: TaskCompletionSource<Outcome>) = studio.Next()
              do! post "/api/music/calm-1.mp3/ended"
              do! Task.Delay 50
              Expect.equal studio.Begun 0 "the clip goes on"
              do! post "/api/stories/a/turns"
              let! _, (again: TaskCompletionSource<Outcome>) = studio.Next()
              Expect.isFalse (obj.ReferenceEquals(first, again)) "stopped, and begun again after it"
              Expect.equal (List.ofSeq served) [ 0; 0 ] "both served, neither beside a new clip"
              again.SetResult Made
          }

          testTask "a clip that could not begin is tried after the next request, and one that failed is not" {
              let studio = Studio()
              let logged = ConcurrentQueue<string>()
              let maker = maker studio.Compose (RPGGen.Engine.Log.text >> logged.Enqueue)
              want Calm maker
              let! _, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              ending.SetResult(NotNow "no room")
              do! Task.Delay 50
              Expect.equal studio.Begun 0 "not at once"
              do! wait (during maker (fun () -> Task.CompletedTask))
              let! _, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              ending.SetResult(Failed "over the limit")
              do! Task.Delay 50
              do! wait (during maker (fun () -> Task.CompletedTask))
              do! Task.Delay 50
              Expect.equal studio.Begun 0 "let go"

              Expect.equal
                  (List.ofSeq logged)
                  [ "no new clip for calm yet (no room)"; "no new clip for calm (over the limit)" ]
                  "logged"
          }

          testTask "a request that throws is over too" {
              let studio = Studio()
              let maker = maker studio.Compose ignore

              let! failed =
                  during maker (fun () -> Task.FromException(Exception "no")) |> Async.AwaitTask |> Async.Catch

              Expect.isTrue failed.IsChoice2Of2 "thrown on"
              want Calm maker
              let! _, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              ending.SetResult Made
          }

          testTask "a clip joins the library with its record only when the voice is parked and the card has room" {
              let cases =
                  [ Ok(), 20600, [ "calm-3.json"; "calm-3.mp3" ]
                    Ok(), 21501, []
                    Error "the sidecar hung", 20600, [] ]

              for parked, inUse, added in cases do
                  let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
                  Directory.CreateDirectory folder |> ignore
                  File.WriteAllBytes(Path.Combine(folder, "calm-2.mp3"), [| 1uy |])

                  try
                      let comfy = new QuickComfy()
                      let client = Comfy.client (new HttpClient(comfy)) Comfy.defaults
                      let idle = TaskCompletionSource()

                      // The clip's memory comes back only after the request waiting for it was let on.
                      let read _ =
                          let resident = List.contains "/prompt" comfy.Seen && not idle.Task.IsCompleted
                          Task.FromResult(Ok(if resident then inUse + 8000 else inUse))

                      let! (outcome: Outcome) =
                          composer
                              (speaker parked)
                              client
                              read
                              folder
                              ignore
                              Calm
                              (idle.TrySetResult >> ignore)
                              CancellationToken.None

                      let files =
                          Directory.GetFiles folder
                          |> Array.map (fun path -> FileInfo(path).Name)
                          |> Array.sort
                          |> List.ofArray

                      Expect.equal (files |> List.except [ "calm-2.mp3" ]) added $"{parked}, {inUse} MiB"

                      if added.IsEmpty then
                          Expect.isTrue outcome.IsNotNow "not begun"
                          Expect.isEmpty comfy.Seen "ComfyUI was not asked"
                      else
                          Expect.equal outcome Made "made"
                          Expect.isTrue idle.Task.IsCompleted "said so"
                          Expect.equal (List.last comfy.Seen) "/free" "and freed"

                          Expect.equal
                              (RPGGen.Engine.Music.recordOf folder "calm-3.mp3" |> Result.map _.Words)
                              (Ok(RPGGen.Engine.Music.tags Calm))
                              "its record"
                  finally
                      Directory.Delete(folder, true)
          }

          testTask "a clip that cannot be saved still frees ComfyUI's memory" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              // A folder where the clip's file should go.
              Directory.CreateDirectory(Path.Combine(folder, "calm-1.mp3")) |> ignore

              try
                  let comfy = new QuickComfy()
                  let client = Comfy.client (new HttpClient(comfy)) Comfy.defaults
                  let read _ = Task.FromResult(Ok 20600)

                  let! (outcome: Outcome) =
                      composer (speaker (Ok())) client read folder ignore Calm ignore CancellationToken.None

                  Expect.isTrue outcome.IsFailed "not kept"
                  Expect.contains comfy.Seen "/prompt" "it was made"
                  Expect.equal (List.last comfy.Seen) "/free" "but freed"
              finally
                  Directory.Delete(folder, true)
          }

          testTask "a log that fails does not end the making of music" {
              let studio = Studio()
              let maker = maker studio.Compose (fun _ -> failwith "the log is shut")
              want Calm maker
              let! _, (ending: TaskCompletionSource<Outcome>) = studio.Next()
              ending.SetResult Made

              // The state settles a moment after the clip: press until one begins.
              let limit = DateTime.UtcNow.AddSeconds 5.0

              while studio.Begun = 0 && DateTime.UtcNow < limit do
                  do! Task.Delay 5
                  want Peril maker

              Expect.equal studio.Begun 1 "the next press makes one"
          }

          test "a turn, a question and suggestions stop a clip; reading, votes and the page's files do not" {
              let uses (method: string) (path: string) =
                  let context = DefaultHttpContext()
                  context.Request.Method <- method
                  context.Request.Path <- PathString path
                  usesGpu context.Request

              for path in
                  [ "/api/stories"
                    "/api/stories/a/turns"
                    "/api/stories/a/ask"
                    "/api/creation/roll"
                    "/api/creation/brief/answer"
                    "/api/stories/counterfeit-crown/turns"
                    "/api/stories/a/counter/portrait"
                    "/api/characters/sketch"
                    "/api/characters/voices"
                    "/api/characters/voices/recorded"
                    "/api/dictation" ] do
                  Expect.isTrue (uses "POST" path) path

              Expect.isTrue (uses "GET" "/api/stories/a/suggestions") "suggestions"

              for path in
                  [ "/api/music/calm-1.mp3/refreshed"
                    "/api/characters/a/copy"
                    "/api/stories/a/counter"
                    "/api/stories/a/counter/terms"
                    "/api/stories/a/counter/offer"
                    "/api/stories/a/commands/check"
                    "/api/stories/check" ] do
                  Expect.isFalse (uses "POST" path) path

              for path in [ "/"; "/api/music"; "/api/stories/a"; "/api/voice" ] do
                  Expect.isFalse (uses "GET" path) path
          } ]
