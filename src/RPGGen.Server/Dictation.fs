/// Push-to-talk (#45): the reader's words as a WAV in, the text out, for the page to write into the quill. Nothing is
/// sent from here as a turn. The audio is held in memory only: never written to disk, never logged.
module RPGGen.Server.Dictation

open System
open System.Net.Http
open System.Net.Http.Headers
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// What turns a WAV into words: Ok "" when it hears none; Error with the detail for the log.
type Listen = byte array -> CancellationToken -> Task<Result<string, string>>

/// The longest recording taken: a 44-byte header and 31 s of 16 kHz 16-bit mono (the page stops at 30 s).
let maxBytes = 44 + 16_000 * 2 * 31

/// A sample this loud or louder is something to hear (-40 dBFS, the voice's SILENCE_LEVEL).
let private audibleLevel = 328

/// Is there anything to hear in this WAV? Only the page's own is read: the 44-byte header of 16-bit mono PCM at 16 kHz,
/// then its samples (a header claiming another rate could make a few bytes into hours of audio). Silence is answered
/// here, so no model is asked to make words of it. Error: not such a WAV.
let audible (wav: byte array) : Result<bool, string> =
    if wav.Length < 44 || Array.take 44 wav <> Speech.wavHeader 16_000 (wav.Length - 44) then
        Error "not a 16 kHz mono 16-bit WAV"
    else
        wav
        |> Seq.skip 44
        |> Seq.chunkBySize 2
        |> Seq.exists (fun sample -> sample.Length = 2 && abs (int (BitConverter.ToInt16(sample, 0))) >= audibleLevel)
        |> Ok

/// The voice sidecar at `address` (voice/server.py, POST /dictate: faster-whisper on the CPU).
let sidecar (http: HttpClient) (address: Uri) : Listen =
    fun wav ct ->
        task {
            try
                use content = new ByteArrayContent(wav)
                content.Headers.ContentType <- MediaTypeHeaderValue "audio/wav"
                use! response = http.PostAsync(Uri(address, "/dictate"), content, ct)
                let! body = response.Content.ReadAsStringAsync ct

                if not response.IsSuccessStatusCode then
                    return
                        Error $"the voice answered {int response.StatusCode}: {body.Substring(0, min 200 body.Length)}"
                else
                    use document = JsonDocument.Parse body

                    return
                        match document.RootElement.TryGetProperty "text" with
                        | true, text when text.ValueKind = JsonValueKind.String ->
                            Ok(text.GetString() |> Option.ofObj |> Option.defaultValue "")
                        | _ -> Error "the voice's answer had no text"
            with error ->
                return Error $"the voice at {address} did not answer /dictate: {error.Message}"
        }

/// The fake engine's ears (no model): what it always hears.
let fakeText = "We follow the tracks along the shore"

let fake: Listen = fun _ _ -> Task.FromResult(Ok fakeText)

/// The most one recording may take to be heard (the first one loads the model).
let private deadline = TimeSpan.FromSeconds 60.0

/// The body, up to one byte more than the most a recording may be (so a longer one is known to be longer).
let private recording (ctx: HttpContext) =
    task {
        let buffer = Array.zeroCreate<byte>(maxBytes + 1)

        let! read =
            ctx.Request.Body.ReadAtLeastAsync(
                buffer.AsMemory(),
                buffer.Length,
                throwOnEndOfStream = false,
                cancellationToken = ctx.RequestAborted
            )

        return Array.truncate read buffer
    }

let private words (text: string) : HttpHandler = json {| text = text |}

/// POST /api/dictation, a WAV as the body: 200 {text} ("" when nothing was heard). `listen` None: speaking is off.
let hear (listen: Listen option) (log: Log.Note -> unit) : HttpHandler =
    fun next ctx ->
        task {
            match listen with
            | None -> return! problem 503 "speaking is off: the storybook was started without its voice" next ctx
            // Not a type another site's page may send without asking first, so none can set the model to work.
            | Some _ when not (String.Equals(ctx.Request.ContentType, "audio/wav", StringComparison.OrdinalIgnoreCase)) ->
                return! problem 415 "send the recording as audio/wav" next ctx
            | Some listen ->
                let! wav = recording ctx

                if wav.Length > maxBytes then
                    return! problem 413 "that was too long: speak for up to 30 seconds" next ctx
                else
                    match audible wav with
                    | Error _ -> return! problem 400 "the recording could not be read" next ctx
                    | Ok false -> return! words "" next ctx
                    | Ok true ->
                        use limit = CancellationTokenSource.CreateLinkedTokenSource ctx.RequestAborted
                        limit.CancelAfter deadline

                        let! heard =
                            task {
                                use span = Telemetry.workSpan "dictation"
                                let! heard = listen wav limit.Token

                                if heard.IsError then
                                    span.Fail "not heard"

                                return heard
                            }

                        match heard with
                        | Ok text -> return! words (text.Trim()) next ctx
                        | Error detail ->
                            log (Log.because "a recording was not heard" detail)

                            return!
                                problem
                                    503
                                    "Your words could not be heard: the voice service is not answering. Type them, or start it with pwsh -File scripts/dev.ps1 up voice."
                                    next
                                    ctx
        }

let endpoints (listen: Listen option) (log: Log.Note -> unit) = [ POST [ route "/api/dictation" (hear listen log) ] ]
