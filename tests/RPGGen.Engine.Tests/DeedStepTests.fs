/// What a page's acts come to at a great moment (docs/design/deed-turns.md), with a made-up answer to the question.
module RPGGen.Engine.Tests.DeedStepTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira, private bram = CharacterId "mira", CharacterId "bram"

let private act who intent =
    { Actor = who
      Intent = intent
      Kind = NoRoll "" }

/// The acts found, and those asked about. Any act with "deed" in its words is one.
let private met tried =
    let asked = System.Collections.Generic.Queue<string>()

    let ask (action: PlannedAction) =
        asked.Enqueue action.Intent
        Task.FromResult(action.Intent.Contains "deed")

    let found = (DeedStep.met ask [] tried).Result

    [ for how in found do
          match how with
          | Faced.Deed(_, what, _, cameOff) -> what, cameOff
          | _ -> () ],
    List.ofSeq asked

[<Tests>]
let tests =
    testList
        "the deed step"
        [ test "one that came off settles it, and nothing more is asked" {
              Expect.equal
                  (met [ act mira "a deed", true; act bram "another deed", false ])
                  ([ "a deed", true ], [ "a deed" ])
                  "one question"
          }

          test "small acts that come off do not hide a failed deed" {
              Expect.equal
                  (met [ act mira "looks", true; act bram "the deed", false ] |> fst)
                  [ "the deed", false ]
                  "a failed try"

              Expect.isEmpty (met [ act mira "looks", true; act bram "waits", false ] |> fst) "no try at all"
          }

          test "one hero's acts stand or fall together" {
              Expect.equal
                  (met [ act mira "climbs up for the deed", true; act mira "the deed", false ] |> fst)
                  [ "the deed", false ]
                  "up there, and failed at it"

              Expect.equal
                  (met [ act mira "the deed", true; act mira "looks round", false ] |> fst)
                  [ "the deed", true ]
                  "what failed was no deed"
          } ]
