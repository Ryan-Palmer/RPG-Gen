/// Class features (#27): the SRD 5.2.1 table columns pinned against the text, feature pools at creation, level-up and
/// rests, each use (refusals included), the passive effects on the sheet, the strike and round hooks, and properties.
module RPGGen.Core.Tests.FeatureTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

// ---------- a party of every class ----------

let private pc name classKey abilities skills gear : Setup.PcSpec =
    { Name = name
      Pronouns = None
      Concept = classKey
      Visual = classKey
      Description = classKey
      Class = classKey
      Abilities = abilities
      Skills = skills
      Expertise = []
      Gear = gear
      GoldGp = 5 }

let private scores str dex con int wis cha =
    { Str = str
      Dex = dex
      Con = con
      Int = int
      Wis = wis
      Cha = cha }

let private dagger: Setup.GearSpec =
    { Name = "Dagger"
      Kind = Weapon "dagger"
      Count = 1
      Equip = true }

let private greataxe: Setup.GearSpec =
    { Name = "Greataxe"
      Kind = Weapon "greataxe"
      Count = 1
      Equip = true }

let private staff: Setup.GearSpec =
    { Name = "Quarterstaff"
      Kind = Weapon "quarterstaff"
      Count = 1
      Equip = true }

let private plate: Setup.GearSpec =
    { Name = "Plate"
      Kind = Armor "plate-armor"
      Count = 1
      Equip = false }

let private shield: Setup.GearSpec =
    { Name = "Buckler"
      Kind = Armor "shield"
      Count = 1
      Equip = false }

/// Una the barbarian, Lyra the bard, Cora the cleric, Dorn the druid, Bram the fighter, Kai the monk, Pell the paladin,
/// Rhea the ranger, Mira the rogue, Sora the sorcerer, Vale the warlock, Wren the wizard; a wolf and a bandit.
let private party, private partyEvents =
    let members =
        [ pc "Una" "barbarian" (scores 16 14 14 8 12 10) [ Athletics; Survival ] [ greataxe; plate; shield ]
          pc "Lyra" "bard" (scores 8 14 12 10 12 16) [ Performance; Persuasion; Insight ] [ dagger ]
          pc "Cora" "cleric" (scores 13 10 14 8 16 12) [ Insight; Medicine ] []
          pc "Dorn" "druid" (scores 10 12 14 10 15 8) [ Nature; Survival ] []
          bram
          pc "Kai" "monk" (scores 10 16 12 10 14 8) [ Acrobatics; Stealth ] [ staff; shield ]
          pc "Pell" "paladin" (scores 16 10 14 8 12 14) [ Athletics; Insight ] []
          pc "Rhea" "ranger" (scores 12 16 12 10 14 8) [ Nature; Stealth; Survival ] []
          mira
          pc "Sora" "sorcerer" (scores 8 14 14 10 12 16) [ Arcana; Insight ] []
          pc "Vale" "warlock" (scores 8 14 13 10 12 15) [ Arcana; Deception ] []
          pc "Wren" "wizard" (scores 8 14 13 15 12 10) [ Arcana; History ] [] ]

    let events =
        Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party of every class"

    let opened = Evolve.fold Evolve.empty events
    let built, more = apply opened [ npc "Wolf" (Some "wolf"); npc "Bandit" (Some "bandit") ]
    built, events @ more

let private who name (current: World) = current.Characters[CharacterId name]
let private uses name pool (current: World) = (who name current).Resources[pool].Current

/// Everyone in the party at `level`: the level, then the pools and slots it brings.
let private atLevel level (current: World) =
    current.Party
    |> List.fold
        (fun (soFar: World) id ->
            let character = soFar.Characters[id]

            let events =
                LevelGained(id, level, character.Hp) :: ClassFeatures.levelUp character level
                @ Spellcasting.levelUp character level

            Evolve.fold soFar events)
        current

let private level2 = atLevel 2 party
let private level3 = atLevel 3 party

let private useWith rolls (current: World) name feature =
    UseFeature.useFeature
        (Rng.fixedRolls rolls)
        current
        { User = CharacterId name
          Use = feature }

let private useOk rolls current name feature =
    let outcome = Expect.wantOk (useWith rolls current name feature) $"{name} uses {feature}"
    outcome, Evolve.fold current outcome.Events

/// A refusal draws no dice: `fixedRolls []` throws on any roll.
let private refused current name feature (fragment: string) =
    match useWith [] current name feature with
    | Ok outcome -> failtestf "expected a refusal, got %A" outcome.Events
    | Error errors -> Expect.isTrue (errors |> List.exists _.Contains(fragment)) $"%A{errors} mentions '{fragment}'"

let private set events (current: World) = Evolve.fold current events
let private id = CharacterId

let private hurt amount name (current: World) =
    Evolve.fold current (Harm.damage (who name current) amount Piercing "a test")

// ---------- the data, against the SRD text ----------

