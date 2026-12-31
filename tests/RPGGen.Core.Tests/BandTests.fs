/// Bands (docs/design/gangs.md): several people under one name, who are several once they fight.
module RPGGen.Core.Tests.BandTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private band name role : CastEntry =
    { Key = CastKey "band"
      Name = name
      Kind = CastPerson
      Role = role
      Wants = None
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

let private words =
    [ "The Toll-Takers", "A gang that robs whoever crosses the bridge", Some "bandit"
      "The Black Tide", "A ruthless band of coastal raiders.", Some "bandit"
      "The Debt Collectors", "Thugs working for local creditors", Some "bandit"
      "The Canal Watch", "The law enforcement of the city, in heavy gondolas.", Some "guard"
      "The Low Tide Gang", "A crew who operate outside the city's law.", Some "bandit"
      "The Dredge-Kin", "A gang of starving goblins.", Some "goblin-warrior"
      // Nobody's enemies, and nobody of flesh.
      "The Canal Rats", "A gang of street urchins and pickpockets", None
      "The Berry-Pickers", "A group of frantic labourers trying to save the harvest", None
      "The Rattle-Bones", "A pack of animated, starving skeletons.", None
      // One person.
      "Silas Vane", "A ruthless smuggler with a collection of charms.", None
      "Scavenger Leader", "The leader of a trio of scavengers.", None
      "Old Silas", "A thief who sees too much.", None ]

[<Tests>]
let tests =
    testList
        "bands"
        [ testList
              "a planned band's stat block"
              [ for name, role, block in words do
                    test $"{name}: {role}" { Expect.equal (BandWords.block name role) block "its block" } ]

          testList
              "a name for several"
              [ for name, isSeveral in
                    [ "The Toll-Takers", true
                      "Vane's Men", true
                      "Blackwood Thugs", true
                      "Pack of Wolves", true
                      "Goblins", true
                      "Silt-Rat Gang", true
                      "Jon Banks", false
                      "Father Giles", false
                      "Mara Rivers", false
                      "Silas", false
                      "Captain Voss", false
                      "Hooded Smuggler", false ] do
                    test name { Expect.equal (BandWords.isName name) isSeveral "several?" } ]

          test "the plan makes a gang as bandits, and one man as before" {
              let made name role = CastMade.made 1UL world [ band name role ] |> Evolve.fold world
              let gang = (made "The Toll-Takers" "A gang of robbers").Characters[CharacterId "the-toll-takers"]
              let bandit = (Srd.tryStatBlock "bandit").Value

              Expect.equal gang.StatBlock (Some "bandit") "its block"
              Expect.equal gang.Hp.Max (Srd.average bandit.Hp) "its hit points"
              Expect.equal gang.Attitude Indifferent "no enemy yet"

              let man = (made "Old Silas" "A thief").Characters[CharacterId "old-silas"]
              Expect.equal man.StatBlock (Some "commoner") "as before"
          } ]
