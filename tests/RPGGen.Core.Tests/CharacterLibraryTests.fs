/// The character library's rules (#330): what a hero of a story leaves in it, and what comes back out.
module RPGGen.Core.Tests.CharacterLibraryTests

open Expecto
open RPGGen.Core
open RPGGen.Core.CharacterLibrary

let private tamsin: Creation.PcChoice =
    { Name = "Tamsin Reed"
      Concept = "a ferrywoman who lost her boat in a wager"
      Looks = "a broad woman in her fifties, grey plait, oilskin coat"
      Class = "rogue"
      Array = (Creation.suggested "rogue").Value
      Plus2 = Dexterity
      Plus1 = Charisma
      Skills = [ Stealth; Perception; Acrobatics; Investigation ]
      Expertise = [ Stealth; Perception ] }

let private start = LocationId "start"

let private sheetOf (hero: Creation.PcChoice) =
    let spec = Expect.wantOk (Creation.pc hero) "the form takes them"
    let events = Expect.wantOk (Setup.newPc Evolve.empty spec start) "the rules take them"
    (Evolve.fold Evolve.empty events).Characters.Values |> Seq.head

let private kept (character: Character) = Expect.wantSome (fromStory character) "kept"

let private scores str dex con int wis cha =
    { Str = str
      Dex = dex
      Con = con
      Int = int
      Wis = wis
      Cha = cha }

[<Tests>]
let tests =
    testList
        "the character library"
        [ test "a hero of every class comes back with the same sheet" {
              for classData in Srd.classes do
                  let skills = classData.SkillChoices |> List.truncate classData.SkillCount

                  let hero =
                      { tamsin with
                          Class = classData.Key
                          Array = (Creation.suggested classData.Key).Value
                          Skills = skills
                          Expertise = skills |> List.truncate (Creation.expertiseCount classData.Key) }

                  let sheet = sheetOf hero
                  let back = kept sheet
                  Expect.isEmpty (problems back) classData.Key
                  Expect.equal (sheetOf back.Hero) sheet $"the same {classData.Key}"
          }

          test "a hero who has gone far starts again at level 1, with the class's kit and coin" {
              let sheet = sheetOf tamsin

              let far =
                  { sheet with
                      Level = 9
                      Xp = 48000
                      Gold = 1234567
                      Hp = { Current = 3; Max = 70; Temp = 5 }
                      Conditions = Map [ Poisoned, None ]
                      Description = "limping" }

              Expect.equal (sheetOf (kept far).Hero) sheet "as they began"
          }

          test "scores the form could not make keep their order" {
              let array, plus2, plus1 = apart (scores 16 12 14 10 11 10)
              Expect.equal array (scores 15 13 14 10 12 8) "the highest gets the 15, and so on"
              Expect.equal (plus2, plus1) (Strength, Constitution) "the two highest"
          }

          test "scores a level or an item raised are laid out too" {
              let array, _, _ = apart (scores 20 20 20 20 20 20)

              Expect.equal
                  ([ array.Str; array.Dex; array.Con; array.Int; array.Wis; array.Cha ] |> List.sortDescending)
                  Creation.standardArray
                  "the Standard Array, whatever they were"
          }

          test "someone with no class is not kept" {
              Expect.isNone (fromStory { sheetOf tamsin with Class = None }) "no class"
          }

          test "a file that breaks a rule is told so" {
              let refused hero =
                  problems
                      { Hero = hero
                        Talk = None
                        Portrait = None }

              Expect.isNonEmpty
                  (refused
                      { tamsin with
                          Array = { tamsin.Array with Str = 30 } })
                  "a score of 30"

              Expect.isNonEmpty
                  (refused
                      { tamsin with
                          Skills = [ Arcana; Stealth; Perception; Acrobatics ] })
                  "a skill"

              Expect.isNonEmpty (refused { tamsin with Class = "dragon" }) "a class"
              Expect.isNonEmpty (refused { tamsin with Name = "" }) "a name"
          }

          test "guests are recorded on page 0 as they were picked, and nobody is one twice or in the party" {
              let someone =
                  guest
                      { Hero = tamsin
                        Talk = Some "  Short sentences. "
                        Portrait = None }

              Expect.equal someone.Talk (Some "Short sentences.") "trimmed"

              let opening =
                  { Fixture.opening with
                      Guests = [ someone ] }

              let events = Expect.wantOk (Setup.opening opening) "begins"
              Expect.equal (Evolve.fold Evolve.empty events).Guests [ someone ] "in the world"

              let without = Expect.wantOk (Setup.opening Fixture.opening) "begins"
              Expect.isFalse (without |> List.exists _.IsGuestsInvited) "no event for none"

              Expect.isEmpty (guestProblems [ "Wren" ] [ someone ]) "fine"
              Expect.hasLength (guestProblems [ "tamsin reed" ] [ someone ]) 1 "in the party"
              Expect.hasLength (guestProblems [] [ someone; someone ]) 1 "twice"
          } ]
