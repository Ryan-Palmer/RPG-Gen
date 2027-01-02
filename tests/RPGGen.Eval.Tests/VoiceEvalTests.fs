/// The voice eval's scoring (#14; docs/evals.md "Voice"): word error rate, the WAV checks on generated tones, and a
/// page scored with a fake speech-to-text. No sidecar, no GPU.
module RPGGen.Eval.Tests.VoiceEvalTests

open System
open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.VoiceEval
open RPGGen.Tests

let private rate = 48_000

/// `seconds` of a sine at `amplitude` (0 to 1) as samples; amplitude 0 is silence.
let private tone (amplitude: float) (seconds: float) : int16 array =
    Array.init (int (float rate * seconds)) (fun index ->
        int16 (amplitude * 32767.0 * sin (2.0 * Math.PI * 220.0 * float index / float rate)))

let private silence (seconds: float) = tone 0.0 seconds

let private pcm (samples: int16 array) = samples |> Array.collect BitConverter.GetBytes

/// The bytes of a WAV file the way the store writes one.
let private wavBytes (samples: int16 array) =
    let data = pcm samples
    Array.append (Speech.wavHeader rate data.Length) data

let private wav (samples: int16 array) : Wav = { Rate = rate; Samples = samples }

let private near (expected: float) (actual: float) message =
    Expect.isTrue (abs (expected - actual) < 0.0151) $"{message}: expected {expected}, was {actual}"

[<Tests>]
let wordTests =
    testList
        "voice words and word error rate"
        [ test "case, punctuation and dashes do not make words" {
              Expect.equal
                  (words "The Old Man said — \"Don’t go,\" and left; well-known!")
                  [ "the"; "old"; "man"; "said"; "don't"; "go"; "and"; "left"; "well"; "known" ]
                  "words"
          }

          test "apostrophes inside a word stay; quotes round it go" {
              Expect.equal (words "'tis the 'dragon's' lair") [ "tis"; "the"; "dragon's"; "lair" ] "words"
          }

          test "numbers are words" {
              Expect.equal (words "Room 12, floor 3.5") [ "room"; "12"; "floor"; "3"; "5" ] "words"
          }

          test "the same words give no errors, whatever their case or punctuation" {
              let errors = wordErrors "Long ago, the roads were narrow." "long ago the roads were narrow"
              Expect.equal errors.Words 6 "words"
              Expect.equal errors.Rate 0.0 "rate"
              Expect.isEmpty errors.Differences "differences"
          }

          test "one wrong word is one substitution" {
              let errors = wordErrors "a small band of travellers" "a small band of travelers"
              Expect.equal errors.Differences [ Replaced("travellers", "travelers") ] "differences"
              Expect.floatClose Accuracy.high errors.Rate 0.2 "1 in 5"
          }

          test "a word left out and a word added" {
              let errors = wordErrors "one two three four" "one three four five"
              Expect.equal errors.Differences [ Missed "two"; Added "five" ] "differences"
              Expect.floatClose Accuracy.high errors.Rate 0.5 "2 in 4"
          }

          test "differences come in text order" {
              let errors = wordErrors "a b c d e f" "a x c e f g"
              Expect.equal errors.Differences [ Replaced("b", "x"); Missed "d"; Added "g" ] "differences"
          }

          test "hearing nothing is every word missed" {
              let errors = wordErrors "one two three" ""
              Expect.equal errors.Rate 1.0 "rate"
              Expect.equal errors.Differences [ Missed "one"; Missed "two"; Missed "three" ] "differences"
          }

          test "more heard than said can pass 100%" {
              let errors = wordErrors "go" "no no no"
              Expect.equal errors.Rate 3.0 "one substitution and two insertions over one word"
          }

          test "no words said: 0 if nothing was heard, else 1" {
              Expect.equal (wordErrors "" "").Rate 0.0 "nothing"
              Expect.equal (wordErrors "" "hello").Rate 1.0 "something"
          }

          test "describe says each difference briefly" {
              Expect.equal (describe (Replaced("a", "b"))) "a -> b" "replaced"
              Expect.equal (describe (Missed "a")) "-a" "missed"
              Expect.equal (describe (Added "a")) "+a" "added"
          } ]

