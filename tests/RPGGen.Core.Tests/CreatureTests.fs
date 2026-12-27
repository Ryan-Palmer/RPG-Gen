/// Every stat block against the SRD 5.2.1's own arithmetic (#367): Hit Points, attack bonuses, Armour Class, XP and
/// Proficiency Bonus. spikes/stat-blocks-367/check.fsx reads the numbers themselves against the SRD's text.
module RPGGen.Core.Tests.CreatureTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

/// Each block's Challenge Rating, as the SRD gives it.
let private ratings =
    [ "0", [ "cat"; "commoner"; "goat"; "hawk"; "raven" ]
      "1/8",
      [ "bandit"
        "cultist"
        "giant-crab"
        "giant-rat"
        "guard"
        "kobold-warrior"
        "mastiff"
        "merfolk-skirmisher"
        "mule"
        "noble"
        "warrior-infantry" ]
      "1/4",
      [ "giant-centipede"
        "giant-venomous-snake"
        "goblin-warrior"
        "priest-acolyte"
        "riding-horse"
        "skeleton"
        "swarm-of-rats"
        "wolf"
        "zombie" ]
      "1/2", [ "crocodile"; "gray-ooze"; "scout"; "shadow"; "tough" ]
      "1",
      [ "animated-armor"
        "brown-bear"
        "dire-wolf"
        "dryad"
        "ghoul"
        "giant-octopus"
        "giant-spider"
        "goblin-boss"
        "harpy"
        "pirate"
        "specter"
        "spy" ]
      "2",
      [ "bandit-captain"
        "berserker"
        "cultist-fanatic"
        "druid"
        "gargoyle"
        "griffon"
        "hunter-shark"
        "ogre"
        "polar-bear"
        "priest" ]
      "3", [ "green-hag"; "knight"; "owlbear"; "warrior-veteran"; "wight"; "winter-wolf" ]
      "4", [ "ghost"; "guard-captain" ]
      "5", [ "hill-giant"; "troll" ]
      "6", [ "mage"; "young-white-dragon" ]
      "7", [ "shield-guardian" ] ]

/// SRD 5.2.1 "Experience Points by Challenge Rating" and "Proficiency Bonus by Challenge Rating", as far as they go here.
let private worth =
    Map
        [ "0", (10, 2)
          "1/8", (25, 2)
          "1/4", (50, 2)
          "1/2", (100, 2)
          "1", (200, 2)
          "2", (450, 2)
          "3", (700, 2)
          "4", (1100, 2)
          "5", (1800, 3)
          "6", (2300, 3)
          "7", (2900, 3) ]

let private abilities = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]

let private modifiers (block: Srd.StatBlock) =
    let scores = block.Abilities

    [ scores.Str; scores.Dex; scores.Con; scores.Int; scores.Wis; scores.Cha ]
    |> List.map Rules.modifier

let private made key =
    let built, _ = apply world [ npc "Stranger" (Some key) ]
    built.Characters[CharacterId "stranger"]

let private each name check =
    test name {
        for block in Srd.statBlocks do
            check block
    }

