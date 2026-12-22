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

          test "an MP3 loses its tags and nothing else" {
              let sound = [| 0xFFuy; 0xFBuy; 1uy; 2uy |]
              let tag = Array.concat [ "ID3"B; [| 4uy; 0uy; 0uy; 0uy; 0uy; 1uy; 2uy |]; Array.create 130 7uy ]
              let old = Array.append "TAG"B (Array.create 125 0uy)
              Expect.equal (MusicCompareCommand.untagged (Array.concat [ tag; sound; old ])) sound "both tags"
              Expect.equal (MusicCompareCommand.untagged sound) sound "none"
          }

          test "every clip is turned down to the quietest" {
              Expect.equal (MusicCompareCommand.volumes [ -14.0; -20.0; -17.0 ]) [ 0.501; 1.0; 0.708 ] "volumes"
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
