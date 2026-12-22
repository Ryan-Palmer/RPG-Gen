/// The music commands' own choices (#47).
module RPGGen.Eval.Tests.MusicCommandTests

open Expecto
open RPGGen.Core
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

          test
              "the listening test has XL twice and a kept clip once in every mood, and v1 at three step counts in three" {
              let entries = MusicCompareCommand.entries
              Expect.equal entries.Length 30 "clips"
              Expect.equal (entries |> List.map _.Id |> List.distinct |> List.length) 30 "each its own id"
              Expect.equal (entries |> List.map _.Mood |> List.distinct) MusicMoods.all "the page's order"

              for mood in MusicMoods.all do
                  let own = entries |> List.filter (fun entry -> entry.Mood = mood)

                  let count (is: MusicCompareCommand.Source -> bool) =
                      own |> List.filter (_.Source >> is) |> List.length

                  Expect.equal (count _.IsXl) 2 "XL"
                  Expect.equal (count _.IsYardstick) 1 "yardstick"

                  if count _.IsV1 > 0 then
                      let steps = own |> List.filter _.Source.IsV1 |> List.map _.Steps |> List.sort
                      Expect.equal steps [ 50; 100; 150 ] "v1"

              Expect.equal (entries |> List.filter _.Source.IsV1 |> List.length) 9 "v1 in three moods"
              let firsts = entries |> List.filter _.Id.EndsWith("-a") |> List.map _.Source.IsXl |> List.distinct
              Expect.hasLength firsts 2 "the letter does not follow the arm"
          }

          test "every clip is brought to the quietest, a little lower" {
              Expect.equal (MusicCompareCommand.gains [ -14.0; -20.0; -17.5 ]) [ -7.0; -1.0; -3.5 ] "gains"
          }

          test "the loudness is the last reading in ffmpeg's log" {
              let log = "frame:0\nlavfi.r128.I=-70.000\nframe:1\r\nlavfi.r128.I=-14.520\r\nlavfi.r128.LRA=3.1\r\n"
              Expect.equal (MusicCompareCommand.loudnessIn log) (Ok -14.52) "last"
              Expect.isError (MusicCompareCommand.loudnessIn "") "none"
          }

          testTask "with no clip to make, draw touches neither the GPU nor ComfyUI" {
              let! code = MusicCommand.draw "no-such-folder" []
              Expect.equal code 0 "done"
          }

          test "the command lines parse, and a bad mood stops them" {
              Expect.isOk (Cli.plan [ "music"; "draw"; "--moods"; "calm"; "--takes"; "1" ]) "draw"
              Expect.isOk (Cli.plan [ "music"; "graph" ]) "graph"
              Expect.isOk (Cli.plan [ "music"; "compare" ]) "compare"
              Expect.isError (Cli.plan [ "music"; "draw"; "--moods"; "loud" ]) "mood"
          } ]
