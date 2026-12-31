/// The voice's relay to browsers (#14): listeners come and go, the fake speaker's tones, and /api/voice as a WebSocket
/// (the hello, then the close), with no sidecar and no server.
module RPGGen.Server.Tests.VoiceRelayTests

open System
open System.IO
open System.IO.Pipelines
open System.Net.WebSockets
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Http.Features
open RPGGen.Server

/// One end of an in-memory duplex connection: reads what the other end writes.
type private End(reading: PipeReader, writing: PipeWriter) =
    inherit Stream()
    let input = reading.AsStream()
    let output = writing.AsStream()
    override _.CanRead = true
    override _.CanWrite = true
    override _.CanSeek = false
    override _.Length = raise (NotSupportedException())

    override _.Position
        with get () = raise (NotSupportedException())
        and set _ = raise (NotSupportedException())

    override _.Flush() = output.Flush()
    override _.FlushAsync ct = output.FlushAsync ct
    override _.Read(buffer, offset, count) = input.Read(buffer, offset, count)
    override _.ReadAsync(buffer: Memory<byte>, ct) = input.ReadAsync(buffer, ct)

    override _.ReadAsync(buffer: byte array, offset, count, ct) = input.ReadAsync(buffer, offset, count, ct)

    override _.Write(buffer, offset, count) = output.Write(buffer, offset, count)
    override _.WriteAsync(buffer: ReadOnlyMemory<byte>, ct) = output.WriteAsync(buffer, ct)

    override _.WriteAsync(buffer: byte array, offset, count, ct) = output.WriteAsync(buffer, offset, count, ct)

    override _.Seek(_, _) = raise (NotSupportedException())
    override _.SetLength _ = raise (NotSupportedException())

/// A server and a client WebSocket joined in memory.
let private joined () =
    let toServer, toClient = Pipe(), Pipe()
    let keepAlive = TimeSpan.Zero

    WebSocket.CreateFromStream(new End(toServer.Reader, toClient.Writer), true, null, keepAlive),
    WebSocket.CreateFromStream(new End(toClient.Reader, toServer.Writer), false, null, keepAlive)

/// A request that asks for a WebSocket and is given `server`.
type private Upgrade(server: WebSocket) =
    interface IHttpWebSocketFeature with
        member _.IsWebSocketRequest = true
        member _.AcceptAsync _ = Task.FromResult server

let private receiveText (socket: WebSocket) =
    task {
        let buffer = Array.zeroCreate<byte> 4096
        use timeout = new CancellationTokenSource(TimeSpan.FromSeconds 10.0)
        let! received = socket.ReceiveAsync(ArraySegment buffer, timeout.Token)
        return received.MessageType, Encoding.UTF8.GetString(buffer, 0, received.Count)
    }

let rec private becomes (voice: Voice.Voice) (wanted: bool) (tries: int) =
    task {
        if Voice.isWanted voice = wanted then
            return true
        elif tries = 0 then
            return false
        else
            do! Task.Delay 20
            return! becomes voice wanted (tries - 1)
    }

