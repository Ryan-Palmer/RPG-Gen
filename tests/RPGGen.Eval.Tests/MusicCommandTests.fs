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

          testTask "with no clip to make, draw touches neither the GPU nor ComfyUI" {
              let! code = MusicCommand.draw "no-such-folder" []
              Expect.equal code 0 "done"
          }

          test "the command lines parse, and a bad mood stops them" {
              Expect.isOk (Cli.plan [ "music"; "draw"; "--moods"; "calm"; "--takes"; "1" ]) "draw"
              Expect.isOk (Cli.plan [ "music"; "graph" ]) "graph"
              Expect.isError (Cli.plan [ "music"; "draw"; "--moods"; "loud" ]) "mood"
          } ]
