/// Rests that do not happen (#587): beside a foe the players have just read of, and one that the words do not tell.
module RPGGen.Core.Tests.RestBesideTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

let private withWolf = Evolve.fold world [ AttitudeChanged(wolfId, Hostile) ]

let private read (narration: string) : Page list =
    [ { NotebookTests.blank with
          Number = 1
          Narration = narration } ]

let private near = read "Up the beach a wolf stands stiff and watchful."

let private sleep =
    { Actor = miraId
      Intent = "sleeps"
      Kind = TakeRest LongRest }

let private rests (actions: PlannedAction list) = actions |> List.exists _.Kind.IsTakeRest

/// The rest stands with no foe to ask about.
let private after pages current input = (RestBeside.asked pages current input [ sleep ]).IsNone

[<Tests>]
let tests =
    testList
        "rests that do not happen (#587)"
        [ test "a rest beside a foe who stands on the page just read is asked about" {
              for input in
                  [ "We lie down right here and get some sleep."
                    "We make camp for the night."
                    "Let's take an hour to catch our breath."
                    "Mira dozes while Bram keeps watch"
                    "/rest long" ] do
                  Expect.isFalse (after near withWolf input) input
          }

          test "a rest stays: no foe, one not on the page, one who cannot attack, and a party that goes away first" {
              Expect.isTrue (after near world "We sleep") "no foe"
              Expect.isTrue (after (read "Rain falls on the empty beach.") withWolf "We sleep") "left behind by play"

              Expect.isTrue
                  (after near (Evolve.fold withWolf [ AttitudeChanged(wolfId, Friendly) ]) "We sleep")
                  "a friend"

              Expect.isTrue (after near (Evolve.fold withWolf [ LifeChanged(wolfId, Dead) ]) "We sleep") "dead"

              Expect.isTrue
                  (after near (Evolve.fold withWolf [ ConditionAdded(wolfId, Unconscious, None) ]) "We sleep")
                  "out cold"

              Expect.isTrue
                  (after near (Evolve.fold withWolf [ CharacterMoved(wolfId, LocationId "ledge-cave") ]) "We sleep")
                  "elsewhere"

              for input in
                  [ "We go back to the inn and sleep."
                    "We find somewhere safe to rest until dawn."
                    "Bram leads the way up the path, out of reach, and they camp"
                    "They climb to the ledge and rest there"
                    "We retreat to the cave for the night" ] do
                  Expect.isTrue (after near withWolf input) input
          }

          test "the other acts of the line stand" {
              let look =
                  { Actor = bramId
                    Intent = "keeps watch"
                    Kind = NoRoll "easy" }

              Expect.equal
                  (RestBeside.refuse withWolf.Characters[wolfId] [ look; sleep ] |> List.map _.Kind.IsImpossible)
                  [ false; true ]
                  "the watch"
          }

          test "a rest that no word tells goes only on a clear no" {
              let told = "Bram stands in the last light of the sun and feels his wound close."
              Expect.isFalse (RestBeside.unsaid true told [ sleep ] |> rests) "told"
              Expect.isTrue (RestBeside.unsaid false told [ sleep ] |> rests) "not sure"
              Expect.isTrue (RestBeside.unsaid true "We sleep a while." [ sleep ] |> rests) "a word of rest"
              let odds no = Some(Map [ "LONG", 0.0; "SHORT", 1.0 - no; "NO", no ])
              Expect.isTrue (Mechanics.restDenied [ odds 0.9; odds 0.95; odds 1.0 ]) "every order"
              Expect.isFalse (Mechanics.restDenied [ odds 0.9; odds 0.5; odds 1.0 ]) "one is unsure"
              Expect.isFalse (Mechanics.restDenied [ odds 0.9; None ]) "missing"
          } ]