[<Tests>]
let tests =
    testList
        "voice relay"
        [ testTask "a listener's queue closes when it leaves; leaving twice is harmless" {
              let relay = Voice.relay ()
              let first, firstMessages = Voice.listen relay
              let _, secondMessages = Voice.listen relay
              Voice.leave relay first
              do! firstMessages.Completion.WaitAsync(TimeSpan.FromSeconds 5.0)
              Expect.isTrue firstMessages.Completion.IsCompleted "closed"
              Voice.leave relay first
              Expect.isFalse secondMessages.Completion.IsCompleted "the other listener stays"
          }

          testTask "the fake speaker gives four short tones at once at pace 0, and parks without fault" {
              let speaker = Voice.fake 0.0
              let! spoken = speaker.Speak "A sentence." None true CancellationToken.None
              let speech: RPGGen.Engine.Speech.Speech = Expect.wantOk spoken "spoken"
              Expect.equal speech.Rate RPGGen.Engine.Speech.defaultRate "rate"
              let! (chunks: byte array list) = speech.Pcm |> TaskSeq.toListAsync
              Expect.equal chunks.Length 4 "four chunks"
              Expect.all chunks (fun chunk -> chunk.Length = speech.Rate / 10 * 2) "0.1 s of 16-bit samples each"
              Expect.isTrue (chunks |> List.exists (Array.exists ((<>) 0uy))) "a tone, not silence"

              // Each designed voice is a tone of its own (#46).
              let voiceOf (look: string) =
                  task {
                      let! designed = speaker.Design look "Words." CancellationToken.None

                      let clip: RPGGen.Engine.Speech.Clip =
                          { Text = "Words."
                            Wav = Expect.wantOk designed "designed" }

                      let! spoken = speaker.Speak "A sentence." (Some clip) true CancellationToken.None
                      let speech: RPGGen.Engine.Speech.Speech = Expect.wantOk spoken "spoken"
                      return! speech.Pcm |> TaskSeq.toListAsync
                  }

              let! keeper = voiceOf "stooped, grey robe"
              let! again = voiceOf "stooped, grey robe"
              let! guard = voiceOf "tall, iron helm"
              Expect.equal again keeper "one voice, one tone"
              Expect.isTrue (keeper <> chunks && guard <> chunks && keeper <> guard) "three tones"
              let! parked = speaker.Park CancellationToken.None
              Expect.isOk parked "parked"
          }

          testTask "a plain request to /api/voice is a 400" {
              let context = DefaultHttpContext()
              let body = new MemoryStream()
              context.Response.Body <- body
              let finish: Giraffe.Core.HttpFunc = fun ctx -> Task.FromResult(Some ctx)
              let! _ = Voice.socket (Voice.silent ()) finish context
              Expect.equal context.Response.StatusCode 400 "refused"
              Expect.stringContains (Encoding.UTF8.GetString(body.ToArray())) "a WebSocket only" "says why"
          }

          testTask "the socket says hello with the voice off, and ends when the browser closes" {
              let server, client = joined ()
              let context = DefaultHttpContext()
              context.Features.Set<IHttpWebSocketFeature>(Upgrade server)
              let finish: Giraffe.Core.HttpFunc = fun ctx -> Task.FromResult(Some ctx)
              let serving = Voice.socket (Voice.silent ()) finish context
              let! kind, hello = receiveText client
              Expect.equal kind WebSocketMessageType.Text "text"
              Expect.equal hello """{"kind":"hello","on":false}""" "hello, voice off"
              do! client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None)
              let! ended = Task.WhenAny(serving, Task.Delay(TimeSpan.FromSeconds 10.0))
              Expect.isTrue (obj.ReferenceEquals(ended, serving)) "the handler ended"
          }

          testTask "a page tells over the socket that it is muted, and that it is not; other words change nothing" {
              let server, client = joined ()
              let context = DefaultHttpContext()
              context.Features.Set<IHttpWebSocketFeature>(Upgrade server)
              let finish: Giraffe.Core.HttpFunc = fun ctx -> Task.FromResult(Some ctx)
              let nobody: Voice.Who = fun _ _ -> Task.FromResult []
              use folder = new Fixture.Stories()
              let voice = Voice.start (Voice.fake 0.0) nobody folder.Root ignore
              let serving = Voice.socket voice finish context
              let! _ = receiveText client

              let send (words: string) =
                  client.SendAsync(
                      ArraySegment(Encoding.UTF8.GetBytes words),
                      WebSocketMessageType.Text,
                      true,
                      CancellationToken.None
                  )

              for words, wanted in
                  [ """{"Muted":true}""", false
                    "not json", false
                    """{"Muted":false}""", true
                    """{"Muted":true}""", false ] do
                  do! send words
                  let! became = becomes voice wanted 250
                  Expect.isTrue became words

              do! client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None)
              do! (serving :> Task).WaitAsync(TimeSpan.FromSeconds 10.0)
              Expect.isTrue (Voice.isWanted voice) "one who has left counts no longer"
          } ]
