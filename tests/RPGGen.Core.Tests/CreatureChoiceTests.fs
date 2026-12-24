/// Which block a new creature gets from the creature questions (#406): whom they are asked about, how the odds are read,
/// and the two promises: the page stays within the encounter budget, and a person never gets a monster's block.
module RPGGen.Core.Tests.CreatureChoiceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Core.Tests.Fixture

let private spec name block : NewCharacter =
    { Name = name
      Pronouns = Some Pronouns.It
      Concept = name
      Visual = name
      Description = name
      StatBlock = Some block
      Attitude = Hostile
      Place = Place "here"
      Carrying = [] }

let private named word = all |> List.find (fun creature -> creature.Word = word)

/// Two orders whose odds give each option its share, whatever its letter.
let private orders (options: 'option list) (share: 'option -> float) =
    [ options; List.rev options ]
    |> List.map (fun listed -> listed, Some(List.zip (letters listed.Length) (listed |> List.map share) |> Map.ofList))

let private kindsAt (pairs: (Kind * float) list) =
    orders kinds (fun kind -> pairs |> List.tryFind (fst >> (=) kind) |> Option.map snd |> Option.defaultValue 0.0)

let private blocks (ops: Op list) =
    ops
    |> List.choose (fun op ->
        match op with
        | CreateCharacter made -> made.StatBlock
        | _ -> None)

let private settled tier world word ops = settle tier world (fun _ -> Some(named word)) ops |> blocks

