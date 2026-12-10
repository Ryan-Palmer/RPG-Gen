/// The narration cut into sentences as it streams (a port of Holly's SentenceChunker), and the sound helpers (#14).
module RPGGen.Engine.Tests.SpeechTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open Expecto
open FsCheck
open RPGGen.Engine

/// Feed `deltas` one by one, then flush: every chunk, in order.
let private chunks (deltas: string list) =
    let state, said =
        deltas
        |> List.fold
            (fun (state, said) delta ->
                let state, chunks = Speech.feed state delta
                state, said @ chunks)
            (Speech.chunker, [])

    said @ Speech.flush state

let private narration =
    "The fog lifts from the harbour. Mira kneels by the nets, her fingers cold and quick; something glints below. "
    + "\"Dr. Halloran said it would be here,\" she whispers. The tide turns at 3.5 bells! Does anyone hear the bell?"

/// A body handed out at most `most` bytes a read, as a slow network would.
type Trickle(bytes: byte array, most: int) =
    inherit MemoryStream(bytes)

    override stream.Read(buffer: byte array, offset: int, count: int) = base.Read(buffer, offset, min count most)

    override stream.ReadAsync(buffer: Memory<byte>, ct: CancellationToken) =
        base.ReadAsync(buffer.Slice(0, min buffer.Length most), ct)

/// A fake sidecar: answers /speak with `status`, `rate` in X-Sample-Rate and `body` in `most`-byte reads; keeps the
/// request bodies it saw.
type FakeSidecar(status: HttpStatusCode, rate: string option, body: byte array, most: int) =
    inherit HttpMessageHandler()
    let seen = Collections.Concurrent.ConcurrentQueue<string * string>()

    member _.Seen = List.ofSeq seen

    override _.SendAsync(request: HttpRequestMessage, ct: CancellationToken) =
        let text =
            match request.Content with
            | null -> ""
            | content -> content.ReadAsStringAsync(ct).Result

        let path = request.RequestUri |> Option.ofObj |> Option.map _.AbsolutePath |> Option.defaultValue ""
        seen.Enqueue(path, text)
        let response = new HttpResponseMessage(status, Content = new StreamContent(new Trickle(body, most)))
        rate |> Option.iter (fun rate -> response.Headers.Add("X-Sample-Rate", rate))
        Task.FromResult response

let private utf8 (text: string) = Encoding.UTF8.GetBytes text

let private speakWith (sidecar: FakeSidecar) (first: bool) : Task<Result<int * byte array list, string>> =
    task {
        let speaker = Speech.sidecar (new HttpClient(sidecar)) Speech.defaultAddress

        match! speaker.Speak "The bell rings." first CancellationToken.None with
        | Error error -> return Error error
        | Ok speech ->
            let! chunks = speech.Pcm |> TaskSeq.toListAsync
            return Ok(speech.Rate, chunks)
    }

