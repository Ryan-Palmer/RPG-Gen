/// The character library's rules (#330): what a hero of a story leaves in it, and what comes back out.
module RPGGen.Core.Tests.CharacterLibraryTests

open Expecto
open RPGGen.Core
open RPGGen.Core.CharacterLibrary

let private tamsin: Creation.PcChoice =
    { Name = "Tamsin Reed"
      Pronouns = Some Pronouns.She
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
                      Purse = 12346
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

          test "a portrait stays with a look that is saved on one line now (#594)" {
              let drawn =
                  { Look = "Tall.  Grey hair,\r\nand a cloak."
                    Pronouns = None
                    ArtStyle = "ink" }

              Expect.isTrue (still "Tall. Grey hair, and a cloak." None drawn) "the same look"
              Expect.isFalse (still "Tall. Red hair, and a cloak." None drawn) "another look"
          }

          test "a file that breaks a rule is told so" {
              let refused hero =
                  problems
                      { Hero = hero
                        Talk = None
                        Voice = None
                        Meet = None
                        Portrait = None
                        From = None }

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

          test "pronouns are kept; a hero with none is no faulty file, and a new story still asks" {
              for pronouns in [ Pronouns.She; Pronouns.He; Pronouns.They ] do
                  let hero = { tamsin with Pronouns = Some pronouns }
                  let one = kept (sheetOf hero)
                  Expect.equal one.Hero.Pronouns (Some pronouns) "as in the story"
                  Expect.equal (sheetOf one.Hero).Pronouns (Some pronouns) "and in the next"

              let older = kept { sheetOf tamsin with Pronouns = None }
              Expect.isNone older.Hero.Pronouns "never guessed"
              Expect.isEmpty (faults older) "nothing to mend"
              Expect.hasLength (problems older) 1 "but they must be chosen"
          }

          test
              "a person of a new story is their file: name, pronouns, back story, class, look and talk, each on one line" {
              let one =
                  { Hero =
                      { tamsin with
                          Concept = "a ferrywoman\n- who lost her boat." }
                    Talk = Some "Calls everyone\r\n'passenger'."
                    Voice = None
                    Meet = None
                    Portrait = None
                    From = None }

              Expect.equal
                  (people [ "Mira" ] [ "Cliff Foot" ] [ one ])
                  (Ok
                      [ { Name = tamsin.Name
                          Pronouns = Some Pronouns.She
                          Role = "a ferrywoman - who lost her boat (a rogue)"
                          Look = Some tamsin.Looks
                          Talk = Some "Calls everyone 'passenger'."
                          Sheet =
                            Some
                                { Class = "rogue"
                                  Abilities = (sheetOf one.Hero).Abilities
                                  Skills = tamsin.Skills
                                  Expertise = tamsin.Expertise } } ])
                  "as the file has them"
          }

          test "somebody to meet needs no class, scores or skills; a hero to play does (#635)" {
              let classless =
                  { kept (sheetOf tamsin) with
                      Hero =
                          { tamsin with
                              Class = ""
                              Skills = []
                              Expertise = [] }
                      Meet = Some true }

              Expect.isEmpty (problems classless) "nothing to mend"
              Expect.isNonEmpty (problems { classless with Meet = None }) "a hero has a class"

              Expect.isNonEmpty
                  (problems
                      { classless with
                          Hero = { classless.Hero with Looks = "" } })
                  "a look all the same"

              Expect.isNonEmpty
                  (problems
                      { classless with
                          Hero = { classless.Hero with Class = "dragon" } })
                  "no such class"

              let given = Expect.wantOk (people [] [] [ classless ]) "given" |> List.exactlyOne
              Expect.isNone given.Sheet "none of their own"
              Expect.equal given.Role (tamsin.Concept.TrimEnd '.') "and none is told"

              let classed =
                  { kept (sheetOf tamsin) with
                      Meet = Some true }

              let given = Expect.wantOk (people [] [] [ classed ]) "given" |> List.exactlyOne
              Expect.isSome given.Sheet "a class that is in the file counts"
          }

          test "a person is refused for a name in the tale already, a faulty file, or being one too many" {
              let named name = kept (sheetOf { tamsin with Name = name })
              let reasons taken picked = Expect.wantError (people [] taken picked) "refused"
              Expect.hasLength (reasons [ "tamsin reed!" ] [ named "Tamsin Reed" ]) 1 "a hero's name"
              Expect.hasLength (reasons [] [ named "Odo"; named "odo" ]) 1 "each other's"
              Expect.hasLength (reasons [ "Zoë" ] [ named "Zoé" ]) 1 "the same id, so the same portrait"
              Expect.hasLength (reasons [] ([ "A"; "B"; "C"; "D" ] |> List.map named)) 1 "four"
              Expect.isOk (people [ "Mira" ] [] ([ "A"; "B"; "C" ] |> List.map named)) "three"

              let older = kept { sheetOf tamsin with Pronouns = None }
              Expect.stringContains (reasons [] [ older ]).Head "pronouns" "none chosen"
          }

          test "a person with the first name of a hero, or of another, is refused, as a second hero is (#594)" {
              let named name = kept (sheetOf { tamsin with Name = name })
              let picked party taken names = people party taken (names |> List.map named)

              for party, names in
                  [ [ "Tamsin Reed" ], [ "Tamsin" ]
                    [ "Tamsin" ], [ "Tamsin Reed" ]
                    [ "Odo"; "Tamsin Reed" ], [ "Tamsin Vole" ]
                    [ "Odo" ], [ "Tamsin Vole"; "Tamsin Reed" ] ] do
                  Expect.hasLength (Expect.wantError (picked party [] names) "refused") 1 $"{party}, {names}"

              Expect.isOk (picked [ "Tamsin Reed" ] [] [ "Odo Reed" ]) "one family"
              Expect.isOk (picked [ "Old Meg" ] [] [ "Old Tam" ]) "a look is no name"
              Expect.isOk (picked [ "Von Holt" ] [] [ "Von Dorn" ]) "nor is the start of a last name"
              Expect.isOk (picked [ "Mad Jack" ] [] [ "Mad Meg" ]) "nor what they are called"
              Expect.isError (picked [ "Al Holt" ] [] [ "Al Dorn" ]) "Al is a first name"
              Expect.isError (picked [ "Odo" ] [ "The Raven" ] [ "Raven" ]) "the place where it begins"
              Expect.isOk (picked [ "Odo" ] [ "Tamsin Hall" ] [ "Tamsin Vole" ]) "a place may have somebody's name"
          }

          test
              "a person given to the arc is in its cast, with or without a brief, and whoever makes them they are their file" {
              let tamsin =
                  Expect.wantOk
                      (people
                          []
                          []
                          [ { kept (sheetOf tamsin) with
                                Talk = Some "slowly" } ])
                      "given"

              let worldWith brief =
                  Evolve.fold
                      Evolve.empty
                      (Expect.wantOk
                          (Setup.opening
                              { Fixture.opening with
                                  Brief = brief
                                  Given = tamsin })
                          "opens")

              for brief in [ None; Some BriefTests.brief ] do
                  let world = worldWith brief
                  let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 BriefTests.spine) "passes"
                  let entry = arc.Cast |> List.find (fun entry -> entry.Name = tamsin.Head.Name)
                  Expect.equal (entry.Role, entry.Pronouns) (tamsin.Head.Role, tamsin.Head.Pronouns) "their own"
                  Expect.isTrue (StoryArc.askedFor world entry) "kept though nothing uses them"

              let world = worldWith None

              let made, _ =
                  Fixture.apply
                      world
                      [ CreateCharacter
                            { Name = tamsin.Head.Name
                              Pronouns = None
                              Concept = "the maker's concept"
                              Visual = "the maker's look"
                              Description = "the maker's words"
                              StatBlock = None
                              Attitude = Friendly
                              Place = Place "here"
                              Carrying = [] } ]

              let person = made.Characters[CharacterId "tamsin-reed"]
              let look = tamsin.Head.Look.Value

              Expect.equal
                  (person.Concept, person.Visual, person.Description)
                  (tamsin.Head.Role, look, look)
                  "their file's"

              Expect.equal person.Pronouns tamsin.Head.Pronouns "with no arc to say so"

              let joined, _ = Fixture.apply made [ JoinParty(person.Id, "rogue") ]
              let member' = joined.Characters[person.Id]
              Expect.equal (member'.Kind, member'.Concept) (PlayerCharacter, tamsin.Head.Role) "in the party too"
          }

          test "nobody given: no event for it" {
              let events = Expect.wantOk (Setup.opening Fixture.opening) "opens"
              Expect.isFalse (events |> List.exists _.IsPeopleGiven) "none"
          } ]
