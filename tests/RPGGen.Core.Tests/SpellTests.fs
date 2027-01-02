/// Spellcasting (#24): the SRD 5.2.1 spell data and class tables pinned against the text, slots and prepared spells
/// at creation and level-up, casting (attack, save, heal, buff), Concentration, and rests.
module RPGGen.Core.Tests.SpellTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

// ---------- a party of casters ----------

let private caster name concept classKey abilities skills : Setup.PcSpec =
    { Name = name
      Pronouns = None
      Concept = concept
      Visual = concept
      Description = concept
      Class = classKey
      Abilities = abilities
      Skills = skills
      Expertise = []
      Gear = []
      GoldGp = 5 }

/// Wren the wizard (Int 15), Cora the cleric (Wis 15), Vale the warlock (Cha 15), Bram the fighter; a wolf and a bandit.
let private casters, private castersEvents =
    let party =
        [ caster
              "Wren"
              "wizard"
              "wizard"
              { Str = 8
                Dex = 14
                Con = 13
                Int = 15
                Wis = 12
                Cha = 10 }
              [ Arcana; History ]
          caster
              "Cora"
              "cleric"
              "cleric"
              { Str = 13
                Dex = 10
                Con = 14
                Int = 8
                Wis = 15
                Cha = 12 }
              [ Insight; Medicine ]
          caster
              "Vale"
              "warlock"
              "warlock"
              { Str = 8
                Dex = 14
                Con = 13
                Int = 10
                Wis = 12
                Cha = 15 }
              [ Arcana; Deception ]
          bram ]

    let events = Expect.wantOk (Setup.opening { opening with Party = party }) "a valid party of casters"
    let opened = Evolve.fold Evolve.empty events
    let built, more = apply opened [ npc "Wolf" (Some "wolf"); npc "Bandit" (Some "bandit") ]
    built, events @ more

let private who name (current: World) = current.Characters[CharacterId name]

let private castWith rolls (current: World) name spell slot targets =
    CastSpell.cast
        (Rng.fixedRolls rolls)
        current
        { Caster = CharacterId name
          Spell = spell
          SlotLevel = slot
          Targets = targets |> List.map CharacterId }

let private castOk rolls current name spell slot targets =
    let outcome = Expect.wantOk (castWith rolls current name spell slot targets) $"{name} casts {spell}"
    outcome, Evolve.fold current outcome.Events

let private refused rolls current name spell slot targets (fragment: string) =
    match castWith rolls current name spell slot targets with
    | Ok outcome -> failtestf "expected a refusal, got %A" outcome.Events
    | Error errors -> Expect.isTrue (errors |> List.exists _.Contains(fragment)) $"%A{errors} mentions '{fragment}'"

let private hurtBy amount name (current: World) =
    Evolve.fold current (Harm.damage (who name current) amount Bludgeoning "a test")

let private slots name pool (current: World) = (who name current).Resources[pool].Current

let private spell key = Spells.tryFind key |> Option.get

// ---------- the data, against the SRD text ----------

[<Tests>]
let data =
    testList
        "spell data"
        [ test "183 spells of levels 0 to 3, as in the SRD class lists and descriptions" {
              Expect.equal Spells.spells.Length 183 "every spell of levels 0-3"
              Expect.equal (Spells.spells |> List.countBy _.Level) [ 0, 27; 1, 57; 2, 57; 3, 42 ] "by level"
              Expect.equal (Spells.spells |> List.distinctBy _.Key).Length 183 "unique keys"

              // Per class, cantrips and levels 1-3, counted from the SRD 5.2.1 text: the class spell lists, plus the classes
              // a description names that its list omits (False Life, Phantasmal Force; Mind Spike for the Sorcerer).
              let counts classKey =
                  [ 0..3 ]
                  |> List.map (fun level ->
                      Spells.spells
                      |> List.filter (fun spell -> spell.Level = level && spell.Classes |> List.contains classKey)
                      |> List.length)

              Expect.equal (counts "bard") [ 10; 23; 23; 17 ] "bard"
              Expect.equal (counts "cleric") [ 7; 15; 17; 19 ] "cleric"
              Expect.equal (counts "druid") [ 11; 18; 21; 13 ] "druid"
              Expect.equal (counts "paladin") [ 0; 13; 11; 6 ] "paladin"
              Expect.equal (counts "ranger") [ 0; 13; 15; 12 ] "ranger"
              Expect.equal (counts "sorcerer") [ 16; 21; 27; 21 ] "sorcerer"
              Expect.equal (counts "warlock") [ 7; 12; 10; 11 ] "warlock"
              Expect.equal (counts "wizard") [ 15; 30; 36; 29 ] "wizard"
          }

          test "sampled figures match the descriptions" {
              let fireBolt = spell "fire-bolt"

              Expect.equal
                  (fireBolt.Level, fireBolt.Range, fireBolt.Duration)
                  (0, Spells.Feet 120, Spells.Instantaneous)
                  "Fire Bolt"

              match fireBolt.Effect with
              | Spells.SpellAttack attack ->
                  Expect.equal (attack.Damage.Dice, attack.Damage.Type, attack.Melee) (Dice.d 1 10, Fire, false) ""
              | other -> failtestf "Fire Bolt is %A" other

              match (spell "fireball").Effect with
              | Spells.ForcedSave save ->
                  Expect.equal
                      (save.Ability, save.Damage |> Option.map _.Dice, save.Half)
                      (Dexterity, Some(Dice.d 8 6), true)
                      "Fireball"
              | other -> failtestf "Fireball is %A" other

              Expect.equal (spell "fireball").Range (Spells.Feet 150) "Fireball range"
              Expect.equal (spell "cure-wounds").Effect (Spells.Healing(Dice.d 2 8, true)) "Cure Wounds"
              Expect.equal (spell "cure-wounds").Scaling (Spells.ExtraDice(Dice.d 2 8)) "Cure Wounds upcast"
              Expect.equal (spell "healing-word").CastingTime Spells.BonusAction "Healing Word"

              match (spell "magic-missile").Effect with
              | Spells.AutoHit(damage, darts) ->
                  Expect.equal (damage.Dice, damage.Type, darts) (Dice.d 1 4 |> Dice.plus 1, Force, 3) ""
              | other -> failtestf "Magic Missile is %A" other

              let hold = spell "hold-person"
              Expect.equal (hold.Concentration, hold.Duration) (true, Spells.For(Spells.Minutes 1)) "Hold Person"

              Expect.equal
                  hold.Effect
                  (Spells.ForcedSave
                      { Ability = Wisdom
                        Damage = None
                        Half = false
                        OnFail = [ Paralyzed ] })
                  ""

              let mark = spell "hunters-mark"

              Expect.equal
                  (mark.Concentration, mark.CastingTime, mark.Duration)
                  (true, Spells.BonusAction, Spells.For(Spells.Hours 1))
                  "Hunter's Mark"


              Expect.equal
                  (spell "prayer-of-healing").CastingTime
                  (Spells.Longer(Spells.Minutes 10))
                  "Prayer of Healing"
          }

          test "the effects, scaling and picks are consistent" {
              // An effect under a misspelt key reaches no spell, and the count is short.
              Expect.equal
                  (Spells.spells |> List.filter (fun spell -> spell.Effect <> Spells.Narrated) |> List.length)
                  54
                  "spells code resolves"

              for spell in Spells.spells do
                  // A Concentration spell has a duration to hold it for.
                  if spell.Concentration then
                      Expect.isTrue spell.Duration.IsFor $"{spell.Key} lasts a while"

                      // Damage could end another caster's hold before this spell's own is recorded (#344).
                      match spell.Effect with
                      | Spells.SpellAttack attack -> Expect.isEmpty attack.OnHit $"{spell.Key} hurts and holds"
                      | Spells.ForcedSave { Damage = Some _; OnFail = held } ->
                          Expect.isEmpty held $"{spell.Key} hurts and holds"
                      | Spells.OnHit { Extra = Some _; Hold = held } ->
                          Expect.isNone held $"{spell.Key} hurts and holds"
                      | _ -> ()

                  // Extra dice are the spell's own kind of die.
                  let dice =
                      match spell.Effect with
                      | Spells.SpellAttack attack -> Some attack.Damage.Dice
                      | Spells.ForcedSave { Damage = Some damage } -> Some damage.Dice
                      | Spells.OnHit { Extra = Some damage } -> Some damage.Dice
                      | Spells.AutoHit(damage, _) -> Some damage.Dice
                      | Spells.Healing(dice, _) -> Some dice
                      | _ -> None

                  match spell.Scaling, dice with
                  | Spells.ExtraDice extra, Some dice ->
                      Expect.equal extra.Sides dice.Sides $"{spell.Key} scales by its own die"
                  | Spells.ExtraDice _, None -> failtestf "%s scales dice it has none of" spell.Key
                  | _ -> ()

              for KeyValue(classKey, (cantrips, levelled)) in Spells.picks do
                  for key in cantrips @ levelled do
                      let found = Spells.tryFind key
                      Expect.isSome found $"{classKey} pick {key}"
                      Expect.contains found.Value.Classes classKey $"{key} is on the {classKey} list"

                  Expect.isTrue (cantrips |> List.forall (fun key -> (spell key).Level = 0)) $"{classKey} cantrips"
                  Expect.isTrue (levelled |> List.forall (fun key -> (spell key).Level > 0)) $"{classKey} spells"
          }

          test "slot tables, cantrips and prepared spells match the class tables" {
              let levels (pools: Map<string, Resource>) =
                  [ 1..9 ]
                  |> List.choose (fun level -> pools.TryFind(Spellcasting.slotPool level) |> Option.map _.Max)

              Expect.equal (levels (Spellcasting.pools "wizard" 1)) [ 2 ] "wizard 1"
              Expect.equal (levels (Spellcasting.pools "wizard" 5)) [ 4; 3; 2 ] "wizard 5"
              Expect.equal (levels (Spellcasting.pools "bard" 20)) [ 4; 3; 3; 3; 3; 2; 2; 1; 1 ] "bard 20"
              Expect.equal (levels (Spellcasting.pools "paladin" 1)) [ 2 ] "paladin 1"
              Expect.equal (levels (Spellcasting.pools "ranger" 5)) [ 4; 2 ] "ranger 5"
              Expect.equal (levels (Spellcasting.pools "paladin" 17)) [ 4; 3; 3; 3; 1 ] "paladin 17"
              Expect.isEmpty (Spellcasting.pools "fighter" 5) "fighters have no slots"

              Expect.equal
                  (Spellcasting.pools "warlock" 1).[Spellcasting.pactPool]
                  { Current = 1
                    Max = 1
                    Recharge = OnShortRest }
                  "warlock 1"

              Expect.equal (Spellcasting.pools "warlock" 11).[Spellcasting.pactPool].Max 3 "warlock 11"

              Expect.equal
                  ([ 1; 2; 3; 5; 9 ] |> List.map Spellcasting.pactSlotLevel)
                  [ 1; 1; 2; 3; 5 ]
                  "pact slot level"

              Expect.equal ((Spells.tryCasting "wizard").Value.Cantrips |> List.distinct) [ 3; 4; 5 ] "wizard cantrips"
              Expect.equal (Spells.tryCasting "sorcerer").Value.Cantrips[9] 6 "sorcerer 10"
              Expect.equal (Spells.tryCasting "cleric").Value.Prepared[4] 9 "cleric 5"
              Expect.equal (Spells.tryCasting "wizard").Value.Prepared[19] 25 "wizard 20"
          }

          test "always-prepared spells come on top of the number prepared (#404)" {
              // SRD 5.2.1: Druidic (Druid 1), Paladin's Smite (2), Faithful Steed (5), Favored Enemy (Ranger 1).
              let ready classKey level = Spellcasting.prepared classKey level |> Option.defaultValue Set.empty

              let gained classKey level =
                  Set.difference (ready classKey level) (if level = 1 then Set.empty else ready classKey (level - 1))
                  |> Set.toList

              Expect.equal (gained "ranger" 1) [ "cure-wounds"; "entangle"; "hunters-mark" ] "ranger 1"
              Expect.equal (gained "ranger" 2) [ "ensnaring-strike" ] "ranger 2"
              Expect.equal (gained "ranger" 3) [ "goodberry" ] "ranger 3"
              Expect.equal (gained "paladin" 1) [ "bless"; "cure-wounds" ] "paladin 1"
              Expect.equal (gained "paladin" 2) [ "divine-smite"; "shield-of-faith" ] "paladin 2"
              Expect.equal (gained "paladin" 3) [ "heroism" ] "paladin 3"
              Expect.contains (gained "paladin" 5) "find-steed" "paladin 5"
              Expect.contains (gained "druid" 1) "speak-with-animals" "druid 1"

              for entry in Spells.casting do
                  let always = Spells.alwaysPrepared |> Map.tryFind entry.Class |> Option.defaultValue []
                  let _, levelled = Spells.picks[entry.Class]

                  for from, key in always do
                      Expect.isFalse (List.contains key levelled) $"{key} is not a pick too"
                      Expect.contains (spell key).Classes entry.Class $"{key} is on the {entry.Class} list"

                      Expect.isTrue
                          ((spell key).Level <= Spellcasting.highestSlot entry.Class from)
                          $"{key} has a slot from level {from}"

                  for level in 1..3 do
                      let count = always |> List.filter (fun (from, _) -> from <= level) |> List.length

                      Expect.equal
                          (ready entry.Class level).Count
                          (entry.Cantrips[level - 1] + entry.Prepared[level - 1] + count)
                          $"{entry.Class} {level}: the table's numbers and {count} more"
          }

          test "a ranger of an older story gets the missing spells on a Long Rest, or with a level (#404)" {
              let old =
                  { who "cora" casters with
                      Class = Some "ranger"
                      Spells = Some(set [ "hunters-mark"; "cure-wounds"; "fly" ]) }

              let world =
                  { casters with
                      Characters = casters.Characters.Add(old.Id, old) }

              let spellsAfter events = (Evolve.fold world events).Characters[old.Id].Spells
              let rested kind = Rest.rest (Rng.fixedRolls [ 3 ]) world kind

              Expect.equal
                  (spellsAfter (rested LongRest))
                  (Some(set [ "hunters-mark"; "cure-wounds"; "fly"; "entangle" ]))
                  "Entangle; nothing is taken away"

              Expect.equal (spellsAfter (rested ShortRest)) old.Spells "not on a Short Rest"

              Expect.equal
                  (spellsAfter (Spellcasting.levelUp old 2))
                  (Some(set [ "hunters-mark"; "cure-wounds"; "fly"; "entangle"; "ensnaring-strike" ]))
                  "with a level too"

              let again = Evolve.fold world (rested LongRest)

              Expect.isFalse
                  (Rest.rest (Rng.fixedRolls [ 3 ]) again LongRest |> List.exists _.IsSpellsSet)
                  "the next rest says nothing"

              Expect.isEmpty
                  (Spellcasting.prepareAnew { old with Spells = None })
                  "a hero from before spells has no slots: a level gives both"
          } ]

