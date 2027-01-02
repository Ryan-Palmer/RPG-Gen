/// The voice eval's report and its reading of the sidecar's transcription answer (#14), with no sidecar running.
module RPGGen.Eval.Tests.VoiceReportTests

open System
open System.Net
open System.Net.Http
open System.Threading.Tasks
open Expecto
open RPGGen.Eval
open RPGGen.Eval.VoiceEval

let private scored (number: int) (words: int) (errors: int) (speak: float option) (flags: string list) : PageScore =
    { Page = number
      Audio = $"voice/{number}.wav"
      Expected = ""
      Heard = ""
      Words = words
      Errors = errors
      Wer = float errors / float words
      Differences = []
      Checks =
        { Seconds = 10.0
          Peak = 0.5
          ClippedSamples = 3 * (number - 1)
          LeadingSilence = 0.25
          LongestInnerSilence = 0.5
          TrailingSilence = 0.0 }
      SpeakSeconds = speak
      RealTimeFactor = speak |> Option.map (fun spoken -> spoken / 10.0)
      FirstAudio = speak |> Option.map (fun _ -> 1.5)
      Flags = flags }

let private scorecard (pages: PageScore list) (silent: int list) (unscored: Unscored list) =
    { Story = "lantern"
      Sidecar = "http://127.0.0.1:8766/"
      Marks = marks
      Summary = summarise pages
      Pages = pages
      Silent = silent
      Unscored = unscored }

/// A handler that answers every request with `answer`, and keeps the last request's content type and path.
type private Canned(answer: unit -> HttpResponseMessage) =
    inherit HttpMessageHandler()
    member val LastPath = "" with get, set
    member val LastType = "" with get, set

    override handler.SendAsync(request, _) =
        handler.LastPath <- request.RequestUri |> Option.ofObj |> Option.map _.AbsolutePath |> Option.defaultValue ""

        handler.LastType <-
            request.Content
            |> Option.ofObj
            |> Option.bind (fun content -> content.Headers.ContentType |> Option.ofObj)
            |> Option.map _.MediaType
            |> Option.bind Option.ofObj
            |> Option.defaultValue ""

        Task.FromResult(answer ())

let private answering (status: HttpStatusCode) (body: string) =
    new Canned(fun () -> new HttpResponseMessage(status, Content = new StringContent(body)))

let private sidecar = Uri "http://127.0.0.1:8766"

let private transcribe (handler: HttpMessageHandler) =
    use http = new HttpClient(handler)
    (sidecarTranscriber http sidecar [| 1uy; 2uy |]).Result

[<Tests>]
let tests =
    testList
        "voice report"
        [ test "the report: a header, one line per page, the summary, then silent and unscored pages" {
              let report =
                  scorecard
                      [ scored 1 100 1 (Some 5.0) []; scored 2 20 5 None [ "WER 25.0%" ] ]
                      [ 3 ]
                      [ { Page = 4
                          Reason = "voice/4.wav is missing" } ]
                  |> VoiceEval.report

              let lines = report.Split '\n'

              Expect.equal lines[0] "voice eval of story lantern (transcripts from http://127.0.0.1:8766/)" "title"
              Expect.equal lines[1] "page  words     WER   clips   lead    gap    RTF  first  flags" "header"
              Expect.equal lines[2] "   1    100    1.0%       0   0.25   0.50   0.50   1.50  " "page 1"
              Expect.equal lines[3] "   2     20   25.0%       3   0.25   0.50      -      -  WER 25.0%" "page 2"
              Expect.stringStarts lines[4] "2 pages scored, 120 words, WER 5.0% pooled (worst page 25.0%)" "summary"
              Expect.stringContains lines[4] "1 clipped" "clipped pages"
              Expect.stringContains lines[4] "1 flagged" "flagged pages"
              Expect.equal lines[5] "silent pages (narration, no audio): [3]" "silent"
              Expect.equal lines[6] "page 4 not scored: voice/4.wav is missing" "unscored"
              Expect.equal lines.Length 7 "nothing else"
          }

          test "no silent or unscored pages: no lines for them" {
              let report = scorecard [ scored 1 10 0 (Some 5.0) [] ] [] [] |> VoiceEval.report
              Expect.equal (report.Split '\n').Length 4 "title, header, page, summary"
          }

          test "the sidecar's text is the transcript; the WAV goes to /transcribe as audio/wav" {
              let handler = answering HttpStatusCode.OK """{"text":"The road was long."}"""
              Expect.equal (transcribe handler) (Ok "The road was long.") "text"
              Expect.equal handler.LastPath "/transcribe" "path"
              Expect.equal handler.LastType "audio/wav" "content type"
          }

          test "a saved FLAC goes to /wav as audio/flac, and the answer is the WAV; an older sidecar is a reason" {
              let decode (handler: HttpMessageHandler) =
                  use http = new HttpClient(handler)
                  (sidecarDecoder http sidecar [| 1uy; 2uy |]).Result

              let handler = answering HttpStatusCode.OK "RIFF"
              Expect.equal (Expect.wantOk (decode handler) "decoded") "RIFF"B "the WAV"
              Expect.equal handler.LastPath "/wav" "path"
              Expect.equal handler.LastType "audio/flac" "content type"
              let refused = decode (answering HttpStatusCode.NotFound "Not Found")
              Expect.stringContains (Expect.wantError refused "refused") "404" "why"
          }

          test "a null text is an empty transcript" {
              Expect.equal (transcribe (answering HttpStatusCode.OK """{"text":null}""")) (Ok "") "empty"
          }

          test "an error status, an answer with no text, and no answer are errors with the reason" {
              match transcribe (answering HttpStatusCode.InternalServerError "model failed") with
              | Error reason -> Expect.stringContains reason "answered 500: model failed" "status and body"
              | Ok text -> failtest text

              match transcribe (answering HttpStatusCode.OK """{"words":[]}""") with
              | Error reason -> Expect.stringContains reason "has no text" "no text"
              | Ok text -> failtest text

              match transcribe (new Canned(fun () -> raise (HttpRequestException "refused"))) with
              | Error reason -> Expect.stringContains reason "did not answer: refused" "no answer"
              | Ok text -> failtest text
          } ]
