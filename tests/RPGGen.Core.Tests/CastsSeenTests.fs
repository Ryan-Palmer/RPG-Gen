/// What each spell looks like, and which spells a page is told to show (#670).
module RPGGen.Core.Tests.CastsSeenTests

open System
open Expecto
open RPGGen.Core

let private wren = CharacterId "wren"
let private pell = CharacterId "pell"
let private ogre = CharacterId "ogre"

let private casts actor spell : PlannedAction =
    { Actor = actor
      Intent = "casts"
      Kind = Cast(SpellId spell, []) }

let private stabs: PlannedAction =
    { Actor = wren
      Intent = "stabs"
      Kind = Attack(ogre, None) }

let private seen actions rolls = CastsSeen.onPage actions rolls |> List.map _.Key

let private d20: D20 =
    { Faces = [ 15 ]
      Kept = 15
      Modifier = 5
      Total = 20
      Advantage = Normal }

let private struck weapon = Attacked(pell, ogre, weapon, d20, 12, true, false, 9)

let private words (text: string) = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)

[<Tests>]
let tests =
    testList
        "what a spell looks like (#670)"
        [ test "every spell has a look, and no look is without its spell" {
              Expect.equal
                  (Spells.looks.Keys |> Seq.sort |> List.ofSeq)
                  (Spells.spells |> List.map _.Key |> List.sort)
                  "one for each"
          }

          test "a look is 8 to 25 words with no number" {
              for KeyValue(key, look) in Spells.looks do
                  let count = (words look).Length
                  Expect.isTrue (count >= 8 && count <= 25) $"{key} has {count} words"
                  Expect.isFalse (look |> Seq.exists Char.IsDigit) $"{key} has a digit"
          }

          test "no two looks begin with the same four words" {
              let alike =
                  Spells.looks
                  |> Seq.groupBy (fun (KeyValue(_, look)) ->
                      (words (look.ToLowerInvariant()) |> Array.truncate 4 |> String.concat " "))
                  |> Seq.filter (fun (_, group) -> Seq.length group > 1)
                  |> Seq.map fst
                  |> List.ofSeq

              Expect.isEmpty alike "each opens its own way"
          }

          test "a spell that was cast is seen, once" {
              let rolls = [ Unrolled wren; Unrolled pell ]

              Expect.equal
                  (seen [ casts wren "mage-hand"; casts pell "mage-hand"; casts pell "light" ] rolls)
                  [ "mage-hand"; "light" ]
                  "each spell once, in the order of the orders"

              Expect.equal (seen [ stabs ] rolls) [] "no spell, none"
              Expect.equal (CastsSeen.note []) "" "and no line"
          }

          test "a cast that was refused is not seen" {
              let refused why = [ Refused(wren, why) ]

              Expect.equal (seen [ casts wren "mage-hand" ] (refused "no Mage Hand is cast: not known")) [] "refused"
              Expect.equal (seen [ casts wren "mage-hand" ] (refused "Wren cannot act right now")) [] "cannot act"
              Expect.equal (seen [ casts wren "mage-hand" ] [ Skipped(wren, "no foe left standing") ]) [] "turn lost"
              Expect.equal (seen [ casts wren "mage-hand" ] []) [] "no dice at all"

              Expect.equal
                  (seen [ casts wren "shield" ] [ Unrolled wren; Refused(wren, "no Light is cast: not known") ])
                  [ "shield" ]
                  "another spell's refusal is its own"
          }

          test "beside a second act that was refused, the first is still seen, and a second cast is not" {
              let rolls = [ Unrolled wren; Refused(wren, CombatOrders.OneAction) ]

              Expect.equal (seen [ casts wren "light"; stabs ] rolls) [ "light" ] "the first act was played"
              Expect.equal (seen [ stabs; casts wren "light" ] rolls) [] "the second was not"
          }

          test "a spell on a blow is seen when it landed" {
              let smite = [ casts pell "divine-smite" ]

              Expect.equal (seen smite [ struck "longsword and Divine Smite" ]) [ "divine-smite" ] "landed"
              Expect.equal (seen smite [ struck "longsword (Divine Smite not spent)" ]) [] "not spent"
              Expect.equal (seen smite [ struck "longsword" ]) [] "a plain blow"
          }

          test "the line says the look, and that the player's words come first" {
              let one = CastsSeen.onPage [ casts wren "mage-hand" ] [ Unrolled wren ]
              let look = Spells.looks["mage-hand"]

              Expect.equal
                  (CastsSeen.note one)
                  $"Mage Hand looks so: {look} Show it, in words of your own; the player's own words for how it looks come first."
                  "one spell"

              let light = Spells.looks["light"]

              let two =
                  CastsSeen.onPage [ casts wren "mage-hand"; casts pell "light" ] [ Unrolled wren; Unrolled pell ]

              Expect.equal
                  (CastsSeen.note two)
                  ($"Mage Hand looks so: {look}\nLight looks so: {light}\n"
                   + "Show them, in words of your own; the player's own words for how they look come first.")
                  "two spells"
          } ]