// ---------- sheets ----------

[<Tests>]
let sheets =
    testList
        "spell sheets"
        [ test "a caster starts with the class's slots and the spells code prepares; a fighter with none" {
              let wren = who "wren" casters

              Expect.equal
                  wren.Resources[Spellcasting.slotPool 1]
                  { Current = 2
                    Max = 2
                    Recharge = OnLongRest }
                  "two level 1 slots"

              Expect.equal
                  wren.Spells
                  (Some(
                      set
                          [ "fire-bolt"
                            "ray-of-frost"
                            "mage-hand"
                            "magic-missile"
                            "sleep"
                            "burning-hands"
                            "mage-armor" ]
                  ))
                  "3 cantrips and 4 level 1 spells"

              Expect.equal (who "cora" casters).Spells.Value.Count 7 "cleric: 3 cantrips and 4 spells"
              Expect.equal (who "vale" casters).Resources[Spellcasting.pactPool].Recharge OnShortRest "pact magic"
              Expect.isNone (who "bram" casters).Spells "fighters cast no spells"

              Expect.equal
                  (List.ofSeq (who "bram" casters).Resources.Keys)
                  [ Features.Pools.secondWind ]
                  "and have no slots (only Second Wind, #27)"

              Expect.isNone (who "wolf" casters).Spells "nor does a wolf"
          }

          test "spell attack bonus and save DC are ability modifier + proficiency (+8)" {
              let wren = who "wren" casters
              Expect.equal (Sheet.spellAttackBonus wren, Sheet.spellSaveDc wren) (Some 4, Some 12) "Int 15 at level 1"
              let cora = who "cora" casters
              Expect.equal (Sheet.spellSaveDc cora) (Some 12) "Wis 15"
              Expect.equal (Sheet.spellSaveDc (who "bram" casters)) None "a fighter"
          }

          test "a level-up brings new slots unspent and new spells" {
              let spent = Evolve.fold casters [ ResourceSet(CharacterId "wren", Spellcasting.slotPool 1, 0) ]
              let events = Spellcasting.levelUp (who "wren" spent) 3

              Expect.contains
                  events
                  (ResourceGranted(
                      CharacterId "wren",
                      Spellcasting.slotPool 1,
                      { Current = 2
                        Max = 4
                        Recharge = OnLongRest }
                  ))
                  "two new level 1 slots"

              Expect.contains
                  events
                  (ResourceGranted(
                      CharacterId "wren",
                      Spellcasting.slotPool 2,
                      { Current = 2
                        Max = 2
                        Recharge = OnLongRest }
                  ))
                  "level 2 slots"

              let known = Evolve.fold spent events |> who "wren" |> _.Spells |> Option.get
              Expect.isTrue (known.Contains "scorching-ray" && known.Contains "hold-person") "level 2 spells prepared"
              Expect.isTrue (known.Contains "magic-missile") "nothing forgotten"
          }

          test "XP that raises a level raises the slots too" {
              let after, _ = apply casters (List.replicate 12 (AwardXp("deeds", Low)))
              let wren = who "wren" after
              Expect.isGreaterThan wren.Level 1 "levelled"

              Expect.equal
                  (wren.Resources
                   |> Map.filter (fun name _ -> name.StartsWith "spell-slots")
                   |> Map.map (fun _ pool -> pool.Max))
                  (Spellcasting.pools "wizard" wren.Level |> Map.map (fun _ pool -> pool.Max))
                  "slots for the new level"

              Expect.equal
                  (who "vale" after).Resources[Spellcasting.pactPool].Max
                  (fst Spells.pactSlots[(who "vale" after).Level - 1])
                  "pact slots"
          } ]

// ---------- casting ----------

[<Tests>]
let casting =
    testList
        "casting"
        [ test "a spell attack cantrip hits with the spell attack bonus and spends no slot" {
              let wolf = who "wolf" casters
              // d20 15 + 4 hits AC 12; 1d10 = 7.
              let outcome, after = castOk [ 15; 7 ] casters "wren" "fire-bolt" None [ "wolf" ]

              match outcome.Rolls with
              | [ Attacked(_, _, "Fire Bolt", roll, 12, true, false, 7) ] ->
                  Expect.equal roll.Modifier 4 "spell attack bonus"
              | other -> failtestf "%A" other

              Expect.equal (who "wolf" after).Hp.Current (wolf.Hp.Current - 7) "fire damage"
              Expect.equal (slots "wren" (Spellcasting.slotPool 1) after) 2 "cantrips spend no slot"
              Expect.equal (who "wolf" after).Attitude Hostile "the wolf is angered"
          }

          test "cantrips grow at level 5: Fire Bolt rolls 2d10, Eldritch Blast makes two attacks" {
              let raised =
                  Evolve.fold
                      casters
                      [ LevelGained(CharacterId "wren", 5, (who "wren" casters).Hp)
                        LevelGained(CharacterId "vale", 5, (who "vale" casters).Hp) ]

              let outcome, _ = castOk [ 15; 3; 4 ] raised "wren" "fire-bolt" None [ "wolf" ]

              match outcome.Rolls with
              | [ Attacked(_, _, _, _, _, true, _, 7) ] -> ()
              | other -> failtestf "2d10 = 3 + 4: %A" other

              let blast, _ = castOk [ 15; 2 ] raised "vale" "eldritch-blast" None [ "wolf"; "bandit" ]
              Expect.equal blast.Rolls.Length 2 "two beams"
              refused [ 1 ] casters "vale" "eldritch-blast" None [ "wolf"; "bandit" ] "at most 1"
          }

          test "a save spell rolls damage once; a success halves it; the slot is spent" {
              // 3d6 = 4 + 5 + 6 = 15; the wolf's Dex save: 20 succeeds (half, 7); the bandit's: 4 + 1 fails (15).
              let outcome, after = castOk [ 4; 5; 6; 20; 4 ] casters "wren" "burning-hands" None [ "wolf"; "bandit" ]

              match outcome.Rolls with
              | [ Checked(_, SavingThrow Dexterity, 12, _, true); Checked(_, SavingThrow Dexterity, 12, _, false) ] ->
                  ()
              | other -> failtestf "%A" other

              Expect.contains
                  outcome.Events
                  (Damaged(CharacterId "wolf", 7, Fire, "Wren's Burning Hands", (who "wolf" after).Hp))
                  "half on a success"

              Expect.contains
                  outcome.Events
                  (Damaged(CharacterId "bandit", 15, Fire, "Wren's Burning Hands", (who "bandit" after).Hp))
                  "full on a failure"

              Expect.equal
                  (outcome.Events |> List.filter _.IsDamageRolled)
                  [ DamageRolled(
                        OfArea(CharacterId "wren", "Burning Hands"),
                        [ { Sides = 6
                            Faces = [ 4; 5; 6 ]
                            Modifier = 0
                            From = None } ]
                    ) ]
                  "the one roll, kept once"

              Expect.equal
                  (Evolve.fold casters (outcome.Events |> List.filter (_.IsDamageRolled >> not)))
                  after
                  "and it changes nothing"

              Expect.equal (slots "wren" (Spellcasting.slotPool 1) after) 1 "a level 1 slot spent"
          }

          test "healing adds the spellcasting modifier and grows with the slot" {
              let hurt = hurtBy 10 "bram" casters
              let _, healed = castOk [ 3; 4 ] hurt "cora" "cure-wounds" None [ "bram" ]
              Expect.equal (who "bram" healed).Hp.Current ((who "bram" hurt).Hp.Current + 9) "2d8 (3 + 4) + Wis 2"

              let downed = hurtBy (who "wren" casters).Hp.Current "wren" casters
              let _, woken = castOk [ 1 ] downed "cora" "healing-word" None [ "wren" ]
              Expect.equal (who "wren" woken).Life Alive "healing wakes the downed"
              Expect.isFalse ((who "wren" woken).Conditions.ContainsKey Unconscious) "no longer unconscious"

              let withSlot =
                  Evolve.fold
                      hurt
                      [ ResourceGranted(
                            CharacterId "cora",
                            Spellcasting.slotPool 2,
                            { Current = 1
                              Max = 1
                              Recharge = OnLongRest }
                        ) ]

              let higher, _ = castOk [ 1 ] withSlot "cora" "cure-wounds" (Some 2) [ "bram" ]

              Expect.contains
                  higher.Events
                  (ResourceSet(CharacterId "cora", Spellcasting.slotPool 2, 0))
                  "a level 2 slot"

              match
                  higher.Events
                  |> List.tryPick (function
                      | Healed(_, amount, _) -> Some amount
                      | _ -> None)
              with
              | Some amount -> Expect.equal amount 6 "4d8 at 1 each + 2"
              | None -> failtest "no healing"

              Expect.contains
                  higher.Events
                  (HealingRolled(CharacterId "bram", 8, [ 1; 1; 1; 1 ], 2))
                  "the dice and the modifier are kept"
          }

          test "Magic Missile's darts always hit, and a higher slot adds a dart" {
              let outcome, after = castOk [ 1 ] casters "wren" "magic-missile" None [ "wolf" ]
              Expect.isEmpty outcome.Rolls "no attack roll"
              Expect.equal (who "wolf" after).Hp.Current ((who "wolf" casters).Hp.Current - 6) "3 darts of 1d4+1 at 1"

              let withSlot =
                  Evolve.fold
                      casters
                      [ ResourceGranted(
                            CharacterId "wren",
                            Spellcasting.slotPool 2,
                            { Current = 1
                              Max = 1
                              Recharge = OnLongRest }
                        ) ]

              let _, split = castOk [ 1 ] withSlot "wren" "magic-missile" (Some 2) [ "wolf"; "bandit" ]
              Expect.equal (who "wolf" split).Hp.Current ((who "wolf" casters).Hp.Current - 4) "darts 1 and 3"
              Expect.equal (who "bandit" split).Hp.Current ((who "bandit" casters).Hp.Current - 4) "darts 2 and 4"
          }

          test "a spell that kills an NPC does not turn it Hostile, nor put a condition on it" {
              let nearDeath = hurtBy ((who "wolf" casters).Hp.Current - 1) "wolf" casters
              Expect.equal (who "wolf" nearDeath).Attitude Indifferent "calm until hit"

              let _, missiled = castOk [ 4 ] nearDeath "wren" "magic-missile" None [ "wolf" ]
              Expect.equal (who "wolf" missiled).Life Dead "Magic Missile killed it"
              Expect.equal (who "wolf" missiled).Attitude Indifferent "a dead wolf is not angered"

              let _, bolted = castOk [ 15; 7 ] nearDeath "wren" "fire-bolt" None [ "wolf" ]
              Expect.equal (who "wolf" bolted).Life Dead "Fire Bolt killed it"
              Expect.equal (who "wolf" bolted).Attitude Indifferent "nor by a spell attack"
          }

          test "a buff with no mechanics is narrated: the slot is spent and Concentration held" {
              let outcome, after = castOk [ 1 ] casters "cora" "bless" None [ "wren"; "bram" ]
              Expect.equal outcome.Rolls [ Unrolled(CharacterId "cora") ] "no roll"
              Expect.equal (slots "cora" (Spellcasting.slotPool 1) after) 1 "slot spent"

              Expect.equal
                  (who "cora" after).Concentration
                  (Some
                      { Spell = "bless"
                        Until = Some(GameTime(World.minutes casters.Clock + 10))
                        EndsAfterRound = None
                        Holds = [] })
                  "ten minutes: it is made ready for what comes next"

              let ends current spell =
                  let _, after = castOk [ 1; 1 ] current "cora" spell None [ "bram" ]

                  after,
                  ((who "cora" after).Concentration.Value.Until, (who "bram" after |> Active.all |> List.head).Ends)

              let now = World.minutes casters.Clock
              let after, held = ends casters "bless"
              Expect.equal held (Some(GameTime(now + 10)), Some(GameTime(now + 10))) "the boon too"

              let isOn minutes =
                  Active.isUnder "bless" (who "bram" (Evolve.fold after (Clock.advanceTime after minutes)))

              Expect.equal ([ 1; 9; 10; 120 ] |> List.map isOn) [ true; true; false; false ] "it ends in time"

              Expect.equal (Spellcasting.readied casters 60) 60 "an hour is an hour"
          }

          test "Hex and Hunter's Mark hold longer from a higher slot (#360)" {
              let vale level =
                  let ready =
                      Evolve.fold
                          casters
                          [ LevelGained(CharacterId "vale", level, (who "vale" casters).Hp)
                            SpellsSet(CharacterId "vale", Set.ofList [ "hex" ]) ]

                  let _, after = castOk [ 1 ] ready "vale" "hex" None [ "wolf" ]

                  match (who "vale" after).Concentration |> Option.bind _.Until with
                  | Some(GameTime ends) -> (ends - World.startMinute ready) / 60
                  | None -> failtest "no end"

              Expect.equal ([ 1; 3; 5; 7; 9 ] |> List.map vale) [ 1; 4; 8; 8; 24 ] "hours of Hex by warlock level"

              Expect.equal
                  ([ 1..5 ] |> List.map (Spells.durationAt (spell "hunters-mark")))
                  ([ 1; 1; 8; 8; 24 ] |> List.map (Spells.Hours >> Spells.For))
                  "Hunter's Mark by slot"

              Expect.equal (Spells.durationAt (spell "bless") 5) (spell "bless").Duration "others keep theirs"
          }

          test "Vampiric Touch gives back half the damage dealt, not half of what a resistance took" {
              let ready current =
                  let wren = who "wren" current

                  let able =
                      { wren with
                          Hp = { wren.Hp with Current = 1; Max = 40 }
                          Spells = wren.Spells |> Option.map (Set.add "vampiric-touch")
                          Resources =
                              wren.Resources.Add(
                                  Spellcasting.slotPool 3,
                                  { Current = 1
                                    Max = 1
                                    Recharge = OnLongRest }
                              ) }

                  let wolf = who "wolf" current

                  { current with
                      Characters =
                          current.Characters
                              .Add(wren.Id, able)
                              .Add(
                                  wolf.Id,
                                  { wolf with
                                      Hp = { wolf.Hp with Current = 60; Max = 60 } }
                              ) }

              // SRD: a petrified creature has Resistance to all damage.
              let stone = Evolve.fold casters [ ConditionAdded(CharacterId "wolf", Petrified, None) ]

              // Everybody has Advantage on it: two dice.
              for current, d20s, dealt in [ casters, [ 15 ], 12; stone, [ 15; 15 ], 6 ] do
                  let current = ready current
                  let outcome, after = castOk (d20s @ [ 4; 4; 4 ]) current "wren" "vampiric-touch" (Some 3) [ "wolf" ]
                  Expect.equal (60 - (who "wolf" after).Hp.Current) dealt "dealt"

                  match outcome.Rolls with
                  | [ Attacked(_, _, _, _, _, true, _, told) ] -> Expect.equal told dealt "and told (#582)"
                  | other -> failtestf "%A" other

                  Expect.equal (who "wren" after).Hp.Current (1 + dealt / 2) "half of it back"
          }

          test "refusals: unknown, not known, no slot, wrong slot, targets, armour, unable to act" {
              refused [ 1 ] casters "wren" "wish" None [] "not an SRD spell"
              refused [ 1 ] casters "bram" "fire-bolt" None [ "wolf" ] "casts no spells"
              refused [ 1 ] casters "wren" "cure-wounds" None [ "bram" ] "does not know"
              refused [ 1 ] casters "wren" "fire-bolt" (Some 1) [ "wolf" ] "cantrip"
              refused [ 1 ] casters "wren" "magic-missile" (Some 2) [ "wolf" ] "no level 2 spell slot"
              refused [ 1 ] casters "vale" "hex" (Some 2) [ "wolf" ] "pact slots are level 1"
              refused [ 1 ] casters "wren" "fire-bolt" None [ "wolf"; "bandit" ] "at most 1"
              refused [ 1 ] casters "wren" "fire-bolt" None [] "needs a target"
              refused [ 1 ] casters "wren" "fire-bolt" None [ "ghost" ] "no character"
              refused [ 1 ] casters "wren" "fire-bolt" None [ "wolf"; "wolf" ] "named twice"
              refused [ 1 ] casters "wren" "mage-armor" None [ "nobody" ] "no character"

              let spent = Evolve.fold casters [ ResourceSet(CharacterId "wren", Spellcasting.slotPool 1, 0) ]
              refused [ 1 ] spent "wren" "magic-missile" None [ "wolf" ] "no level 1 spell slot left"

              let dead = Evolve.fold casters [ LifeChanged(CharacterId "wolf", Dead) ]
              refused [ 1 ] dead "wren" "fire-bolt" None [ "wolf" ] "is dead"

              let away = Evolve.fold casters [ CharacterMoved(CharacterId "wolf", LocationId "nowhere") ]
              refused [ 1 ] away "wren" "fire-bolt" None [ "wolf" ] "is not here"

              let stunned = Evolve.fold casters [ ConditionAdded(CharacterId "wren", Stunned, None) ]
              refused [ 1 ] stunned "wren" "fire-bolt" None [ "wolf" ] "cannot act"

              // SRD 5.2.1 Armor Training: a wizard in leather armour cannot cast.
              let armoured, made =
                  apply
                      casters
                      [ CreateItem
                            { Name = "Leather Armor"
                              Description = ""
                              Category = ItemCategory.Armor
                              SrdKey = Some "leather-armor"
                              Worth = None
                              Destination = Destination "wren"
                              Quantity = 1 } ]

              let armour =
                  made
                  |> List.pick (function
                      | ItemCreated item -> Some item.Id
                      | _ -> None)

              let worn, _ = apply armoured [ Equip(CharacterId "wren", armour) ]
              refused [ 1 ] worn "wren" "fire-bolt" None [ "wolf" ] "not trained"
          }

          test "a long rest restores spell slots; a short rest only pact slots" {
              let spent =
                  Evolve.fold
                      casters
                      [ ResourceSet(CharacterId "wren", Spellcasting.slotPool 1, 0)
                        // Arcane Recovery already used (#27), or it would bring a slot back on the short rest.
                        ResourceSet(CharacterId "wren", Features.Pools.arcaneRecovery, 0)
                        ResourceSet(CharacterId "vale", Spellcasting.pactPool, 0) ]

              let short = Evolve.fold spent (Rest.rest (Rng.fixedRolls [ 3 ]) spent ShortRest)
              Expect.equal (slots "wren" (Spellcasting.slotPool 1) short) 0 "a short rest keeps spell slots spent"
              Expect.equal (slots "vale" Spellcasting.pactPool short) 1 "pact slots come back"
              let long = Evolve.fold spent (Rest.rest (Rng.fixedRolls [ 3 ]) spent LongRest)
              Expect.equal (slots "wren" (Spellcasting.slotPool 1) long) 2 "a long rest restores them"
          } ]

