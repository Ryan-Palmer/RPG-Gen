/// A person's structured look (#258, docs/design/revealed-look.md §7): the one line Core writes from the fields.
module RPGGen.Core.Tests.PersonLookTests

open Expecto
open RPGGen.Core
open RPGGen.Core.PersonLook

let private woman: Draft =
    { Who = Who.Woman
      People = People.Human
      Age = Age.MiddleAged
      Build = Build.Average
      Hair = "dark hair tied back"
      Clothes = "a patched grey coat"
      Mark = "none" }

[<Tests>]
let tests =
    testList
        "person look"
        [ test "the fields in one line; human goes unsaid, and none is left out" {
              Expect.equal
                  (text woman)
                  "A middle-aged woman, of average build, dark hair tied back, a patched grey coat."
                  "a woman"

              Expect.equal
                  (text
                      { woman with
                          People = People.Dwarf
                          Age = Age.Old
                          Build = Build.Stout
                          Hair = " Grey braids. "
                          Mark = "a scar over one eye." })
                  "An old dwarf woman, stout, Grey braids, a patched grey coat, a scar over one eye."
                  "trimmed, and the mark last"
          }

          test "who: a child has no age word, a band and a creature are named as such" {
              let who who people =
                  let line =
                      text
                          { woman with
                              Who = who
                              People = people }

                  line.Split(',')[0]

              Expect.equal (who Who.Boy People.Human) "A boy" "a boy"
              Expect.equal (who Who.Girl People.HalfElf) "A half-elf girl" "a girl"
              Expect.equal (who Who.Band People.Human) "A band of people" "several"
              Expect.equal (who Who.Band People.Elf) "An elf band" "several elves"
              Expect.equal (who Who.Creature People.Other) "A creature" "no person"
              Expect.equal (who Who.Man People.Goblin) "A middle-aged goblin man" "a goblin"
          }

          test "blank fields leave no gap" {
              Expect.equal
                  (text
                      { woman with
                          Hair = "None."
                          Clothes = " "
                          Mark = "" })
                  "A middle-aged woman, of average build."
                  "only who and build"
          } ]
