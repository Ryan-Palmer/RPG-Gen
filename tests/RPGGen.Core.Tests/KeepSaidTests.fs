/// #232 (docs/design/agency-reader.md): the Interpreter's actions are kept only when their copied words are the
/// player's.
module RPGGen.Core.Tests.KeepSaidTests

open Expecto
open RPGGen.Core

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private act actor words intent : InterpretedAction =
    { Actor = actor
      Words = words
      Intent = intent
      Kind = NoRoll "" }

[<Tests>]
let tests =
    testList
        "keep said (#232)"
        [ test "words are the player's when they are a run of the player's words" {
              let input = "We search their boat, then Mira’s cousin waves."
              Expect.isTrue (Mechanics.saidBy input "We search their boat") "a run"
              Expect.isTrue (Mechanics.saidBy input "search THEIR boat.") "case and punctuation aside"
              Expect.isTrue (Mechanics.saidBy input "Mira's cousin waves") "a curly apostrophe is straight"
              Expect.isTrue (Mechanics.saidBy "Bram climbs up after her." "climb up after her") "an ending s aside"
              Expect.isTrue (Mechanics.saidBy input "we search the boat") "one word in four may differ"
              Expect.isFalse (Mechanics.saidBy input "we search a cart") "two words of four differ"
              Expect.isFalse (Mechanics.saidBy input "search the boat") "a short run must match"
              Expect.isFalse (Mechanics.saidBy input "boat search") "out of order"
              Expect.isFalse (Mechanics.saidBy input "") "empty"
              Expect.isFalse (Mechanics.saidBy input "  ...  ") "no words"
          }

          test "an action whose words the player did not write is dropped, and counted" {
              let actions =
                  [ act miraId "Mira climbs the cliff" "Mira climbs the cliff"
                    act bramId "keeps watch on the tide" "Bram keeps watch on the tide" ]

              let kept, dropped = Mechanics.keepSaid "Mira climbs the cliff." actions
              Expect.equal (kept |> List.map _.Actor) [ miraId ] "Bram's watch is not the player's"
              Expect.equal dropped 1 "one dropped"
              Expect.equal kept.Head.Intent "Mira climbs the cliff" "the intent is kept as written"
          }

          test "a group line's words cover every member who copies them" {
              let actions =
                  [ act miraId "We search the cave" "Mira searches the cave"
                    act bramId "We search the cave" "Bram searches the cave" ]

              let kept, dropped = Mechanics.keepSaid "We search the cave." actions
              Expect.equal (kept |> List.map _.Actor) [ miraId; bramId ] "both"
              Expect.equal dropped 0 "none dropped"
          }

          test "a turn never loses all its actions" {
              let actions = [ act miraId "Mira looks about" "Mira looks about" ]
              let kept, dropped = Mechanics.keepSaid "She has a look round." actions
              Expect.equal (kept |> List.map _.Actor) [ miraId ] "kept"
              Expect.equal dropped 0 "nothing counted as dropped"
          } ]