// ---------- Concentration ----------

/// Wren puts the wolf and the bandit to sleep (both fail: 1 + their Wis).
let private asleep () = castOk [ 1 ] casters "wren" "sleep" None [ "wolf"; "bandit" ]

[<Tests>]
let concentration =
    testList
        "concentration"
        [ test "a Concentration spell holds its conditions" {
              let _, after = asleep ()
              Expect.isTrue ((who "wolf" after).Conditions.ContainsKey Incapacitated) "the wolf sleeps"

              Expect.equal
                  (who "wren" after).Concentration.Value.Holds
                  [ { Bearer = CharacterId "wolf"
                      Effect = Incapacitated }
                    { Bearer = CharacterId "bandit"
                      Effect = Incapacitated } ]
                  "held"
          }

          test "a second Concentration spell ends the first, and what it held" {
              let _, slept = asleep ()
              let outcome, after = castOk [ 20 ] slept "wren" "sleep" None [ "bandit" ]

              Expect.equal
                  outcome.Events[1]
                  (ConcentrationEnded(CharacterId "wren", "sleep", "cast Sleep"))
                  "the old one ends first"

              Expect.isFalse ((who "wolf" after).Conditions.ContainsKey Incapacitated) "the wolf wakes"

              Expect.isFalse
                  ((who "bandit" after).Conditions.ContainsKey Incapacitated)
                  "the bandit saved this time (20)"

              Expect.equal (who "wren" after).Concentration.Value.Holds [] "holding no one"
          }

          test "damage calls for a Constitution save: DC 10 or half the damage, up to 30" {
              let _, slept = asleep ()
              let wren = who "wren" slept

              // 1 + Con 1 fails DC 10: the sleepers wake.
              let failed = Harm.damageRolled (Rng.fixedRolls [ 1 ]) slept false wren 4 Piercing "an arrow"

              Expect.contains
                  failed
                  (ConcentrationEnded(CharacterId "wren", "sleep", "failed a DC 10 Constitution save (2)"))
                  "lost"

              Expect.contains failed (ConditionRemoved(CharacterId "wolf", Incapacitated)) "the wolf wakes"

              // 9 + 1 = 10 meets DC 10.
              let kept = Harm.damageRolled (Rng.fixedRolls [ 9 ]) slept false wren 4 Piercing "an arrow"
              Expect.isFalse (kept |> List.exists _.IsConcentrationEnded) "kept"

              let tried events =
                  events
                  |> List.choose (function
                      | ConcentrationTried(who, spell, dc, roll, held) -> Some(who, spell, dc, roll.Total, held)
                      | _ -> None)

              Expect.equal (tried kept) [ wren.Id, "sleep", 10, 10, true ] "the save that held is in the log"
              Expect.equal (tried failed) [ wren.Id, "sleep", 10, 2, false ] "and the one that did not"

              let save amount =
                  match Spellcasting.concentrationSave (Rng.fixedRolls [ 1 ]) slept wren.Id amount with
                  | ConcentrationTried(_, _, dc, _, _) :: _ -> dc
                  | other -> failtestf "%A" other

              Expect.equal ([ 1; 21; 22; 45; 80 ] |> List.map save) [ 10; 10; 11; 22; 30 ] "the DC"

              Expect.equal
                  (Spellcasting.concentrationSave (Rng.fixedRolls []) casters wren.Id 5)
                  []
                  "no roll without Concentration"
          }

          test "the Concentration DC is half the damage taken, after a Rage's resistance" {
              let _, slept = asleep ()

              let raging =
                  Evolve.fold
                      slept
                      [ FeatureStarted(
                            CharacterId "wren",
                            { Feature = Raging
                              Ends = None
                              EndsAfterRound = None }
                        ) ]

              // Hit points enough to stand the blows.
              let sturdy =
                  { raging with
                      Characters =
                          raging.Characters.Change(
                              CharacterId "wren",
                              Option.map (fun wren ->
                                  { wren with
                                      Hp =
                                          { wren.Hp with
                                              Max = 200
                                              Current = 200 } })
                          ) }

              let wren = who "wren" sturdy
              // 30 piercing is 15 after the Rage: DC 10 (1 + Con 1 fails it); unresisted, 30 would be DC 15.
              let resisted = Harm.damageRolled (Rng.fixedRolls [ 1 ]) sturdy false wren 30 Piercing "an arrow"

              Expect.contains
                  resisted
                  (ConcentrationEnded(CharacterId "wren", "sleep", "failed a DC 10 Constitution save (2)"))
                  "DC from the 15 taken"

              let burned = Harm.damageRolled (Rng.fixedRolls [ 1 ]) sturdy false wren 30 Fire "a torch"

              Expect.contains
                  burned
                  (ConcentrationEnded(CharacterId "wren", "sleep", "failed a DC 15 Constitution save (2)"))
                  "fire is not resisted"
          }

          test "Concentration ends when the caster falls, dies or is incapacitated" {
              let _, slept = asleep ()

              let fell =
                  Harm.damageRolled
                      (Rng.fixedRolls [])
                      slept
                      false
                      (who "wren" slept)
                      (who "wren" slept).Hp.Current
                      Piercing
                      "a boulder"

              Expect.contains fell (ConcentrationEnded(CharacterId "wren", "sleep", "fell")) "down at 0 HP"

              let stunned, _ = apply slept [ AddCondition(CharacterId "wren", Stunned, Some 1) ]
              Expect.isNone (who "wren" stunned).Concentration "incapacitated"
              Expect.isFalse ((who "wolf" stunned).Conditions.ContainsKey Incapacitated) "the wolf wakes"
          }

          test "a spell that incapacitates a concentrating creature ends its Concentration" {
              let _, blessed = castOk [ 1 ] casters "cora" "bless" None [ "bram" ]
              // Cora fails her Wisdom save (1 + 2) against Wren's Sleep.
              let outcome, after = castOk [ 1 ] blessed "wren" "sleep" None [ "cora" ]

              Expect.contains
                  outcome.Events
                  (ConcentrationEnded(CharacterId "cora", "bless", "was incapacitated"))
                  "Bless ends"

              Expect.isNone (who "cora" after).Concentration "Cora holds nothing"
              Expect.equal (who "wren" after).Concentration.Value.Spell "sleep" "Wren holds Sleep"
          }

          test "a Concentration spell ends when its duration runs out" {
              let _, slept = asleep ()
              let later, _ = apply slept [ AdvanceTime 1 ]
              Expect.isNone (who "wren" later).Concentration "one minute is up"
              Expect.isFalse ((who "bandit" later).Conditions.ContainsKey Incapacitated) "the bandit wakes"
          }

          test "a hit in a fight or a hazard rolls for the target's Concentration" {
              let _, slept = asleep ()
              // Bram's longsword hits Wren (15 + 5), 1d8+3 = 4 + 3; Wren's save: 1 + 1 fails DC 10.
              match
                  Mechanics.strike
                      (Rng.fixedRolls [ 15; 4; 1 ])
                      slept
                      (who "bram" slept)
                      (who "wren" slept)
                      (Some(ItemId "bram-longsword"))
                      []
              with
              | Ok(_, events) -> Expect.isTrue (events |> List.exists _.IsConcentrationEnded) "lost to a hit"
              | Error reason -> failtest reason

              let after, _, _ =
                  Decide.applyOps (ctx [ 1 ]) slept [ Damage(CharacterId "wren", "a dart trap", Nuisance, Piercing) ]

              Expect.isNone (who "wren" after).Concentration "lost to a hazard"
          } ]