[<Tests>]
let data =
    testList
        "feature data"
        [ test "the class table columns match the SRD 5.2.1 feature tables" {
              // Read off the Barbarian, Fighter, Monk, Bard, Cleric, Paladin, Druid, Ranger and Rogue Features tables.
              let at (table: int list) levels = levels |> List.map (fun level -> table[level - 1])
              Expect.equal (at Features.rages [ 1; 2; 3; 6; 12; 17; 20 ]) [ 2; 2; 3; 4; 5; 6; 6 ] "Rages"
              Expect.equal (at Features.rageDamage [ 1; 8; 9; 15; 16; 20 ]) [ 2; 2; 3; 3; 4; 4 ] "Rage Damage"
              Expect.equal (at Features.secondWind [ 1; 3; 4; 9; 10; 20 ]) [ 2; 2; 3; 3; 4; 4 ] "Second Wind"

              Expect.equal
                  (at Features.martialArts [ 1; 4; 5; 10; 11; 16; 17 ])
                  [ 6; 6; 8; 8; 10; 10; 12 ]
                  "Martial Arts"

              Expect.equal (at Features.bardicDie [ 1; 4; 5; 9; 10; 14; 15 ]) [ 6; 6; 8; 8; 10; 10; 12 ] "Bardic Die"

              Expect.equal
                  (at Features.clericChannelDivinity [ 1; 2; 5; 6; 17; 18 ])
                  [ 0; 2; 2; 3; 3; 4 ]
                  "Cleric Channel Divinity"

              Expect.equal
                  (at Features.paladinChannelDivinity [ 2; 3; 10; 11; 20 ])
                  [ 0; 2; 2; 3; 3 ]
                  "Paladin Channel Divinity"

              Expect.equal (at Features.wildShape [ 1; 2; 5; 6; 16; 17 ]) [ 0; 2; 2; 3; 3; 4 ] "Wild Shape"
              Expect.equal (at Features.favoredEnemy [ 1; 4; 5; 9; 13; 17 ]) [ 2; 2; 3; 4; 5; 6 ] "Favored Enemy"

              Expect.equal
                  ([ 1; 2; 3; 5; 19; 20 ] |> List.map Features.sneakAttackDice)
                  [ 1; 1; 2; 3; 10; 10 ]
                  "Sneak Attack d6s"

              Expect.equal ([ 1; 2; 3; 20 ] |> List.map Features.focusPoints) [ 0; 2; 3; 20 ] "Focus Points"

              for table in
                  [ Features.rages
                    Features.rageDamage
                    Features.secondWind
                    Features.martialArts
                    Features.bardicDie
                    Features.clericChannelDivinity
                    Features.paladinChannelDivinity
                    Features.wildShape
                    Features.favoredEnemy ] do
                  Expect.equal table.Length 20 "a row per level"
          }

          test "each feature is gained at its SRD level, and only by its class" {
              Expect.isTrue (Features.has (Some "fighter") 1 Features.SecondWind) "Second Wind at Fighter 1"
              Expect.isFalse (Features.has (Some "fighter") 1 Features.ActionSurge) "Action Surge waits for level 2"
              Expect.isTrue (Features.has (Some "fighter") 2 Features.ActionSurge) "Action Surge at Fighter 2"
              Expect.isFalse (Features.has (Some "paladin") 2 Features.ChannelDivinity) "a paladin channels at 3"
              Expect.isTrue (Features.has (Some "cleric") 2 Features.ChannelDivinity) "a cleric at 2"
              Expect.isFalse (Features.has (Some "rogue") 20 Features.Rage) "only barbarians rage"
              Expect.isFalse (Features.has None 20 Features.Rage) "nor do NPCs"

              Expect.isTrue
                  (Features.gained |> List.forall (fun (_, level, _) -> level >= 1 && level <= 3))
                  "levels 1 to 3"

              for _, _, feature in Features.gained do
                  match Features.poolName feature with
                  | Some name ->
                      Expect.isFalse
                          (name.StartsWith "spell-slots" || name = Spellcasting.pactPool)
                          "no clash with slots"
                  | None -> ()
          } ]

// ---------- pools ----------

[<Tests>]
let pools =
    testList
        "feature pools"
        [ test "a level 1 character starts with the uses their class gives" {
              let pool name key = (who name party).Resources.TryFind key

              Expect.equal
                  (pool "una" Features.Pools.rage)
                  (Some
                      { Current = 2
                        Max = 2
                        Recharge = OneOnShortRest })
                  "two Rages"

              Expect.equal
                  (pool "lyra" Features.Pools.bardicInspiration)
                  (Some
                      { Current = 3
                        Max = 3
                        Recharge = OnLongRest })
                  "Cha 16: three"

              Expect.equal
                  (pool "bram" Features.Pools.secondWind)
                  (Some
                      { Current = 2
                        Max = 2
                        Recharge = OneOnShortRest })
                  "Second Wind"

              Expect.equal
                  (pool "pell" Features.Pools.layOnHands)
                  (Some
                      { Current = 5
                        Max = 5
                        Recharge = OnLongRest })
                  "5 x level"

              Expect.equal
                  (pool "rhea" Features.Pools.favoredEnemy)
                  (Some
                      { Current = 2
                        Max = 2
                        Recharge = OnLongRest })
                  "Favored Enemy"

              Expect.equal
                  (pool "sora" Features.Pools.innateSorcery)
                  (Some
                      { Current = 2
                        Max = 2
                        Recharge = OnLongRest })
                  "Innate Sorcery"

              Expect.equal
                  (pool "wren" Features.Pools.arcaneRecovery)
                  (Some
                      { Current = 1
                        Max = 1
                        Recharge = OnLongRest })
                  "Arcane Recovery"

              Expect.isNone (pool "cora" Features.Pools.channelDivinity) "Channel Divinity waits for level 2"
              Expect.isNone (pool "kai" Features.Pools.focusPoints) "Focus waits for level 2"
              Expect.equal (who "mira" party).Resources Map.empty "Sneak Attack has no uses"
          }

          test "a level-up brings new pools full and grows the old ones" {
              Expect.equal (uses "cora" Features.Pools.channelDivinity level2) 2 "cleric 2"
              Expect.equal (uses "dorn" Features.Pools.wildShape level2) 2 "druid 2"
              Expect.equal (uses "bram" Features.Pools.actionSurge level2) 1 "fighter 2"
              Expect.equal (uses "kai" Features.Pools.focusPoints level2) 2 "monk 2"
              Expect.equal (uses "kai" Features.Pools.uncannyMetabolism level2) 1 "monk 2"
              Expect.equal (uses "pell" Features.Pools.paladinsSmite level2) 1 "paladin 2"
              Expect.equal (uses "vale" Features.Pools.magicalCunning level2) 1 "warlock 2"

              Expect.isFalse
                  ((who "pell" level2).Resources.ContainsKey Features.Pools.channelDivinity)
                  "paladin channels at 3"

              Expect.equal (uses "pell" Features.Pools.channelDivinity level3) 2 "paladin 3"
              Expect.equal (uses "pell" Features.Pools.layOnHands level3) 15 "5 x 3"
              Expect.equal (uses "kai" Features.Pools.focusPoints level3) 3 "monk 3"

              // Una spent a Rage at level 2; at 3 she has one more Rage, unspent.
              let spent = set [ ResourceSet(id "una", Features.Pools.rage, 1) ] level2
              let events = ClassFeatures.levelUp (who "una" spent) 3

              Expect.equal
                  events
                  [ ResourceGranted(
                        id "una",
                        Features.Pools.rage,
                        { Current = 2
                          Max = 3
                          Recharge = OneOnShortRest }
                    ) ]
                  "one new Rage"
          }

          test "XP that raises a level brings the pools too" {
              let after, _ = apply party (List.replicate 6 (AwardXp("deeds", Low)))
              let cora = who "cora" after
              Expect.isGreaterThan cora.Level 1 "levelled"
              Expect.equal cora.Resources[Features.Pools.channelDivinity].Max 2 "Channel Divinity"
          }

          test
              "a short rest brings back one use of Rage and Second Wind, all of Action Surge and Focus; a long rest all" {
              let spent =
                  set
                      [ ResourceSet(id "una", Features.Pools.rage, 0)
                        ResourceSet(id "bram", Features.Pools.secondWind, 0)
                        ResourceSet(id "bram", Features.Pools.actionSurge, 0)
                        ResourceSet(id "kai", Features.Pools.focusPoints, 0)
                        ResourceSet(id "pell", Features.Pools.layOnHands, 1)
                        ResourceSet(id "lyra", Features.Pools.bardicInspiration, 0) ]
                      level2

              let short = set (Rest.rest (Rng.fixedRolls [ 3 ]) spent ShortRest) spent
              Expect.equal (uses "una" Features.Pools.rage short) 1 "one Rage back"
              Expect.equal (uses "bram" Features.Pools.secondWind short) 1 "one Second Wind back"
              Expect.equal (uses "bram" Features.Pools.actionSurge short) 1 "Action Surge back"
              Expect.equal (uses "kai" Features.Pools.focusPoints short) 2 "all Focus back"
              Expect.equal (uses "pell" Features.Pools.layOnHands short) 1 "Lay on Hands waits for a long rest"

              Expect.equal
                  (uses "lyra" Features.Pools.bardicInspiration short)
                  0
                  "so does Bardic Inspiration before level 5"

              let long = set (Rest.rest (Rng.fixedRolls [ 3 ]) spent LongRest) spent
              Expect.equal (uses "una" Features.Pools.rage long) 2 "every Rage"
              Expect.equal (uses "pell" Features.Pools.layOnHands long) 10 "the whole pool"
              Expect.equal (uses "lyra" Features.Pools.bardicInspiration long) 3 "every Bardic die"
          }

          test "Arcane Recovery brings back slots on the first short rest with one spent, once per long rest" {
              let spent = set [ ResourceSet(id "wren", Spellcasting.slotPool 1, 0) ] party
              let short = set (Rest.rest (Rng.fixedRolls [ 3 ]) spent ShortRest) spent

              Expect.equal
                  (uses "wren" (Spellcasting.slotPool 1) short)
                  1
                  "half of level 1, rounded up: one level 1 slot"

              Expect.equal (uses "wren" Features.Pools.arcaneRecovery short) 0 "used"

              let again = set [ ResourceSet(id "wren", Spellcasting.slotPool 1, 0) ] short
              let second = set (Rest.rest (Rng.fixedRolls [ 3 ]) again ShortRest) again
              Expect.equal (uses "wren" (Spellcasting.slotPool 1) second) 0 "not twice"

              let unspent = set (Rest.rest (Rng.fixedRolls [ 3 ]) party ShortRest) party
              Expect.equal (uses "wren" Features.Pools.arcaneRecovery unspent) 1 "kept when no slot is spent"
          }

          test "Arcane Recovery chooses the highest slots that fit half the Wizard level" {
              let spent =
                  set
                      [ ResourceSet(id "wren", Spellcasting.slotPool 1, 1)
                        ResourceSet(id "wren", Spellcasting.slotPool 2, 0) ]
                      level3

              let events = Rest.arcaneRecovery (who "wren" spent)

              Expect.contains
                  events
                  (ResourceSet(id "wren", Spellcasting.slotPool 2, 1))
                  "a level 2 slot (2 of 2 levels)"

              Expect.isFalse
                  (events
                   |> List.exists (function
                       | ResourceSet(_, pool, _) -> pool = Spellcasting.slotPool 1
                       | _ -> false))
                  "nothing left for level 1"
          } ]

