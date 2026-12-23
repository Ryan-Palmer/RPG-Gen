/// The attack question (#180): what it offers, and how its answer becomes the attack.
module RPGGen.Core.Tests.AttackChoiceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private tamId = CharacterId "old-tam"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

/// The fixture with the wolf hostile, plus a dead Scarred Wolf, a hidden Goblin Lookout and a Grey Wolf in the cave.
let private scene =
    let built, _ =
        apply
            world
            [ npc "Scarred Wolf" (Some "wolf")
              npc "Goblin Lookout" (Some "goblin-warrior")
              npc "Grey Wolf" (Some "wolf") ]

    let cave = world.Locations.Values |> Seq.find (fun place -> place.Name = "Ledge Cave")

    built
    |> update wolfId (fun character -> { character with Attitude = Hostile })
    |> update (CharacterId "scarred-wolf") (fun character -> { character with Life = Dead })
    |> update (CharacterId "goblin-lookout") (fun character ->
        { character with
            Tags = character.Tags.Add "hidden" })
    |> update (CharacterId "grey-wolf") (fun character ->
        { character with
            Location = cave.Id
            Attitude = Hostile })

let private itemNamed (name: string) = scene.Items.Values |> Seq.find (fun item -> item.Name = name) |> _.Id

let private shortsword = itemNamed "Shortsword"
let private rope = itemNamed "Rope"

let private attack actor intent target weapon : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Attack(target, weapon) }

let private settled (action: PlannedAction) target weapon = (AttackChoice.settle scene action target weapon).Kind

let private gull = attack miraId "Mira hurls a stone at the nearest gull" miraId (Some shortsword)

/// One order's odds of the blow question: this share for THING, the rest for SOMEONE.
let private blow (thing: float) = Some(Map [ AttackChoice.AtThing, thing; AttackChoice.AtSomeone, 1.0 - thing ])

