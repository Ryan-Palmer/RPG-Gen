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

          test "in a round only a won act with a roll of its own may be one, and no blow" {
              let foe = CharacterId "foe"
              let athletics = SkillCheck Athletics

              let die: D20 =
                  { Faces = [ 12 ]
                    Kept = 12
                    Modifier = 2
                    Total = 14
                    Advantage = Normal }

              let order who kind =
                  { Actor = who
                    Intent = "x"
                    Kind = kind }

              let check who = order who (Check("x", athletics, Medium, Normal, None))
              let rolled who won = who, [ Checked(who, athletics, 15, die, won) ]

              let world =
                  { Evolve.ofPages [] with
                      Party = [ mira; bram ] }

              let won orders turns = Deeds.wonInRound world orders turns |> List.map _.Actor

              Expect.equal
                  (won [ check mira; check bram ] [ rolled mira true; rolled bram false ])
                  [ mira ]
                  "hers came off"

              Expect.isEmpty (won [ order mira (Attack(foe, None)) ] [ rolled mira true ]) "a blow"
              Expect.isEmpty (won [ order mira (NoRoll "shouts") ] [ mira, [] ]) "words alone"
              Expect.isEmpty (won [ check mira ] [ mira, [ Checked(foe, athletics, 15, die, true) ] ]) "another's roll"
              Expect.isEmpty (won [ check foe ] [ rolled foe true ]) "a foe's act"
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
