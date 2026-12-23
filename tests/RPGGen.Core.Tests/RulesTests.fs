module RPGGen.Core.Tests.RulesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

/// An attack with a weapon (None: the first line, or an Unarmed Strike) and nothing from outside both sheets.
let private attack rng world attacker target weapon =
    Checks.attackWithLine rng world attacker target (Sheet.attackWith world attacker weapon) []

[<Tests>]
let srd =
    testList
        "srd"
        [ test "ability modifiers and proficiency bonus" {
              Expect.equal
                  ([ 1; 3; 8; 9; 10; 11; 12; 15; 20 ] |> List.map Rules.modifier)
                  [ -5; -4; -1; -1; 0; 0; 1; 2; 5 ]
                  ""

              Expect.equal
                  ([ 1; 4; 5; 8; 9; 13; 17; 20 ] |> List.map Rules.proficiencyBonus)
                  [ 2; 2; 3; 3; 4; 5; 6; 6 ]
                  ""
          }

          test "character advancement" {
              Expect.equal (Srd.levelForXp 0) 1 ""
              Expect.equal (Srd.levelForXp 299) 1 ""
              Expect.equal (Srd.levelForXp 300) 2 ""
              Expect.equal (Srd.levelForXp 355000) 20 ""
              Expect.equal Srd.xpForLevel.Length 20 ""
          }

          test "XP budget per character" {
              Expect.equal (Srd.xpAward Low 1) 50 ""
              Expect.equal (Srd.xpAward High 3) 400 ""
              Expect.equal (Srd.xpAward High 17) 11700 ""
              Expect.equal (Srd.xpAward Moderate 20) 13200 ""
          }

          test "falling: 1d6 per 10 feet, at most 20d6, nothing under 10 feet" {
              Expect.equal (Srd.fallDamage 9) None "under 10 feet"
              Expect.equal (Srd.fallDamage 10) (Some(Dice.d 1 6)) "10 feet"
              Expect.equal (Srd.fallDamage 45) (Some(Dice.d 4 6)) "45 feet"
              Expect.equal (Srd.fallDamage 500) (Some(Dice.d 20 6)) "capped"
          }

          test "trap damage tiers" {
              Expect.equal (Srd.hazardDamage Nuisance 1) (Dice.d 1 10) ""
              Expect.equal (Srd.hazardDamage Deadly 4) (Dice.d 2 10) ""
              Expect.equal (Srd.hazardDamage Deadly 5) (Dice.d 4 10) ""
              Expect.equal (Srd.hazardDamage Nuisance 17) (Dice.d 10 10) ""
          }

          test "class core traits" {
              let classNamed key = Expect.wantSome (Srd.tryClass key) $"the SRD has the {key} class"
              let hitDie key = (classNamed key).HitDie
              Expect.equal ([ "barbarian"; "fighter"; "rogue"; "wizard" ] |> List.map hitDie) [ 12; 10; 8; 6 ] ""
              Expect.equal (classNamed "rogue").SkillCount 4 ""
              Expect.equal (classNamed "bard").SkillChoices.Length 18 ""
              Expect.equal Srd.classes.Length 12 ""
          }

          test "stat block numbers survive onto the sheet" {
              let animal = wolf world
              Expect.equal animal.ArmorClass 12 "AC"
              Expect.equal animal.Hp.Max 11 "HP 2d8+2 averages 11"
              Expect.equal (Sheet.skillBonus animal Perception) 5 "Perception +5 (expertise)"
              Expect.equal (Sheet.skillBonus animal Stealth) 4 "Stealth +4"
              let bite = Sheet.attackWith world animal None
              Expect.equal (bite.ToHit, bite.Damage) (4, Dice.d 1 6 |> Dice.plus 2) "Bite +4, 1d6+2"
          }

          test "dice averages and parsing" {
              Expect.equal (Srd.average (Dice.d 2 8 |> Dice.plus 2)) 11 ""
              Expect.equal (Srd.average (Dice.d 8 8 |> Dice.plus 16)) 52 "bandit captain"
              Expect.equal (Dice.tryParse "2d4+2") (Some(Dice.d 2 4 |> Dice.plus 2)) ""
              Expect.equal (Dice.tryParse "d20") (Some(Dice.d 1 20)) ""
              Expect.equal (Dice.tryParse "two") None ""
          } ]

