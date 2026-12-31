/// Whom a blow is meant for (docs/design/right-target.md), after pages of an evening played by hand.
module RPGGen.Core.Tests.RightTargetTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private raider = CharacterId "goblin-raider"
let private second = CharacterId "second-raider"
let private prisoner = CharacterId "shadowy-bandit"
let private thug = CharacterId "bandit-thug"
let private cave = LocationId "ledge-cave"

let private update id change (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private hostile (one: Character) = { one with Attitude = Hostile }

let private leftWith hp (one: Character) =
    { one with
        Hp = { one.Hp with Current = hp } }

let private dead (one: Character) = { leftWith 0 one with Life = Dead }
let private away (one: Character) = { one with Location = cave }

/// Two goblins with one name, a bandit whom the party has beaten and tied up, and a beaten thug who is an enemy again.
let private scene =
    let made, _ =
        apply
            world
            [ npc "Goblin Raider" (Some "bandit")
              npc "Second Raider" (Some "bandit")
              npcAs (Some Pronouns.He) "Shadowy Bandit" (Some "bandit")
              npcAs (Some Pronouns.He) "Bandit Thug" (Some "bandit") ]

    Evolve.fold made [ FoesPaid [ prisoner; thug ]; BoundSet(prisoner, true) ]
    |> update raider hostile
    |> update second (fun one ->
        { hostile one with
            Name = "Goblin Raider" })
    |> update prisoner (fun one ->
        { leftWith 1 one with
            Attitude = Indifferent })
    |> update thug (leftWith 1 >> hostile)
    // The fixture's wolf stands elsewhere, so that only these are here.
    |> update (CharacterId "wolf") away

let private act actor intent kind =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private settled world input kind = (RightTarget.settle world [] input [ act bram "Bram strikes" kind ]).Head.Kind

let private foesAway = scene |> update raider away |> update second away |> update thug away

[<Tests>]
let tests =
    testList
        "whom a blow is meant for"
        [ test "a living foe here goes before a dead or absent one of the same name" {
              for out in [ dead; away ] do
                  let world = scene |> update raider out
                  let line = "Bram shoots at a goblin."
                  Expect.equal (settled world line (Attack(raider, None))) (Attack(second, None)) "a blow"
                  let bolt who = Cast(SpellId "guiding-bolt", [ who ])
                  Expect.equal (settled world line (bolt raider)) (bolt second) "a spell"

              Expect.equal
                  (settled scene "Bram shoots at a goblin." (Attack(second, None)))
                  (Attack(second, None))
                  "one who stands here is kept"

              let world = scene |> update raider away
              let blow = [ act bram "Bram strikes" (Attack(raider, None)) ]
              Expect.equal (RightTarget.settle world [ raider ] "" blow) blow "a foe next door comes to the blow"
          }

          test "a free foe whom the words name goes before the prisoner, unless they mean the prisoner" {
              let at input = settled scene input (Attack(prisoner, None))
              Expect.equal (at "Bram cuts at the first bandit he meets.") (Attack(thug, None)) "the thug is a bandit"

              for input in
                  [ "Bram cuts the prisoner's throat."
                    "Bram kills the bandit he tied up."
                    "Bram kills Shadowy Bandit."
                    "Bram hits him." ] do
                  Expect.equal (at input) (Attack(prisoner, None)) input
          }

          test "nobody else is struck in place of somebody of another kind who is away" {
              let line = "Bram shoots the wolf."
              let wolf = Attack(CharacterId "wolf", None)
              Expect.equal (settled scene line wolf) wolf "no wolf here: it is refused"

              Expect.equal
                  (settled scene "Bram charges the hulking shape while Mira keeps the thug busy." wolf)
                  wolf
                  "the thug is for Mira"
          }

          test "a prisoner is struck only when the player's words or the question mean him" {
              let strikes input =
                  let blow = act bram "Bram strikes the first bandit" (Attack(prisoner, None))
                  AttackChoice.settle foesAway input blow "shadowy-bandit" AttackChoice.Unarmed

              let vague = "Bram charges up the stairs and cuts at the first bandit he meets."
              Expect.isTrue (strikes vague).Kind.IsImpossible "the only one here, and not meant"

              Expect.isSome
                  (AttackChoice.yieldedTarget
                      foesAway
                      vague
                      (act bram "Bram strikes the first bandit" (Attack(prisoner, None)))
                      "shadowy-bandit")
                  "the question is asked"

              Expect.isTrue (strikes "Bram kills Shadowy Bandit.").Kind.IsAttack "named by the player"
          }

          test "the attack question cannot turn a blow at somebody away onto the prisoner" {
              let blow = act bram "Bram shoots the fleeing bandit" (Attack(raider, None))

              let kept =
                  AttackChoice.settle foesAway "Bram shoots the bandit who bolted." blow "shadowy-bandit" "UNARMED"

              Expect.equal kept.Kind (Attack(raider, None)) "refused later: he is not here"
          }

          test "a stamp that also grapples stays a contest" {
              let contest intent = act bram intent (Contest(SkillCheck Athletics, thug, SkillCheck Athletics))

              let asked intent = AttackChoice.mayBeKick scene "Bram does it." [ contest intent ]
              Expect.isEmpty (asked "Bram stamps on the thug's hand and grapples him") "a hold must not kill"
              Expect.hasLength (asked "Bram stamps on the thug's hand") 1 "a stamp alone may be a blow"
          }

          test "an enemy whom the answer puts in bonds is asked about when the line ties somebody" {
              let line = "Bram ties the thug's hands and ropes him to the other one."
              let ties = [ AddCondition(thug, Restrained, None) ]
              let asked line ops = Prisoners.asked scene scene scene [] line line ops |> List.map _.Id
              Expect.contains (asked line ties) thug "roped"
              Expect.isFalse (List.contains thug (asked line [])) "no bonds in the answer"

              let goblin = "Bram ties the raider's hands."
              let bonds = [ AddCondition(raider, Restrained, None) ]
              Expect.isFalse (List.contains raider (asked goblin bonds)) "an enemy whom nobody has beaten"
              Expect.isFalse (List.contains thug (asked "Bram throws a net on the thug." ties)) "no words of tying"
          }

          test "a tying that the plan lost is an act again" {
              let world = Evolve.fold foesAway [ BoundSet(prisoner, false) ]

              let look = act mira "Mira looks about" (NoRoll "looking")
              let lost input = Prisoners.withLostTying world input [ look ] |> List.map _.Actor

              for input, who in
                  [ "Bram ties the one who gave up and takes his purse.", [ mira; bram ]
                    "Mira looks about. Bram ties him up.", [ mira; bram ]
                    "Bram looks about and Mira binds the bandit.", [ mira; mira ]
                    "Bram binds the bandit's wounds.", [ mira ]
                    "Bram ties up his horse.", [ mira ]
                    "If he moves, Bram ties him up.", [ mira ]
                    "Bram says: \"Mira ties him up.\"", [ mira ]
                    "Bram ties the rope to the beam.", [ mira ]
                    "Bram ties the bandit's boat to the pier.", [ mira ] ] do
                  Expect.equal (lost input) who input

              let done' = [ act bram "Bram binds the bandit" (NoRoll "") ]
              Expect.equal (Prisoners.withLostTying world "Bram ties him up." done') done' "the plan has it"
              let line = "Bram ties him up."
              Expect.equal (Prisoners.withLostTying foesAway line [ look ]) [ look ] "tied up already"
          } ]