[<Tests>]
let tests =
    testList
        "Speech"
        [ test
              "while no sentence has ended, the first chunk may end at a clause break; later ones only at sentence ends" {
              let said =
                  chunks
                      [ "Mira kneels by the old nets, cold"; " and quick, and listens. Then she stands, slowly. Done." ]

              Expect.equal
                  said
                  [ "Mira kneels by the old nets,"
                    "cold and quick, and listens."
                    "Then she stands, slowly."
                    "Done." ]
                  "a clause cut first, then whole sentences"
          }

          test "abbreviations, initials and decimals do not end a sentence" {
              let said = Speech.sentences narration

              Expect.equal
                  said
                  [ "The fog lifts from the harbour."
                    "Mira kneels by the nets, her fingers cold and quick; something glints below."
                    "\"Dr. Halloran said it would be here,\" she whispers."
                    "The tide turns at 3.5 bells!"
                    "Does anyone hear the bell?" ]
                  "one chunk a sentence"
          }

          test "a sentence end waits for the next character" {
              let state, said = Speech.feed Speech.chunker "The door opens."
              Expect.isEmpty said "nothing is sure yet"
              Expect.equal (Speech.flush state) [ "The door opens." ] "the rest comes at the end"
          }

          test "a one-word sentence goes with the next" {
              Expect.equal (Speech.sentences "Silence. The bell rings out.") [ "Silence. The bell rings out." ] "joined"
          }

          test "markdown and emoji are not spoken; words in asterisks are" {
              Expect.equal (Speech.clean "## The *old* bell rings 🔔 at `dawn`.") "The old bell rings at dawn." "cleaned"
          }

          testProperty "any split of the narration into deltas gives the sentences of the whole"
          <| fun (cuts: int list) ->
              let at = cuts |> List.map (fun cut -> abs cut % (narration.Length + 1)) |> List.distinct |> List.sort

              let deltas =
                  (0 :: at) @ [ narration.Length ]
                  |> List.distinct
                  |> List.pairwise
                  |> List.map (fun (start, finish) -> narration.Substring(start, finish - start))

              // Fed whole, the first chunk may be cut at a clause break just the same.
              chunks deltas = chunks [ narration ]

          test "a WAV header describes 16-bit mono PCM at the rate" {
              let header = Speech.wavHeader 48_000 9_600
              Expect.equal header.Length 44 "44 bytes"
              Expect.equal (Encoding.ASCII.GetString(header, 0, 4)) "RIFF" "RIFF"
              Expect.equal (BitConverter.ToInt32(header, 4)) (36 + 9_600) "the RIFF size"
              Expect.equal (Encoding.ASCII.GetString(header, 8, 8)) "WAVEfmt " "WAVE fmt"
              Expect.equal (BitConverter.ToInt16(header, 22)) 1s "mono"
              Expect.equal (BitConverter.ToInt32(header, 24)) 48_000 "the rate"
              Expect.equal (BitConverter.ToInt16(header, 34)) 16s "16 bits"
              Expect.equal (BitConverter.ToInt32(header, 40)) 9_600 "the data size"
              Expect.floatClose Accuracy.medium (Speech.seconds 48_000 96_000L) 1.0 "a second"
          }

          test "an odd byte is carried to the next chunk" {
              let whole, carried = Speech.wholeSamples [||] [| 1uy; 2uy; 3uy |]
              Expect.equal whole [| 1uy; 2uy |] "whole samples"
              Expect.equal carried [| 3uy |] "the odd byte"
              let whole, carried = Speech.wholeSamples carried [| 4uy |]
              Expect.equal whole [| 3uy; 4uy |] "joined"
              Expect.isEmpty carried "nothing left"
          }

          testTask "the sidecar is asked with the text and trim_lead, and its rate is used" {
              let sidecar = new FakeSidecar(HttpStatusCode.OK, Some "24000", Array.zeroCreate 8, 8)
              let! spoken = speakWith sidecar true
              let rate, chunks = Expect.wantOk spoken "spoken"
              Expect.equal rate 24_000 "X-Sample-Rate"
              Expect.equal (chunks |> List.sumBy (fun (chunk: byte array) -> chunk.Length)) 8 "every byte"
              let path, body = List.exactlyOne sidecar.Seen
              Expect.equal path "/speak" "/speak"
              Expect.stringContains body "\"text\":\"The bell rings.\"" "the text"
              Expect.stringContains body "\"trim_lead\":true" "trim_lead for the first sentence"
          }

          testTask "an answer that is not 200 is an Error" {
              let sidecar =
                  new FakeSidecar(HttpStatusCode.ServiceUnavailable, None, utf8 "no narrator voice set", 100)

              let! spoken = speakWith sidecar false
              Expect.stringContains (Expect.wantError spoken "refused") "503" "the status"
          }

          testTask "a body in thousands of odd-sized reads comes out whole, in whole samples, at the default rate" {
              let body = Array.init 6_001 byte
              let sidecar = new FakeSidecar(HttpStatusCode.OK, None, body, 3)
              let! spoken = speakWith sidecar false
              let rate, chunks = Expect.wantOk spoken "spoken"
              Expect.equal rate Speech.defaultRate "48 kHz"
              Expect.isTrue (chunks |> List.forall (fun (chunk: byte array) -> chunk.Length % 2 = 0)) "whole samples"

              Expect.equal
                  (Array.concat chunks)
                  body[..5_999]
                  "every whole sample, in order (the odd last byte dropped)"
          } ]