[<Tests>]
let wavTests =
    testList
        "voice WAV files"
        [ test "a WAV the store writes reads back" {
              let samples = tone 0.5 0.1

              match parseWav (wavBytes samples) with
              | Ok parsed ->
                  Expect.equal parsed.Rate rate "rate"
                  Expect.equal parsed.Samples samples "samples"
              | Error error -> failtest error
          }

          test "a file that is not a WAV is refused" {
              Expect.isError (parseWav (Text.Encoding.ASCII.GetBytes "hello, this is no audio")) "text"
              Expect.isError (parseWav [||]) "empty"
          }

          test "stereo or 8-bit audio is refused, not misread" {
              let stereo = wavBytes (tone 0.5 0.01)
              Array.blit (BitConverter.GetBytes 2s) 0 stereo 22 2
              Expect.isError (parseWav stereo) "stereo"
              let eightBit = wavBytes (tone 0.5 0.01)
              Array.blit (BitConverter.GetBytes 8s) 0 eightBit 34 2
              Expect.isError (parseWav eightBit) "8 bit"
          }

          test "a streamed header that claims more data than the file has is cut to what is there" {
              let bytes = wavBytes (tone 0.5 0.01)
              Array.blit (BitConverter.GetBytes Int32.MaxValue) 0 bytes 40 4

              match parseWav bytes with
              | Ok parsed -> Expect.equal parsed.Samples.Length (int (float rate * 0.01)) "all the samples"
              | Error error -> failtest error
          }

          test "a file with no data chunk is refused" {
              Expect.isError (parseWav (Speech.wavHeader rate 0 |> Array.take 36)) "no data"
          } ]

[<Tests>]
let checkTests =
    testList
        "voice audio checks"
        [ test "a clean tone: no clipping, no silence" {
              let checks = analyse (wav (tone 0.5 1.0))
              near 1.0 checks.Seconds "seconds"
              Expect.equal checks.ClippedSamples 0 "clipped"
              Expect.isTrue (checks.Peak > 0.49 && checks.Peak <= 0.5) $"peak {checks.Peak}"
              near 0.0 checks.LeadingSilence "lead"
              near 0.0 checks.LongestInnerSilence "gap"
              near 0.0 checks.TrailingSilence "trail"
          }

          test "a tone driven past full scale clips" {
              let loud = tone 1.0 0.5 |> Array.map (fun sample -> sample)
              let clipped = loud |> Array.map (fun sample -> int16 (max -32767 (min 32767 (int sample * 2))))
              let checks = analyse (wav clipped)
              Expect.isTrue (checks.ClippedSamples > 100) $"clipped {checks.ClippedSamples}"
              Expect.equal checks.Peak 1.0 "peak"
          }

          test "a tone just below full scale does not clip" {
              Expect.equal (analyse (wav (tone 0.99 0.5))).ClippedSamples 0 "clipped"
          }

          test "leading silence is measured to the first sound" {
              let checks = analyse (wav (Array.concat [ silence 0.5; tone 0.5 1.0 ]))
              near 0.5 checks.LeadingSilence "lead"
              near 0.0 checks.LongestInnerSilence "gap"
          }

          test "the longest silence between sounds is the inner silence" {
              let checks =
                  analyse (wav (Array.concat [ tone 0.5 0.5; silence 0.3; tone 0.5 0.5; silence 1.2; tone 0.5 0.5 ]))

              near 0.0 checks.LeadingSilence "lead"
              near 1.2 checks.LongestInnerSilence "gap"
              near 0.0 checks.TrailingSilence "trail"
          }

          test "trailing silence is measured after the last sound" {
              let checks = analyse (wav (Array.concat [ tone 0.5 0.5; silence 0.8 ]))
              near 0.8 checks.TrailingSilence "trail"
              near 0.0 checks.LongestInnerSilence "gap"
          }

          test "sound under -40 dBFS counts as silence" {
              let checks = analyse (wav (Array.concat [ tone 0.005 0.5; tone 0.5 0.5 ]))
              near 0.5 checks.LeadingSilence "lead"
          }

          test "audio with no sound is all leading silence" {
              let checks = analyse (wav (silence 2.0))
              near 2.0 checks.LeadingSilence "lead"
              near 0.0 checks.LongestInnerSilence "gap"
          }

          test "no samples at all" {
              let checks = analyse (wav [||])
              Expect.equal checks.Seconds 0.0 "seconds"
              Expect.equal checks.ClippedSamples 0 "clipped"
          } ]

