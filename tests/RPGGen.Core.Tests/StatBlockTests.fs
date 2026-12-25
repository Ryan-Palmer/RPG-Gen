/// Stat-block strikes and fight XP (#97, docs/combat-rounds.md §6 and §7), pinned to the SRD 5.2.1 text.
module RPGGen.Core.Tests.StatBlockTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

/// The fixture world plus one NPC of each given stat block (ids: the block key).
let private withFoes keys =
    let foes = keys |> List.map (fun (key: string) -> npc key (Some key))
    fst (apply world foes)

let private foe (built: World) key = built.Characters[CharacterId key]


[<Tests>]
let multiattackData =
    testList
        "multiattack data"
        [ test
              "of the blocks on offer, only the bandit captain, the scout and the brown bear have a Multiattack (SRD 5.2.1)" {
              let found =
                  Srd.offeredBlocks
                  |> List.choose (fun block -> block.Multiattack |> Option.map (fun rule -> block.Key, rule))

              Expect.equal
                  found
                  [ "bandit-captain", Srd.AnyOf(2, [ "Scimitar"; "Pistol" ])
                    "scout", Srd.AnyOf(2, [ "Shortsword"; "Longbow" ])
                    "brown-bear", Srd.Sequence [ "Bite"; "Claw" ] ]
                  "two attacks in any combination; one Bite and one Claw"
          }

          test "every Multiattack names lines the stat block has" {
              for block in Srd.statBlocks do
                  match block.Multiattack with
                  | None -> ()
                  | Some(Srd.Sequence lines)
                  | Some(Srd.AnyOf(_, lines)) ->
                      for line in lines do
                          Expect.isTrue
                              (block.Attacks |> List.exists (fun attack -> attack.Name = line))
                              $"{block.Key} has a {line} line"
          }

          test "XP values match the SRD" {
              let xp = Srd.statBlocks |> List.map (fun block -> block.Key, block.Xp) |> Map.ofList

              Expect.equal xp["commoner"] 10 ""
              Expect.equal xp["wolf"] 50 ""
              Expect.equal xp["brown-bear"] 200 ""
              Expect.equal xp["ogre"] 450 ""
              Expect.equal xp["bandit-captain"] 450 ""
              Expect.equal xp["scout"] 100 ""
          } ]

