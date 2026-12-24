/// How high a voice speaks, and which of a child's clips is kept (#345, docs/design/npc-voices.md section 12).
module RPGGen.Engine.Tests.PitchTests

open System
open Expecto
open RPGGen.Engine

let private rate = 48_000

/// Two seconds of these samples, as the sidecar writes a WAV.
let private wav (sample: int -> float) =
    let pcm =
        Array.init (2 * rate) (sample >> (*) 8_000.0 >> int16 >> BitConverter.GetBytes) |> Array.concat

    Array.append (Speech.wavHeader rate pcm.Length) pcm

/// A buzzing voice: its overtones, each `strength` of the one before but the first.
let private buzz (hertz: float) (fundamental: float) =
    wav (fun index ->
        let at = 2.0 * Math.PI * hertz * float index / float rate
        0.4 * (fundamental * sin at + sin (2.0 * at) / 2.0 + sin (3.0 * at) / 3.0 + sin (4.0 * at) / 4.0))

let private noise =
    let random = Random 1
    wav (fun _ -> random.NextDouble() - 0.5)

[<Tests>]
let tests =
    testList
        "Pitch"
        [ test "a voice reads as its own pitch, not an octave off, even with a weak fundamental" {
              for hertz in [ 110.0; 155.0; 250.0; 330.0 ] do
                  for fundamental in [ 1.0; 0.3 ] do
                      let read = Expect.wantSome (Pitch.ofWav (buzz hertz fundamental)) $"{hertz}"
                      Expect.isLessThan (abs (read / hertz - 1.0)) 0.03 $"{hertz} Hz, fundamental {fundamental}: {read}"
          }

          test "no voice has no pitch" {
              for clip, why in
                  [ noise, "noise"
                    wav (fun _ -> 0.0), "silence"
                    [| 1uy |], "no WAV"
                    Speech.wavHeader rate 0, "no sound"
                    Array.zeroCreate 100, "no rate" ] do
                  Expect.isNone (Pitch.ofWav clip) why
          }

          test "the highest is kept; one over a child's range, or with no reading, only when there is nothing else" {
              let low, high, squeak = buzz 130.0 1.0, buzz 280.0 1.0, buzz 450.0 1.0
              Expect.equal (Pitch.highest [ low; high; squeak; noise ]) (Some high) "the highest a child can have"
              Expect.equal (Pitch.highest [ squeak; low ]) (Some low) "not the squeak"
              Expect.equal (Pitch.highest [ noise; squeak ]) (Some noise) "the first"
              Expect.isNone (Pitch.highest []) "none"
          } ]
