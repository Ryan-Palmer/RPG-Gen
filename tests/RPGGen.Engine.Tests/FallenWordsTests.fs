/// #115: on a round page, what the player's words give a downed member to do reaches neither the Resolver nor the
/// Narrator: the requests are built from `Mechanics.withoutFallen` and `hideFallen`, as `Pipeline` builds them.
module RPGGen.Engine.Tests.FallenWordsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

/// The compass opening with Mira down.
let private miraDown =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold (Evolve.fold Evolve.empty events) [ LifeChanged(miraId, Down) ]
    | Error errors -> failwithf "%A" errors

/// The Resolver's and the Narrator's requests for `input`, with Bram on guard and Mira's turn a death save.
let private requests (input: string) =
    let guard =
        { Actor = bramId
          Intent = "Bram keeps on guard"
          Kind = Dodge "on guard" }

    let actions = Mechanics.refuseTheFallen miraDown input [ guard ]

    let rolls =
        [ yield Unrolled bramId
          yield
              DeathSave(
                  miraId,
                  { Faces = [ 12 ]
                    Kept = 12
                    Modifier = 0
                    Total = 12
                    Advantage = Normal },
                  { Successes = 1; Failures = 0 }
              )
          for action in actions do
              match action.Kind with
              | Impossible reason -> yield Refused(action.Actor, reason)
              | _ -> () ]

    let said = Mechanics.withoutFallen miraDown input
    let shownActions, shownRolls = Mechanics.hideFallen miraDown actions rolls
    let resolve = Prompts.resolveUser "SLICE" said shownActions (Prompts.rolls miraDown shownRolls) []
    let narrate = Prompts.narrateUser "SLICE" said "BEAT" [] []
    actions, rolls, resolve, narrate

[<Tests>]
let tests =
    testList
        "fallen words (#115)"
        [ test "a downed member's act is on the page, not in the Resolver's or the Narrator's request" {
              let actions, rolls, resolve, narrate =
                  requests "Bram holds the line while Mira slips round behind the wolves and stabs at one."

              Expect.exists actions (fun action -> action.Actor = miraId && action.Kind.IsImpossible) "refused order"
              Expect.exists rolls (fun roll -> roll.IsRefused) "the refusal on the page"

              for request in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "stabs") "no act"
                  Expect.isFalse (request.Contains "slips round") "no act"
                  Expect.stringContains request "Bram holds the line." "Bram's words stay"

              Expect.isFalse (resolve.Contains "cannot do this") "no refusal line for the Resolver to read as a try"
              Expect.stringContains resolve "death saving throw" "Mira's turn is still told"
          }

          test "words that give only the downed member an act leave the player's part empty" {
              let _, _, resolve, narrate = requests "Mira slips round behind the wolves and stabs at one."
              Expect.stringContains resolve "THE PLAYER WROTE:\n\n" "empty, on purpose: code refused it all"
              Expect.stringContains narrate "THE PLAYER WROTE:\n\n" "the same"
              Expect.isFalse (resolve.Contains "Mira slips") "no act"
          } ]