[<Tests>]
let arithmetic =
    testList
        "stat blocks against the SRD's arithmetic (#367)"
        [ test "every block has a Challenge Rating here, once" {
              Expect.equal
                  (ratings |> List.collect snd |> List.sort)
                  (Srd.statBlocks |> List.map _.Key |> List.sort)
                  "one each"
          }

          test "XP and Proficiency Bonus come from the Challenge Rating" {
              for rating, keys in ratings do
                  for block in Srd.statBlocks |> List.filter (fun block -> List.contains block.Key keys) do
                      Expect.equal (block.Xp, Srd.blockProficiency block) worth[rating] block.Key
          }

          each "Hit Points add the Constitution modifier for each die" (fun block ->
              Expect.equal block.Hp.Bonus (block.Hp.Count * Rules.modifier block.Abilities.Con) block.Key)

          each
              "an attack bonus is an ability modifier and the Proficiency Bonus; its damage adds that modifier or nothing, or is 1 flat"
              (fun block ->
                  for line in block.Attacks do
                      Expect.isTrue
                          (modifiers block
                           |> List.exists (fun modifier ->
                               line.ToHit = modifier + Srd.blockProficiency block
                               && (line.Damage.Bonus = modifier || line.Damage.Bonus = 0 || line.Damage.Count = 0)))
                          $"{block.Key}'s {line.Name}")

          each "body armour, a shield and Dexterity make the Armour Class" (fun block ->
              let wears = block.Gear |> List.choose Srd.tryArmor |> List.exists (fun armour -> armour.Key <> "shield")

              if wears then
                  Expect.equal (made block.Key).ArmorClass block.Ac block.Key)

          each "gear is SRD gear, and every line that a rule names is there" (fun block ->
              for key in block.Gear do
                  Expect.isTrue ((Srd.tryArmor key).IsSome || (Srd.tryWeapon key).IsSome) $"{block.Key}'s {key}"

              let lines = block.Attacks |> List.map _.Name

              for it in block.Traits do
                  match it with
                  | Srd.KnocksProne line
                  | Srd.AddsDamage(line, _, _) -> Expect.contains lines line $"{block.Key}'s {line}"
                  | _ -> ())

          each "no skill is both proficient and expert, and no name or key comes twice" (fun block ->
              Expect.isEmpty (Set.intersect (Set.ofList block.Skills) (Set.ofList block.Expertise)) block.Key
              Expect.hasLength (Srd.statBlocks |> List.filter (fun one -> one.Key = block.Key)) 1 block.Key
              Expect.equal block.Key (block.Name.ToLowerInvariant().Replace(' ', '-')) "the key is the name")

          test "a creature of CR 5 or more adds 3 to its skills and saves" {
              Expect.equal (Sheet.skillBonus (made "mage") Arcana) 6 "SRD: Arcana +6"
              Expect.equal (Sheet.skillBonus (made "troll") Perception) 5 "SRD: Perception +5, -1 and twice 3"
              Expect.equal (Sheet.checkBonus (made "young-white-dragon") (SavingThrow Wisdom)) 3 "SRD: Wisdom save +3"
              Expect.equal (Sheet.skillBonus (made "spy") Stealth) 6 "SRD: Stealth +6, 2 and twice 2"
          }

          test "who cannot speak (their Languages line)" {
              Expect.equal
                  (Srd.statBlocks |> List.filter (_.Talks >> not) |> List.map _.Key |> List.sort)
                  [ "animated-armor"
                    "brown-bear"
                    "cat"
                    "crocodile"
                    "dire-wolf"
                    "giant-centipede"
                    "giant-crab"
                    "giant-octopus"
                    "giant-rat"
                    "giant-spider"
                    "giant-venomous-snake"
                    "goat"
                    "gray-ooze"
                    "griffon"
                    "hawk"
                    "hunter-shark"
                    "mastiff"
                    "mule"
                    "owlbear"
                    "polar-bear"
                    "raven"
                    "riding-horse"
                    "shadow"
                    "shield-guardian"
                    "skeleton"
                    "specter"
                    "swarm-of-rats"
                    "wolf"
                    "zombie" ]
                  "beasts, made things and the undead with no voice"

              Expect.isTrue (Srd.talks None) "a person with no block"
              Expect.isTrue (Srd.talks (Some "dragon-queen")) "a key no block has"
          } ]

[<Tests>]
let offer =
    testList
        "blocks that wait for their measured run (#367)"
        [ test "the storyteller may still name the same fifteen, in the same order" {
              Expect.equal
                  Srd.statBlockKeys
                  [ "commoner"
                    "bandit"
                    "bandit-captain"
                    "cultist"
                    "goblin-warrior"
                    "guard"
                    "noble"
                    "priest-acolyte"
                    "scout"
                    "skeleton"
                    "zombie"
                    "ogre"
                    "brown-bear"
                    "giant-rat"
                    "wolf" ]
                  "the enum"
          }

          test "a waiting block is not suggested by a refusal, and its name changes no reading of a line" {
              Expect.equal
                  (Encounter.fitting 100_000 |> List.map _.Key |> List.sort)
                  (List.sort Srd.statBlockKeys)
                  "fitting"

              Expect.isFalse (Targets.kinds.Contains "shadow") "\"attack the shadow\" names nobody absent"
              Expect.isTrue (Names.isNamedPerson "Druid Harpy") "not kinds yet"
          }

          test "code can make one by its key" {
              let ghoul = made "ghoul"
              Expect.equal ghoul.StatBlock (Some "ghoul") "the block"
              Expect.equal ghoul.Hp.Max 22 "SRD: HP 22 (5d8)"
          } ]
