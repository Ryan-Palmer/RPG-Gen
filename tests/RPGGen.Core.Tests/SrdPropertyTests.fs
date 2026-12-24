/// The arithmetic of the SRD 5.2.1 as properties: what must hold for any dice, scores, levels and wounds (#360).
module RPGGen.Core.Tests.SrdPropertyTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private allConditions =
    [ Blinded
      Charmed
      Frightened
      Grappled
      Incapacitated
      Invisible
      Paralyzed
      Petrified
      Poisoned
      Prone
      Restrained
      Stunned
      Unconscious ]

let private genDice =
    gen {
        let! count = Gen.choose (1, 12)
        let! sides = Gen.elements [ 4; 6; 8; 10; 12 ]
        let! bonus = Gen.choose (-5, 10)
        return Dice.d count sides |> Dice.plus bonus
    }

/// Mira or the wolf at any level, wounded any way short of falling, under any conditions.
let private genBody =
    gen {
        let! character = Gen.elements [ mira' world; bram' world; wolf world ]
        let! highest = Gen.choose (1, 120)
        let! current = Gen.choose (1, highest)
        let! temporary = Gen.choose (0, 15)
        let! level = Gen.choose (1, 20)
        let! exhaustion = Gen.choose (0, 5)
        let! conditions = Gen.subListOf allConditions

        return
            { character with
                Level = level
                Exhaustion = exhaustion
                Hp =
                    { Current = current
                      Max = highest
                      Temp = temporary }
                Conditions = conditions |> List.map (fun condition -> condition, None) |> Map.ofList }
    }

type private Arbs =
    static member Dice() = Arb.fromGen genDice
    static member Body() = Arb.fromGen genBody

let private property name check =
    testPropertyWithConfig
        { FsCheckConfig.defaultConfig with
            arbitrary = [ typeof<Arbs> ]
            maxTest = 500 }
        name
        check

let private with' (character: Character) =
    { world with
        Characters = world.Characters.Add(character.Id, character) }

