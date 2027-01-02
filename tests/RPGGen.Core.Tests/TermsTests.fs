// A bonus is the sum of its named numbers (#666): what the card of a roll tells is what the rules roll with.
module RPGGen.Core.Tests.TermsTests

open Expecto
open RPGGen.Core

let private world = Fixture.world

let private heroes = world.Party |> List.map (fun id -> world.Characters[id])

/// Every hero as every class, at a low and a high level, with every weapon in hand in turn.
let private everyone =
    [ for hero in heroes do
          for data in Srd.classes do
              for level in [ 1; 5; 9 ] do
                  { hero with
                      Class = Some data.Key
                      Level = level } ]

let private abilities = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]

let private skills =
    [ Acrobatics
      AnimalHandling
      Arcana
      Athletics
      Deception
      History
      Insight
      Intimidation
      Investigation
      Medicine
      Nature
      Perception
      Performance
      Persuasion
      Religion
      SleightOfHand
      Stealth
      Survival ]

[<Tests>]
let tests =
    testList
        "bonus terms (#666)"
        [ test "every skill and saving throw is the sum of its terms, which hold the ability and the proficiency" {
              for character in everyone do
                  let proficiency = Sheet.proficiency character

                  for skill in skills do
                      let expected =
                          Sheet.modifier character (Rules.skillAbility skill)
                          + (if character.Expertise.Contains skill then 2 * proficiency
                             elif character.SkillProficiencies.Contains skill then proficiency
                             elif Sheet.hasFeature character Features.JackOfAllTrades then proficiency / 2
                             else 0)

                      Expect.equal
                          (Sheet.total (Sheet.checkTerms character (SkillCheck skill)))
                          expected
                          $"{character.Name} {skill}"

                      Expect.equal (Sheet.skillBonus character skill) expected $"{character.Name} {skill} bonus"

                  for ability in abilities do
                      let expected =
                          Sheet.modifier character ability
                          + (if character.SaveProficiencies.Contains ability then proficiency else 0)

                      Expect.equal
                          (Sheet.total (Checks.rollTerms character (SavingThrow ability)))
                          expected
                          $"{character.Name} {ability} save"
          }

          test "every weapon's line, in hand and thrown, is the sum of its terms" {
              let hero = heroes.Head
              let weapon = hero.Equipped |> Seq.find (fun id -> world.Items[id].Kind.IsWeapon)

              for data in Srd.weapons do
                  let armed =
                      { world with
                          Items =
                              world.Items.Add(
                                  weapon,
                                  { world.Items[weapon] with
                                      Kind = Weapon data.Key }
                              ) }

                  for character in everyone |> List.filter (fun one -> one.Id = hero.Id) do
                      for blow in [ Sheet.strikeWith false; Sheet.strikeWith true ] do
                          for held in [ Some weapon; None ] do
                              let strike = blow armed character held

                              Expect.equal
                                  (Sheet.total strike.ToHit)
                                  strike.Line.ToHit
                                  $"to hit with {strike.Line.Name} as {character.Class}"

                              // A weapon's own fixed damage (a bare fist's 1) is the weapon's, and no term's.
                              Expect.contains
                                  [ 0; 1 ]
                                  (strike.Line.Damage.Bonus - Sheet.total strike.Damage)
                                  $"damage with {strike.Line.Name} as {character.Class}"
          }

          test "a rogue's shortsword and expert Stealth, by name" {
              let mira = heroes |> List.find (fun one -> one.Name = "Mira")
              let sword = mira.Equipped |> Seq.find (fun id -> world.Items[id].Kind.IsWeapon)

              let named terms = terms |> List.map (fun (term: Sheet.Term) -> term.Name, term.Value)

              Expect.equal
                  (named (Sheet.strikeWith false world mira (Some sword)).ToHit)
                  [ "Dexterity", 3; "Proficiency", 2 ]
                  "to hit"

              Expect.equal
                  (named (Sheet.checkTerms mira (SkillCheck Stealth)))
                  [ "Dexterity", 3; "Proficiency", 2; "Expertise (proficiency again)", 2 ]
                  "stealth"
          }

          test "a thing that resists, and what does it" {
              let raging =
                  Evolve.fold
                      world
                      [ FeatureStarted(
                            heroes.Head.Id,
                            { Feature = Raging
                              Ends = None
                              EndsAfterRound = None }
                        ) ]

              let sways = Harm.sways raging.Characters[heroes.Head.Id] Slashing
              Expect.equal sways.Halved [ "is raging" ] "rage halves a cut"
              Expect.isEmpty (Harm.sways heroes.Head Slashing).Halved "and nothing else does"
          } ]