[<Tests>]
let tests =
    testList
        "the attack question (#180)"
        [ test "it offers everyone here who is alive and not hidden, companions too, never the attacker" {
              let offered = AttackChoice.offeredTargets scene (mira' scene) |> List.map _.Id
              Expect.equal offered [ bramId; tamId; wolfId ] "sorted by id; no Mira, no dead, hidden or absent wolf"
          }

          test "it offers the attacker's own weapons only" {
              Expect.equal
                  (AttackChoice.offeredWeapons scene (mira' scene) |> List.map _.Id)
                  [ shortsword ]
                  "Mira's shortsword: not her armour or rope, not Bram's longsword"
          }

          test "it is asked for a party member's attack only" {
              Expect.isTrue (AttackChoice.asks scene gull) "Mira's attack"

              Expect.isFalse (AttackChoice.asks scene (attack wolfId "the wolf bites Mira" miraId None)) "a non-member"

              Expect.isFalse
                  (AttackChoice.asks
                      scene
                      { gull with
                          Kind = NoRoll "looks around" })
                  "not an attack"
          }

          test "NOBODY on an attack the Interpreter aimed at the attacker is refused with a true reason" {
              Expect.equal
                  (settled gull AttackChoice.Nobody AttackChoice.Improvised)
                  (Impossible(AttackChoice.nobodyReason gull.Intent))
                  "the gull"
          }

          test "NOBODY on an attack aimed at a companion, or at someone here not hostile and not named, is refused" {
              let atBram = attack miraId "Mira shoots at shadows" bramId None
              Expect.isTrue (settled atBram AttackChoice.Nobody AttackChoice.Unarmed).IsImpossible "a companion"

              let atTam = attack miraId "Mira shoots at shadows" tamId None
              Expect.isTrue (settled atTam AttackChoice.Nobody AttackChoice.Unarmed).IsImpossible "Old Tam, not named"
          }

          test "NOBODY keeps a lawful target, and one that code refuses for being away or dead" {
              let atWolf = attack miraId "Mira stabs the wolf" wolfId (Some shortsword)

              Expect.equal
                  (settled atWolf AttackChoice.Nobody (Id.item shortsword))
                  (Attack(wolfId, Some shortsword))
                  "a hostile wolf here stays"

              let atTam = attack miraId "Mira stabs Old Tam" tamId None
              Expect.equal (settled atTam AttackChoice.Nobody AttackChoice.Unarmed) (Attack(tamId, None)) "named"

              let away = attack miraId "Mira stabs the grey wolf" (CharacterId "grey-wolf") None

              Expect.equal
                  (settled away AttackChoice.Nobody AttackChoice.Unarmed)
                  (Attack(CharacterId "grey-wolf", None))
                  "elsewhere: Mechanics refuses it as before"

              let dead = attack miraId "Mira stabs the scarred wolf" (CharacterId "scarred-wolf") None

              Expect.equal
                  (settled dead AttackChoice.Nobody AttackChoice.Unarmed)
                  (Attack(CharacterId "scarred-wolf", None))
                  "dead: Mechanics refuses it as before"
          }

          test "a target answer turns a forced self-target onto the one asked" {
              Expect.equal (settled gull "wolf" AttackChoice.Unarmed) (Attack(wolfId, None)) "Mira to the wolf"
          }

          test "a target answer code would refuse never replaces the Interpreter's lawful one" {
              let atWolf = attack miraId "Mira stabs the wolf" wolfId (Some shortsword)

              Expect.equal (settled atWolf "bram" (Id.item shortsword)) (Attack(wolfId, Some shortsword)) "a companion"

              Expect.equal
                  (settled atWolf "old-tam" (Id.item shortsword))
                  (Attack(wolfId, Some shortsword))
                  "a bystander not named"
          }

          test "a target answer code would refuse is kept when the Interpreter's was no better" {
              Expect.equal (settled gull "bram" AttackChoice.Unarmed) (Attack(bramId, None)) "code refuses Bram"
          }

          test "a target answer not offered keeps the Interpreter's" {
              Expect.equal (settled gull "goblin-lookout" AttackChoice.Unarmed) (Attack(miraId, None)) "hidden"
          }

          test "the weapon answer: a held weapon, UNARMED, IMPROVISED" {
              let atWolf weapon = attack miraId "Mira strikes the wolf" wolfId weapon

              Expect.equal (settled (atWolf None) "wolf" (Id.item shortsword)) (Attack(wolfId, Some shortsword)) "own"
              Expect.equal (settled (atWolf (Some shortsword)) "wolf" AttackChoice.Unarmed) (Attack(wolfId, None)) ""

              Expect.equal
                  (settled (atWolf (Some rope)) "wolf" AttackChoice.Improvised)
                  (Attack(wolfId, Some rope))
                  "a held object that is not a weapon stays (Sheet.attackWith improvises with it)"

              Expect.equal
                  (settled (atWolf (Some shortsword)) "wolf" AttackChoice.Improvised)
                  (Attack(wolfId, None))
                  "a stone picked up is no item: unarmed numbers"

              let longsword = itemNamed "Longsword"

              Expect.equal
                  (settled (atWolf (Some longsword)) "wolf" "longsword-x")
                  (Attack(wolfId, Some longsword))
                  "an answer not offered keeps the Interpreter's weapon"
          }

          test "the named-target check, run again on the answer, refuses an absent creature the self-target hid (#132)" {
              // In the fixture (no lookout anywhere) "Mira stabs" names Mira, so her forced self-target passes the check;
              // the wolf the question may choose is not named, so the check refuses it.
              let input = "Mira stabs the goblin lookout."
              let hostile = world |> update wolfId (fun character -> { character with Attitude = Hostile })
              let forced = attack miraId "Mira stabs the goblin lookout" miraId None
              Expect.equal (Targets.refuseAbsent hostile "" input [ forced ]) [ forced ] "the self-target passes"

              let moved = AttackChoice.settle hostile forced "wolf" AttackChoice.Unarmed
              Expect.equal moved.Kind (Attack(wolfId, None)) "the question chose the wolf"

              Expect.isTrue
                  (Targets.refuseAbsent hostile "" input [ moved ] |> List.exactlyOne |> _.Kind.IsImpossible)
                  "refused"
          }

          test "code refuses an attack on the attacker" {
              let outcome = Mechanics.run (Rng.fixedRolls [ 10 ]) scene [ gull ]
              Expect.equal outcome.Rolls [ Refused(miraId, "Mira has no one here to attack") ] "no dice"
          }

          test "a refused blow is played unless both orders say SOMEONE (#314)" {
              let door = attack miraId "Mira stabs the boathouse door" miraId (Some shortsword)
              let refused = AttackChoice.settle scene door AttackChoice.Nobody (Id.item shortsword)
              Expect.isTrue refused.Kind.IsImpossible "refused before the question"
              let settled = AttackChoice.settleBlow scene door (Id.item shortsword) refused

              let played =
                  { door with
                      Kind = Check(AttackChoice.ThingReason, AbilityCheck Strength, Easy, Normal, None) }

              Expect.equal (settled [ blow 0.95; blow 0.9 ]) played "a thing"
              Expect.equal (settled [ blow 0.4; blow 0.1 ]) played "one order in doubt: an honest act is not refused"
              Expect.equal (settled [ blow 0.1; blow 0.15 ]) refused "somebody absent"
              Expect.equal (settled [ blow 0.9; None ]) refused "a call that failed changes nothing"
              Expect.equal (settled []) refused "no answer changes nothing"
          }

          test "a blow the enum forced onto a hostile creature is played only when both orders say THING (#314)" {
              let chest = attack miraId "Mira stabs at the chest" wolfId (Some shortsword)
              let kept = AttackChoice.settle scene chest AttackChoice.Nobody (Id.item shortsword)
              Expect.isTrue kept.Kind.IsAttack "the wolf stays the target before the question"
              let settled = AttackChoice.settleBlow scene chest (Id.item shortsword) kept

              Expect.isTrue (settled [ blow 0.95; blow 0.9 ]).Kind.IsCheck "a thing"
              Expect.equal (settled [ blow 0.95; blow 0.6 ]) kept "doubt never takes an attack away"
              Expect.equal (settled [ blow 0.05; blow 0.1 ]) kept "somebody"
              Expect.equal (settled [ blow 0.95; None ]) kept "a call that failed changes nothing"
          }

          test "a shot at a thing with a ranged weapon is a Dexterity check (#314)" {
              let longbow = ItemId "longbow"

              let armed =
                  { scene with
                      Items =
                          scene.Items.Add(
                              longbow,
                              { scene.Items[shortsword] with
                                  Id = longbow
                                  Name = "Longbow"
                                  Kind = Weapon "longbow" }
                          ) }

              let shot = attack miraId "Mira shoots the lamp" miraId None
              let refused = AttackChoice.settle armed shot AttackChoice.Nobody "longbow"

              Expect.equal
                  (AttackChoice.settleBlow armed shot "longbow" refused [ blow 0.9; blow 0.9 ]).Kind
                  (Check(AttackChoice.ThingReason, AbilityCheck Dexterity, Easy, Normal, None))
                  "Dexterity"
          } ]
