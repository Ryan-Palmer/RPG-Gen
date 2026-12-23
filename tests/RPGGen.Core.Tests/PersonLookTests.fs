/// A person's structured look (#258, docs/design/revealed-look.md §7): the one line Core writes from the fields.
module RPGGen.Core.Tests.PersonLookTests

open Expecto
open RPGGen.Core
open RPGGen.Core.PersonLook

let private woman: Draft =
    { Who = Who.Adult
      People = People.Human
      Kind = "none"
      Age = Age.MiddleAged
      Build = Build.Average
      Hair = "dark hair tied back"
      Clothes = "a patched grey coat"
      Mark = Mark.NoMark }

let private she = Some Pronouns.She

let private lineOf pronouns draft = Expect.wantOk (text pronouns draft) "a look"

let private line = lineOf she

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
                          Mark = Mark.ScarredFace })
                  "An old dwarf woman, stout, grey braids, a patched grey coat, a scarred face."
                  "trimmed, and the mark last"
          }

          test "who: the noun is the pronouns' (#311), a child has no age word, a band is several" {
              let who pronouns who people =
                  (lineOf
                      pronouns
                      { woman with
                          Who = who
                          People = people })
                      .Split(',')[0]

              let he, they = Some Pronouns.He, Some Pronouns.They
              Expect.equal (who he Who.Child People.Human) "A boy" "a boy"
              Expect.equal (who she Who.Child People.HalfElf) "A half-elf girl" "a girl"
              Expect.equal (who they Who.Child People.Human) "A child" "a child"
              Expect.equal (who they Who.Adult People.Dwarf) "A middle-aged dwarf person" "they"
              Expect.equal (who None Who.Adult People.Human) "A middle-aged person" "a log before #311"
              Expect.equal (who he Who.Adult People.Goblin) "A middle-aged goblin man" "a goblin"
              Expect.equal (who they Who.Band People.Human) "A band of people" "several"
              Expect.equal (who they Who.Band People.Elf) "A band of elves" "several elves"
              Expect.equal (who they Who.Band People.Goblin) "A band of goblins" "several goblins"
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
              Expect.isError (text she { creature with Kind = "none" }) "no kind, no look"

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
              Expect.isError (text she { tabaxi with Kind = "" }) "no kind, no look"
              Expect.stringStarts (line { woman with Kind = "fishwife" }) "A middle-aged woman," "not needed, not told"
          }

          test "the article and the noun fit the kind (#258)" {
              let creature kind =
                  line
                      { woman with
                          Who = Who.Creature
                          Kind = kind
                          Hair = "none"
                          Clothes = "none" }

              for kind, said in
                  [ "unicorn", "A unicorn."
                    "undead hound", "An undead hound."
                    "wolves", "Wolves."
                    "the ghosts of drowned men", "Ghosts of drowned men."
                    "suit of bones", "A suit of bones."
                    "cyclops", "A cyclops."
                    "colossus", "A colossus."
                    "specimen", "A specimen." ] do
                  Expect.equal (creature kind) said kind

              Expect.stringStarts
                  (line
                      { woman with
                          People = People.Other
                          Kind = "ghostly woman" })
                  "A middle-aged ghostly woman,"
                  "a woman once"
          }

          test "a part that says nothing is dropped, however it says it" {
              let hair words =
                  line
                      { woman with
                          Who = Who.Band
                          Hair = words }

              for words in [ "none"; "None."; "none to see"; "No hair visible"; "not given"; "unknown"; "N/A"; " " ] do
                  Expect.equal (hair words) "A band of people, a patched grey coat." words

              Expect.equal
                  (hair "grey hair, no beard")
                  "A band of people, grey hair, a patched grey coat."
                  "the rest stays"

              Expect.equal
                  (hair "nondescript brown hair")
                  "A band of people, nondescript brown hair, a patched grey coat."
                  "only whole words"
          }

          test "a field is kept to its first parts within the limit" {
              let clothes words =
                  line
                      { woman with
                          Who = Who.Band
                          Hair = "none"
                          Clothes = words }

              let long = "a coat that whips about her legs as she runs down to the sea shouting"
              Expect.equal (clothes $"a wool coat, {long}") "A band of people, a wool coat." "the long part goes"
              Expect.equal (clothes long) "A band of people." "nothing fits"
          }

          test "one person without hair or clothes is refused; a bald head is an answer" {
              Expect.equal
                  (text she { woman with Hair = "none" })
                  (Error "the look has no hair, nor says the head is bald")
                  "no hair"

              Expect.equal (text she { woman with Clothes = "none" }) (Error "the look has no clothes") "no clothes"
              Expect.equal (line { woman with Hair = "Bald" }) "A middle-aged woman, bald, a patched grey coat." "bald"

              Expect.equal
                  (line { woman with Hair = "No hair." })
                  "A middle-aged woman, bald, a patched grey coat."
                  "none"

              Expect.equal
                  (line
                      { woman with
                          Hair = "no hair, a grey beard" })
                  "A middle-aged woman, bald, a grey beard, a patched grey coat."
                  "the beard stays"

              Expect.isError (text she { woman with Hair = "no hair visible" }) "not seen is not bald"
          }

          test "hair is called hair, and each part starts in lower case" {
              let hair pronouns words =
                  lineOf
                      pronouns
                      { woman with
                          Hair = words
                          Clothes = "A grey coat" }

              Expect.equal
                  (hair (Some Pronouns.He) "Short, dark and unkempt")
                  "A middle-aged man, short, dark and unkempt hair, a grey coat."
                  "said"

              Expect.equal
                  (hair (Some Pronouns.He) "hidden under a hood")
                  "A middle-aged man, hair hidden under a hood, a grey coat."
                  "where it is comes after it"

              Expect.equal
                  (hair (Some Pronouns.He) "damp waves")
                  "A middle-aged man, damp waves, a grey coat."
                  "waves are hair"

              Expect.equal
                  (hair (Some Pronouns.He) "grey dreadlocks")
                  "A middle-aged man, grey dreadlocks, a grey coat."
                  "already said"

              Expect.equal
                  (line
                      { woman with
                          Who = Who.Creature
                          Kind = "wolf"
                          Hair = "grey fur"
                          Clothes = "none" })
                  "A wolf, grey fur."
                  "fur is not hair"
          }

          test "a mark is told in plain words" {
              let mark mark = line { woman with Mark = mark }
              Expect.stringEnds (mark Mark.MissingEye) ", a patched grey coat, one eye missing." "an eye"
              Expect.stringEnds (mark Mark.CloudedEyes) ", a patched grey coat, clouded eyes." "clouded"
          } ]