[<Tests>]
let tests =
    testList
        "SRD arithmetic"
        [ property "a roll lies between its lowest and its highest, with every die on its own faces"
          <| fun (dice: Dice, seed: uint64) ->
              let faces, total = Rng.roll (Rng.seeded seed) dice
              Expect.hasLength faces dice.Count "one face for each die"
              Expect.all faces (fun face -> face >= 1 && face <= dice.Sides) "each on the die"
              Expect.equal total (List.sum faces + dice.Bonus) "the bonus once"

          property "Advantage keeps the higher die, Disadvantage the lower, and never more than two are rolled"
          <| fun (seed: uint64, advantage: Advantage, modifier: int) ->
              let roll = Checks.rollD20 (Rng.seeded seed) advantage modifier

              let kept, dice =
                  match advantage with
                  | Normal -> List.head roll.Faces, 1
                  | Advantage -> List.max roll.Faces, 2
                  | Disadvantage -> List.min roll.Faces, 2

              Expect.hasLength roll.Faces dice "dice"
              Expect.equal roll.Kept kept "the die kept"
              Expect.equal roll.Total (kept + modifier) "the total"

          property "any number of sources on both sides cancel to a straight roll"
          <| fun (sources: Advantage list) ->
              let expected =
                  match List.contains Advantage sources, List.contains Disadvantage sources with
                  | true, false -> Advantage
                  | false, true -> Disadvantage
                  | _ -> Normal

              Expect.equal (Rules.combine sources) expected "the SRD's rule"
              Expect.equal (Rules.combine (sources @ sources)) expected "the count does not matter"

          property "a 1 misses, a 20 is a critical hit, and otherwise the total meets the Armor Class or not"
          <| fun (attacker: Character, target: Character, dice: Dice, ranged: bool, seed: uint64) ->
              let line =
                  { Name = "Blow"
                    ToHit = dice.Bonus
                    Damage = dice
                    DamageType = Slashing
                    Ranged = ranged }

              match Checks.attackWithLine (Rng.seeded seed) world attacker target line [] with
              | Attacked(_, _, _, roll, ac, hit, critical, damage), _ ->
                  let lands = roll.Kept = 20 || (roll.Kept <> 1 && roll.Total >= ac)
                  Expect.equal hit lands "hit"
                  Expect.isTrue (roll.Kept <> 20 || critical) "a 20 is critical"
                  Expect.isTrue (hit || (not critical && damage = 0)) "a miss does nothing"

                  if hit then
                      // A Critical Hit rolls the dice twice and adds the bonus once.
                      let count = if critical then dice.Count * 2 else dice.Count
                      Expect.isGreaterThanOrEqual damage (max 0 (count + dice.Bonus)) "the least"
                      Expect.isLessThanOrEqual damage (max 0 (count * dice.Sides + dice.Bonus)) "the most"
              | other -> failtestf "%A" other

          property "damage takes Temporary Hit Points first, then Hit Points down to 0, and loses none on the way"
          <| fun (body: Character, critical: bool, NonNegativeInt amount) ->
              match Harm.hurt critical body amount Fire "a test" with
              | Damaged(_, taken, _, _, hp) :: _ ->
                  Expect.isTrue (hp.Current >= 0 && hp.Current <= hp.Max && hp.Temp >= 0) $"{hp}"
                  Expect.isTrue (hp.Temp = 0 || hp.Current = body.Hp.Current) "Temporary Hit Points first"
                  let lost = body.Hp.Current + body.Hp.Temp - hp.Current - hp.Temp
                  Expect.equal lost (min taken (body.Hp.Current + body.Hp.Temp)) "all of it lands"
              | other -> failtestf "%A" other

          property "healing never passes the maximum and leaves Temporary Hit Points alone"
          <| fun (body: Character, NonNegativeInt amount) ->
              match Harm.heal body amount with
              | Healed(_, restored, hp) :: _ ->
                  Expect.equal hp.Current (min body.Hp.Max (body.Hp.Current + amount)) "up to the maximum"
                  Expect.equal restored (hp.Current - body.Hp.Current) "what was restored"
                  Expect.equal (hp.Temp, hp.Max) (body.Hp.Temp, body.Hp.Max) "the rest"
              | other -> failtestf "%A" other

          property "experience only adds: each level gained adds Hit Points and at most one step of proficiency"
          <| fun (NonNegativeInt first, NonNegativeInt more) ->
              let before =
                  { mira' world with
                      Xp = first
                      Level = Srd.levelForXp first }

              let after = (Evolve.fold (with' before) (Xp.gain before more)).Characters[before.Id]

              let levels = after.Level - before.Level
              Expect.equal after.Xp (first + more) "experience"
              Expect.equal after.Level (Srd.levelForXp after.Xp) "the level its experience gives"
              Expect.equal after.Hp.Max (before.Hp.Max + levels * Sheet.hpPerLevel before) "Hit Points"
              Expect.isLessThanOrEqual (Sheet.proficiency after - Sheet.proficiency before) levels "proficiency"

          test "modifiers, proficiency and spell slots over their whole range" {
              Expect.equal
                  [ for score in 1..30 -> Rules.modifier score ]
                  [ for score in 1..30 -> score / 2 - 5 ]
                  "the modifiers of 1 to 30"

              Expect.equal
                  ([ 1..20 ] |> List.map Rules.proficiencyBonus |> List.countBy id)
                  [ for bonus in 2..6 -> bonus, 4 ]
                  "2 to 6, four levels each"

              // No level takes a slot away (Pact Magic trades its slots for higher ones, so it is not here).
              for table in [ Spells.fullSlots; Spells.halfSlots ] do
                  for fewer, more in List.pairwise table do
                      Expect.isGreaterThanOrEqual more.Length fewer.Length "slot levels"

                      Expect.all
                          (List.zip fewer (List.take fewer.Length more))
                          (fun (before, after) -> after >= before)
                          "slots of each level"
          } ]