// ---------- property ----------

type private Step =
    | Cast of CastSpell.Cast
    | Ops of Op list
    | Rested of RestKind

let private ids = [ "wren"; "cora"; "vale"; "bram"; "wolf"; "bandit"; "ghost" ] |> List.map CharacterId

let private genStep: Gen<Step> =
    let spellKeys = (Spells.spells |> List.map _.Key) @ [ "wish" ]
    let anyone = Gen.elements ids

    Gen.frequency
        [ 6,
          gen {
              let! caster =
                  Gen.frequency [ 6, Gen.elements (ids |> List.take 3); 1, Gen.constant (CharacterId "bram") ]
              // Mostly spells the caster knows, to exercise the effects; sometimes anything.
              let known = (who (Id.character caster) casters).Spells |> Option.defaultValue Set.empty |> Set.toList

              let! spell =
                  Gen.frequency
                      [ 3, Gen.elements (if known.IsEmpty then spellKeys else known); 1, Gen.elements spellKeys ]

              let! slot = Gen.elements [ None; None; Some 0; Some 1; Some 2; Some 3 ]
              let! count = Gen.frequency [ 1, Gen.constant 0; 6, Gen.constant 1; 3, Gen.constant 2; 1, Gen.constant 3 ]
              // Mostly distinct creatures that exist; sometimes a repeat or a stranger.
              let! shuffled = Gen.shuffle (ids |> List.take 6)

              let! odd =
                  Gen.frequency
                      [ 8, Gen.constant []
                        1, Gen.constant [ CharacterId "ghost" ]
                        1, Gen.constant [ CharacterId "wolf" ] ]

              let targets = (List.truncate count (Array.toList shuffled)) @ odd

              return
                  Cast
                      { Caster = caster
                        Spell = spell
                        SlotLevel = slot
                        Targets = targets }
          }
          2,
          gen {
              let! target = anyone

              let! op =
                  Gen.elements
                      [ Damage(target, "a trap", Deadly, Fire)
                        AddCondition(target, Stunned, Some 1)
                        AdvanceTime 1
                        AwardXp("deeds", High) ]

              return Ops [ op ]
          }
          1, Gen.elements [ Rested ShortRest; Rested LongRest ] ]

type private StepsArb =
    static member Steps() = Arb.fromGen (Gen.zip (Gen.listOf genStep) (Gen.choose (0, 1_000_000)))

let private play (steps: Step list, seed: int) =
    let rng = Rng.seeded (uint64 seed)

    steps
    |> List.fold
        (fun (current: World, events, casts) step ->
            let produced =
                match step with
                | Cast request ->
                    match CastSpell.cast rng current request with
                    | Ok outcome -> outcome.Events
                    | Error _ -> []
                | Ops ops ->
                    let _, made, _ =
                        Decide.applyOps
                            { Rng = rng
                              AttackedThisPage = Set.empty
                              Denials = None
                              MayStopFighting = Set.empty
                              RoundPage = false
                              Budget = Decide.Budget.Unchecked }
                            current
                            ops

                    made
                | Rested kind -> Rest.rest rng current kind

            let cast = if step.IsCast && not produced.IsEmpty then 1 else 0
            Evolve.fold current produced, events @ produced, casts + cast)
        (casters, [], 0)

[<Tests>]
let properties =
    let config =
        { FsCheckConfig.defaultConfig with
            arbitrary = [ typeof<StepsArb> ]
            maxTest = 300 }

    testList
        "spell properties"
        [ testPropertyWithConfig
              config
              "invariants hold after any casts, damage, conditions and rests"
              (fun (steps: Step list, seed: int) ->
                  let after, _, _ = play (steps, seed)

                  match Invariants.check casters after with
                  | [] -> ()
                  | broken -> failtestf "%A\nsteps: %A" broken steps)

          testPropertyWithConfig config "the world is the fold of its events" (fun (steps: Step list, seed: int) ->
              let after, events, _ = play (steps, seed)
              Expect.equal (Evolve.fold casters events) after "")

          test "the generator casts often enough to matter" {
              let samples = sampled 100 (Gen.zip (Gen.listOfLength 20 genStep) (Gen.choose (0, 1000)))
              let casts = samples |> Array.sumBy (fun sample -> let _, _, casts = play sample in casts)
              Expect.isGreaterThan casts 100 $"{casts} accepted casts in 2000 steps"
          } ]

// ---------- one condition, several holders (#344) ----------

/// The casters with the spells and slots the tests need. Vale has Wren's and Cora's level too, by a slot of their own.
let private holders =
    let ready name spells pools =
        SpellsSet(CharacterId name, Set.ofList spells)
        :: [ for pool in pools ->
                 ResourceGranted(
                     CharacterId name,
                     pool,
                     { Current = 9
                       Max = 9
                       Recharge = OnLongRest }
                 ) ]

    let slots = [ 1..3 ] |> List.map Spellcasting.slotPool

    Evolve.fold
        casters
        (ready "wren" [ "sleep"; "hideous-laughter"; "hypnotic-pattern"; "charm-person"; "ray-of-sickness" ] slots
         @ ready "cora" [ "sleep"; "hypnotic-pattern"; "stinking-cloud"; "charm-person" ] slots
         @ ready "vale" [ "hideous-laughter"; "charm-person" ] [ Spellcasting.pactPool ])

let private holding rolls name spell targets current = snd (castOk rolls current name spell None targets)

let private letsGo name (current: World) =
    Evolve.fold current (Spellcasting.endConcentration current (who name current) "a test")

let private has condition name (current: World) = (who name current).Conditions.ContainsKey condition

/// Wren's Sleep, then Vale's Hideous Laughter, on the wolf.
let private twice () =
    holders
    |> holding [ 1 ] "wren" "sleep" [ "wolf" ]
    |> holding [ 1 ] "vale" "hideous-laughter" [ "wolf" ]

