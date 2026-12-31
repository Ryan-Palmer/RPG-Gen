/// Acts for which the reading names somebody who is not here, and bodies made as people (docs/design/nobody-here.md).
module RPGGen.Core.Tests.NobodyHereTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.MagicTests

let private bramId, private miraId, private wolfId =
    CharacterId "bram", CharacterId "mira", CharacterId "wolf"

let private dorrin, private nan = CharacterId "dorrin", CharacterId "nan"

let private update id change (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private atCave (one: Character) =
    { one with
        Location = LocationId "ledge-cave" }

let private asDead (one: Character) =
    { one with
        Life = Dead
        Hp = { one.Hp with Current = 0 } }

/// Dorrin is with the party.
let private met = apply world [ npc "Dorrin" None ] |> fst
let private away = met |> update dorrin atCave

let private contest skill opponent intent =
    { Actor = bramId
      Intent = intent
      Kind = Contest(SkillCheck skill, opponent, SkillCheck Insight) }

let private read world input action = (NotHere.unopposed world [] input [ action ]).Head

let private plain skill (action: PlannedAction) =
    { action with
        Kind = Check(action.Intent, SkillCheck skill, Medium, Normal, None) }

/// A caster of level 5 with this spell; whoever is not of the party is away.
let private alone key spell =
    worldOf key 5
    |> update cass (fun one ->
        { one with
            Spells = Some(Set.singleton spell) })
    |> fun current ->
        { current with
            Characters =
                current.Characters
                |> Map.map (fun id one -> if List.contains id current.Party then one else atCave one) }

let private cast spell targets intent (world: World) =
    Mechanics.run
        (Rng.fixedRolls [ 10; 10; 10 ])
        world
        [ { Actor = cass
            Intent = intent
            Kind = Cast(SpellId spell, targets) } ]

let private refusals (outcome: Mechanics.Outcome) =
    outcome.Rolls
    |> List.choose (function
        | Refused(_, reason) -> Some reason
        | _ -> None)

let private person name concept visual block attitude : NewCharacter =
    { Name = name
      Pronouns = None
      Concept = concept
      Visual = visual
      Description = concept
      StatBlock = block
      Attitude = attitude
      Place = Place "here"
      Carrying = [] }

[<Tests>]
let tests =
    testList
        "nobody here"
        [ test "a contest with somebody away or dead whom nobody named is a check at the plain difficulty" {
              let act = contest Intimidation dorrin "shout a challenge at the darkness"
              let input = "\"Show yourself!\" shouts Bram."
              Expect.equal (read away input act) (plain Intimidation act) "away"
              Expect.equal (read (met |> update dorrin asDead) input act) (plain Intimidation act) "dead"
          }

          test "whoever the words or the act name stays the opponent" {
              let act = contest Intimidation dorrin "threatens him"
              Expect.equal (read away "Bram threatens Dorrin." act) act "typed"
              let act = contest Intimidation dorrin "threatens Dorrin"
              Expect.equal (read away "Bram threatens him." act) act "in the act"
          }

          test "whoever is here stays the opponent, and so does a foe next door" {
              let act = contest Athletics dorrin "shoves him"
              Expect.equal (read met "Bram shoves him." act) act "here"
              Expect.equal (NotHere.unopposed away [ dorrin ] "Bram shoves him." [ act ]) [ act ] "next door"
          }

          test "of two with one name, one gone, the one who is here opposes" {
              let second = CharacterId "dorrin-2"

              let two =
                  away.Characters[dorrin]
                  |> fun one ->
                      { away with
                          Characters =
                              away.Characters.Add(
                                  second,
                                  { one with
                                      Id = second
                                      Location = away.PartyLocation }
                              ) }

              for input in [ "Bram shoves him back."; "Bram shoves Dorrin back." ] do
                  let act = contest Athletics dorrin "shoves him back"
                  Expect.equal (read two input act).Kind (contest Athletics second "").Kind input

              let fallen = two |> update second asDead
              let act = contest Athletics dorrin "shoves him back"
              Expect.equal (read fallen "Bram shoves him back." act) (plain Athletics act) "not when that one is dead"
          }

          test "an act on the dead one is not at the living one of the same name; of two, the foe comes first" {
              let second, third = CharacterId "dorrin-2", CharacterId "dorrin-3"

              let copy id attitude (world: World) =
                  { world with
                      Characters =
                          world.Characters.Add(
                              id,
                              { met.Characters[dorrin] with
                                  Id = id
                                  Attitude = attitude }
                          ) }

              let world = met |> update dorrin asDead |> copy second Friendly |> copy third Hostile
              let act = contest SleightOfHand dorrin "picks the dead man's pockets"
              Expect.equal (read world "Bram picks the dead Dorrin's pockets." act) act "the dead one"
              let act = contest Athletics dorrin "shoves him back"
              Expect.equal (read world "Bram shoves him back." act).Kind (contest Athletics third "").Kind "the foe"
          }

          test "somebody away who is told by their work stays the opponent" {
              let world =
                  away
                  |> update dorrin (fun one ->
                      { one with
                          Concept = "an innkeeper, known in the whole valley" })

              let act = contest Deception dorrin "bluffs the innkeeper again"
              Expect.equal (read world "Bram bluffs the innkeeper again." act) act ""
          }

          test "two heroes who wrestle oppose each other without a name" {
              let act = contest Athletics miraId "holds her back from the edge"
              Expect.equal (read world "Bram holds her back from the edge." act) act ""
          }

          test "a companion is an opponent only when named" {
              let act = contest Stealth miraId "creeps on through the trees"
              Expect.equal (read world "Bram creeps on." act) (plain Stealth act) "not named"
              let act = contest Athletics miraId "wrestles her"
              Expect.equal (read world "Bram wrestles Mira for fun." act) act "named"
          }

          test "hiding from somebody away keeps its own rule, at the dice" {
              let act = contest Stealth dorrin "creeps into the cave"
              Expect.equal (read away "Bram creeps into the cave." act) act "Mechanics.act rolls it"
          }

          test "a spell at a thing goes off when the reading names somebody away or a companion for it" {
              for target, intent in
                  [ wolfId, "Cass casts Fire Bolt at the oily rag"
                    bramId, "Cass casts Fire Bolt at the oily rag"
                    wolfId, "Cast fire bolt at the darkness to create a makeshift torch" ] do
                  let outcome = alone "wizard" "fire-bolt" |> cast "fire-bolt" [ target ] intent

                  Expect.isEmpty (refusals outcome) $"%A{target}"
                  Expect.isFalse (outcome.Events |> List.exists _.IsDamaged) $"%A{target} is not hurt"
          }

          test "a spell at a creature that the log does not have is not cast, and nothing is spent" {
              for spell, name, target in [ "sleep", "Sleep", wolfId; "burning-hands", "Burning Hands", bramId ] do
                  let intent = $"Cass casts {name} at the creature"
                  let outcome = alone "wizard" spell |> cast spell [ target ] intent

                  Expect.equal
                      (refusals outcome)
                      [ $"no {name} is cast: nobody here is its target ({intent})" ]
                      "nobody is told of a companion"

                  Expect.isEmpty outcome.Events "no slot"
          }

          test "a spell at foes who are gone keeps its slot" {
              for spell, intent in
                  [ "magic-missile", "Cass casts Magic Missile at the wolves"
                    "magic-missile", "Cass casts Magic Missile at the raiders"
                    "fire-bolt", "Cass casts Fire Bolt at the wolves"
                    "burning-hands", "Cass casts Burning Hands to repel the lunging scavengers"
                    "burning-hands", "Cass casts Burning Hands toward the pursuers" ] do
                  let outcome = alone "wizard" spell |> cast spell [ wolfId ] intent
                  Expect.isNonEmpty (refusals outcome) intent
                  Expect.isEmpty outcome.Events intent
          }

          test "a spell with a slot goes off at a thing that is here" {
              let world =
                  alone "wizard" "burning-hands"
                  |> fun world ->
                      let crate =
                          { Seq.head world.Items.Values with
                              Id = ItemId "crate"
                              Name = "Crate of Fish"
                              Holder = InLocation world.PartyLocation }

                      Evolve.fold world [ ItemCreated crate ]

              let outcome = cast "burning-hands" [ wolfId ] "Cass casts Burning Hands at the crate of fish" world
              Expect.isEmpty (refusals outcome) ""
          }

          test "a spell at somebody named keeps its reason" {
              let said target name world =
                  world
                  |> cast "fire-bolt" [ target ] $"Cass casts Fire Bolt at {name}"
                  |> refusals
                  |> String.concat ""

              let world = alone "wizard" "fire-bolt"
              Expect.stringContains (said bramId "Bram" world) "will not turn a spell on Bram" "a companion"
              Expect.stringContains (said wolfId "the wolf" world) "Wolf is not here" "away"
          }

          test "a spell at a friend who is only described does not go off as at a thing" {
              let outcome =
                  alone "wizard" "fire-bolt" |> cast "fire-bolt" [ bramId ] "Cass casts Fire Bolt at the fighter"

              Expect.isNonEmpty (refusals outcome) "refused"
          }

          test "a body made as a person is dead from the start" {
              let made (spec: NewCharacter) =
                  let after, _ = apply world [ CreateCharacter spec ]

                  let one = after.Characters.Values |> Seq.find (fun one -> one.Name = spec.Name)

                  one.Life, one.Hp.Current > 0

              let corpse = person "Waterlogged Corpse" "a bloated corpse" "a pale figure in the surf"
              Expect.equal (made (corpse None Indifferent)) (Dead, false) "a corpse"
              Expect.equal (made (corpse (Some "commoner") Indifferent)) (Dead, false) "with a commoner's numbers"

              Expect.equal
                  (made (person "Dead Sailor" "a waterlogged corpse" "a man in rags" None Indifferent))
                  (Dead, false)
                  "named dead"

              for spec in
                  [ person "Shambling Corpse" "a walking corpse" "grey skin" (Some "zombie") Hostile
                    person "Still Corpse" "a corpse that only waits" "grey skin" (Some "zombie") Indifferent
                    person "Unconscious Body" "none" "a man face down in the mud" None Indifferent
                    person "Corpse Washer" "washes each corpse of the parish" "a stout woman" None Friendly
                    person "Dead-Eye Jack" "a marksman" "a gaunt man with lifeless eyes" None Friendly
                    person "Dead Tom" "a tinker" "a thin body in a coat, who remains by the fire" None Friendly
                    person "Whispering Corpse" "a corpse of the old kind" "grey skin" None Indifferent
                    person "Old Corpse" "a corpse that speaks in riddles" "grey skin" None Indifferent
                    person "Weeping Man" "a man beside a corpse" "a man on his knees" None Friendly ] do
                  Expect.equal (made spec) (Alive, true) spec.Name
          } ]