[<Tests>]
let sheets =
    testList
        "sheets"
        [ test "level-1 PCs" {
              let rogue, fighter = mira' world, bram' world
              Expect.equal rogue.Hp.Max 9 "rogue d8 + Con 1"
              Expect.equal fighter.Hp.Max 12 "fighter d10 + Con 2"
              Expect.equal rogue.ArmorClass 14 "leather 11 + Dex 3"
              Expect.equal fighter.ArmorClass 18 "chain mail 16 + shield 2"
              Expect.equal (Sheet.skillBonus rogue Stealth) 7 "Dex 3 + expertise 4"
              Expect.equal (Sheet.checkBonus fighter (SavingThrow Constitution)) 4 "Con 2 + proficient"
              Expect.equal rogue.Gold 800 "8 gp in copper"
          }

          test "heavy armour adds no Dex; medium caps it at +2 but keeps a penalty; light is uncapped (#81)" {
              let clumsy =
                  { bram' world with
                      Abilities = { (bram' world).Abilities with Dex = 8 } }

              Expect.equal (Sheet.armorClass world clumsy) 18 "chain mail 16 + shield 2, Dex -1 ignored"

              let wearing armour dexterity =
                  let spec =
                      { bram with
                          Name = "Hilde"
                          Abilities = { bram.Abilities with Dex = dexterity }
                          Gear =
                              [ { Name = "Armour"
                                  Kind = Armor armour
                                  Count = 1
                                  Equip = true } ] }

                  let created = Expect.wantOk (Setup.newPc world spec world.PartyLocation) "a valid PC"
                  let after = Evolve.fold world created
                  Sheet.armorClass after after.Characters[CharacterId "hilde"]

              Expect.equal (wearing "hide-armor" 8) 11 "hide 12, Dex -1"
              Expect.equal (wearing "hide-armor" 18) 14 "hide 12, Dex +4 capped at +2"
              Expect.equal (wearing "leather-armor" 18) 15 "leather 11, Dex +4"
              Expect.equal (wearing "plate-armor" 8) 18 "plate 18, Dex -1 ignored"
          }

          test "a shield gives its +2 only to those trained with shields (#93)" {
              // SRD 5.2.1 Armor Training: without training a Shield gives no AC benefit.
              let shield =
                  { Name = "Shield"
                    Kind = Armor "shield"
                    Count = 1
                    Equip = true }
                  : Setup.GearSpec

              let withShield (className: string) =
                  let classData = (Srd.tryClass className).Value

                  let spec =
                      { mira with
                          Name = "Hilde"
                          Class = className
                          Skills = classData.SkillChoices |> List.truncate classData.SkillCount
                          Expertise = []
                          Abilities = { mira.Abilities with Dex = 14 }
                          Gear = [ shield ] }

                  let created = Expect.wantOk (Setup.newPc world spec world.PartyLocation) "a valid PC"
                  let after = Evolve.fold world created
                  after, after.Characters[CharacterId "hilde"]

              for className, expected in [ "fighter", 14; "cleric", 14; "rogue", 12; "wizard", 12 ] do
                  let after, character = withShield className

                  Expect.equal
                      (Sheet.armorClass after character)
                      expected
                      $"{className}: 10 + Dex 2, +2 only if trained"

                  Expect.equal character.ArmorClass expected $"{className}: stored AC agrees"
                  Expect.isEmpty (Invariants.check after after) $"{className}: the PC AC invariant still holds"

              // Equipping later goes through Decide, which re-derives AC from the same rule.
              let after, wizard = withShield "wizard"
              let shieldId = wizard.Equipped |> Seq.exactlyOne
              let unequipped, _ = apply after [ Unequip(wizard.Id, shieldId) ]
              let reequipped, _ = apply unequipped [ Equip(wizard.Id, shieldId) ]
              Expect.equal reequipped.Characters[wizard.Id].ArmorClass 12 "an untrained wizard re-equips for no AC"
              Expect.isEmpty (Invariants.check reequipped reequipped) "and the invariant holds"
          }

          test "weapon attacks: finesse uses the better ability; class training gives proficiency" {
              let rogue = mira' world
              let shortsword = rogue.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Weapon "shortsword")
              let stab = Sheet.attackWith world rogue (Some shortsword)
              Expect.equal (stab.ToHit, stab.Damage) (5, Dice.d 1 6 |> Dice.plus 3) "Dex 3 + PB 2; 1d6+3"
              let fighter = bram' world
              let longsword = fighter.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Weapon "longsword")
              let swing = Sheet.attackWith world fighter (Some longsword)
              Expect.equal (swing.ToHit, swing.Damage) (5, Dice.d 1 8 |> Dice.plus 3) "Str 3 + PB 2; 1d8+3"
          } ]

[<Tests>]
let checks =
    testList
        "checks"
        [ test "a check meets the DC" {
              match Checks.check (Rng.fixedRolls [ 8 ]) world (mira' world) (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, 15, roll, true) -> Expect.equal roll.Total 15 "8 + 7"
              | other -> failtestf "%A" other
          }

          test "advantage keeps the higher die, disadvantage the lower" {
              let advantaged = Checks.rollD20 (Rng.fixedRolls [ 3; 17 ]) Advantage 0
              Expect.equal advantaged.Kept 17 ""
              let disadvantaged = Checks.rollD20 (Rng.fixedRolls [ 3; 17 ]) Disadvantage 0
              Expect.equal disadvantaged.Kept 3 ""
              Expect.equal (Rules.combine [ Advantage; Disadvantage; Advantage ]) Normal "they cancel"
          }

          test "poisoned gives disadvantage on ability checks" {
              let poisoned =
                  { mira' world with
                      Conditions = Map [ Poisoned, None ] }

              match Checks.check (Rng.fixedRolls [ 17; 3 ]) world poisoned (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, false) -> Expect.equal roll.Kept 3 ""
              | other -> failtestf "%A" other
          }

          test "exhaustion subtracts 2 per level from d20 tests" {
              let exhausted = { mira' world with Exhaustion = 2 }

              match Checks.check (Rng.fixedRolls [ 10 ]) world exhausted (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, _) -> Expect.equal roll.Total 13 "10 + 7 - 4"
              | other -> failtestf "%A" other
          }

          test "a paralyzed creature fails Strength and Dexterity saves" {
              let paralyzed =
                  { mira' world with
                      Conditions = Map [ Paralyzed, None ] }

              match Checks.check (Rng.fixedRolls [ 20 ]) world paralyzed (SavingThrow Dexterity) VeryEasy Normal with
              | Checked(_, _, _, _, success) -> Expect.isFalse success ""
              | other -> failtestf "%A" other
          }

          test "a natural 20 hits and doubles the damage dice" {
              let fighter = bram' world
              let longsword = fighter.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Weapon "longsword")

              match attack (Rng.fixedRolls [ 20; 4; 5 ]) world fighter (wolf world) (Some longsword) with
              | Attacked(_, _, _, _, _, true, true, damage), Slashing -> Expect.equal damage 12 "4 + 5 + 3"
              | other -> failtestf "%A" other
          }

          test "a natural 1 misses whatever the bonus" {
              let veteran = { bram' world with Level = 20 }

              match attack (Rng.fixedRolls [ 1 ]) world veteran (wolf world) None with
              | Attacked(_, _, _, _, _, hit, _, _), _ -> Expect.isFalse hit ""
              | other -> failtestf "%A" other
          }

          test "armour with Stealth disadvantage gives disadvantage on Stealth checks only (#85)" {
              let fighter = bram' world // chain mail: Stealth "Disadvantage" in the SRD Armor table

              match Checks.check (Rng.fixedRolls [ 17; 3 ]) world fighter (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, _) ->
                  Expect.equal roll.Advantage Disadvantage "chain mail"
                  Expect.equal roll.Kept 3 "the lower die"
              | other -> failtestf "%A" other

              match Checks.check (Rng.fixedRolls [ 17 ]) world fighter (SkillCheck Athletics) Medium Normal with
              | Checked(_, _, _, roll, _) -> Expect.equal roll.Advantage Normal "trained, and not Stealth"
              | other -> failtestf "%A" other

              match Checks.check (Rng.fixedRolls [ 17 ]) world (mira' world) (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, _) -> Expect.equal roll.Advantage Normal "leather armour has no Stealth penalty"
              | other -> failtestf "%A" other
          }

          test "armour without training gives disadvantage on Strength and Dexterity d20 tests (#85)" {
              let wizard =
                  { bram' world with
                      Class = Some "wizard" } // chain mail and no armour training

              let advantageOn kind =
                  match Checks.check (Rng.fixedRolls [ 17; 3 ]) world wizard kind Medium Normal with
                  | Checked(_, _, _, roll, _) -> roll.Advantage
                  | other -> failtestf "%A" other

              Expect.equal (advantageOn (SkillCheck Athletics)) Disadvantage "Strength skill"
              Expect.equal (advantageOn (SkillCheck Acrobatics)) Disadvantage "Dexterity skill"
              Expect.equal (advantageOn (AbilityCheck Strength)) Disadvantage "Strength check"
              Expect.equal (advantageOn (SavingThrow Dexterity)) Disadvantage "Dexterity save"
              Expect.equal (advantageOn (SavingThrow Wisdom)) Normal "Wisdom save"
              Expect.equal (advantageOn (SkillCheck Perception)) Normal "Wisdom skill"

              let longsword = wizard.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Weapon "longsword")

              match attack (Rng.fixedRolls [ 17; 3; 4 ]) world wizard (wolf world) (Some longsword) with
              | Attacked(_, _, _, roll, _, _, _, _), _ -> Expect.equal roll.Advantage Disadvantage "attack roll"
              | other -> failtestf "%A" other

              match attack (Rng.fixedRolls [ 17; 4 ]) world (bram' world) (wolf world) (Some longsword) with
              | Attacked(_, _, _, roll, _, _, _, _), _ -> Expect.equal roll.Advantage Normal "a trained fighter"
              | other -> failtestf "%A" other

              // SRD: a monster has training with any armour in its stat block (no class: trained).
              let guard =
                  { bram' world with
                      Class = None
                      Kind = NonPlayer }

              let guardRoll =
                  match Checks.check (Rng.fixedRolls [ 17 ]) world guard (SkillCheck Athletics) Medium Normal with
                  | Checked(_, _, _, roll, _) -> roll.Advantage
                  | other -> failtestf "%A" other

              Expect.equal guardRoll Normal "stat-block armour"
          }

          test "a hit with a damage penalty can deal 0, not less (#88)" {
              // SRD 5.2.1 Damage Rolls: "If there's a penalty to the damage, it's possible to deal 0 damage but not
              // negative damage."
              let weakling =
                  { bram' world with
                      Abilities = { (bram' world).Abilities with Str = 6 } } // Str -2

              let longsword = weakling.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Weapon "longsword")

              match attack (Rng.fixedRolls [ 15; 1 ]) world weakling (wolf world) (Some longsword) with
              | Attacked(_, _, _, _, _, true, false, damage), _ -> Expect.equal damage 0 "1 - 2, floored at 0"
              | other -> failtestf "%A" other
          }

          test "a paralyzed or unconscious creature fails a Strength or Dexterity save in a contest (#88)" {
              // SRD 5.2.1 Paralyzed / Unconscious: "You automatically fail Strength and Dexterity saving throws."
              let paralyzed =
                  { wolf world with
                      Conditions = Map [ Paralyzed, None ] }

              match
                  Checks.contest
                      (Rng.fixedRolls [ 2; 20 ])
                      world
                      (bram' world)
                      (SkillCheck Athletics)
                      paralyzed
                      (SavingThrow Strength)
              with
              | Contested(_, _, _, _, wins) -> Expect.isTrue wins "the save fails whatever the roll"
              | other -> failtestf "%A" other

              let sleeping =
                  { mira' world with
                      Conditions = Map [ Unconscious, None ] }

              match
                  Checks.contest
                      (Rng.fixedRolls [ 20; 2 ])
                      world
                      sleeping
                      (SavingThrow Dexterity)
                      (wolf world)
                      (SkillCheck Athletics)
              with
              | Contested(_, _, _, _, wins) -> Expect.isFalse wins "the actor's own save fails too"
              | other -> failtestf "%A" other

              // Ability checks have no automatic failure in the SRD: the roll stands.
              match
                  Checks.contest
                      (Rng.fixedRolls [ 2; 20 ])
                      world
                      (bram' world)
                      (SkillCheck Athletics)
                      paralyzed
                      (SkillCheck Athletics)
              with
              | Contested(_, _, _, _, wins) -> Expect.isFalse wins "a check, not a save"
              | other -> failtestf "%A" other
          }

          test "a downed PC is Prone: a ranged attack on them is a straight roll, a melee one has advantage (#88)" {
              let armed, _ =
                  apply
                      world
                      [ CreateItem
                            { Name = "Shortbow"
                              Description = ""
                              Category = ItemCategory.Weapon
                              SrdKey = Some "shortbow"
                              ValueCp = None
                              Destination = Destination "wolf"
                              Quantity = 1 } ]

              let down = Evolve.fold armed (Harm.damage (mira' armed) 9 Bludgeoning "fall")
              let archer = wolf down

              match attack (Rng.fixedRolls [ 15; 3 ]) down archer (mira' down) (Some(ItemId "shortbow")) with
              | Attacked(_, _, _, roll, _, _, _, _), _ ->
                  Expect.equal roll.Advantage Normal "Unconscious advantage cancels Prone"
              | other -> failtestf "%A" other

              match attack (Rng.fixedRolls [ 15; 3 ]) down archer (mira' down) None with
              | Attacked(_, _, _, roll, _, _, _, _), _ -> Expect.equal roll.Advantage Advantage "melee"
              | other -> failtestf "%A" other
          }

          test "a contest tie goes against the actor" {
              match
                  Checks.contest
                      (Rng.fixedRolls [ 10; 12 ])
                      world
                      (mira' world)
                      (SkillCheck Stealth)
                      (wolf world)
                      (SkillCheck Perception)
              with
              | Contested(_, stealth, _, perception, wins) ->
                  Expect.equal stealth.Total perception.Total "17 vs 17"
                  Expect.isFalse wins ""
              | other -> failtestf "%A" other
          } ]
