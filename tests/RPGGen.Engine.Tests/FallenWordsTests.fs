/// #115: on a round page the Resolver and the Narrator read the party's orders (`Commands.roundSaid`), never the
/// player's words, and nothing of a member who could not act as the round began (`Mechanics.hideFallen`). The
/// requests are built as `Pipeline` builds them.
module RPGGen.Engine.Tests.FallenWordsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

/// The compass opening with Mira down.
let private miraDown =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold (Evolve.fold Evolve.empty events) [ LifeChanged(miraId, Down) ]
    | Error errors -> failwithf "%A" errors

let private order actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

[<Tests>]
let tests =
    testList
        "fallen words (#115)"
        [ test "the round's requests carry the orders of those who can act, not the words or a downed member's order" {
              // Words that gave Mira an act, as the 12-13 Dec runs had them; an order for her (a first round's
              // exploration Interpreter can give one), Bram's default, and a foe's order.
              let input = "Bram holds the line while Mira slips round behind the wolves and stabs at one."

              let orders =
                  [ order bramId "Bram keeps on guard" (Dodge "no order given")
                    order miraId "Mira stabs at the wolf" (Attack(wolfId, None))
                    order wolfId "Wolf attacks Bram" (Attack(bramId, None)) ]

              let rolls =
                  [ Unrolled bramId
                    DeathSave(
                        miraId,
                        { Faces = [ 12 ]
                          Kept = 12
                          Modifier = 0
                          Total = 12
                          Advantage = Normal },
                        { Successes = 1; Failures = 0 }
                    )
                    Refused(miraId, Mechanics.fallenReason miraDown.Characters[miraId]) ]

              let said = Commands.roundSaid miraDown orders
              Expect.equal said "Bram keeps on guard." "Bram's order alone: no foe's, no Mira's, not the words"

              let shownActions, shownRolls = Mechanics.hideFallen miraDown orders rolls
              let resolve = Prompts.resolveUser "SLICE" said shownActions (Prompts.rolls miraDown shownRolls) []
              let narrate = Prompts.narrateUser "SLICE" said "BEAT" [] []

              for request in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "stabs") "no act of Mira's"
                  Expect.isFalse (request.Contains input) "not the player's words"

              Expect.isFalse (resolve.Contains "cannot do this") "no refusal line for the Resolver to read as a try"
              Expect.stringContains resolve "death saving throw" "Mira's turn is still told"
          } ]