// ---------- A page ----------

let private page number narration audio (timings: (string * float) list) : Page =
    { Blank.page number with
        Narration = narration
        Audio = audio
        Timings = Map.ofList timings }

/// A story folder holding page 1's WAV, for as long as `body` runs.
let private withStory (samples: int16 array) (body: string -> Task) =
    task {
        let folder = Capture.tempFolder "voiceeval"
        Directory.CreateDirectory(Path.Combine(folder, "voice")) |> ignore
        File.WriteAllBytes(Path.Combine(folder, "voice", "1.wav"), wavBytes samples)

        do! body folder
    }

let private narration = "The road was long. The lantern burned low, and the travellers rested."

let private hears (text: string) : Transcribe = fun _ -> Task.FromResult(Ok text)

let private noDecode: Decode = fun _ -> Task.FromResult(Error "no decoder")

[<Tests>]
let pageTests =
    testList
        "voice page scoring"
        [ testTask "a page heard word for word scores 0 and carries its timings" {
              do!
                  withStory (Array.concat [ tone 0.5 2.0 ]) (fun folder ->
                      task {
                          let spoken = page 1 narration (Some "voice/1.wav") [ "voice", 1.0; "voice-first", 0.8 ]

                          match!
                              scorePage
                                  (hears "the road was long the lantern burned low and the travellers rested")
                                  noDecode
                                  folder
                                  spoken
                          with
                          | Scored score ->
                              Expect.equal score.Wer 0.0 "wer"
                              Expect.equal score.Words 12 "words"

                              Expect.equal
                                  score.Expected
                                  "The road was long. The lantern burned low, and the travellers rested."
                                  "expected"

                              Expect.floatClose
                                  Accuracy.high
                                  score.RealTimeFactor.Value
                                  0.5
                                  "1 s of speaking for 2 s of audio"

                              Expect.equal score.FirstAudio (Some 0.8) "first audio"
                              Expect.isEmpty score.Flags "no flags"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          }

          testTask "a mishearing is counted and flagged, with the words that differ" {
              do!
                  withStory (tone 0.5 2.0) (fun folder ->
                      task {
                          let spoken = page 1 narration (Some "voice/1.wav") []

                          match!
                              scorePage
                                  (hears "the road was long the lantern burned low and the traveller rested")
                                  noDecode
                                  folder
                                  spoken
                          with
                          | Scored score ->
                              Expect.equal score.Errors 1 "errors"
                              Expect.equal score.Differences [ "travellers -> traveller" ] "differences"
                              Expect.equal score.RealTimeFactor None "no timings recorded"

                              Expect.isTrue
                                  (score.Flags |> List.exists (fun flag -> flag.StartsWith "WER"))
                                  "WER flagged"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          }

          testTask "slow speaking, a clipped sound and a long lead are all flagged" {
              let samples =
                  Array.concat
                      [ silence 0.8; tone 1.0 1.0 |> Array.map (fun sample -> if sample > 0s then 32767s else -32767s) ]

              do!
                  withStory samples (fun folder ->
                      task {
                          let spoken = page 1 "Hello there." (Some "voice/1.wav") [ "voice", 3.6; "voice-first", 2.5 ]

                          match! scorePage (hears "hello there") noDecode folder spoken with
                          | Scored score ->
                              let text = String.Join("|", score.Flags)
                              Expect.stringContains text "clipped" "clipping"
                              Expect.stringContains text "leading silence" "lead"
                              Expect.stringContains text "real-time factor" "rtf"
                              Expect.stringContains text "first audio" "first audio"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          }

          testTask "a page with no audio is silent, and a page whose audio is missing or unreadable is unscored" {
              do!
                  withStory (tone 0.5 0.5) (fun folder ->
                      task {
                          let! silent = scorePage (hears "") noDecode folder (page 1 narration None [])
                          Expect.equal silent (Silent 1) "silent"

                          match! scorePage (hears "") noDecode folder (page 2 narration (Some "voice/2.wav") []) with
                          | Unscored unscored -> Expect.stringContains unscored.Reason "missing" "missing"
                          | other -> failtest $"{other}"

                          File.WriteAllText(Path.Combine(folder, "voice", "3.wav"), "not audio")

                          match! scorePage (hears "") noDecode folder (page 3 narration (Some "voice/3.wav") []) with
                          | Unscored unscored -> Expect.stringContains unscored.Reason "not a WAV" "unreadable"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          }

          testTask "a page saved as FLAC is decoded for the checks, or unscored with the reason" {
              do!
                  withStory (tone 0.5 0.5) (fun folder ->
                      task {
                          let wav = File.ReadAllBytes(Path.Combine(folder, "voice", "1.wav"))
                          File.WriteAllBytes(Path.Combine(folder, "voice", "2.flac"), "fLaC"B)
                          let spoken = page 2 narration (Some "voice/2.flac") []
                          let decodes: Decode = fun _ -> Task.FromResult(Ok wav)

                          match! scorePage (hears "") decodes folder spoken with
                          | Scored score -> Expect.floatClose Accuracy.medium score.Checks.Seconds 0.5 "its samples"
                          | other -> failtest $"{other}"

                          match! scorePage (hears "") noDecode folder spoken with
                          | Unscored unscored -> Expect.stringContains unscored.Reason "no decoder" "why"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          }

          testTask "a transcription that fails leaves the page unscored with the reason" {
              do!
                  withStory (tone 0.5 0.5) (fun folder ->
                      task {
                          let failing: Transcribe = fun _ -> Task.FromResult(Error "the sidecar is gone")

                          match! scorePage failing noDecode folder (page 1 narration (Some "voice/1.wav") []) with
                          | Unscored unscored -> Expect.stringContains unscored.Reason "the sidecar is gone" "reason"
                          | other -> failtest $"{other}"
                      }
                      :> Task)
          } ]

[<Tests>]
let summaryTests =
    let scored
        (number: int)
        (words: int)
        (errors: int)
        (seconds: float)
        (speak: float option)
        (first: float option)
        : PageScore =
        { Page = number
          Audio = $"voice/{number}.wav"
          Expected = ""
          Heard = ""
          Words = words
          Errors = errors
          Wer = float errors / float words
          Differences = []
          Checks =
            { Seconds = seconds
              Peak = 0.5
              ClippedSamples = 0
              LeadingSilence = 0.1 * float number
              LongestInnerSilence = 0.2
              TrailingSilence = 0.0 }
          SpeakSeconds = speak
          RealTimeFactor = speak |> Option.map (fun spoken -> spoken / seconds)
          FirstAudio = first
          Flags = [] }

    testList
        "voice summary"
        [ test "the word error rate is pooled over words, not averaged over pages" {
              let summary = summarise [ scored 1 100 1 10.0 None None; scored 2 10 5 2.0 None None ]
              Expect.equal summary.Words 110 "words"
              Expect.equal summary.Errors 6 "errors"
              Expect.floatClose Accuracy.high summary.Wer (6.0 / 110.0) "pooled"
              Expect.floatClose Accuracy.high summary.WorstWer 0.5 "worst page"
          }

          test "real-time factor is pooled over the pages that have timings; first audio by median and max" {
              let summary =
                  summarise
                      [ scored 1 10 0 10.0 (Some 5.0) (Some 1.0)
                        scored 2 10 0 10.0 (Some 15.0) (Some 3.0)
                        scored 3 10 0 10.0 None None ]

              Expect.floatClose Accuracy.high summary.RealTimeFactor.Value 1.0 "20 speaking over 20 audio"
              Expect.floatClose Accuracy.high summary.WorstRealTimeFactor.Value 1.5 "worst"
              Expect.equal summary.FirstAudioMedian (Some 2.0) "median"
              Expect.equal summary.FirstAudioMax (Some 3.0) "max"
              Expect.floatClose Accuracy.high summary.LongestLeadingSilence 0.3 "longest lead"
          }

          test "no pages, no timings: nothing to report, no division by zero" {
              let summary = summarise []
              Expect.equal summary.Pages 0 "pages"
              Expect.equal summary.Wer 0.0 "wer"
              Expect.equal summary.RealTimeFactor None "rtf"
              Expect.equal summary.FirstAudioMedian None "first"
          } ]
