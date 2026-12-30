/// Ability Score Improvements (#600): where code puts them, what follows, and what an older story's heroes are owed.
module RPGGen.Core.Tests.ImprovementTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private hero = world.Characters[CharacterId "mira"]

let private scores str dex con int wis cha =
    { Str = str
      Dex = dex
      Con = con
      Int = int
      Wis = wis
      Cha = cha }

let private placed key abilities =
    ClassFeatures.improvement
        { hero with
            Class = Some key
            Abilities = abilities }

[<Tests>]
let tests =
    testList
        "ability score improvement (#600)"
        [ test "it goes where it helps most" {
              Expect.equal (placed "fighter" (scores 16 14 14 8 10 12)) [ Strength; Strength ] "the main ability"
              Expect.equal (placed "fighter" (scores 14 16 14 8 10 12)) [ Dexterity; Dexterity ] "a quick fighter's own"
              Expect.equal (placed "wizard" (scores 8 12 13 17 14 10)) [ Intelligence; Constitution ] "two odd scores"
              Expect.equal (placed "wizard" (scores 8 12 14 17 14 10)) [ Intelligence; Intelligence ] "one odd score"
              Expect.equal (placed "cleric" (scores 8 12 14 10 19 10)) [ Wisdom; Constitution ] "19: one there"
              Expect.equal (placed "bard" (scores 8 12 14 10 10 20)) [ Constitution; Constitution ] "20: elsewhere"
          }

          test "level 4 raises the scores, and hit points and Armour Class follow" {
              let current =
                  { world with
                      Characters =
                          world.Characters.Add(
                              hero.Id,
                              { hero with
                                  Abilities = scores 8 17 13 12 10 10 }
                          ) }

              let start =
                  Evolve.fold current [ ArmorClassSet(hero.Id, Sheet.armorClass current current.Characters[hero.Id]) ]

              let before = start.Characters[hero.Id]
              let after = Evolve.fold start (Xp.gained start before Srd.xpForLevel[3])
              let raised = after.Characters[hero.Id]
              Expect.equal (raised.Level, raised.Abilities.Dex, raised.Abilities.Con) (4, 18, 14) "both evened out"

              // Three levels at the old Constitution, and one more for each of the four.
              Expect.equal raised.Hp.Max (before.Hp.Max + 3 * Sheet.hpPerLevel before + 4) "hit points"
              Expect.equal raised.ArmorClass (before.ArmorClass + 1) "Armour Class"
              Expect.isEmpty (Xp.overdue after) "nothing is owed"

              Expect.stringContains
                  (Powers.brought before raised |> Option.get)
                  "+1 Dexterity; +1 Constitution;"
                  "told"

              Expect.equal
                  (CharacterLibrary.fromStory raised |> Option.map _.Hero)
                  (CharacterLibrary.fromStory before |> Option.map _.Hero)
                  "the library keeps the hero as they began"
          }

          test "a hero from before is given what they missed, once" {
              let old =
                  { world with
                      Characters =
                          world.Characters.Add(
                              hero.Id,
                              { hero with
                                  Class = Some "rogue"
                                  Level = 5 }
                          ) }

              let given = Xp.overdue old
              Expect.equal (given |> List.filter _.IsAbilitiesImproved).Length 1 "one"
              let after = Evolve.fold old given
              Expect.isEmpty (Xp.overdue after) "once"

              Expect.stringContains
                  (Powers.brought old.Characters[hero.Id] after.Characters[hero.Id] |> Option.get)
                  "has grown at level 5: +"
                  "told on that page"
          } ]
