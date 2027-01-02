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
open RPGGen.Core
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

        match! speaker.Speak "The bell rings." None first CancellationToken.None with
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
              Expect.stringContains body "\"voice\":null" "the narrator"
          }

          testTask "a page's WAV is packed by /flac; a sidecar without it is an error" {
              let sidecar = new FakeSidecar(HttpStatusCode.OK, None, utf8 "fLaC", 8)

              let! packed =
                  Speech.flac (new HttpClient(sidecar)) Speech.defaultAddress (utf8 "RIFF") CancellationToken.None

              Expect.equal (Expect.wantOk packed "packed") (utf8 "fLaC") "the answer as it came"
              Expect.equal sidecar.Seen [ "/flac", "RIFF" ] "the WAV sent"

              let older = new FakeSidecar(HttpStatusCode.NotFound, None, utf8 "Not Found", 64)

              let! refused =
                  Speech.flac (new HttpClient(older)) Speech.defaultAddress (utf8 "RIFF") CancellationToken.None

              Expect.stringContains (Expect.wantError refused "refused") "404" "why"
          }

          testTask "a person's clip goes with the sentence, and a new one is designed from a description (#46)" {
              let sidecar = new FakeSidecar(HttpStatusCode.OK, None, [| 1uy; 2uy |], 8)
              let speaker = Speech.sidecar (new HttpClient(sidecar)) Speech.defaultAddress

              let clip: Speech.Clip =
                  { Text = "Well now."
                    Wav = [| 1uy; 2uy; 3uy |] }

              let! spoken = speaker.Speak "Go home." (Some clip) false CancellationToken.None
              Expect.isOk spoken "spoken"
              let! designed = speaker.Design "A man, stooped" "Well now." CancellationToken.None
              Expect.equal (Expect.wantOk designed "designed") [| 1uy; 2uy |] "the WAV as it came"

              match sidecar.Seen with
              | [ "/speak", speak; "/design", design ] ->
                  Expect.stringContains speak "\"voice\":{\"text\":\"Well now.\",\"wav\":\"AQID\"}" "the clip"
                  Expect.stringContains design "\"description\":\"A man, stooped\"" "the description"
                  Expect.stringContains design "\"text\":\"Well now.\"" "what it says"
              | other -> failtest $"unexpected calls: {other}"
          }

          test "a page is cut at the quotes with a voice, one of a single word too (#46, #659)" {
              let page = "The keeper turns. \"Halt!\" he cries. \"The bell is gone. Go home,\" he adds, and sits."
              let voiced = Speakers.quotes page |> List.map (fun quote -> quote, "keeper")

              Expect.equal
                  (Speech.lines voiced page)
                  [ "The keeper turns.", None
                    "\"Halt!\"", Some "keeper"
                    "he cries.", None
                    "\"The bell is gone.", Some "keeper"
                    "Go home,\"", Some "keeper"
                    "he adds, and sits.", None ]
                  "narrator and keeper in turn"
          }

          test "a word said alone is sent with more after it, and cut at the pause (#659)" {
              Expect.equal (Speech.withMore "“GUYS!”") "“GUYS! Listen to me now, please.”" "it ends by itself"
              Expect.equal (Speech.withMore "\"Yes,\"") "“Yes. Listen to me now, please.”" "a comma would make no pause"
              Expect.isTrue (Speech.isOneWord "“GUYS!”") "one"
              Expect.isFalse (Speech.isOneWord "“Oh no!”") "two"

              let sound (hundredths: int) (level: int16) =
                  Array.init (hundredths * 10) (fun index -> if index % 2 = 0 then level else -level)

              let pcm parts =
                  parts |> Array.concat |> Array.collect (fun (sample: int16) -> BitConverter.GetBytes sample)
              // A word with a stop of 0.08 s in it, a pause of 0.4 s, then the rest.
              let word = [ sound 20 9000s; sound 8 0s; sound 20 9000s ]
              let said = pcm ([ sound 50 0s ] @ word @ [ sound 40 0s; sound 90 9000s; sound 30 0s ])

              Expect.equal
                  (Speech.untilPause 1000 said)
                  (Some(pcm ([ sound 12 0s ] @ word @ [ sound 12 0s ])))
                  "the word with a breath on each side"

              Expect.isNone (Speech.untilPause 1000 (pcm word)) "no pause"
              Expect.isNone (Speech.untilPause 1000 [||]) "no sound"
          }

          test "a word left alone at the end of a person's line or of the page goes with the words before it (#308)" {
              let page =
                  "She frowns. \"The bell sounds... wrong,\" she says. \"Stay close. Listen to it. Now.\" He nods. Silence."

              let voiced = Speakers.quotes page |> List.map (fun quote -> quote, "keeper")

              Expect.equal
                  (Speech.lines voiced page)
                  [ "She frowns.", None
                    "\"The bell sounds... wrong,\"", Some "keeper"
                    "she says.", None
                    "\"Stay close.", Some "keeper"
                    "Listen to it. Now.\"", Some "keeper"
                    "He nods. Silence.", None ]
                  "no word is said alone"
          }

          test "a dash before the last word of a sentence is sent as a comma; every other dash stays (#447)" {
              for sentence, sent in
                  [ "Through the silt, a shadow moved—Fenn.", "Through the silt, a shadow moved, Fenn."
                    "There is only one thing left to say — run.", "There is only one thing left to say, run."
                    "\"One thing is left – run!\"", "\"One thing is left, run!\""
                    "It came from someone—or something—unwelcome.", "It came from someone—or something, unwelcome."
                    "The latch was \"stuck\"—half-open.", "The latch was \"stuck\", half-open."
                    // Two words or more after it, none after it, a range of numbers, a hyphen, or nothing before it.
                    "The guard did not reach for it—not yet.", "The guard did not reach for it—not yet."
                    "\"Wait, that is not—\"", "\"Wait, that is not—\""
                    "The ledger covers 1412–1415.", "The ledger covers 1412–1415."
                    "The door stood half-open.", "The door stood half-open."
                    "—Run.", "—Run." ] do
                  Expect.equal (Speech.sentences sentence) [ sent ] sentence
          }

          test "the comma for a dash is no new place to cut the page's first sentence (#447)" {
              Expect.equal
                  (Speech.lines ([]: (Speakers.Quote * unit) list) "Out in the silt a shadow moved—Fenn. He waved.")
                  [ "Out in the silt a shadow moved, Fenn.", None; "He waved.", None ]
                  "one sentence, whole"
          }

          testProperty "whoever speaks, the words are those of the page, in order (#46)"
          <| fun (voices: bool list) (parts: NonEmptyArray<int>) ->
              let pool =
                  [ "The fog lifts."
                    "\"Who goes there?\""
                    "she asks, and waits."
                    "\"No!\""
                    "\u201CTake the lamp. Go now,\u201D"
                    "\n\n"
                    "a voice says." ]

              let page = parts.Get |> Array.map (fun part -> pool[abs (part % pool.Length)]) |> String.concat " "
              let voices = voices @ List.replicate parts.Get.Length true

              let voiced =
                  Speakers.quotes page
                  |> List.zip (List.truncate (Speakers.quotes page).Length voices)
                  |> List.choose (fun (voice, quote) -> if voice then Some(quote, ()) else None)

              let words (sentences: string list) =
                  (String.concat " " sentences).Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries)

              words (Speech.lines voiced page |> List.map fst) = words (Speech.sentences page)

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
