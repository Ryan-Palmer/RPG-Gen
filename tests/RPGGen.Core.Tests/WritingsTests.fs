/// Which acts read a writing, and when it keeps its roll (docs/design/paper-read.md).
module RPGGen.Core.Tests.WritingsTests

open Expecto
open RPGGen.Core

let private bram = CharacterId "bram"
let private letterId = ItemId "sealed-letter"

let private withLetter description holder =
    let letter: Item =
        { Id = letterId
          Name = "Sealed Letter"
          Kind = Gear
          Description = description
          Holder = holder
          Quantity = 1
          Tags = Set.empty }

    Evolve.fold Fixture.world [ ItemCreated letter ]

let private world = withLetter "A folded letter under red wax." (HeldBy bram)

let private act actor intent : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Check("to make it out", SkillCheck Religion, Medium, Normal, None) }

let private settled world line = (Writings.settle world [] line [ act bram line ]).Head.Kind

[<Tests>]
let tests =
    testList
        "a writing that is read"
        [ test "plain writing needs no roll" {
              for line in
                  [ "Bram breaks the seal of the letter and reads it."
                    "\"What was in that letter?\" Bram unfolds it once more and reads it out loud, word for word."
                    "Bram opens the letter."
                    "Bram looks at what the letter says."
                    "Bram reads the notice on the door." ] do
                  Expect.isTrue (settled world line).IsNoRoll line
          }

          test "other acts keep their roll" {
              for line in
                  [ "Bram searches the letter for hidden marks."
                    "Bram reads Tam's face."
                    "Bram asks Tam to read the letter."
                    "Bram cannot read the letter."
                    "Bram reads the spell in the book."
                    "Bram gets ready to burn the letter."
                    "Bram takes note of the exits and reads the room." ] do
                  Expect.isTrue (settled world line).IsCheck line
          }

          test "a cipher and a spoilt page keep theirs, and say which" {
              let hard world line = (Writings.onPage world [] line [ act bram line, [] ]) |> List.map (fst >> _.Hard)

              let line = "Bram reads the letter."

              Expect.equal
                  (hard (withLetter "A letter in cipher." (HeldBy bram)) line)
                  [ Some Writings.Strange ]
                  "cipher"

              let wet = withLetter "A sodden letter." (HeldBy bram)
              Expect.equal (hard wet line) [ Some Writings.Spoilt ] "wet"
              Expect.isTrue (settled wet line).IsCheck "it rolls"

              // Read once, it can be read again.
              let read =
                  Evolve.fold wet [ FactSet("what-it-says-sealed-letter", "Sealed Letter says: Come at dusk.") ]

              Expect.isTrue (settled read line).IsNoRoll "known"
              Expect.equal (Writings.all read) [ "Sealed Letter says: Come at dusk." ] "for the DM"
          }

          test "the thing that is read is the reader's own, or one that lies elsewhere" {
              let line = "Bram reads the letter."

              let item world =
                  Writings.onPage world [] line [ act bram line, [] ]
                  |> List.choose (fun (reading, _) -> reading.Item |> Option.map _.Id)

              Expect.equal (item world) [ letterId ] "his"

              let hers =
                  { world.Items[letterId] with
                      Id = ItemId "a-letter"
                      Holder = HeldBy(CharacterId "mira") }

              Expect.equal (item (Evolve.fold world [ ItemCreated hers ])) [ letterId ] "his before hers"
          }

          test "a lost roll reads nothing" {
              let line = "Bram reads the letter."

              let lost =
                  Checked(
                      bram,
                      SkillCheck Religion,
                      15,
                      { Faces = [ 2 ]
                        Kept = 2
                        Modifier = 0
                        Total = 2
                        Advantage = Normal },
                      false
                  )

              Expect.equal (Writings.onPage world [] line [ act bram line, [ lost ] ] |> List.map snd) [ false ] "lost"
          } ]