[<Tests>]
let tests =
    testList
        "creature choice (#406)"
        [ test "each creature's blocks are known, weaker as they go, and none is a person's" {
              for creature in all do
                  let found = creature.Blocks |> List.map (Srd.tryStatBlock >> Option.get)
                  Expect.isNonEmpty found creature.Word

                  Expect.equal
                      (found |> List.map _.Xp)
                      (found |> List.map _.Xp |> List.sortDescending)
                      $"{creature.Word}: strongest first"

              for key in [ "commoner"; "guard"; "bandit"; "tough"; "spy"; "knight"; "mage" ] do
                  Expect.isFalse (all |> List.exists (fun creature -> List.contains key creature.Blocks)) key
          }

          test "a miller and a guard are not asked about; a creature is, and so is a person given a monster's block" {
              let one pronouns block =
                  { spec "X" block with
                      Pronouns = pronouns }

              Expect.isNone (asked world (one (Some Pronouns.He) "commoner")) "a miller"
              Expect.isNone (asked world (one (Some Pronouns.They) "guard")) "a guard"

              Expect.isNone
                  (asked
                      world
                      { one (Some Pronouns.She) "x" with
                          StatBlock = None })
                  "no block: a commoner"

              Expect.isSome (asked world (one (Some Pronouns.It) "guard")) "an it with a guard's block: empty armour?"
              Expect.isSome (asked world (one (Some Pronouns.He) "zombie")) "a drowned man"
          }

          test "a share of a person keeps the block, whatever leads" {
              Expect.equal (kindOf (kindsAt [ Kind.Made, 0.9; Kind.Person, 0.1 ])) (Some Kind.Made) "armour"
              Expect.isNone (kindOf (kindsAt [ Kind.Made, 0.75; Kind.Person, 0.25 ])) "perhaps a guard"
              Expect.isNone (kindOf (kindsAt [ Kind.Person, 1.0 ])) "a miller"
              Expect.isNone (kindOf (kindsAt [ Kind.Unknown, 1.0 ])) "a shape in the fog"
              Expect.isNone (kindOf (kindsAt [ Kind.Animal, 0.45; Kind.Dead, 0.4; Kind.Made, 0.15 ])) "no leader"
              let sure = kindsAt [ Kind.Person, 0.5; Kind.Dead, 0.5 ] |> List.head
              Expect.isTrue (surelyPerson sure) "one order is enough"
          }

          test "a creature is the leader of both orders; none of these, or no odds, is nobody" {
              let animals = within Kind.Animal
              let at option = orders animals (fun other -> if other = option then 0.9 else 0.0)
              Expect.equal (creatureOf (at (Some(named "crab")))) (Some(named "crab")) "a crab"
              Expect.isNone (creatureOf (at None)) "none of these"
              // A share for none of these holds the block, whatever leads.
              let split =
                  orders animals (fun other ->
                      match other with
                      | None -> 0.3
                      | Some found when found.Word = "wolf" -> 0.7
                      | _ -> 0.0)

              Expect.isNone (creatureOf split) "a fair chance of none"
              Expect.isNone (creatureOf [ animals, None; List.rev animals, None ]) "no odds"

              Expect.isNone
                  (creatureOf (at (Some(named "crab")) |> List.map (fun (listed, _) -> listed, Some Map.empty)))
                  "no mass"

              // The same letter in both orders is a habit, not an answer.
              let habit = [ animals, Some(Map [ "A", 1.0 ]); List.rev animals, Some(Map [ "A", 1.0 ]) ]
              Expect.isNone (creatureOf habit) "half each"
          }

          test "a block comes only within the budget, Hostile or not" {
              let budget = Encounter.budget Low world
              let xp key = (Srd.tryStatBlock key |> Option.get).Xp
              Expect.isLessThan budget (xp "shield-guardian") "a golem is too much for this party"

              Expect.equal
                  (settled Low world "crab" [ CreateCharacter(spec "Crab" "giant-rat") ])
                  [ "giant-crab" ]
                  "a rat's equal"

              for attitude in [ Hostile; Indifferent; Friendly ] do
                  let golem =
                      { spec "Golem" "ogre" with
                          Attitude = attitude }

                  let weaker = settled High world "guardian" [ CreateCharacter golem ]
                  Expect.equal weaker [ "animated-armor" ] $"the weaker stand-in, {attitude}"

                  Expect.equal
                      (settled Low world "guardian" [ CreateCharacter golem ])
                      [ "ogre" ]
                      "over the budget already"

              Expect.equal
                  (settled Low world "dragon" [ CreateCharacter(spec "Wyrm" "brown-bear") ])
                  [ "brown-bear" ]
                  "nothing fits: the Resolver's"
          }

          test "several on one page share one budget, whatever the creature and tier" {
              for tier in [ Low; Moderate; High ] do
                  for creature in all do
                      let ops = [ for number in 1..6 -> CreateCharacter(spec $"Thing {number}" "giant-rat") ]
                      let total keys = keys |> List.sumBy (fun key -> (Srd.tryStatBlock key |> Option.get).Xp)
                      let before, after = total (blocks ops), total (settled tier world creature.Word ops)

                      Expect.isTrue
                          (after = before || after <= Encounter.budget tier world)
                          $"{creature.Word} at {tier}: {after} XP"
          }

          test "foes already there count" {
              let foe = List.replicate 1 (CreateCharacter(spec "Thing" "giant-rat"))
              let room = Encounter.budget High world

              let crowded =
                  let wolf =
                      { world.Characters[world.Party.Head] with
                          Id = CharacterId "there"
                          Kind = NonPlayer
                          Attitude = Hostile
                          Life = Alive
                          Location = world.PartyLocation
                          StatBlock = Some "young-white-dragon" }

                  { world with
                      Characters = world.Characters.Add(wolf.Id, wolf) }

              Expect.isGreaterThanOrEqual room 100 "room for a ghoul or a dog alone"
              Expect.equal (settled High world "shadow" foe) [ "shadow" ] "alone"
              Expect.equal (settled High crowded "shadow" foe) [ "giant-rat" ] "beside a dragon"
          }

          test "a member's own move counts as the party's: the foes there are seen" {
              let cave = LocationId "cave"

              let there =
                  { world with
                      Characters =
                          world.Characters.Add(
                              CharacterId "drake",
                              { world.Characters[world.Party.Head] with
                                  Id = CharacterId "drake"
                                  Kind = NonPlayer
                                  Attitude = Hostile
                                  Life = Alive
                                  Location = cave
                                  StatBlock = Some "young-white-dragon" }
                          ) }

              let thing = CreateCharacter(spec "Thing" "giant-rat")

              for move in [ MoveParty cave; MoveCharacter(world.Party.Head, Place "cave") ] do
                  Expect.equal (settled High there "shadow" [ move; thing ]) [ "giant-rat" ] $"{move}"

              Expect.equal (settled High there "shadow" [ thing ]) [ "shadow" ] "far from the cave"
          }

          test "someone who is not Hostile keeps a voice: no silent stand-in for a ghost" {
              let ghost attitude =
                  settled
                      Low
                      world
                      "ghost"
                      [ CreateCharacter
                            { spec "Lady" "commoner" with
                                Attitude = attitude } ]

              Expect.equal (ghost Friendly) [ "commoner" ] "she can still be spoken to"
              let xp = (Srd.tryStatBlock "specter" |> Option.get).Xp
              let budget = Encounter.budget Low world
              Expect.equal (ghost Hostile) [ (if xp <= budget then "specter" else "commoner") ] "a foe need not talk"
          }

          test "a beast with a new block gets no speaking voice" {
              for word in
                  [ "crab"
                    "octopus"
                    "shark"
                    "spider"
                    "centipede"
                    "snake"
                    "dog"
                    "rats"
                    "ooze"
                    "griffon"
                    "owlbear" ] do
                  for key in (named word).Blocks do
                      let beast =
                          { world.Characters[world.Party.Head] with
                              Kind = NonPlayer
                              StatBlock = Some key }

                      Expect.isEmpty (Speakers.talkers [ beast ]) $"{word} as {key}"
          } ]