let private inFight round (current: World) =
    Evolve.fold
        current
        [ FightBegan
              { Round = round
                Order = []
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

let private endRound (current: World) = Evolve.fold current (Round.endRound current)

let private rounds count current = Seq.init count id |> Seq.fold (fun current _ -> endRound current) current

[<Tests>]
let severalHolders =
    testList
        "one condition, several holders (#344)"
        [ test "the wolf is held until the last caster lets go, in each order" {
              for first, second in [ "wren", "vale"; "vale", "wren" ] do
                  let one = twice () |> letsGo first
                  Expect.isTrue (has Incapacitated "wolf" one) $"{second} still holds it after {first} lets go"
                  let none = one |> letsGo second
                  Expect.isFalse (has Incapacitated "wolf" none) "free"
                  Expect.isFalse (has Prone "wolf" none) "and not Prone"
          }

          test "a spell that lets go ends only what no other spell holds" {
              let slept = twice () |> letsGo "vale"
              Expect.isFalse (has Prone "wolf" slept) "Prone was the laughter's alone"
              Expect.isTrue (has Incapacitated "wolf" slept) "Sleep holds on"
          }

          test "two casters who fall at once let go, in one step" {
              let after, _ =
                  apply
                      (twice ())
                      [ AddCondition(CharacterId "wren", Stunned, Some 1)
                        AddCondition(CharacterId "vale", Stunned, Some 1) ]

              Expect.isFalse (has Incapacitated "wolf" after) "one after the other"

              let felled =
                  Evolve.fold
                      (twice ())
                      [ ConditionAdded(CharacterId "wren", Stunned, None)
                        ConditionAdded(CharacterId "vale", Stunned, None) ]

              let lapses = Spellcasting.lapses felled

              Expect.equal
                  (lapses |> List.filter _.IsConditionRemoved)
                  [ ConditionRemoved(CharacterId "wolf", Prone); ConditionRemoved(CharacterId "wolf", Incapacitated) ]
                  "each goes once"
          }

          test "two spells whose time is up together let go, on the clock and in rounds" {
              let later = Evolve.fold (twice ()) (Clock.advanceTime (twice ()) 1)
              Expect.isFalse (has Incapacitated "wolf" later) "a minute later"

              let fighting =
                  holders
                  |> inFight 1
                  |> holding [ 1 ] "wren" "sleep" [ "wolf" ]
                  |> holding [ 1 ] "vale" "hideous-laughter" [ "wolf" ]
                  |> rounds 10

              Expect.isTrue (has Incapacitated "wolf" fighting) "rounds left"
              Expect.isFalse (has Incapacitated "wolf" (endRound fighting)) "their rounds are up"
          }

          test "the same caster casting again holds with the new spell only" {
              let again = twice () |> holding [ 1 ] "wren" "sleep" [ "wolf" ]
              Expect.isTrue (has Incapacitated "wolf" (letsGo "vale" again)) "the new Sleep holds it"

              // The wolf saves against the second Sleep: only the laughter is left.
              let missed = twice () |> holding [ 20 ] "wren" "sleep" [ "wolf" ]
              Expect.isTrue (has Incapacitated "wolf" missed) "the laughter holds it"
              Expect.isFalse (has Incapacitated "wolf" (letsGo "vale" missed)) "free"
          }

          test "a caster whose spell stops another caster keeps what both held" {
              let both =
                  holders
                  |> holding [ 1 ] "wren" "sleep" [ "wolf" ]
                  |> holding [ 1 ] "cora" "sleep" [ "wolf"; "wren" ]

              Expect.isNone (who "wren" both).Concentration "Wren sleeps"
              Expect.isTrue (has Incapacitated "wolf" both) "Cora holds the wolf"
              Expect.isFalse (has Incapacitated "wolf" (letsGo "cora" both)) "free"
          }

          test "a caster caught in their own spell holds no one" {
              let caught = holders |> holding [ 1 ] "wren" "sleep" [ "wren"; "wolf" ]
              Expect.isNone (who "wren" caught).Concentration "over at once"
              Expect.isFalse (has Incapacitated "wolf" caught) "no one is left asleep for good"
              Expect.isFalse (has Incapacitated "wren" caught) "nor the caster"
          }

          test "a condition with its own clock outlasts the spell, and the spell outlasts the clock" {
              // Charm Person is an hour, Hypnotic Pattern a minute.
              for spells in
                  [ [ "vale", "charm-person"; "wren", "hypnotic-pattern" ]
                    [ "wren", "hypnotic-pattern"; "vale", "charm-person" ] ] do
                  let charmed =
                      spells
                      |> List.fold (fun current (name, spell) -> holding [ 1 ] name spell [ "bandit" ] current) holders

                  let released = letsGo "wren" charmed
                  Expect.isTrue (has Charmed "bandit" released) $"%A{spells}: the hour is left"
                  Expect.isFalse (has Incapacitated "bandit" released) "the pattern's own is gone"
                  let later = Evolve.fold released (Clock.advanceTime released 60)
                  Expect.isFalse (has Charmed "bandit" later) "the hour is up"

              let timed, _ = apply holders [ AddCondition(CharacterId "wolf", Incapacitated, Some 1) ]

              let slept =
                  Evolve.fold
                      timed
                      [ ConcentrationStarted(
                            CharacterId "wren",
                            { Spell = "sleep"
                              Until = Some(GameTime(World.startMinute timed + 5))
                              EndsAfterRound = None
                              Holds =
                                [ { Bearer = CharacterId "wolf"
                                    Effect = Incapacitated } ] }
                        ) ]

              let later = Evolve.fold slept (Clock.advanceTime slept 2)
              Expect.isTrue (has Incapacitated "wolf" later) "its minute is over, Sleep is not"
              Expect.isFalse (has Incapacitated "wolf" (letsGo "wren" later)) "and Sleep's end ends it"
          }

          test "a round timer and a spell each keep the condition, in a fight and after it" {
              // Ray of Sickness poisons for one round (code's span), Stinking Cloud for a minute.
              let poisoned =
                  holders
                  |> inFight 1
                  |> holding [ 1 ] "cora" "stinking-cloud" [ "bandit" ]
                  |> holding [ 19; 1; 1 ] "wren" "ray-of-sickness" [ "bandit" ]

              Expect.equal poisoned.Combat.Value.Timers.Length 1 "a timer beside the spell"
              Expect.isTrue (has Poisoned "bandit" (letsGo "cora" poisoned)) "the ray's round is left"
              let played = rounds 2 poisoned
              Expect.isEmpty played.Combat.Value.Timers "the round is over"
              Expect.isTrue (has Poisoned "bandit" played) "the cloud is not"
              let over = Evolve.fold poisoned (Clock.endFight poisoned FightEnd.Won)
              Expect.isTrue (has Poisoned "bandit" over) "nor when the fight ends"
              Expect.isFalse (has Poisoned "bandit" (letsGo "cora" played)) "free"
          }

          test "a condition that no spell brought stays when a spell on it ends" {
              let down = Evolve.fold holders [ ConditionAdded(CharacterId "wolf", Prone, None) ]
              let laughed = down |> holding [ 1 ] "vale" "hideous-laughter" [ "wolf" ]
              let after = letsGo "vale" laughed
              Expect.isTrue (has Prone "wolf" after) "it lay there before"
              Expect.isFalse (has Incapacitated "wolf" after) "the laughter's own goes"
          }

          test "a condition ended by other means is held by no one" {
              let freed, _ = apply (twice ()) [ RemoveCondition(CharacterId "wolf", Incapacitated) ]
              let struck, _ = apply freed [ AddCondition(CharacterId "wolf", Incapacitated, Some 5) ]
              let after = struck |> letsGo "wren" |> letsGo "vale"
              Expect.isTrue (has Incapacitated "wolf" after) "the new one is not the spells'"
          } ]

type private HoldStep =
    | Hold of caster: string * spell: string * targets: string list
    | LetGo of string
    | Struck of string
    | Later

let private genHolds: Gen<HoldStep list * bool * int> =
    let casters = Gen.elements [ "wren"; "cora"; "vale" ]

    let step =
        Gen.frequency
            [ 6,
              gen {
                  let! caster = casters

                  let! spell =
                      Gen.elements (
                          match caster with
                          | "wren" -> [ "sleep"; "hideous-laughter"; "hypnotic-pattern" ]
                          | "cora" -> [ "sleep"; "hypnotic-pattern" ]
                          | _ -> [ "hideous-laughter" ]
                      )

                  let! shuffled = Gen.shuffle [ "wolf"; "wolf"; "bandit"; "bram"; "wren"; "cora"; "vale" ]
                  let! count = Gen.choose (1, 4)

                  let targets =
                      shuffled
                      |> Array.toList
                      |> List.distinct
                      |> List.truncate (if spell = "hideous-laughter" then 1 else count)

                  return Hold(caster, spell, targets)
              }
              2, Gen.map LetGo casters
              1, Gen.map Struck casters
              1, Gen.constant Later ]

    Gen.zip3 (Gen.listOfLength 15 step) (Gen.elements [ true; false ]) (Gen.choose (0, 1_000_000))

type private HoldsArb =
    static member Holds() = Arb.fromGen genHolds

/// Who holds whom with what, worked out from the saves that failed and the Concentrations that ended, never from
/// `Concentration.Holds`.
let private track (held: Map<CharacterId, (CharacterId * Condition) list>) caught events =
    events
    |> List.fold
        (fun (held: Map<CharacterId, _>) event ->
            match event with
            | ConcentrationStarted(caster, _) -> held.Add(caster, caught)
            | ConcentrationEnded(caster, _, _) -> held.Remove caster
            | _ -> held)
        held

[<Tests>]
let holderProperties =
    testList
        "holder properties (#344)"
        [ testPropertyWithConfig
              { FsCheckConfig.defaultConfig with
                  arbitrary = [ typeof<HoldsArb> ]
                  maxTest = 150 }
              "a condition from spells is there exactly while at least one of them holds"
              (fun (steps: HoldStep list, fighting: bool, seed: int) ->
                  let rng = Rng.seeded (uint64 seed)
                  let start = if fighting then inFight 1 holders else holders

                  let play (current: World, held) step =
                      // Slots never run out here.
                      let current =
                          Evolve.fold
                              current
                              [ for name in [ "wren"; "cora"; "vale" ] do
                                    for KeyValue(pool, resource) in (who name current).Resources do
                                        ResourceSet(CharacterId name, pool, resource.Max) ]

                      let caught, events =
                          match step with
                          | Hold(caster, key, targets) ->
                              let request: CastSpell.Cast =
                                  { Caster = CharacterId caster
                                    Spell = key
                                    SlotLevel = None
                                    Targets = targets |> List.map CharacterId }

                              match CastSpell.cast rng current request, (spell key).Effect with
                              | Ok outcome, Spells.ForcedSave save ->
                                  [ for roll in outcome.Rolls do
                                        match roll with
                                        | Checked(target, _, _, _, false) ->
                                            for condition in save.OnFail do
                                                target, condition
                                        | _ -> () ],
                                  outcome.Events
                              | _ -> [], []
                          | LetGo caster -> [], Spellcasting.endConcentration current (who caster current) "a test"
                          | Struck caster ->
                              [], Harm.damageRolled rng current false (who caster current) 2 Piercing "an arrow"
                          | Later when fighting ->
                              [],
                              [ 1..5 ]
                              |> List.fold
                                  (fun (world, events) _ ->
                                      let ended = Round.endRound world in Evolve.fold world ended, events @ ended)
                                  (current, [])
                              |> snd
                          | Later -> [], Clock.advanceTime current 1

                      let after = Evolve.fold current events
                      let held = track held caught events

                      let expected =
                          held.Values
                          |> Seq.collect id
                          |> Set.ofSeq
                          |> Set.filter (fun (_, condition) -> condition <> Prone)

                      let there =
                          set
                              [ for character in after.Characters.Values do
                                    for condition in [ Incapacitated; Charmed ] do
                                        if character.Conditions.ContainsKey condition then
                                            character.Id, condition ]

                      Expect.equal there expected $"after %A{step} of %A{steps}"
                      Expect.isEmpty (Invariants.check holders after) "invariants"
                      after, held

                  steps |> List.fold play (start, Map.empty) |> ignore)

          test "the generator puts two spells on one creature often enough to matter" {
              let doubled =
                  sampled 100 genHolds
                  |> Array.sumBy (fun (steps, _, seed) ->
                      let rng = Rng.seeded (uint64 seed)

                      steps
                      |> List.fold
                          (fun (current, count) step ->
                              match step with
                              | Hold(caster, key, targets) ->
                                  match
                                      CastSpell.cast
                                          rng
                                          current
                                          { Caster = CharacterId caster
                                            Spell = key
                                            SlotLevel = None
                                            Targets = targets |> List.map CharacterId }
                                  with
                                  | Ok outcome ->
                                      let after = Evolve.fold current outcome.Events

                                      let twice =
                                          after.Characters.Values
                                          |> Seq.collect (fun caster ->
                                              caster.Concentration |> Option.map _.Holds |> Option.defaultValue [])
                                          |> Seq.countBy id
                                          |> Seq.exists (fun (_, holders) -> holders > 1)

                                      after, (if twice then count + 1 else count)
                                  | Error _ -> current, count
                              | _ -> current, count)
                          (holders, 0)
                      |> snd)

              Expect.isGreaterThan doubled 40 $"{doubled} steps with a creature held twice, in 1500"
          } ]

// ---------- the spell check on the player's words (#125) ----------

let private checkActs (input: string) (acts: (string * string) list) =
    acts
    |> List.map (fun (actor, intent) ->
        { Actor = CharacterId actor
          Intent = intent
          Kind = Check("casting", SkillCheck Religion, Medium, Normal, None) })
    |> Spellcasting.refuseUnknown casters input
    |> List.map (fun action ->
        match action.Kind with
        | Impossible reason -> Id.character action.Actor, Some reason
        | _ -> Id.character action.Actor, None)

let private check (input: string) (actors: string list) =
    actors |> List.map (fun actor -> actor, input) |> checkActs input

[<Tests>]
let spellCheck =
    testList
        "the spell check (#125)"
        [ test "a non-caster, a spell above the caster's slots and a spell not prepared are refused" {
              Expect.equal
                  (check "Bram casts cure wounds on Cora." [ "bram" ])
                  [ "bram", Some "Bram casts no spells" ]
                  ""

              Expect.equal
                  (check "Cora casts spirit guardians." [ "cora" ])
                  [ "cora", Some "Cora cannot cast Spirit Guardians yet (a level 3 spell)" ]
                  ""

              Expect.equal
                  (check "Cora casts sanctuary on Bram." [ "cora" ])
                  [ "cora", Some "Cora does not know Sanctuary" ]
                  ""
          }

          test "a known spell, or no spell named after cast, is left alone" {
              Expect.equal (check "Cora casts bless on Bram and herself." [ "cora" ]) [ "cora", None ] "known"
              Expect.equal (check "Cora casts light on her holy symbol." [ "cora" ]) [ "cora", None ] "cantrip"
              Expect.equal (check "Wren casts a portal spell." [ "wren" ]) [ "wren", None ] "not an SRD name"
              Expect.equal (check "Bram casts a net over the wolf." [ "bram" ]) [ "bram", None ] "not a spell"
              Expect.equal (check "Bram sleeps by the fire." [ "bram" ]) [ "bram", None ] "a spell name, no cast"
          }

          test "with several members named before cast, only those whose own act is the cast are refused (#390)" {
              Expect.equal
                  (checkActs
                      "Bram moves toward the shouting while Wren attempts to cast a cure wounds spell."
                      [ "bram", "Bram moves toward the shouting"; "wren", "Wren attempts to cast a cure wounds spell" ])
                  [ "bram", None; "wren", Some "Wren does not know Cure Wounds" ]
                  "Bram keeps their act"

              Expect.equal
                  (checkActs
                      "Bram and Wren cast sanctuary."
                      [ "bram", "Bram casts sanctuary"; "wren", "Wren casts sanctuary" ])
                  [ "bram", Some "Bram casts no spells"; "wren", Some "Wren does not know Sanctuary" ]
                  "both cast"

              Expect.equal
                  (checkActs
                      "Bram moves up while Wren casts sanctuary."
                      [ "bram", "Bram moves up while Wren casts sanctuary"; "wren", "Wren casts sanctuary" ])
                  [ "bram", None; "wren", Some "Wren does not know Sanctuary" ]
                  "an intent that only speaks of the other's cast"

              Expect.equal
                  (checkActs
                      "Bram moves up while Wren prepares to cast cure wounds."
                      [ "bram", "Bram moves up"; "wren", "Wren gets ready" ])
                  [ "bram", None; "wren", None ]
                  "nobody's act is the cast: the Interpreter decides"
          }

          test "a member the cast is on keeps their act; a lone actor is the caster" {
              Expect.equal
                  (checkActs
                      "Bram lays a hand on Wren and casts cure wounds."
                      [ "bram", "Bram casts cure wounds on Wren"; "wren", "Wren holds still" ])
                  [ "bram", Some "Bram casts no spells"; "wren", None ]
                  "Bram, not Wren (neither knows it)"

              Expect.equal
                  (check "I cast shield of faith on Bram." [ "wren" ])
                  [ "wren", Some "Wren does not know Shield of Faith" ]
                  "the only actor speaks"
          }

          test "a cast by someone else, or one a named member knows, is left to the Interpreter" {
              Expect.equal
                  (check "Bram holds the door while Cora casts bless." [ "bram"; "cora" ])
                  [ "bram", None; "cora", None ]
                  "Cora knows bless"

              Expect.equal (check "Bram asks Cora to cast bless on him." [ "bram" ]) [ "bram", None ] "asked"

              Expect.equal
                  (check "Bram asks the bandit to cast cure wounds on him." [ "bram" ])
                  [ "bram", None ]
                  "someone here who is not in the party"
          }

          test "a thing casting, or cast meaning throw, is not a spell" {
              Expect.equal (check "Bram casts his shield aside and charges." [ "bram" ]) [ "bram", None ] "shield"
              Expect.equal (check "Bram's lantern casts light across the cave." [ "bram" ]) [ "bram", None ] "light"
          }

          test "a plain-word spell name as a figure of speech is not a cast (#144)" {
              Expect.equal
                  (check "Bram lifts the lantern and casts light across the cave." [ "bram" ])
                  [ "bram", None ]
                  "light across"

              Expect.equal (check "Bram roars and casts fear into the wolf." [ "bram" ]) [ "bram", None ] "fear into"

              Expect.equal
                  (check "Bram raises his torch and casts light on the wall." [ "bram" ])
                  [ "bram", None ]
                  "a light source"
          }

          test "a real cast of a plain-word spell is still caught (#144)" {
              Expect.equal
                  (check "Bram casts Light on his staff." [ "bram" ])
                  [ "bram", Some "Bram casts no spells" ]
                  "light on"

              Expect.equal
                  (check "Bram casts Sleep on the goblins." [ "bram" ])
                  [ "bram", Some "Bram casts no spells" ]
                  "sleep on"

              Expect.equal
                  (check "Bram casts fireball into the room." [ "bram" ])
                  [ "bram", Some "Bram casts no spells" ]
                  "not a plain word"
          }

          test "a caster with no spell list (a log before #24) is not checked" {
              let old =
                  { who "cora" casters with
                      Spells = None }

              Expect.isNone (Spellcasting.unknownReason old (spell "sanctuary")) "not checked"
          }

          test "a quoted line is a character speaking, not a cast" {
              Expect.equal (check "Bram shouts \"cast sanctuary!\" at Cora." [ "bram" ]) [ "bram", None ] ""
          } ]

// ---------- the cast kind (#119) ----------

let private wolfId = CharacterId "wolf"
let private wrenId = CharacterId "wren"

/// The casters' world with the wolf Hostile.
let private wolfHostile = Evolve.fold casters [ AttitudeChanged(wolfId, Hostile) ]

let private cast actor intent spell targets : PlannedAction =
    { Actor = CharacterId actor
      Intent = intent
      Kind = ActionKind.Cast(SpellId spell, targets |> List.map CharacterId) }

let private refusal (outcome: Mechanics.Outcome) =
    outcome.Rolls
    |> List.tryPick (function
        | Refused(_, reason) -> Some reason
        | _ -> None)

[<Tests>]
let castBothUnknown =
    test "a cast with an unknown caster and an unknown spell reports both (#248)" {
        match castWith [ 1 ] casters "nobody" "no-such-spell" None [] with
        | Ok _ -> failtest "expected a refusal"
        | Error errors -> Expect.equal (List.length errors) 2 (sprintf "%A" errors)
    }

[<Tests>]
let castKind =
    testList
        "the cast kind (#119)"
        [ test "a known spell is rolled by code, and its target counts as attacked" {
              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 15; 7 ])
                      wolfHostile
                      [ cast "wren" "Wren hurls fire at the wolf" "fire-bolt" [ "wolf" ] ]

              match outcome.Rolls with
              | [ Attacked(attacker, target, name, _, _, true, _, 7) ] ->
                  Expect.equal (attacker, target, name) (wrenId, wolfId, "Fire Bolt") "the spell attack"
              | other -> failtestf "%A" other

              Expect.contains outcome.Attacked wolfId "a Damage op for the wolf is refused"
          }

          test "a cast that rolls nothing is Unrolled, and spends its slot" {
              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 1 ])
                      wolfHostile
                      [ cast "wren" "Wren looses darts at the wolf" "magic-missile" [ "wolf" ] ]

              Expect.equal outcome.Rolls [ Unrolled wrenId ] "no d20"

              Expect.equal
                  outcome.World.Characters[wrenId].Resources[Spellcasting.slotPool 1].Current
                  (casters.Characters[wrenId].Resources[Spellcasting.slotPool 1].Current - 1)
                  "a level 1 slot spent"
          }

          test "a spell the caster does not know, or no caster, is refused by code" {
              let unknown =
                  Mechanics.run
                      (Rng.fixedRolls [ 1 ])
                      wolfHostile
                      [ cast "wren" "Wren heals Bram" "cure-wounds" [ "bram" ] ]

              Expect.stringContains (refusal unknown |> Option.defaultValue "") "does not know" "Wren"

              let fighter =
                  Mechanics.run
                      (Rng.fixedRolls [ 1 ])
                      wolfHostile
                      [ cast "bram" "Bram burns the wolf" "fire-bolt" [ "wolf" ] ]

              Expect.equal (refusal fighter) (Some "no Fire Bolt is cast: Bram casts no spells") "Bram"
          }

          test "a harmful spell is never turned on a companion" {
              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 15; 7 ])
                      wolfHostile
                      [ cast "wren" "Wren hurls fire at Bram" "fire-bolt" [ "bram" ] ]

              Expect.equal
                  (refusal outcome)
                  (Some "no Fire Bolt is cast: Wren will not turn a spell on Bram, a companion")
                  "named"

              Expect.isEmpty outcome.Events "nothing spent"

              // Not named, he was only the one whom the answer had to pick (docs/design/nobody-here.md).
              let forced =
                  Mechanics.run
                      (Rng.fixedRolls [ 15; 7 ])
                      wolfHostile
                      [ cast "wren" "Wren hurls fire" "fire-bolt" [ "bram" ] ]

              Expect.equal
                  (refusal forced)
                  (Some "no Fire Bolt is cast: nobody here is its target (Wren hurls fire)")
                  "not named"

              Expect.isEmpty forced.Events "nothing spent"
          }

          test "someone not hostile must be named to be harmed; named, they turn hostile" {
              let unnamed =
                  Mechanics.run
                      (Rng.fixedRolls [ 15; 7 ])
                      casters
                      [ cast "wren" "Wren hurls fire" "fire-bolt" [ "wolf" ] ]

              Expect.equal
                  (refusal unnamed)
                  (Some "no Fire Bolt is cast: nobody here is its target (Wren hurls fire)")
                  "unnamed"

              let named =
                  Mechanics.run
                      (Rng.fixedRolls [ 15; 7 ])
                      casters
                      [ cast "wren" "Wren hurls fire at the wolf" "fire-bolt" [ "wolf" ] ]

              Expect.isNone (refusal named) "named"
              Expect.equal named.World.Characters[wolfId].Attitude Hostile "provoked"
          }

          test "a harmful spell with no target is aimed at a thing: the slot is spent, nothing rolls, no fight" {
              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 1 ])
                      casters
                      [ cast "wren" "Wren sets the crate alight" "burning-hands" [] ]

              Expect.equal outcome.Rolls [ Unrolled wrenId ] "no d20, no damage"

              Expect.equal
                  outcome.World.Characters[wrenId].Resources[Spellcasting.slotPool 1].Current
                  (casters.Characters[wrenId].Resources[Spellcasting.slotPool 1].Current - 1)
                  "a level 1 slot spent"

              Expect.isEmpty outcome.Attacked "nobody attacked"

              Expect.isEmpty
                  (Combat.partyAttacks 1UL 1 casters [ cast "wren" "Wren sets the crate alight" "burning-hands" [] ])
                  "no fight starts"
          }

          test "a healing spell still needs a target" {
              let outcome = Mechanics.run (Rng.fixedRolls [ 3 ]) casters [ cast "cora" "Cora heals" "cure-wounds" [] ]

              Expect.equal (refusal outcome) (Some "no Cure Wounds is cast: Cure Wounds needs a target") ""
          }

          test "a healing spell needs no hostile target" {
              let bramHere = casters.Characters[CharacterId "bram"]

              let hurt =
                  { casters with
                      Characters =
                          casters.Characters.Add(
                              bramHere.Id,
                              { bramHere with
                                  Hp = { bramHere.Hp with Current = 7 } }
                          ) }

              let outcome =
                  Mechanics.run (Rng.fixedRolls [ 3 ]) hurt [ cast "cora" "Cora tends Bram" "cure-wounds" [ "bram" ] ]

              Expect.equal outcome.Rolls [ Unrolled(CharacterId "cora") ] ""
              Expect.isGreaterThan outcome.World.Characters[CharacterId "bram"].Hp.Current 7 "healed"
          }

          test "a cast whose own slots are spent uses the lowest higher slot left (#160)" {
              let coraId = CharacterId "cora"

              let upOnly =
                  Evolve.fold
                      (hurtBy 20 "bram" casters)
                      [ ResourceSet(coraId, Spellcasting.slotPool 1, 0)
                        ResourceGranted(
                            coraId,
                            Spellcasting.slotPool 2,
                            { Current = 2
                              Max = 2
                              Recharge = OnLongRest }
                        )
                        ResourceGranted(
                            coraId,
                            Spellcasting.slotPool 3,
                            { Current = 1
                              Max = 1
                              Recharge = OnLongRest }
                        ) ]

              let bramBefore = (who "bram" upOnly).Hp.Current

              let outcome =
                  Mechanics.run (Rng.fixedRolls [ 1 ]) upOnly [ cast "cora" "Cora heals Bram" "cure-wounds" [ "bram" ] ]

              Expect.isNone (refusal outcome) "cast, not refused"
              Expect.equal (slots "cora" (Spellcasting.slotPool 2) outcome.World) 1 "a level 2 slot spent"
              Expect.equal (slots "cora" (Spellcasting.slotPool 3) outcome.World) 1 "the level 3 slot kept"
              Expect.equal (who "bram" outcome.World).Hp.Current (bramBefore + 6) "upcast: 4d8 at 1 each + Wis 2"

              let noneLeft = Evolve.fold upOnly [ ResourceSet(coraId, Spellcasting.slotPool 2, 0) ]
              let _, after = castOk [ 1 ] noneLeft "cora" "cure-wounds" None [ "bram" ]
              Expect.equal (slots "cora" (Spellcasting.slotPool 3) after) 0 "then level 3"

              let allSpent = Evolve.fold noneLeft [ ResourceSet(coraId, Spellcasting.slotPool 3, 0) ]
              refused [ 1 ] allSpent "cora" "cure-wounds" None [ "bram" ] "no level 1 spell slot left"
          }

          test "a harmful cast names its first target for the named-target check; a heal names none" {
              Expect.equal
                  (Targets.aimedAt (ActionKind.Cast(SpellId "burning-hands", [ wolfId; CharacterId "bandit" ])))
                  (Some wolfId)
                  "harmful"

              Expect.isNone (Targets.aimedAt (ActionKind.Cast(SpellId "cure-wounds", [ wolfId ]))) "healing"
          }

          test "a harmful cast starts a fight like an attack" {
              Expect.equal
                  (Combat.partyAttacks
                      1UL
                      1
                      wolfHostile
                      [ cast "cora" "Cora calls flame on the wolf" "sacred-flame" [ "wolf" ] ])
                  [ wolfId, Near ]
                  "a save spell, no attack roll"
          }

          test "slot pools are spent by casting, never by an op" {
              let _, _, rejected =
                  Decide.applyOps (ctx [ 1 ]) casters [ SpendResource(wrenId, Spellcasting.slotPool 1, 1) ]

              Expect.equal rejected.Length 1 "refused"
          } ]

