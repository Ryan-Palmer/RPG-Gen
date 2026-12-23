/// The music commands' own choices (#47).
module RPGGen.Eval.Tests.MusicCommandTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "Music command (#47)"
        [ test "moods are read by name, all without the flag, and an unknown one is refused" {
              Expect.equal (MusicCommand.moodsOf None) (Ok MusicMoods.all) "all"

              Expect.equal
                  (MusicCommand.moodsOf (Some "calm, battle"))
                  (Ok [ MusicMoods.Calm; MusicMoods.Battle ])
                  "named"

              Expect.isError (MusicCommand.moodsOf (Some "calm,loud")) "unknown"
          }

          test "every mood gets its first take before any gets a second" {
              let clips = MusicCommand.clips [ MusicMoods.Calm; MusicMoods.Tension ] 2 60
              Expect.equal (clips |> List.map _.Take) [ 1; 1; 2; 2 ] "takes"
          }

          test "a take Ryan turned down is never drawn again" {
              let kept = MusicCommand.clips MusicMoods.all 4 60 |> List.map (fun clip -> clip.Mood, clip.Take)
              Expect.equal kept.Length 21 "the 21 good ones"
              Expect.isFalse (List.contains (MusicMoods.Triumph, 1) kept) "triumph-1"
          }

          test "the sound test has each piece in all four arms, and the letter does not follow the arm" {
              let entries = MusicListenCommand.entries
              Expect.equal entries.Length 16 "clips"
              Expect.equal (entries |> List.map _.Id |> List.distinct |> List.length) 16 "each its own id"

              for _, own in entries |> List.groupBy _.Clip do
                  Expect.hasLength (own |> List.map _.Arm |> List.distinct) 4 "arms"

              let firsts = entries |> List.filter _.Id.EndsWith("-a") |> List.map _.Arm |> List.distinct
              Expect.isGreaterThan firsts.Length 1 "letters"
          }

          test "the sound test's two workflows differ in the decoder's precision alone, and save without loss" {
              let sent precision = Comfy.toApi (MusicListenCommand.graph precision MusicListenCommand.entries.Head.Clip)

              let half, full = sent MusicListenCommand.Half, sent MusicListenCommand.Full
              Expect.equal (half.Replace("bf16", "fp32")) full "one word"
              Expect.stringContains full "\"dtype\":\"fp32\"" "full precision"
              Expect.stringContains full "\"SaveAudio\"" "lossless"
              Expect.isFalse (full.Contains "MP3") "no MP3"
          }

          test "every clip is brought to the quietest, a little lower" {
              Expect.equal (MusicListenCommand.gains [ -14.0; -20.0; -17.5 ]) [ -7.0; -1.0; -3.5 ] "gains"
          }

          test "the loudness is the last reading in ffmpeg's log" {
              let log = "frame:0\nlavfi.r128.I=-70.000\nframe:1\r\nlavfi.r128.I=-14.520\r\nlavfi.r128.LRA=3.1\r\n"
              Expect.equal (MusicListenCommand.loudnessIn log) (Ok -14.52) "last"
              Expect.isError (MusicListenCommand.loudnessIn "") "none"
          }

          testTask "with no clip to make, draw touches neither the GPU nor ComfyUI" {
              let! code = MusicCommand.draw "no-such-folder" []
              Expect.equal code 0 "done"
          }

          test "the command lines parse, and a bad mood stops them" {
              Expect.isOk (Cli.plan [ "music"; "draw"; "--moods"; "calm"; "--takes"; "1" ]) "draw"
              Expect.isOk (Cli.plan [ "music"; "graph" ]) "graph"
              Expect.isOk (Cli.plan [ "music"; "listen" ]) "listen"
              Expect.isError (Cli.plan [ "music"; "draw"; "--moods"; "loud" ]) "mood"
          } ]
