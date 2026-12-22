/// A person's structured look (#258, docs/design/revealed-look.md §7): the one line Core writes from the fields.
module RPGGen.Core.Tests.PersonLookTests

open Expecto
open RPGGen.Core
open RPGGen.Core.PersonLook

let private woman: Draft =
    { Who = Who.Woman
      People = People.Human
      Kind = "none"
      Age = Age.MiddleAged
      Build = Build.Average
      Hair = "dark hair tied back"
      Clothes = "a patched grey coat"
      Mark = "none" }

let private line draft = Expect.wantOk (text draft) "a look"

[<Tests>]
let tests =
    testList
        "person look"
        [ test "the fields in one line; human, an average build and none go unsaid" {
              Expect.equal (line woman) "A middle-aged woman, dark hair tied back, a patched grey coat." "a woman"

              Expect.equal
                  (line
                      { woman with
                          People = People.Dwarf
                          Age = Age.Old
                          Build = Build.Stout
                          Hair = " grey  braids. "
                          Mark = "a scar over one eye." })
                  "An old dwarf woman, stout, grey braids, a patched grey coat, a scar over one eye."
                  "trimmed, and the mark last"
          }

          test "who: a child has no age word, an unknown sex is a person, a band is several" {
              let who who people =
                  (line
                      { woman with
                          Who = who
                          People = people })
                      .Split(',')[0]

              Expect.equal (who Who.Boy People.Human) "A boy" "a boy"
              Expect.equal (who Who.Girl People.HalfElf) "A half-elf girl" "a girl"
              Expect.equal (who Who.Person People.Human) "A middle-aged person" "the sex is not known"
              Expect.equal (who Who.Man People.Goblin) "A middle-aged goblin man" "a goblin"
              Expect.equal (who Who.Band People.Human) "A band of people" "several"
              Expect.equal (who Who.Band People.Elf) "A band of elves" "several elves"
              Expect.equal (who Who.Band People.Goblin) "A band of goblins" "several goblins"
          }

          test "a creature and a people outside the list are told by their kind, and refused without it" {
              let creature =
                  { woman with
                      Who = Who.Creature
                      People = People.Other
                      Kind = "a suit of rusted armour"
                      Hair = "none"
                      Clothes = "none" }

              Expect.equal (line creature) "A suit of rusted armour." "what it is, never only a creature"
              Expect.equal (line { creature with Kind = "old wolf" }) "An old wolf." "a wolf"
              Expect.isError (text { creature with Kind = "none" }) "no kind, no look"

              Expect.equal
                  (line
                      { creature with
                          People = People.Goblin
                          Kind = "none" })
                  "A goblin."
                  "a listed people is a kind"

              let tabaxi =
                  { woman with
                      People = People.Other
                      Kind = "tabaxi" }

              Expect.stringStarts (line tabaxi) "A middle-aged tabaxi woman," "never drawn as a human"
              Expect.stringStarts (line { tabaxi with Who = Who.Band }) "A band of tabaxi," "several of them"
              Expect.isError (text { tabaxi with Kind = "" }) "no kind, no look"
              Expect.stringStarts (line { woman with Kind = "fishwife" }) "A middle-aged woman," "not needed, not told"
          }

          test "a part that says nothing is dropped, however it says it" {
              let hair words =
                  line
                      { woman with
                          Hair = words
                          Clothes = "none" }

              for words in [ "none"; "None."; "none to see"; "No hair visible"; "not given"; "unknown"; "N/A"; " " ] do
                  Expect.equal (hair words) "A middle-aged woman." words

              Expect.equal (hair "grey hair, no beard") "A middle-aged woman, grey hair." "the rest stays"

              Expect.equal
                  (hair "nondescript brown hair")
                  "A middle-aged woman, nondescript brown hair."
                  "only whole words"
          }

          test "a field is kept to its first parts within the limit" {
              let clothes words =
                  line
                      { woman with
                          Hair = "none"
                          Clothes = words }

              let long = "a coat that whips about her legs as she runs down to the sea shouting"
              Expect.equal (clothes $"a wool coat, {long}") "A middle-aged woman, a wool coat." "the long part goes"
              Expect.equal (clothes long) "A middle-aged woman." "nothing fits"
          } ]