// ---------- uses ----------

[<Tests>]
let usesTests =
    testList
        "feature uses"
        [ test "Second Wind heals 1d10 + Fighter level and spends a use" {
              let hurtBram = hurt 9 "bram" party
              let _, after = useOk [ 4 ] hurtBram "bram" UseFeature.FeatureUse.SecondWind
              Expect.equal (who "bram" after).Hp.Current ((who "bram" hurtBram).Hp.Current + 5) "4 + 1"
              Expect.equal (uses "bram" Features.Pools.secondWind after) 1 "one left"
              let spent = set [ ResourceSet(id "bram", Features.Pools.secondWind, 0) ] hurtBram
              refused spent "bram" UseFeature.FeatureUse.SecondWind "has only 0"
              refused party "mira" UseFeature.FeatureUse.SecondWind "has no SecondWind"

              refused
                  (set (Harm.damage (who "bram" party) 99 Slashing "") party)
                  "bram"
                  UseFeature.FeatureUse.SecondWind
                  "cannot act"
          }

          test
              "Rage: Resistance to bludgeoning, piercing and slashing, Rage Damage on Strength attacks, Advantage on Strength" {
              let _, raging = useOk [] party "una" UseFeature.FeatureUse.Rage
              let una = who "una" raging
              Expect.isTrue (Sheet.raging una) "raging"
              Expect.equal (uses "una" Features.Pools.rage raging) 1 "a Rage spent"

              Expect.equal
                  (una.Active |> Option.map (List.map _.Ends))
                  (Some [ Some(GameTime(World.minutes party.Clock + 10)) ])
                  "10 minutes"

              let slashed = set (Harm.damage una 9 Slashing "an axe") raging
              Expect.equal (who "una" slashed).Hp.Current (una.Hp.Current - 4) "slashing halved, rounded down"
              let burned = set (Harm.damage una 9 Fire "a torch") raging
              Expect.equal (who "una" burned).Hp.Current (una.Hp.Current - 9) "fire in full"

              let axe =
                  Sheet.attackWith
                      raging
                      una
                      (World.itemsHeldBy una.Id raging
                       |> List.tryFind (fun item -> item.Name = "Greataxe")
                       |> Option.map _.Id)

              Expect.equal axe.Damage { Count = 1; Sides = 12; Bonus = 3 + 2 } "Str +3 and Rage +2"

              Expect.equal
                  (Sheet.attackWith party (who "una" party) None).Damage.Bonus
                  4
                  "unarmed 1 + Str 3 without Rage"

              Expect.equal (Sheet.attackWith raging una None).Damage.Bonus 6 "and +2 with it"

              let roll = Checks.test (Rng.fixedRolls [ 3; 15 ]) raging una (SkillCheck Athletics) Normal
              Expect.equal roll.Advantage Advantage "Strength checks"
              let save = Checks.test (Rng.fixedRolls [ 3; 15 ]) raging una (SavingThrow Strength) Normal
              Expect.equal save.Advantage Advantage "and saves"
          }

          test
              "Rage is refused in heavy armour or while raging, and ends when the barbarian falls, is stunned or dons heavy armour" {
              let plateId = World.itemsHeldBy (id "una") party |> List.find (fun item -> item.Name = "Plate") |> _.Id
              let armoured = set [ Equipped(id "una", plateId) ] party
              refused armoured "una" UseFeature.FeatureUse.Rage "heavy armour"
              let _, raging = useOk [] party "una" UseFeature.FeatureUse.Rage
              refused raging "una" UseFeature.FeatureUse.Rage "already"

              let stunned, events, _ = Decide.applyOps (ctx [ 4 ]) raging [ AddCondition(id "una", Stunned, Some 1) ]
              Expect.contains events (FeatureEnded(id "una", Raging, "was incapacitated")) "stunned"
              Expect.isFalse (Sheet.raging (who "una" stunned)) "no longer raging"

              let donned, events, _ = Decide.applyOps (ctx [ 4 ]) raging [ Equip(id "una", plateId) ]
              Expect.contains events (FeatureEnded(id "una", Raging, "put on heavy armour")) "plate"
              Expect.isFalse (Sheet.raging (who "una" donned)) "no longer raging"

              let una = who "una" raging

              let downed =
                  Harm.damageRolled (Rng.fixedRolls []) raging false una una.Hp.Current Fire "a fall into fire"

              Expect.contains downed (FeatureEnded(id "una", Raging, "fell")) "down"

              let later = set (Clock.advanceTime raging 10) raging
              Expect.isFalse (Sheet.raging (who "una" later)) "10 minutes on, it is over"

              // A spell that incapacitates her ends it too: Wren's Sleep, Una's Wisdom save rolls 1.
              let slept =
                  Expect.wantOk
                      (CastSpell.cast
                          (Rng.fixedRolls [ 1 ])
                          raging
                          { Caster = id "wren"
                            Spell = "sleep"
                            SlotLevel = None
                            Targets = [ id "una" ] })
                      "Sleep"

              Expect.contains slept.Events (FeatureEnded(id "una", Raging, "was incapacitated")) "asleep"
              Expect.isEmpty (Invariants.check party (set slept.Events raging)) "no Rage left on a sleeper"
          }

          test "a raging character casts no spells and starting a Rage ends Concentration" {
              let cora = who "cora" party

              let raging =
                  set
                      [ FeatureStarted(
                            cora.Id,
                            { Feature = Raging
                              Ends = None
                              EndsAfterRound = None }
                        ) ]
                      party

              match
                  CastSpell.cast
                      (Rng.fixedRolls [])
                      raging
                      { Caster = cora.Id
                        Spell = "bless"
                        SlotLevel = None
                        Targets = [ cora.Id ] }
              with
              | Ok _ -> failtest "cast while raging"
              | Error errors -> Expect.isTrue (errors |> List.exists _.Contains("while raging")) $"%A{errors}"

              let concentrating =
                  set
                      [ ConcentrationStarted(
                            id "una",
                            { Spell = "bless"
                              Until = None
                              EndsAfterRound = None
                              Holds = [] }
                        ) ]
                      party

              let outcome, _ = useOk [] concentrating "una" UseFeature.FeatureUse.Rage
              Expect.contains outcome.Events (ConcentrationEnded(id "una", "bless", "raged")) "Concentration ends"
          }

          test "Danger Sense gives a barbarian of level 2 Advantage on Dexterity saves" {
              let save world =
                  Checks.test (Rng.fixedRolls [ 3; 15 ]) world (who "una" world) (SavingThrow Dexterity) Normal

              Expect.equal (save party).Advantage Normal "level 1"
              Expect.equal (save level2).Advantage Advantage "level 2"
          }

          test "Unarmored Defense: 10 + Dex + Con for a barbarian (shield allowed), + Wis for a monk (no shield)" {
              Expect.equal (who "una" party).ArmorClass 14 "10 + 2 + 2"
              Expect.equal (who "kai" party).ArmorClass 15 "10 + 3 + 2"

              let shieldOf name =
                  World.itemsHeldBy (id name) party |> List.find (fun item -> item.Name = "Buckler") |> _.Id

              let una = set [ Equipped(id "una", shieldOf "una") ] party
              Expect.equal (Sheet.armorClass una (who "una" una)) 16 "a barbarian keeps it with a shield"
              let kai = set [ Equipped(id "kai", shieldOf "kai") ] party

              Expect.equal
                  (Sheet.armorClass kai (who "kai" kai))
                  13
                  "a monk with a shield: 10 + Dex, and no shield training"

              Expect.equal (who "bram" party).ArmorClass 18 "a fighter in chain mail and shield is unchanged"
          }

          test "Martial Arts: a monk strikes unarmed for 1d6 + Dex and uses Dex with a quarterstaff" {
              let kai = who "kai" party
              let unarmed = Sheet.attackWith party kai None

              Expect.equal
                  (unarmed.ToHit, unarmed.Damage)
                  (5, { Count = 1; Sides = 6; Bonus = 3 })
                  "Dex +3, proficiency +2"

              let staffId =
                  World.itemsHeldBy kai.Id party |> List.find (fun item -> item.Name = "Quarterstaff") |> _.Id

              let quarterstaff = Sheet.attackWith party kai (Some staffId)

              Expect.equal
                  (quarterstaff.ToHit, quarterstaff.Damage)
                  (5, { Count = 1; Sides = 8; Bonus = 3 })
                  "Dex with a Monk weapon, and both hands on it: 1d8 beats the Martial Arts d6"

              let mira' = who "mira" party

              Expect.equal
                  (Sheet.attackWith party mira' None).Damage
                  { Count = 0; Sides = 1; Bonus = 0 }
                  "a rogue punches for 1 + Str -1"
          }

          test "Jack of All Trades: a level 2 bard adds half proficiency to skill checks they lack" {
              let bonus world skill = Sheet.skillBonus (who "lyra" world) skill
              Expect.equal (bonus party Athletics) -1 "Str 8, level 1"
              Expect.equal (bonus level2 Athletics) 0 "+1 at level 2"
              Expect.equal (bonus level2 Persuasion) 5 "proficient: unchanged"

              Expect.equal
                  (Sheet.checkBonus (who "lyra" level2) (AbilityCheck Strength))
                  -1
                  "a raw ability check uses no skill"
          }

          test "Bardic Inspiration gives another creature a die for an hour, one at a time; a failed check spends it" {
              let outcome, after = useOk [] party "lyra" (UseFeature.FeatureUse.BardicInspiration(id "bram"))
              Expect.equal (uses "lyra" Features.Pools.bardicInspiration after) 2 "spent"

              Expect.contains
                  outcome.Events
                  (FeatureStarted(
                      id "bram",
                      { Feature = Inspired(6, id "lyra")
                        Ends = Some(GameTime(World.minutes party.Clock + 60))
                        EndsAfterRound = None }
                  ))
                  "a d6"

              refused after "lyra" (UseFeature.FeatureUse.BardicInspiration(id "bram")) "only one"
              refused party "lyra" (UseFeature.FeatureUse.BardicInspiration(id "lyra")) "another creature"

              let failed =
                  Checks.check (Rng.fixedRolls [ 7 ]) after (who "bram" after) (SkillCheck Athletics) Medium Normal

              Expect.isFalse
                  (match failed with
                   | Checked(_, _, _, _, success) -> success
                   | _ -> true)
                  "7 + 5 misses 15"

              match UseFeature.inspire (Rng.fixedRolls [ 4 ]) after failed with
              | Some(Checked(_, _, _, roll, true), events) ->
                  Expect.equal roll.Total 16 "12 + 4"

                  Expect.equal
                      events
                      [ FeatureEnded(id "bram", Inspired(6, id "lyra"), "spent on a failed roll") ]
                      "the die is gone"
              | other -> failtestf "expected a success, got %A" other

              Expect.isNone (UseFeature.inspire (Rng.fixedRolls []) party failed) "no die, no roll"
              let later = set (Clock.advanceTime after 60) after
              Expect.isFalse (Active.has (Inspired(0, id "lyra")) (who "bram" later)) "an hour on, it is gone"
          }

          test "Lay on Hands heals from the pool, spending only what heals, and cures poison for 5" {
              let hurtBram = hurt 3 "bram" party
              let _, after = useOk [] hurtBram "pell" (UseFeature.FeatureUse.LayOnHands(id "bram", 5))
              Expect.equal (who "bram" after).Hp.Current (who "bram" party).Hp.Current "healed"
              Expect.equal (uses "pell" Features.Pools.layOnHands after) 2 "3 spent of 5"
              refused party "pell" (UseFeature.FeatureUse.LayOnHands(id "bram", 2)) "is not hurt"
              refused party "pell" (UseFeature.FeatureUse.LayOnHandsCure(id "bram")) "only the Poisoned"
              let poisoned = set [ ConditionAdded(id "bram", Poisoned, None) ] party
              let _, cured = useOk [] poisoned "pell" (UseFeature.FeatureUse.LayOnHandsCure(id "bram"))
              Expect.isFalse ((who "bram" cured).Conditions.ContainsKey Poisoned) "cured"
              Expect.equal (uses "pell" Features.Pools.layOnHands cured) 0 "5 spent"

              let downed = set (Harm.damage (who "bram" party) ((who "bram" party).Hp.Current) Slashing "") party
              let _, woken = useOk [] downed "pell" (UseFeature.FeatureUse.LayOnHands(id "bram", 1))
              Expect.equal (who "bram" woken).Life Alive "a downed ally wakes"
          }

          test "Divine Spark heals or harms (Constitution save); only a cleric of level 2 has it" {
              refused party "cora" (UseFeature.FeatureUse.DivineSpark(id "wolf", true)) "has no"
              refused level3 "pell" (UseFeature.FeatureUse.DivineSpark(id "wolf", true)) "has no"
              let wolf = who "wolf" level2
              // 1d8 = 5, + Wis 3 = 8 radiant; the wolf's Con save rolls 2 against DC 13.
              let outcome, after = useOk [ 5; 2 ] level2 "cora" (UseFeature.FeatureUse.DivineSpark(id "wolf", true))
              Expect.equal (who "wolf" after).Hp.Current (max 0 (wolf.Hp.Current - 8)) "8 radiant"

              Expect.isTrue
                  (match outcome.Rolls with
                   | [ Checked(_, SavingThrow Constitution, 13, _, false) ] -> true
                   | _ -> false)
                  $"%A{outcome.Rolls}"

              Expect.equal (uses "cora" Features.Pools.channelDivinity after) 1 "a Channel Divinity spent"

              let hurtBram = hurt 9 "bram" level2
              let _, healed = useOk [ 1 ] hurtBram "cora" (UseFeature.FeatureUse.DivineSpark(id "bram", false))
              Expect.equal (who "bram" healed).Hp.Current ((who "bram" hurtBram).Hp.Current + 4) "1 + 3"
              refused level2 "cora" (UseFeature.FeatureUse.DivineSpark(id "cora", false)) "another creature"
              let outcome, _ = useOk [] level2 "cora" UseFeature.FeatureUse.TurnUndead
              Expect.equal outcome.Rolls [ Unrolled(id "cora") ] "told by the story"
              let _, _ = useOk [] level3 "pell" UseFeature.FeatureUse.DivineSense
              ()
          }

          test "Wild Shape gives Temporary Hit Points equal to the Druid level; they do not stack" {
              let outcome, after = useOk [] level2 "dorn" UseFeature.FeatureUse.WildShape
              Expect.equal (who "dorn" after).Hp.Temp 2 "level 2"
              Expect.equal (uses "dorn" Features.Pools.wildShape after) 1 "a use spent"
              Expect.isTrue (outcome.Events |> List.exists _.IsTemporaryHpGained) "recorded"
              let _, again = useOk [] after "dorn" UseFeature.FeatureUse.WildShape
              Expect.equal (who "dorn" again).Hp.Temp 2 "still 2"
          }

          test "Innate Sorcery: +1 spell save DC and Advantage on spell attacks, for a minute" {
              let before = Sheet.spellSaveDc (who "sora" party)
              let _, after = useOk [] party "sora" UseFeature.FeatureUse.InnateSorcery
              Expect.equal (Sheet.spellSaveDc (who "sora" after)) (before |> Option.map ((+) 1)) "+1"
              refused after "sora" UseFeature.FeatureUse.InnateSorcery "already"
              let known = (who "sora" after).Spells |> Option.defaultValue Set.empty
              let cantrip = [ "fire-bolt"; "ray-of-frost"; "chill-touch" ] |> List.find known.Contains

              let outcome =
                  Expect.wantOk
                      (CastSpell.cast
                          (Rng.fixedRolls [ 2; 18; 4 ])
                          after
                          { Caster = id "sora"
                            Spell = cantrip
                            SlotLevel = None
                            Targets = [ id "wolf" ] })
                      "a cantrip"

              match outcome.Rolls with
              | Attacked(_, _, _, roll, _, _, _, _) :: _ -> Expect.equal roll.Advantage Advantage "Advantage"
              | other -> failtestf "%A" other

              let later = set (Clock.advanceTime after 1) after
              Expect.isFalse (Active.has InnateSorcery (who "sora" later)) "a minute on, it is over"
          }

          test "Magical Cunning regains half the pact slots, rounded up, once" {
              let spent = set [ ResourceSet(id "vale", Spellcasting.pactPool, 0) ] level2
              let _, after = useOk [] spent "vale" UseFeature.FeatureUse.MagicalCunning
              Expect.equal (uses "vale" Spellcasting.pactPool after) 1 "half of 2"
              refused after "vale" UseFeature.FeatureUse.MagicalCunning "has only 0"
              refused level2 "vale" UseFeature.FeatureUse.MagicalCunning "no expended pact slot"
          }

          test "Favored Enemy and Paladin's Smite cast their spell without a slot" {
              let outcome, after = useOk [] party "rhea" (UseFeature.FeatureUse.FavoredEnemy(id "wolf"))

              Expect.equal
                  (uses "rhea" (Spellcasting.slotPool 1) after)
                  (uses "rhea" (Spellcasting.slotPool 1) party)
                  "no slot spent"

              Expect.equal (uses "rhea" Features.Pools.favoredEnemy after) 1 "a free cast spent"

              Expect.isTrue
                  (outcome.Events
                   |> List.exists (function
                       | ConcentrationStarted(_, held) -> held.Spell = "hunters-mark"
                       | _ -> false))
                  "Hunter's Mark held"

              refused party "pell" UseFeature.FeatureUse.PaladinsSmite "has no"
              let _, smote = useOk [] level2 "pell" UseFeature.FeatureUse.PaladinsSmite
              Expect.equal (uses "pell" Features.Pools.paladinsSmite smote) 0 "the free Divine Smite spent"

              Expect.equal
                  (uses "pell" (Spellcasting.slotPool 1) smote)
                  (uses "pell" (Spellcasting.slotPool 1) level2)
                  "no slot spent"
          }

          test "Action Surge and the Focus options spend their use; the round runner plays the rest" {
              let outcome, after = useOk [] level2 "bram" UseFeature.FeatureUse.ActionSurge
              Expect.equal outcome.Rolls [ Unrolled(id "bram") ] "nothing rolled"
              Expect.equal (uses "bram" Features.Pools.actionSurge after) 0 "spent"
              refused after "bram" UseFeature.FeatureUse.ActionSurge "has only 0"
              refused party "bram" UseFeature.FeatureUse.ActionSurge "has no"

              let afterFocus =
                  [ UseFeature.FeatureUse.FlurryOfBlows; UseFeature.FeatureUse.PatientDefense ]
                  |> List.fold (fun world use' -> snd (useOk [] world "kai" use')) level2

              Expect.equal (uses "kai" Features.Pools.focusPoints afterFocus) 0 "two points spent"
              refused afterFocus "kai" UseFeature.FeatureUse.StepOfTheWind "has only 0"
          } ]