// ---------- a cast on a round page (#119) ----------

let private castRound =
    Evolve.fold
        wolfHostile
        [ FightBegan
              { Round = 1
                Order =
                  [ { Id = wrenId
                      Side = PartySide
                      Initiative = 15
                      Zone = None }
                    { Id = CharacterId "cora"
                      Side = PartySide
                      Initiative = 12
                      Zone = None }
                    { Id = wolfId
                      Side = FoeSide
                      Initiative = 5
                      Zone = Some Near } ]
                Timers = []
                StartedOnPage = 2
                Fled = None
                Edges = None } ]

let private roundWith (rolls: (CharacterId * int list) list) orders =
    let streams = rolls |> Map.ofList |> Map.map (fun _ values -> Rng.fixedRolls values)
    Round.round (fun id -> streams[id]) Set.empty castRound orders

[<Tests>]
let castInARound =
    testList
        "a cast on a round page (#119)"
        [ test "a fire bolt in the round is rolled from the caster's stream" {
              let outcome =
                  roundWith
                      [ wrenId, [ 15; 7 ]; CharacterId "cora", [ 1 ]; wolfId, [ 1 ] ]
                      [ cast "wren" "Wren hurls fire at the wolf" "fire-bolt" [ "wolf" ]
                        { Actor = CharacterId "cora"
                          Intent = "Cora guards"
                          Kind = Dodge "guards" }
                        { Actor = wolfId
                          Intent = "the wolf waits"
                          Kind = Dodge "waits" } ]

              Expect.exists
                  outcome.Rolls
                  (function
                  | Attacked(attacker, target, "Fire Bolt", _, _, true, _, _) -> attacker = wrenId && target = wolfId
                  | _ -> false)
                  "the spell attack"
          }

          test "a harmful spell on an ally in the fight is refused" {
              let outcome =
                  roundWith
                      [ wrenId, [ 15; 7 ]; CharacterId "cora", [ 1 ]; wolfId, [ 1 ] ]
                      [ cast "wren" "Wren hurls fire at Cora" "fire-bolt" [ "cora" ]
                        { Actor = wolfId
                          Intent = "the wolf waits"
                          Kind = Dodge "waits" } ]

              Expect.contains
                  outcome.Rolls
                  (Refused(wrenId, "no Fire Bolt is cast: Wren will not turn a spell on Cora, a companion"))
                  ""
          }

          test "a harmful spell at a foe who fell earlier in the round finds no other: the turn is skipped" {
              let weak =
                  { castRound with
                      Characters =
                          castRound.Characters.Change(
                              wolfId,
                              Option.map (fun wolf ->
                                  { wolf with
                                      Hp = { wolf.Hp with Current = 1 } })
                          ) }

              let streams = Map.ofList [ wrenId, Rng.fixedRolls [ 15; 7 ]; CharacterId "cora", Rng.fixedRolls [ 1 ] ]

              let outcome =
                  Round.round
                      (fun id -> streams[id])
                      Set.empty
                      weak
                      [ cast "wren" "Wren hurls fire at the wolf" "fire-bolt" [ "wolf" ]
                        cast "cora" "Cora calls flame on the wolf" "sacred-flame" [ "wolf" ] ]

              Expect.contains outcome.Rolls (Skipped(CharacterId "cora", "no foe left standing")) "not refused"
          }

          test "a harmful spell at several foes drops the one who fell earlier in the round and hits the rest (#161)" {
              let banditId = CharacterId "bandit"
              let coraId = CharacterId "cora"

              let twoFoes =
                  Evolve.fold
                      wolfHostile
                      [ AttitudeChanged(banditId, Hostile)
                        FightBegan
                            { Round = 1
                              Order =
                                [ { Id = coraId
                                    Side = PartySide
                                    Initiative = 16
                                    Zone = None }
                                  { Id = wrenId
                                    Side = PartySide
                                    Initiative = 15
                                    Zone = None }
                                  { Id = wolfId
                                    Side = FoeSide
                                    Initiative = 5
                                    Zone = Some Near }
                                  { Id = banditId
                                    Side = FoeSide
                                    Initiative = 4
                                    Zone = Some Near } ]
                              Timers = []
                              StartedOnPage = 2
                              Fled = None
                              Edges = None } ]

              let weak =
                  { twoFoes with
                      Characters =
                          twoFoes.Characters.Change(
                              wolfId,
                              Option.map (fun wolf ->
                                  { wolf with
                                      Hp = { wolf.Hp with Current = 1 } })
                          ) }

              let streams = Map.ofList [ coraId, Rng.fixedRolls [ 1 ]; wrenId, Rng.fixedRolls [ 1 ] ]

              let outcome =
                  Round.round
                      (fun id -> streams[id])
                      Set.empty
                      weak
                      [ cast "cora" "Cora calls flame on the wolf" "sacred-flame" [ "wolf" ]
                        cast "wren" "Wren looses darts at the wolf and the bandit" "magic-missile" [ "wolf"; "bandit" ] ]

              Expect.equal outcome.World.Characters[wolfId].Life Dead "Cora's flame killed the wolf first"

              Expect.isFalse
                  (outcome.Rolls
                   |> List.exists (function
                       | Refused(actor, _) -> actor = wrenId
                       | _ -> false))
                  "Wren's cast is not refused"

              Expect.exists
                  outcome.Events
                  (function
                  | Damaged(target, _, _, "Wren's Magic Missile", _) -> target = banditId
                  | _ -> false)
                  "the bandit is hit"

              Expect.isLessThan
                  outcome.World.Characters[banditId].Hp.Current
                  weak.Characters[banditId].Hp.Current
                  "the bandit is hurt"
          } ]