[<Tests>]
let strikes =
    let built = withFoes [ "wolf"; "brown-bear"; "bandit-captain"; "scout"; "ogre"; "commoner" ]

    testList
        "strike by attack-line name"
        [ test "attackLine finds a line by name, ignoring case" {
              let bear = foe built "brown-bear"
              Expect.equal (Sheet.attackLine bear "claw" |> Option.map _.Name) (Some "Claw") ""
              Expect.isNone (Sheet.attackLine bear "Tail") "no such line"
              Expect.isNone (Sheet.attackLine (mira' built) "Bite") "a PC has no stat-block lines"
          }

          test "a turn's attacks: one line, or the whole Multiattack (#346)" {
              let attacks key = Sheet.turnAttacks built (foe built key) |> List.map _.Name

              Expect.equal (attacks "wolf") [ "Bite" ] "one attack"
              Expect.equal (attacks "brown-bear") [ "Bite"; "Claw" ] "one Bite and one Claw"
              Expect.equal (attacks "bandit-captain") [ "Scimitar"; "Scimitar" ] "two, of any line: the first"
              Expect.equal (attacks "scout") [ "Shortsword"; "Shortsword" ] ""
          } ]

/// The state once this foe has no weapon of these names any more: Bram has them.
let private disarmed names key (built: World) =
    World.itemsHeldBy (CharacterId key) built
    |> List.filter (fun item -> names |> List.contains item.Name)
    |> List.map (fun item -> TransferItem(item.Id, Destination "bram"))
    |> apply built
    |> fst

[<Tests>]
let lostWeapons =
    let built = withFoes [ "bandit-captain"; "guard"; "cultist"; "wolf"; "berserker" ]

    let turn (world: World) key = Sheet.turnAttacks world (foe world key) |> List.map _.Name

    testList
        "a foe who lost a weapon does not strike with it (#534)"
        [ test "every weapon in a stat block's gear is the weapon of one of its lines, and of only one" {
              for block in Srd.statBlocks do
                  let weapons = block.Gear |> List.filter (fun key -> (Srd.tryWeapon key).IsSome)

                  Expect.equal
                      (block.Attacks |> List.choose (Sheet.gearOf block) |> List.sort)
                      (List.sort weapons)
                      block.Key
          }

          test "with its weapons a foe strikes as its stat block says; nobody takes a bite away" {
              Expect.equal (turn built "guard") [ "Spear" ] ""
              Expect.equal (turn built "cultist") [ "Ritual Sickle" ] "its gear is a sickle"
              Expect.equal (turn built "wolf") [ "Bite" ] ""
          }

          test "it strikes with its next line, at Hard with the whole Multiattack" {
              let without = built |> disarmed [ "Scimitar" ] "bandit-captain"
              Expect.equal (turn without "bandit-captain") [ "Pistol"; "Pistol" ] ""
              Expect.equal (Sheet.attackWith without (foe without "bandit-captain") None).Name "Pistol" ""
          }

          test "with none of its weapons it strikes unarmed: its Strength and proficiency, 1 + Strength damage" {
              let without = built |> disarmed [ "Greataxe" ] "berserker"
              let line = Sheet.attackWith without (foe without "berserker") None
              Expect.equal (line.Name, line.ToHit, line.Ranged) ("Unarmed Strike", 5, false) ""
              Expect.equal line.Damage (Srd.unarmedDamage |> Dice.plus 3) ""

              let without = built |> disarmed [ "Sickle" ] "cultist"
              Expect.equal (turn without "cultist") [ "Unarmed Strike" ] ""
          }

          test "a broken weapon is a lost one, and one that comes back is used again" {
              let spear = World.itemsHeldBy (CharacterId "guard") built |> List.find _.Kind.IsWeapon

              let broken = Evolve.fold built [ ItemDestroyed(spear.Id, "snapped") ]
              Expect.equal (turn broken "guard") [ "Unarmed Strike" ] ""

              let without = built |> disarmed [ "Spear" ] "guard"
              Expect.equal (turn without "guard") [ "Unarmed Strike" ] ""

              let back = Evolve.fold without [ ItemTransferred(spear.Id, HeldBy(CharacterId "guard")) ]
              Expect.equal (turn back "guard") [ "Spear" ] ""
          }

          test "it strikes with a weapon it came by before it strikes with its fists" {
              let axe = World.itemsHeldBy (CharacterId "berserker") built |> List.find _.Kind.IsWeapon

              let world =
                  Evolve.fold
                      (built |> disarmed [ "Spear" ] "guard")
                      [ ItemTransferred(axe.Id, HeldBy(CharacterId "guard")) ]

              Expect.equal (turn world "guard") [ "Greataxe" ] ""
              Expect.equal (turn world "berserker") [ "Unarmed Strike" ] ""
          } ]

[<Tests>]
let fightXp =
    testList
        "fight XP"
        [ test "a foe is worth its stat block's XP; a missing stat block is a commoner; a PC nothing" {
              let built = withFoes [ "ogre"; "wolf" ]
              Expect.equal (Xp.foeXp built (CharacterId "ogre")) 450 ""
              Expect.equal (Xp.foeXp built (CharacterId "old-tam")) 10 "Tam is a commoner"
              Expect.equal (Xp.foeXp built (CharacterId "mira")) 0 "a PC"
              Expect.equal (Xp.foeXp built (CharacterId "nobody")) 0 "unknown"
          }

          test "the XP of the defeated is shared among the living party, rounded down" {
              let built = withFoes [ "wolf"; "goblin-warrior" ]
              let defeated = [ CharacterId "wolf"; CharacterId "goblin-warrior" ]
              Expect.equal (Xp.fightXpEach built defeated) 50 "(50 + 50) / 2"
              Expect.equal (Xp.fightXpEach built [ CharacterId "wolf"; CharacterId "old-tam" ]) 30 "(50 + 10) / 2"
              Expect.equal (Xp.fightXpEach built [ CharacterId "old-tam" ]) 5 "10 / 2"
              Expect.equal (Xp.fightXpEach built [ CharacterId "wolf"; CharacterId "wolf" ]) 25 "counted once"
          }

          test "a dead party member takes no share" {
              let built = withFoes [ "wolf" ]

              let dead =
                  { built with
                      Characters = built.Characters.Add(CharacterId "bram", { bram' built with Life = Dead }) }

              Expect.equal (Xp.fightXpEach dead [ CharacterId "wolf" ]) 50 "Mira alone"
          }

          test "awardFightXp emits XpGained for each living member, and level-ups" {
              let built = withFoes [ "ogre"; "brown-bear" ]
              let events = Xp.awardFightXp built [ CharacterId "ogre"; CharacterId "brown-bear" ]

              Expect.equal
                  (events
                   |> List.choose (function
                       | XpGained(who, amount) -> Some(who, amount)
                       | _ -> None))
                  [ CharacterId "mira", 325; CharacterId "bram", 325 ]
                  "650 shared by two"

              Expect.equal (events |> List.filter _.IsLevelGained |> List.length) 2 "325 passes level 2 at 300"
          }

          test "nothing defeated, or less than one XP each, awards nothing" {
              let built = withFoes [ "wolf" ]
              Expect.isEmpty (Xp.awardFightXp built []) ""
              Expect.isEmpty (Xp.awardFightXp built [ CharacterId "mira" ]) "a PC is not a foe"
          } ]
