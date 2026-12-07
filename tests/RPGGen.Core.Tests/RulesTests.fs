module RPGGen.Core.Tests.RulesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

[<Tests>]
let srd =
    testList
        "srd"
        [ test "ability modifiers and proficiency bonus" {
              Expect.equal ([ 1; 3; 8; 9; 10; 11; 12; 15; 20 ] |> List.map Rules.modifier) [ -5; -4; -1; -1; 0; 0; 1; 2; 5 ] ""
              Expect.equal ([ 1; 4; 5; 8; 9; 13; 17; 20 ] |> List.map Rules.proficiencyBonus) [ 2; 2; 3; 3; 4; 5; 6; 6 ] ""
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

          test "trap damage tiers" {
              Expect.equal (Srd.hazardDamage Nuisance 1) (Dice.d 1 10) ""
              Expect.equal (Srd.hazardDamage Deadly 4) (Dice.d 2 10) ""
              Expect.equal (Srd.hazardDamage Deadly 5) (Dice.d 4 10) ""
              Expect.equal (Srd.hazardDamage Nuisance 17) (Dice.d 10 10) ""
          }

          test "class core traits" {
              let hd k = (Srd.tryClass k).Value.HitDie
              Expect.equal ([ "barbarian"; "fighter"; "rogue"; "wizard" ] |> List.map hd) [ 12; 10; 8; 6 ] ""
              Expect.equal (Srd.tryClass "rogue").Value.SkillCount 4 ""
              Expect.equal (Srd.tryClass "bard").Value.SkillChoices.Length 18 ""
              Expect.equal Srd.classes.Length 12 ""
          }

          test "stat block numbers survive onto the sheet" {
              let w = wolf world
              Expect.equal w.ArmorClass 12 "AC"
              Expect.equal w.Hp.Max 11 "HP 2d8+2 averages 11"
              Expect.equal (Sheet.skillBonus w Perception) 5 "Perception +5 (expertise)"
              Expect.equal (Sheet.skillBonus w Stealth) 4 "Stealth +4"
              let bite = Sheet.attackWith world w None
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
              let m, b = mira' world, bram' world
              Expect.equal m.Hp.Max 9 "rogue d8 + Con 1"
              Expect.equal b.Hp.Max 12 "fighter d10 + Con 2"
              Expect.equal m.ArmorClass 14 "leather 11 + Dex 3"
              Expect.equal b.ArmorClass 18 "chain mail 16 + shield 2"
              Expect.equal (Sheet.skillBonus m Stealth) 7 "Dex 3 + expertise 4"
              Expect.equal (Sheet.checkBonus b (SavingThrow Constitution)) 4 "Con 2 + proficient"
              Expect.equal m.Gold 800 "8 gp in copper"
          }

          test "weapon attacks: finesse uses the better ability; class training gives proficiency" {
              let m = mira' world
              let sword = m.Equipped |> Seq.find (fun i -> world.Items[i].Kind = Weapon "shortsword")
              let a = Sheet.attackWith world m (Some sword)
              Expect.equal (a.ToHit, a.Damage) (5, Dice.d 1 6 |> Dice.plus 3) "Dex 3 + PB 2; 1d6+3"
              let b = bram' world
              let ls = b.Equipped |> Seq.find (fun i -> world.Items[i].Kind = Weapon "longsword")
              let a = Sheet.attackWith world b (Some ls)
              Expect.equal (a.ToHit, a.Damage) (5, Dice.d 1 8 |> Dice.plus 3) "Str 3 + PB 2; 1d8+3"
          } ]

[<Tests>]
let checks =
    testList
        "checks"
        [ test "a check meets the DC" {
              match Checks.check (Rng.fixedRolls [ 8 ]) (mira' world) (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, 15, roll, true) -> Expect.equal roll.Total 15 "8 + 7"
              | other -> failtestf "%A" other
          }

          test "advantage keeps the higher die, disadvantage the lower" {
              let r = Checks.rollD20 (Rng.fixedRolls [ 3; 17 ]) Advantage 0
              Expect.equal r.Kept 17 ""
              let r = Checks.rollD20 (Rng.fixedRolls [ 3; 17 ]) Disadvantage 0
              Expect.equal r.Kept 3 ""
              Expect.equal (Rules.combine [ Advantage; Disadvantage; Advantage ]) Normal "they cancel"
          }

          test "poisoned gives disadvantage on ability checks" {
              let m = { mira' world with Conditions = Map [ Poisoned, None ] }

              match Checks.check (Rng.fixedRolls [ 17; 3 ]) m (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, false) -> Expect.equal roll.Kept 3 ""
              | other -> failtestf "%A" other
          }

          test "exhaustion subtracts 2 per level from d20 tests" {
              let m = { mira' world with Exhaustion = 2 }

              match Checks.check (Rng.fixedRolls [ 10 ]) m (SkillCheck Stealth) Medium Normal with
              | Checked(_, _, _, roll, _) -> Expect.equal roll.Total 13 "10 + 7 - 4"
              | other -> failtestf "%A" other
          }

          test "a paralyzed creature fails Strength and Dexterity saves" {
              let m = { mira' world with Conditions = Map [ Paralyzed, None ] }

              match Checks.check (Rng.fixedRolls [ 20 ]) m (SavingThrow Dexterity) VeryEasy Normal with
              | Checked(_, _, _, _, success) -> Expect.isFalse success ""
              | other -> failtestf "%A" other
          }

          test "a natural 20 hits and doubles the damage dice" {
              let b = bram' world
              let ls = b.Equipped |> Seq.find (fun i -> world.Items[i].Kind = Weapon "longsword")

              match Checks.attack (Rng.fixedRolls [ 20; 4; 5 ]) world b (wolf world) (Some ls) with
              | Attacked(_, _, _, _, _, true, true, dmg), Slashing -> Expect.equal dmg 12 "4 + 5 + 3"
              | other -> failtestf "%A" other
          }

          test "a natural 1 misses whatever the bonus" {
              let b = { bram' world with Level = 20 }

              match Checks.attack (Rng.fixedRolls [ 1 ]) world b (wolf world) None with
              | Attacked(_, _, _, _, _, hit, _, _), _ -> Expect.isFalse hit ""
              | other -> failtestf "%A" other
          }

          test "a contest tie goes against the actor" {
              match Checks.contest (Rng.fixedRolls [ 10; 12 ]) (mira' world) (SkillCheck Stealth) (wolf world) (SkillCheck Perception) with
              | Contested(_, a, _, b, wins) ->
                  Expect.equal a.Total b.Total "17 vs 17"
                  Expect.isFalse wins ""
              | other -> failtestf "%A" other
          } ]