[<Tests>]
let offered =
    let offeredFor input = Spellcasting.offeredCasters casters input casters.Party |> List.map Id.character

    testList
        "whose spells the Interpreter is offered (#119)"
        [ test "words that ask for no magic offer nobody, so the schema and prompt stay as before casts" {
              for input in
                  [ "Bram climbs the slick wall."
                    "Wren bows to the harbourmaster and asks about the missing bell."
                    "Cora rings the bell she is carrying."
                    "Wren sets fire to a crate of fish." ] do
                  Expect.isEmpty (offeredFor input) input
          }

          test "a spell named for a caster who does not know it offers nobody" {
              Expect.isEmpty (offeredFor "Bram shelters behind his shield of faith.") "Bram knows no spells"
              Expect.isEmpty (offeredFor "Wren conjures a little sanctuary.") "Sanctuary is not Wren's"
          }

          test "a caster's own spell, or a cast word, offers the named casters" {
              Expect.equal (offeredFor "Wren flicks a firebolt at the wolf.") [ "wren" ] "run-together name"
              Expect.equal (offeredFor "Bram holds the door while Cora casts bless.") [ "cora" ] "Bram knows none"
              Expect.equal (offeredFor "Cora prays for a healing spell.") [ "cora" ] "a spell word"
          }

          test "a spell with an everyday name is offered by a cast word, not by its name alone (#404)" {
              let knowing =
                  Evolve.evolve
                      casters
                      (SpellsSet(CharacterId "wren", Set [ "entangle"; "heroism"; "speak-with-animals"; "fire-bolt" ]))

              let offered input = Spellcasting.offeredCasters knowing input knowing.Party |> List.map Id.character

              for input in
                  [ "Wren wishes she could speak with animals."
                    "Roots entangle Wren's foot."
                    "Wren tells of old heroism." ] do
                  Expect.isEmpty (offered input) input

              for input in
                  [ "Wren casts speak with animals."; "Wren uses her entangle spell."; "Wren flicks a firebolt." ] do
                  Expect.equal (offered input) [ "wren" ] input
          }

          test "a spell that the words give to nobody is offered for those who know it" {
              for input in
                  [ "Bless us all while Bram holds the door."
                    "Bless him while Bram holds the door."
                    "Cast bless on Bram and the rest of us!"
                    "While Bram holds the door, bless us all."
                    "Bram holds the door while the rest of us get a bless."
                    "Bram holds the door and I cast bless."
                    "Bram holds the door. Bless us all!"
                    "Bless us all while Wren keeps watch."
                    "Heal Bram with cure wounds."
                    "Give Bram a bless."
                    "Heal her with cure wounds while Bram holds the door." ] do
                  Expect.equal (offeredFor input) [ "cora" ] input
          }

          test "a spell that the words give to a named member is offered for nobody else" {
              for input in
                  [ "Bram casts bless."
                    "Bram holds the door and casts bless."
                    "Bram holds the door while casting bless."
                    "Bram holds the door while he casts bless."
                    "While Bram holds the door, he casts bless."
                    "Bram draws his sword. He casts bless."
                    "Have Bram cast bless."
                    "Tell Bram to cast bless on us."
                    "Now Bram gives us a bless."
                    "Bram with a bless on his lips holds the door."
                    "Bram climbs up by the light of the moon."
                    "Light the way while Bram climbs." ] do
                  Expect.isEmpty (offeredFor input) input

              Expect.equal
                  (offeredFor "Cora casts bless while Wren keeps watch.")
                  [ "wren"; "cora" ]
                  "as before: a cast word, two casters"

              let upright = casters.Party |> List.filter ((<>) (CharacterId "bram"))

              Expect.isEmpty
                  (Spellcasting.offeredCasters casters "Bram gives us a bless while Vale shoots." upright)
                  "Bram is down, and it is still his"

              Expect.equal
                  (offeredFor "Cora gives us her bless while Bram holds the door.")
                  [ "cora" ]
                  "the one who has it"
          }

          test "a cast word naming nobody offers every caster; a named non-caster offers nobody" {
              Expect.equal (offeredFor "We cast every spell we have.") [ "wren"; "cora"; "vale" ] "the casters"
              Expect.isEmpty (offeredFor "Bram casts fireball at the wolf.") "Bram casts nothing"
          }

          test "quoted words are a character speaking, not an order" {
              Expect.isEmpty (offeredFor "Bram shouts \"cast something, Wren!\"") "only Bram, outside the quote"
          } ]

// ---------- a cast the Interpreter missed (#333) ----------

/// The party of casters with the bandit's feelings about them.
let private bandits attitude = Evolve.fold casters [ AttitudeChanged(CharacterId "bandit", attitude) ]

/// The spells the cast question asks about for one act.
let private askedFor world input (action: PlannedAction) =
    CastChoice.missedCasts world input [ action ] |> List.map (fun (_, spell) -> spell.Key)

let private easy actor intent =
    { Actor = CharacterId actor
      Intent = intent
      Kind = Check("making things better", SkillCheck Religion, Easy, Normal, None) }

