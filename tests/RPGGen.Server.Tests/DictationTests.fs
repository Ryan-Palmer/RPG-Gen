/// Push-to-talk (#45): the route that turns the reader's recording into words. Silence, a long or unreadable body,
/// speaking turned off and a sidecar that does not answer are each answered, and nothing is asked of a model for silence.
module RPGGen.Server.Tests.DictationTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open RPGGen.Engine
open RPGGen.Server

/// A WAV as the page writes it: the voice's header, then `samples` of one level at 16 kHz.
let private wav (samples: int) (level: int16) =
    let pcm = Array.init samples (fun _ -> BitConverter.GetBytes level) |> Array.concat
    Array.append (Speech.wavHeader 16_000 pcm.Length) pcm

let private spoken = wav 16_000 3_000s

/// The route's status and body for `bytes`, what was logged, and how often the ears were asked.
let private hearAs (contentType: string) (ears: Result<string, string> option) (bytes: byte array) =
    task {
        let asked = Collections.Concurrent.ConcurrentQueue<unit>()
        let logged = Collections.Concurrent.ConcurrentQueue<string>()

        let listen: Dictation.Listen option =
            ears
            |> Option.map (fun answer ->
                fun _ _ ->
                    asked.Enqueue()
                    Task.FromResult answer)

        let context = DefaultHttpContext()
        use body = new MemoryStream()
        context.Request.ContentType <- contentType
        context.Request.Body <- new MemoryStream(bytes)
        context.Response.Body <- body
        let finish: Giraffe.Core.HttpFunc = fun ctx -> Task.FromResult(Some ctx)
        let! _ = Dictation.hear listen (RPGGen.Engine.Log.text >> logged.Enqueue) finish context

        return context.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()), List.ofSeq logged, asked.Count
    }

let private hear ears bytes = hearAs "audio/wav" ears bytes

type private Canned(answer: unit -> HttpResponseMessage) =
    inherit HttpMessageHandler()
    let paths = Collections.Concurrent.ConcurrentQueue<string>()
    member _.Path = String.concat "," paths

    override _.SendAsync(request: HttpRequestMessage, _: CancellationToken) =
        match request.RequestUri with
        | null -> ()
        | uri -> paths.Enqueue uri.AbsolutePath

        Task.FromResult(answer ())

let private sidecar (status: HttpStatusCode) (body: string) =
    let handler = new Canned(fun () -> new HttpResponseMessage(status, Content = new StringContent(body)))
    let http = new HttpClient(handler)
    let answer = Dictation.sidecar http (Uri "http://127.0.0.1:1") spoken CancellationToken.None
    answer.Result, handler.Path

[<Tests>]
let tests =
    testList
        "dictation"
        [ test "a recording is audible when any sample is loud enough; silence and an empty one are not" {
              Expect.equal (Dictation.audible spoken) (Ok true) "speech"
              Expect.equal (Dictation.audible (wav 16_000 0s)) (Ok false) "silence"
              Expect.equal (Dictation.audible (wav 16_000 100s)) (Ok false) "below -40 dBFS"
              Expect.equal (Dictation.audible (wav 16_000 -3_000s)) (Ok true) "a negative sample counts"
              Expect.equal (Dictation.audible (wav 0 0s)) (Ok false) "no samples"
              Expect.isError (Dictation.audible (Encoding.ASCII.GetBytes "not a recording")) "not a WAV"
          }

          testTask "the words heard come back, trimmed" {
              let! status, body, _, asked = hear (Some(Ok "  We look for tracks ")) spoken
              Expect.equal (status, asked) (200, 1) "heard once"
              Expect.equal body """{"text":"We look for tracks"}""" "the text"
          }

          testTask "silence gives no words and no model is asked" {
              let! status, body, _, asked = hear (Some(Ok "Thank you.")) (wav 16_000 0s)
              Expect.equal (status, body, asked) (200, """{"text":""}""", 0) "nothing"
          }

          testTask "speaking turned off is said, not failed silently" {
              let! status, body, _, _ = hear None spoken
              Expect.equal status 503 "off"
              Expect.stringContains body "speaking is off" "why"
          }

          testTask "a sidecar that does not answer: the reader is told, the detail goes to the log" {
              let! status, body, logged, _ = hear (Some(Error "connection refused")) spoken
              Expect.equal status 503 "unavailable"
              Expect.stringContains body "could not be heard" "the reader's words"
              Expect.isFalse (body.Contains "refused") "no detail"
              Expect.equal logged [ "a recording was not heard (connection refused)" ] "logged"
          }

          testTask "a recording longer than the most taken is refused" {
              let! status, _, _, asked = hear (Some(Ok "x")) (wav (Dictation.maxBytes / 2) 3_000s)
              Expect.equal (status, asked) (413, 0) "too long"
          }

          testTask "a body not sent as audio/wav is refused: another site's page cannot send that type unasked" {
              for contentType in [ "text/plain"; "application/octet-stream"; "" ] do
                  let! status, _, _, asked = hearAs contentType (Some(Ok "x")) spoken
                  Expect.equal (status, asked) (415, 0) contentType
          }

          testTask "a WAV claiming another rate is refused before anything reads it" {
              let slow = Array.copy spoken
              Array.blit (BitConverter.GetBytes 1) 0 slow 24 4
              let! status, _, _, asked = hear (Some(Ok "x")) slow
              Expect.equal (status, asked) (400, 0) "1 Hz"
          }

          testTask "a body that is no recording is refused" {
              let! status, _, _, asked = hear (Some(Ok "x")) [| 1uy; 2uy; 3uy |]
              Expect.equal (status, asked) (400, 0) "unreadable"
          }

          test "the sidecar's text is the transcript, asked on /dictate; a failure is an Error" {
              let answer, path = sidecar HttpStatusCode.OK """{"text":"Run!","seconds":4.1}"""
              Expect.equal (answer, path) (Ok "Run!", "/dictate") "heard"
              Expect.isError (fst (sidecar HttpStatusCode.InternalServerError "model failed")) "a failure"
              Expect.isError (fst (sidecar HttpStatusCode.OK """{"words":[]}""")) "no text"
          } ]