// ---------- hooks for the strike and round paths ----------

[<Tests>]
let hooks =
    testList
        "feature hooks"
        [ test "Sneak Attack: a finesse hit with an able ally beside the target, or with Advantage" {
              let mira = who "mira" world
              let wolf = wolf world
              let sword = World.itemsHeldBy mira.Id world |> List.find (fun item -> item.Name = "Shortsword") |> _.Id
              let swordData = Srd.tryWeapon "shortsword"

              let hit advantage critical =
                  Attacked(
                      mira.Id,
                      wolf.Id,
                      "Shortsword",
                      { Faces = [ 15 ]
                        Kept = 15
                        Modifier = 5
                        Total = 20
                        Advantage = advantage },
                      13,
                      true,
                      critical,
                      4
                  )

              Expect.isTrue
                  (ClassFeatures.sneakAttackApplies world mira wolf swordData Normal)
                  "Bram is beside the wolf"

              Expect.isFalse
                  (ClassFeatures.sneakAttackApplies world mira wolf swordData Disadvantage)
                  "not with Disadvantage"

              Expect.isFalse (ClassFeatures.sneakAttackApplies world mira wolf None Advantage) "not unarmed"

              Expect.isFalse
                  (ClassFeatures.sneakAttackApplies world (bram' world) wolf swordData Advantage)
                  "only a rogue"

              let alone = set (Harm.damage (bram' world) 99 Slashing "") world

              Expect.isFalse
                  (ClassFeatures.sneakAttackApplies alone mira wolf swordData Normal)
                  "a fallen ally does not count"

              Expect.isTrue (ClassFeatures.sneakAttackApplies alone mira wolf swordData Advantage) "Advantage does"

              // Poisoned (Disadvantage) against a Stunned wolf (Advantage): the roll "has neither" (SRD 5.2.1), so the
              // ally beside the wolf is enough (#360).
              let cancelled =
                  world |> set [ ConditionAdded(mira.Id, Poisoned, None); ConditionAdded(wolf.Id, Stunned, None) ]

              Expect.isTrue
                  (ClassFeatures.sneakAttackApplies
                      cancelled
                      (who "mira" cancelled)
                      (who "wolf" cancelled)
                      swordData
                      Normal)
                  "Advantage and Disadvantage cancelled"

              let stunned = world |> set [ ConditionAdded(wolf.Id, Stunned, None) ]

              Expect.isTrue
                  (ClassFeatures.sneakAttackApplies alone (who "mira" stunned) (who "wolf" stunned) swordData Advantage)
                  "Advantage with no Disadvantage anywhere"

              Expect.equal
                  (UseFeature.sneakAttack (Rng.fixedRolls [ 3 ]) world mira (Some sword) (hit Normal false))
                  3
                  "1d6"

              Expect.equal
                  (UseFeature.sneakAttack (Rng.fixedRolls [ 3 ]) world mira (Some sword) (hit Normal true))
                  6
                  "2d6 on a Critical Hit"

              Expect.equal
                  (UseFeature.sneakAttack (Rng.fixedRolls []) alone mira (Some sword) (hit Normal false))
                  0
                  "no dice when it does not apply"

              Expect.equal
                  (UseFeature.sneakAttack (Rng.fixedRolls []) world mira None (hit Normal false))
                  0
                  "nor unarmed"
          }

          test "Tactical Mind adds 1d10 to a failed ability check, spending Second Wind only if it then succeeds" {
              let bram = bram' level2
              let failed = Checks.check (Rng.fixedRolls [ 7 ]) level2 bram (SkillCheck Athletics) Medium Normal

              match UseFeature.tacticalMind (Rng.fixedRolls [ 5 ]) level2 failed with
              | Some(Checked(_, _, _, _, true), [ ResourceSet(_, pool, 1) ]) ->
                  Expect.equal pool Features.Pools.secondWind "spent"
              | other -> failtestf "%A" other

              match UseFeature.tacticalMind (Rng.fixedRolls [ 1 ]) level2 failed with
              | Some(unchanged, []) -> Expect.equal unchanged failed "the original roll, not the boosted total"
              | other -> failtestf "still failing, kept: %A" other

              Expect.isNone (UseFeature.tacticalMind (Rng.fixedRolls []) party failed) "level 1 has none"
              let save = Checks.check (Rng.fixedRolls [ 1 ]) level2 bram (SavingThrow Wisdom) Medium Normal
              Expect.isNone (UseFeature.tacticalMind (Rng.fixedRolls []) level2 save) "saves are not ability checks"
          }

          test
              "Tactical Mind adds 1d10 to the actor's side of a lost contest, spending Second Wind only if it then wins" {
              let bram = bram' level2
              let mira = who "mira" level2

              let lost =
                  Checks.contest
                      (Rng.fixedRolls [ 2; 12 ])
                      level2
                      bram
                      (SkillCheck Athletics)
                      mira
                      (SkillCheck Athletics)

              let gap =
                  match lost with
                  | Contested(_, mine, _, theirs, false) -> theirs.Total - mine.Total
                  | other -> failtestf "expected a lost contest, got %A" other

              Expect.isLessThan gap 10 "the d10 can turn it"

              match UseFeature.tacticalMindContest (Rng.fixedRolls [ gap + 1 ]) level2 (SkillCheck Athletics) lost with
              | Some(Contested(_, _, _, _, true), [ ResourceSet(_, pool, 1) ]) ->
                  Expect.equal pool Features.Pools.secondWind "spent"
              | other -> failtestf "expected the contest won and a use spent, got %A" other

              // A tie is not a win: the actor must beat the opponent.
              match UseFeature.tacticalMindContest (Rng.fixedRolls [ gap ]) level2 (SkillCheck Athletics) lost with
              | Some(unchanged, []) -> Expect.equal unchanged lost "the original contest, the use kept"
              | other -> failtestf "expected the contest kept, got %A" other

              Expect.isNone
                  (UseFeature.tacticalMindContest (Rng.fixedRolls []) party (SkillCheck Athletics) lost)
                  "level 1 has none"

              Expect.isNone
                  (UseFeature.tacticalMindContest (Rng.fixedRolls []) level2 (SavingThrow Strength) lost)
                  "a save is not an ability check"

              let won =
                  Checks.contest
                      (Rng.fixedRolls [ 20; 1 ])
                      level2
                      bram
                      (SkillCheck Athletics)
                      mira
                      (SkillCheck Athletics)

              Expect.isNone
                  (UseFeature.tacticalMindContest (Rng.fixedRolls []) level2 (SkillCheck Athletics) won)
                  "a won contest"
          }

          test "Uncanny Metabolism at full HP regains the Focus, spends the use and heals nothing" {
              let spent = set [ ResourceSet(id "kai", Features.Pools.focusPoints, 0) ] level2
              let events = UseFeature.uncannyMetabolism (Rng.fixedRolls [ 2 ]) spent (id "kai")
              let after = set events spent
              Expect.equal (uses "kai" Features.Pools.focusPoints after) 2 "Focus back"
              Expect.equal (uses "kai" Features.Pools.uncannyMetabolism after) 0 "the use is spent"

              Expect.isEmpty
                  (events
                   |> List.filter (function
                       | Healed _ -> true
                       | _ -> false))
                  "no Healed event at full HP"
          }

          test "Uncanny Metabolism on Initiative regains the Focus and heals Martial Arts die + Monk level, once" {
              Expect.isEmpty
                  (UseFeature.uncannyMetabolism (Rng.fixedRolls []) level2 (id "kai"))
                  "nothing spent, nothing used"

              let spent = hurt 5 "kai" (set [ ResourceSet(id "kai", Features.Pools.focusPoints, 0) ] level2)
              let after = set (UseFeature.uncannyMetabolism (Rng.fixedRolls [ 2 ]) spent (id "kai")) spent
              Expect.equal (uses "kai" Features.Pools.focusPoints after) 2 "Focus back"
              Expect.equal (who "kai" after).Hp.Current ((who "kai" spent).Hp.Current + 4) "2 + 2"

              Expect.isEmpty
                  (UseFeature.uncannyMetabolism
                      (Rng.fixedRolls [])
                      (set [ ResourceSet(id "kai", Features.Pools.focusPoints, 0) ] after)
                      (id "kai"))
                  "once per long rest"
          } ]

// ---------- properties ----------

type private Step =
    | Use of UseFeature.UseFeature
    | Rested of RestKind
    | Hurt of CharacterId

let private memberIds = party.Party

let private genStep: Gen<Step> =
    let anyone = Gen.elements (memberIds @ [ CharacterId "wolf"; CharacterId "ghost" ])

    let genUse =
        gen {
            let! target = anyone
            let! amount = Gen.choose (-1, 12)

            return!
                Gen.elements
                    [ UseFeature.FeatureUse.SecondWind
                      UseFeature.FeatureUse.ActionSurge
                      UseFeature.FeatureUse.Rage
                      UseFeature.FeatureUse.BardicInspiration target
                      UseFeature.FeatureUse.LayOnHands(target, amount)
                      UseFeature.FeatureUse.LayOnHandsCure target
                      UseFeature.FeatureUse.DivineSpark(target, amount % 2 = 0)
                      UseFeature.FeatureUse.TurnUndead
                      UseFeature.FeatureUse.DivineSense
                      UseFeature.FeatureUse.WildShape
                      UseFeature.FeatureUse.FlurryOfBlows
                      UseFeature.FeatureUse.InnateSorcery
                      UseFeature.FeatureUse.MagicalCunning
                      UseFeature.FeatureUse.FavoredEnemy target
                      UseFeature.FeatureUse.PaladinsSmite ]
        }

    // Mostly a feature of the user's own class, to exercise the effects; sometimes anything.
    let genOwn =
        gen {
            let! target = anyone
            let! amount = Gen.choose (1, 8)

            let! user, use' =
                Gen.elements
                    [ "una", UseFeature.FeatureUse.Rage
                      "lyra", UseFeature.FeatureUse.BardicInspiration target
                      "cora", UseFeature.FeatureUse.DivineSpark(target, amount % 2 = 0)
                      "dorn", UseFeature.FeatureUse.WildShape
                      "bram", UseFeature.FeatureUse.SecondWind
                      "bram", UseFeature.FeatureUse.ActionSurge
                      "kai", UseFeature.FeatureUse.FlurryOfBlows
                      "pell", UseFeature.FeatureUse.LayOnHands(target, amount)
                      "pell", UseFeature.FeatureUse.PaladinsSmite
                      "rhea", UseFeature.FeatureUse.FavoredEnemy target
                      "sora", UseFeature.FeatureUse.InnateSorcery
                      "vale", UseFeature.FeatureUse.MagicalCunning ]

            return Use { User = CharacterId user; Use = use' }
        }

    Gen.frequency
        [ 6, genOwn
          2,
          gen {
              let! user = Gen.elements memberIds
              let! use' = genUse
              return Use { User = user; Use = use' }
          }
          2, Gen.map Hurt anyone
          1, Gen.elements [ Rested ShortRest; Rested LongRest ] ]

type private StepsArb =
    static member Steps() = Arb.fromGen (Gen.zip (Gen.listOf genStep) (Gen.elements [ 1; 2; 3 ]))

let private play (steps: Step list, level: int) =
    let start = atLevel level party
    let rng = Rng.seeded (uint64 (steps.Length * 7919 + level))

    steps
    |> List.fold
        (fun (current: World, events) step ->
            let produced =
                match step with
                | Use request ->
                    match UseFeature.useFeature rng current request with
                    | Ok outcome -> outcome.Events
                    | Error _ -> []
                | Hurt target ->
                    match current.Characters.TryFind target with
                    | Some character when character.Life <> Dead ->
                        Harm.damageRolled rng current false character 4 Slashing "a test"
                    | _ -> []
                | Rested kind -> Rest.rest rng current kind

            Evolve.fold current produced, events @ produced)
        (start, [])

[<Tests>]
let properties =
    let config =
        { FsCheckConfig.defaultConfig with
            arbitrary = [ typeof<StepsArb> ]
            maxTest = 300 }

    testList
        "feature properties"
        [ testPropertyWithConfig
              config
              "pools stay in 0..Max and invariants hold under any uses, damage and rests"
              (fun (steps: Step list, level: int) ->
                  let after, _ = play (steps, level)

                  for character in after.Characters.Values do
                      for KeyValue(name, pool) in character.Resources do
                          Expect.isTrue
                              (pool.Current >= 0 && pool.Current <= pool.Max)
                              $"{character.Name} {name} {pool.Current}/{pool.Max}"

                  match Invariants.check party after with
                  | [] -> ()
                  | broken -> failtestf "%A\nsteps: %A" broken steps)

          testPropertyWithConfig config "the world is the fold of its events" (fun (steps: Step list, level: int) ->
              let after, events = play (steps, level)
              Expect.equal (Evolve.fold (atLevel level party) events) after "")

          testPropertyWithConfig
              config
              "a refused use draws no dice and emits nothing"
              (fun (steps: Step list, level: int) ->
                  let after, _ = play (steps, level)

                  for step in steps do
                      match step with
                      | Use request ->
                          // Decide with real dice; then a refused use, run again with fixedRolls [] (which throws on any roll), must
                          // come back refused before any is drawn.
                          match UseFeature.useFeature (Rng.seeded 11UL) after request with
                          | Ok outcome -> Expect.isNonEmpty outcome.Events "an accepted use records its spending"
                          | Error _ ->
                              Expect.isError
                                  (UseFeature.useFeature (Rng.fixedRolls []) after request)
                                  "refused again, no dice"
                      | _ -> ())

          testPropertyWithConfig
              config
              "a short rest gives back exactly one use of a one-per-short-rest pool"
              (fun (steps: Step list, level: int) ->
                  let before, _ = play (steps, level)
                  let after = Evolve.fold before (Rest.rest (Rng.seeded 7UL) before ShortRest)

                  for id in before.Party do
                      let was = before.Characters[id]

                      // The dying gain nothing from a rest (#26).
                      if was.Life <> Dead && not (DeathSaves.rolling was) then
                          for KeyValue(name, pool) in was.Resources do
                              if pool.Recharge = OneOnShortRest then
                                  Expect.equal
                                      after.Characters[id].Resources[name].Current
                                      (min pool.Max (pool.Current + 1))
                                      $"{was.Name} {name}")

          test "the generator uses features often enough to matter" {
              let samples = sampled 100 (Gen.zip (Gen.listOfLength 20 genStep) (Gen.elements [ 1; 2; 3 ]))

              let accepted =
                  samples
                  |> Array.sumBy (fun sample ->
                      let _, events = play sample

                      events
                      |> List.filter (function
                          | ResourceSet _ -> true
                          | _ -> false)
                      |> List.length)

              Expect.isGreaterThan accepted 200 $"{accepted} pool changes in 2000 steps"
          } ]

[<Tests>]
let invariants =
    testList
        "feature invariants"
        [ test "a Rage that should have ended, two dice at once, or an odd die is reported" {
              let una = id "una"

              let raging =
                  set
                      [ FeatureStarted(
                            una,
                            { Feature = Raging
                              Ends = None
                              EndsAfterRound = None }
                        ) ]
                      party

              Expect.isEmpty (Invariants.check party raging) "a Rage alone is fine"
              let stunned = set [ ConditionAdded(una, Stunned, None) ] raging
              Expect.contains (Invariants.check party stunned) "Una rages but cannot act" "stunned"

              let doubled =
                  { (who "bram" party) with
                      Active =
                          Some
                              [ { Feature = Inspired(6, id "lyra")
                                  Ends = None
                                  EndsAfterRound = None }
                                { Feature = Inspired(8, id "lyra")
                                  Ends = None
                                  EndsAfterRound = None } ] }

              let broken =
                  { party with
                      Characters = party.Characters.Add(doubled.Id, doubled) }

              Expect.contains (Invariants.check party broken) "Bram has two features of one kind in effect" "two dice"

              let odd =
                  set
                      [ FeatureStarted(
                            id "bram",
                            { Feature = Inspired(7, id "lyra")
                              Ends = None
                              EndsAfterRound = None }
                        ) ]
                      party

              Expect.contains (Invariants.check party odd) "Bram holds a d7 Bardic die" "a d7"
          } ]