[<Tests>]
let missedCasts =
    testList
        "a cast the Interpreter missed (#333)"
        [ test "asked when the words name a spell the acting member knows, in any wording" {
              let asked input actor = askedFor casters input (easy actor "acts")

              for input, actor, expected in
                  [ "Cora casts cure wounds on Bram.", "cora", [ "cure-wounds" ]
                    "Cora kneels and, humming, does her Cure Wounds.", "cora", [ "cure-wounds" ]
                    "Wren flicks a firebolt at the wolf.", "wren", [ "fire-bolt" ]
                    "Cora searches by the light of a lantern.", "cora", [ "light" ]
                    "Bram casts cure wounds on Cora.", "bram", []
                    "Cora casts sanctuary on Bram.", "cora", []
                    "Cora prays over Bram and heals him.", "cora", []
                    "Cora says \"I will cast cure wounds on you.\"", "cora", [] ] do
                  Expect.equal (asked input actor) expected input
          }

          test "a refusal that says the hero has not a spell they know is asked about (#588)" {
              let asked input reason =
                  askedFor
                      casters
                      input
                      { easy "cora" "Cora knits the flesh together" with
                          Kind = Impossible reason }

              let words = "Cora mends his knee with Cure Wounds."
              Expect.equal (asked words "Cora does not have the Cure Wounds spell") [ "cure-wounds" ] "she has it"
              Expect.isEmpty (asked words "she has already used her action") "another reason"
              Expect.isEmpty (asked "Cora casts sanctuary." "Cora does not know Sanctuary") "she has it not"
          }

          test "not asked for a cast, a feature or a rest, nor for a spell already cast on the page" {
              let input = "Cora casts cure wounds on Bram."
              let act kind = { easy "cora" "acts" with Kind = kind }

              for kind in
                  [ ActionKind.Cast(SpellId "bless", [])
                    UseFeature(FeatureId "divine-spark", None)
                    TakeRest ShortRest ] do
                  Expect.isEmpty (askedFor casters input (act kind)) $"%A{kind}"

              let cure = ActionKind.Cast(SpellId "cure-wounds", [ CharacterId "bram" ])
              let both first = CastChoice.missedCasts casters input [ first; act (NoRoll "easy") ]
              Expect.isEmpty (both (act cure)) "already cast"

              Expect.isNonEmpty
                  (both
                      { act cure with
                          Actor = CharacterId "wren" })
                  "by somebody else"
          }

          test "settled: a slot is spent and the spell's dice heal; its second Heal is dropped; no slot, no heal" {
              let hurt = hurtBy 6 "bram" casters
              let bram = CharacterId "bram"

              let play current =
                  [ CastChoice.settle current "" "" (spell "cure-wounds") [ bram ] (easy "cora" "Cora mends him") ]
                  |> Mechanics.run (Rng.fixedRolls [ 1; 1 ]) current

              let played = play hurt
              Expect.equal (slots "cora" "spell-slots-1" played.World) (slots "cora" "spell-slots-1" hurt - 1) "slot"
              Expect.equal (who "bram" played.World).Hp.Current ((who "bram" hurt).Hp.Current + 4) "2d8 (1, 1) + Wis 2"

              let anselm = Heal(bram, "Brother Anselm binds the cut", Light)

              let kept, dropped =
                  Rulings.dropApplied played.World played.Events [] [ Heal(bram, "Cora's Cure Wounds", Light); anselm ]

              Expect.equal kept [ anselm ] "only the spell's own heal goes"
              Expect.equal dropped.Length 1 "dropped"

              let spent = Evolve.fold hurt [ ResourceSet(CharacterId "cora", "spell-slots-1", 0) ] |> play
              Expect.equal (who "bram" spent.World).Hp (who "bram" hurt).Hp "nobody is healed"

              match spent.Rolls with
              | [ Refused(_, reason) ] -> Expect.stringContains reason "no level 1 spell slot left" ""
              | other -> failtestf "expected a refusal, got %A" other
          }

          test "a cast stands in only for the acts a missed cast is written as" {
              let asked input kind =
                  askedFor
                      casters
                      input
                      { easy "cora" "Cora acts" with
                          Kind = kind }

              let check skill difficulty = Check("ordinary", SkillCheck skill, difficulty, Normal, None)
              let blow = Attack(CharacterId "bandit", None)
              let light, cure = "Cora casts light.", "Cora casts cure wounds on Bram."

              for input, kind, expected in
                  [ light, check Arcana Easy, [ "light" ]
                    light, check Religion VeryEasy, [ "light" ]
                    light, check Medicine Easy, [ "light" ]
                    light, check SleightOfHand Easy, [ "light" ]
                    light, check SleightOfHand Medium, []
                    cure, check Medicine Easy, [ "cure-wounds" ]
                    light, check Perception Easy, [ "light" ]
                    light, Impossible "no", [ "light" ]
                    "Cora works her light.", Impossible "no", []
                    light, Dodge "on guard", []
                    light, Check("ordinary", AbilityCheck Wisdom, Easy, Normal, None), [ "light" ]
                    light, Check("ordinary", SavingThrow Wisdom, Easy, Normal, None), [ "light" ]
                    light, check Perception Medium, [ "light" ]
                    light, check Athletics Medium, []
                    "I cast my light over the door.", check Perception Easy, [ "light" ]
                    "Bram waits. Cora casts light.", check Perception Easy, [ "light" ]
                    "Wren casts light, and Cora listens.", check Perception Easy, []
                    "After casting light, Cora listens.", check Perception Easy, []
                    "Cora searches by the light of a lantern.", check Perception Easy, []
                    light, check Religion Medium, [ "light" ]
                    "Cora reads by the light.", check Religion Medium, []
                    "Cora casts sacred flame at him.", blow, [ "sacred-flame" ]
                    "Cora casts sacred flame at him.",
                    Check("the flame", AbilityCheck Dexterity, Medium, Normal, None),
                    [ "sacred-flame" ]
                    "Cora casts sacred flame at him.",
                    Check("the door", AbilityCheck Strength, Medium, Normal, None),
                    []
                    light, blow, [ "light" ]
                    "Cora lays a bless on Bram.", blow, [ "bless" ]
                    "Cora lays a bless on Bram.", check Persuasion Hard, [ "bless" ]
                    "Cora lays a bless on Bram.", check Acrobatics Hard, []
                    "Bram fights on with the bless on him, and Cora waits.", check Persuasion Hard, []
                    "Cora casts bless on Bram.",
                    Contest(SkillCheck Deception, CharacterId "bandit", SkillCheck Insight),
                    [ "bless" ] ] do
                  Expect.equal (asked input kind) expected $"{input} %A{kind}"
          }

          test "a Nature or Animal Handling check may be a missed cast of a spell with an everyday name (#404)" {
              let knowing = Evolve.evolve casters (SpellsSet(CharacterId "cora", Set [ "entangle"; "bless" ]))

              let asked skill difficulty =
                  askedFor
                      knowing
                      "Cora uses Entangle and hopes for a bless."
                      { easy "cora" "Cora acts" with
                          Kind = Check("ordinary", SkillCheck skill, difficulty, Normal, None) }

              for skill, difficulty in [ Nature, Medium; AnimalHandling, Easy ] do
                  Expect.equal (asked skill difficulty) [ "bless"; "entangle" ] $"%A{skill}"

              Expect.equal (asked Nature Hard) [ "bless" ] "a hard check is no Entangle"
              Expect.equal (asked Survival Easy) [ "bless" ] "another skill only when the words say 'casts'"
          }

          test "not asked about an act that drinks a potion, unless the spell heals; nor about stabilising" {
              let potion: Item =
                  { Id = ItemId "potion-of-healing"
                    Name = "Potion of Healing"
                    Kind = Gear
                    Description = ""
                    Holder = HeldBy(CharacterId "cora")
                    Tags = Set.empty
                    Quantity = 1 }

              let holding = Evolve.fold casters [ ItemCreated potion ]

              let drinks =
                  { easy "cora" "Cora drinks her potion and prays" with
                      Kind = NoRoll "easy" }

              Expect.isSome (Rulings.drinkAsked holding drinks) "the drink question's act"
              let asked = askedFor holding
              Expect.isEmpty (asked "Cora drinks her potion of healing and casts bless on herself." drinks) "kept"
              Expect.isNonEmpty (askedFor casters "Cora prays and casts bless on herself." drinks) "no potion held"
              Expect.isNonEmpty (asked "Cora casts cure wounds, not the potion." drinks) "a spell that heals"
          }

          test "not asked for a spell the member holds already" {
              let holding =
                  { casters with
                      Characters =
                          casters.Characters
                          |> Map.change
                              (CharacterId "cora")
                              (Option.map (fun cora ->
                                  { cora with
                                      Concentration =
                                          Some
                                              { Spell = "bless"
                                                Until = None
                                                EndsAfterRound = None
                                                Holds = [] } })) }

              let asked world = askedFor world "With bless still on them, Cora leads on." (easy "cora" "leads")

              Expect.isNonEmpty (asked casters) "not held"
              Expect.isEmpty (asked holding) "held"

              Expect.isNonEmpty
                  (askedFor holding "Cora casts bless on Bram again." (easy "cora" "prays"))
                  "held, and cast anew"
          }

          test "settled: in doubt the act stays as it was" {
              let bandit = CharacterId "bandit"

              let peaceful = bandits Indifferent

              let settled world input key targets =
                  CastChoice.settle world "" input (spell key) targets (easy "cora" "Cora prays")

              let stays world input key targets =
                  Expect.equal (settled world input key targets) (easy "cora" "Cora prays") $"{key}: {input}"

              stays casters "Cora casts cure wounds on the boy." "cure-wounds" []
              stays peaceful "Cora casts fire bolt at the thief." "fire-bolt" [ bandit ]
              stays peaceful "Cora sends a hex at the thing that scrapes." "hex" [ bandit ]
              let cursed = "Cora casts hex on " + (who "bandit" casters).Name
              Expect.isTrue (settled peaceful cursed "hex" [ bandit ]).Kind.IsCast "a curse on somebody named"

              Expect.equal
                  (settled casters "Cora casts light on her shield." "light" []).Kind
                  (ActionKind.Cast(SpellId "light", []))
                  "a cantrip on a thing"

              Expect.equal
                  (settled casters "Cora casts magic missile at the pots." "magic-missile" []).Kind
                  (ActionKind.Cast(SpellId "magic-missile", []))
                  "a slot spent on a thing"

              let named = "Cora casts fire bolt at " + (who "bandit" casters).Name
              Expect.isTrue (settled peaceful named "fire-bolt" [ bandit ]).Kind.IsCast "somebody the words name"

              // The named-target check: a foe here, but the words aim at a goblin that is not.
              stays (bandits Hostile) "Cora casts fire bolt at the goblin." "fire-bolt" [ bandit ]

              Expect.isTrue
                  (settled (bandits Hostile) "Cora casts fire bolt at him." "fire-bolt" [ bandit ]).Kind.IsCast
                  "a foe, with nobody else named"

              let asleep = "Cora casts sleep on " + (who "bandit" casters).Name
              stays (bandits Friendly) asleep "sleep" [ bandit ]
              stays casters "Cora casts sleep on Bram." "sleep" [ CharacterId "bram" ]

              Expect.isTrue
                  (settled (bandits Hostile) asleep "sleep" [ bandit ]).Kind.IsCast
                  "a foe may be put to sleep"
          }

          test "settled: an attack on a foe stays, unless the cast is on a foe" {
              let bandit = CharacterId "bandit"

              let blow =
                  { easy "wren" "Wren attacks" with
                      Kind = Attack(bandit, None) }

              let settled targets =
                  (CastChoice.settle (bandits Hostile) "" "Wren casts fire bolt." (spell "fire-bolt") targets blow).Kind

              Expect.equal (settled []) blow.Kind "on a thing"
              Expect.equal (settled [ CharacterId "wren" ]) blow.Kind "on herself"
              Expect.equal (settled [ bandit ]) (ActionKind.Cast(SpellId "fire-bolt", [ bandit ])) "on the foe"
          } ]

/// A caster of the party who also knows these spells, with slots enough.
let private knowing name spells current =
    Evolve.fold
        current
        [ SpellsSet(CharacterId name, Set.ofList spells)
          for level in 1..3 do
              ResourceGranted(
                  CharacterId name,
                  Spellcasting.slotPool level,
                  { Current = 4
                    Max = 4
                    Recharge = OnLongRest }
              ) ]

let private strikeAt (current: World) actor target weapon rolls =
    Expect.wantOk
        (Mechanics.strike (Rng.fixedRolls rolls) current (who actor current) (who target current) weapon [])
        "a blow"

[<Tests>]
let numbers =
    testList
        "spells that change numbers (#610)"
        [ test "Shield of Faith, Barkskin and Mage Armor change the Armour Class, for as long as they last" {
              let armour name (current: World) = Checks.armorClass current (who name current)
              let ready = casters |> knowing "cora" [ "shield-of-faith"; "barkskin"; "bless" ]
              let bram = armour "bram" ready
              let _, shielded = castOk [] ready "cora" "shield-of-faith" None [ "bram" ]
              Expect.equal (armour "bram" shielded) (bram + 2) "two more"
              let _, blessed = castOk [] shielded "cora" "bless" None []
              Expect.equal (armour "bram" blessed) bram "gone with the Concentration"

              let _, bark = castOk [] ready "cora" "barkskin" None [ "wren" ]
              Expect.equal (armour "wren" bark) 17 "17 at least"

              let _, dressed = castOk [] casters "wren" "mage-armor" None []
              Expect.equal (armour "wren" dressed) (armour "wren" casters + 3) "13 and Dexterity"
              let later = Evolve.fold dressed (Clock.advanceTime dressed 480)
              Expect.equal (armour "wren" later) (armour "wren" casters) "eight hours"
          }

          test "Bless adds a d4 to an attack and a save, Guidance to a check" {
              let ready = casters |> knowing "cora" [ "guidance"; "bless" ]
              let _, blessed = castOk [] ready "cora" "bless" None [ "bram" ]

              let modifier rolls current =
                  match strikeAt current "bram" "wolf" None rolls with
                  | Attacked(_, _, _, roll, _, _, _, _), _ -> roll.Modifier
                  | other -> failtestf "no blow: %A" other

              Expect.equal (modifier [ 3; 2 ] blessed) (modifier [ 2 ] ready + 3) "the attack"

              let total rolls current kind =
                  (Checks.test (Rng.fixedRolls rolls) current (who "bram" current) kind Normal).Total

              Expect.equal
                  (total [ 4; 10 ] blessed (SavingThrow Wisdom))
                  (total [ 10 ] ready (SavingThrow Wisdom) + 4)
                  "the save"

              let _, guided = castOk [] ready "cora" "guidance" None [ "bram" ]

              Expect.equal
                  (total [ 4; 10 ] guided (SkillCheck Athletics))
                  (total [ 10 ] ready (SkillCheck Athletics) + 4)
                  "the check"
          }

          test "Hex and Hunter's Mark: 1d6 more on the marked one, and on the next when it has fallen" {
              let ready = casters |> knowing "vale" [ "hex"; "eldritch-blast" ]
              let _, hexed = castOk [] ready "vale" "hex" None [ "wolf" ]
              let mark = Spelled("hex", CharacterId "vale")

              let harm target rolls (current: World) =
                  let _, after = castOk rolls current "vale" "eldritch-blast" None [ target ]
                  (who target current).Hp.Current - (who target after).Hp.Current, after

              Expect.equal (fst (harm "wolf" [ 15; 2; 3 ] hexed)) 5 "2 and 3"
              Expect.equal (fst (harm "bandit" [ 15; 2 ] hexed)) 2 "not on another"

              let fallen = Evolve.fold hexed [ LifeChanged(CharacterId "wolf", Dead) ]
              let dealt, moved = harm "bandit" [ 15; 2; 3 ] fallen
              Expect.equal dealt 5 "the next one hit"
              Expect.isTrue (Active.has mark (who "bandit" moved)) "marked now"
              Expect.isFalse (Active.has mark (who "wolf" moved)) "one at a time"

              match strikeAt hexed "vale" "wolf" None [ 15; 3 ] with
              | Attacked(_, _, _, _, _, true, _, damage), _ -> Expect.isGreaterThan damage 2 "a blow too"
              | other -> failtestf "no hit: %A" other
          }

          test "Faerie Fire, Aid, Heroism and Lesser Restoration do what they say" {
              let ready = casters |> knowing "cora" [ "faerie-fire"; "aid"; "heroism"; "lesser-restoration" ]

              let _, lit = castOk [ 1; 20 ] ready "cora" "faerie-fire" None [ "wolf"; "bandit" ]
              Expect.isTrue (Active.isUnder "faerie-fire" (who "wolf" lit)) "outlined"
              Expect.isFalse (Active.isUnder "faerie-fire" (who "bandit" lit)) "saved"

              match strikeAt lit "bram" "wolf" None [ 2; 3 ] with
              | Attacked(_, _, _, roll, _, _, _, _), _ -> Expect.equal roll.Advantage Advantage "easy to hit"
              | other -> failtestf "no blow: %A" other

              let fallen =
                  Evolve.fold ready (Harm.damage (who "bram" ready) (who "bram" ready).Hp.Current Slashing "a blow")

              let _, aided = castOk [] fallen "cora" "aid" None [ "bram"; "wren" ]
              Expect.equal ((who "bram" aided).Life, (who "bram" aided).Hp.Current) (Alive, 5) "up again"
              Expect.equal (who "wren" aided).Hp.Temp 5 "five more"

              let _, brave = castOk [] ready "cora" "heroism" None [ "bram" ]
              Expect.equal (who "bram" brave).Hp.Temp 2 "the Wisdom modifier"
              let _, still = castOk [] fallen "cora" "heroism" None [ "bram" ]
              Expect.equal (who "bram" still).Life Down "it wakes nobody"
              let slept = Evolve.fold aided (Rest.rest (Rng.fixedRolls []) aided LongRest)
              Expect.equal (who "wren" slept).Hp.Temp 0 "gone after the night"

              let blind = Evolve.fold ready [ ConditionAdded(CharacterId "bram", Blinded, None) ]
              let _, cured = castOk [] blind "cora" "lesser-restoration" None [ "bram" ]
              Expect.isFalse (has Blinded "bram" cured) "sees again"
              let _, unnamed = castOk [] blind "cora" "lesser-restoration" None []
              Expect.isFalse (has Blinded "bram" unnamed) "the one who is ill"
          } ]
