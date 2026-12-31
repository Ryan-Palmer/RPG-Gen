/// Magic outside a fight (docs/design/magic-read.md): whom a spell lands on, what it costs, and whether it starts a fight.
module RPGGen.Core.Tests.MagicTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private caster name key : Setup.PcSpec =
    { bram with
        Name = name
        Class = key
        Abilities =
            { Str = 10
              Dex = 12
              Con = 14
              Int = 16
              Wis = 16
              Cha = 16 }
        Skills =
            let data = (Srd.tryClass key).Value
            data.SkillChoices |> List.truncate data.SkillCount
        Gear = [] }

/// A caster of each class at a level, with Bram (in chain mail), Mira (in none), a guard, a friend and a wolf.
let worldOf key level =
    let opened =
        Expect.wantOk
            (Setup.opening
                { opening with
                    Party = [ caster "Cass" key; bram; { mira with Gear = [] } ] })
            "opens"
        |> Evolve.fold Evolve.empty

    let built, _ =
        apply opened [ npc "Guard" (Some "guard"); npc "Nan" None; npc "Stag" (Some "wolf"); npc "Wolf" (Some "wolf") ]

    let cass = built.Characters[CharacterId "cass"]

    [ 2..level ]
    |> List.fold
        (fun (now: World) next ->
            let hero = now.Characters[cass.Id]
            let grown = Evolve.fold now (Spellcasting.levelUp hero next @ ClassFeatures.levelUp hero next)

            { grown with
                Characters =
                    grown.Characters.Add(
                        cass.Id,
                        { grown.Characters[cass.Id] with
                            Level = next }
                    ) })
        (Evolve.fold
            built
            [ AttitudeChanged(CharacterId "wolf", Hostile); AttitudeChanged(CharacterId "nan", Friendly) ])

let cass = CharacterId "cass"
let private ids = List.map CharacterId

let private cast intent spell targets =
    { Actor = cass
      Intent = intent
      Kind = Cast(SpellId spell, ids targets) }

let private play rolls world action = Mechanics.run (Rng.fixedRolls rolls) world [ action ]

let private refusal (outcome: Mechanics.Outcome) =
    outcome.Rolls
    |> List.tryPick (function
        | Refused(_, why) -> Some why
        | _ -> None)

let private slotsLeft (world: World) =
    world.Characters[cass].Resources
    |> Map.toList
    |> List.filter (fst >> Spellcasting.isSlotPool)
    |> List.sumBy (fun (_, pool) -> pool.Current)

let private hurt who left (world: World) =
    let hero = world.Characters[CharacterId who]

    { world with
        Characters =
            world.Characters.Add(
                hero.Id,
                { hero with
                    Hp = { hero.Hp with Current = left } }
            ) }

let private healed (outcome: Mechanics.Outcome) =
    outcome.Events
    |> List.choose (function
        | Healed(who, _, _) -> Some(Id.character who)
        | _ -> None)

/// Refused with these words, and no slot spent.
let private keepsSlot world action (words: string) =
    let outcome = play [ 4 ] world action
    Expect.stringContains (refusal outcome |> Option.defaultValue "it was cast") words action.Intent
    Expect.equal (slotsLeft outcome.World) (slotsLeft world) "no slot is spent"

/// Cast, for one slot.
let private spendsOne world action =
    let outcome = play [ 4 ] world action
    Expect.isNone (refusal outcome) action.Intent
    Expect.equal (slotsLeft outcome.World) (slotsLeft world - 1) "one slot is spent"
    outcome

/// Cast as a ritual: no slot, and ten minutes on the clock.
let private asRitual world action =
    let outcome = play [ 4 ] world action
    Expect.isNone (refusal outcome) action.Intent
    Expect.equal (slotsLeft outcome.World) (slotsLeft world) "no slot is spent"
    Expect.equal (World.minutes outcome.World.Clock) (World.minutes world.Clock + 10) "ten minutes"
    outcome

let private withoutWolf world = Evolve.fold world [ LifeChanged(CharacterId "wolf", Dead) ]
let private toAim = "to aim at"

[<Tests>]
let tests =
    testList
        "magic outside a fight"
        [ test "Charm Person starts no fight and makes nobody hostile, whether it works or not" {
              for rolls in [ [ 2 ]; [ 19 ] ] do
                  let world = worldOf "bard" 5
                  let action = cast "Cass casts Charm Person on the guard" "charm-person" [ "guard" ]
                  let outcome = play rolls world action
                  Expect.isNone (refusal outcome) "it is cast"
                  Expect.isEmpty (Combat.partyAttacks 1UL 1 world [ action ]) "no fight starts"
                  Expect.equal outcome.World.Characters[CharacterId "guard"].Attitude Indifferent "the guard is no foe"
          }

          test "Charm Person beside a blow: the fight is with the one struck" {
              let world = worldOf "bard" 5

              let actions =
                  [ cast "Cass casts Charm Person on the guard" "charm-person" [ "guard" ]
                    { Actor = CharacterId "bram"
                      Intent = "Bram strikes the wolf"
                      Kind = Attack(CharacterId "wolf", None) } ]

              Expect.equal (Combat.partyAttacks 1UL 1 world actions |> List.map fst) (ids [ "wolf" ]) "the wolf alone"
          }

          test "a spell that holds a person still starts the fight" {
              let world = worldOf "bard" 3

              Expect.equal
                  (Combat.partyAttacks
                      1UL
                      1
                      world
                      [ cast "Cass casts Hold Person on the guard" "hold-person" [ "guard" ] ]
                   |> List.map fst)
                  (ids [ "guard" ])
                  "the guard fights"
          }

          test "a told spell for the caster or for a thing is cast whomever the answer names" {
              let away = Evolve.fold (worldOf "druid" 1) [ CharacterMoved(CharacterId "nan", LocationId "ledge") ]

              asRitual (worldOf "druid" 1) (cast "Cass speaks with the stag" "speak-with-animals" [ "stag" ])
              |> ignore

              spendsOne (worldOf "wizard" 5) (cast "Cass casts Misty Step past the guard" "misty-step" [ "guard" ])
              |> ignore

              asRitual away (cast "Cass speaks with the owl" "speak-with-animals" [ "nan" ]) |> ignore

              let light =
                  play
                      [ 4 ]
                      (Evolve.fold (worldOf "wizard" 4) [ CharacterMoved(CharacterId "nan", LocationId "ledge") ])
                      (cast "Cass lights the alcove" "light" [ "nan" ])

              Expect.isNone (refusal light) "the light is made"
          }

          test "a spell that works on a creature alone needs one: no slot goes" {
              for key, level, spell in
                  [ "bard", 3, "hold-person"
                    "bard", 5, "charm-person"
                    "bard", 1, "hideous-laughter"
                    "bard", 1, "dissonant-whispers" ] do
                  keepsSlot (worldOf key level) (cast $"Cass casts {spell}" spell []) "needs a creature here"

              spendsOne (worldOf "wizard" 1) (cast "Cass burns the crate" "burning-hands" []) |> ignore
          }

          test "a spell at one creature with two named strikes the first" {
              let world = worldOf "cleric" 1

              let outcome =
                  spendsOne
                      world
                      (cast "Cass casts Guiding Bolt at the wolf and the stag" "guiding-bolt" [ "wolf"; "stag" ])

              Expect.equal (outcome.Rolls |> List.filter _.IsAttacked |> List.length) 1 "one ray"
          }

          test "a spell that goes out from the caster is never aimed at the caster" {
              let world = worldOf "wizard" 2
              let struck = spendsOne world (cast "Cass throws the wolf back" "burning-hands" [ "cass"; "wolf" ])

              Expect.isTrue
                  (struck.Attacked.Contains(CharacterId "wolf") && not (struck.Attacked.Contains cass))
                  "the wolf"

              let alone = spendsOne world (cast "Cass casts a spell to drive them back" "burning-hands" [ "cass" ])
              Expect.equal alone.Attacked (Set.ofList (ids [ "wolf" ])) "the foe who is here"
              keepsSlot world (cast "Cass sends darts at Bram" "magic-missile" [ "bram" ]) "a companion"

              // With no foe here a burst still clears the way, but nothing aimed goes off at nobody.
              let calm = Evolve.fold world [ LifeChanged(CharacterId "wolf", Dead) ]
              spendsOne calm (cast "Cass casts a spell to clear the web" "burning-hands" [ "cass" ]) |> ignore
              keepsSlot calm (cast "Cass casts a spell" "magic-missile" [ "cass" ]) "somebody or something to aim at"
              let warlock = Evolve.fold (worldOf "warlock" 1) [ LifeChanged(CharacterId "wolf", Dead) ]
              keepsSlot warlock (cast "Cass casts Hex" "hex" [ "cass" ]) "somebody or something to aim at"
          }

          test "healing with nobody named goes to the one who needs it" {
              let world = worldOf "cleric" 1
              let one = hurt "bram" 3 world
              let two = hurt "cass" 5 one
              let plain = cast "Cass casts Cure Wounds" "cure-wounds" []
              Expect.equal (healed (spendsOne one plain)) [ "bram" ] "the only one hurt"
              keepsSlot two plain "needs a target"
              keepsSlot world plain "needs a target"

              Expect.equal
                  (healed (spendsOne two (cast "Cass casts Cure Wounds on herself" "cure-wounds" [])))
                  [ "cass" ]
                  "herself"

              Expect.equal
                  (healed (spendsOne two (cast "Cass casts Cure Wounds on Bram" "cure-wounds" [])))
                  [ "bram" ]
                  "the one the words name"

              let away = Evolve.fold one [ CharacterMoved(CharacterId "nan", LocationId "ledge") ]
              keepsSlot away (cast "Cass casts Cure Wounds on Nan" "cure-wounds" []) "needs a target"

              keepsSlot two (cast "Cass heals them both" "cure-wounds" [ "bram"; "cass" ]) "at most 1"

              let all = worldOf "bard" 5 |> hurt "bram" 2 |> hurt "mira" 1

              Expect.equal
                  (healed (spendsOne all (cast "Cass casts Mass Healing Word" "mass-healing-word" [])) |> List.sort)
                  [ "bram"; "mira" ]
                  "all who are hurt"
          }

          test "Hex and Hunter's Mark are not laid on a companion, nor on somebody nobody named" {
              let world = worldOf "warlock" 1
              keepsSlot world (cast "Cass hexes Bram" "hex" [ "bram" ]) "a companion"

              keepsSlot
                  world
                  (cast "Cass hexes the robber" "hex" [ "nan" ])
                  "nobody here is its target (Cass hexes the robber)"

              let marked = spendsOne world (cast "Cass hexes the wolf" "hex" [ "wolf" ])
              Expect.isTrue (Active.isUnder "hex" marked.World.Characters[CharacterId "wolf"]) "the wolf"
          }

          test "Mage Armor goes on nobody who wears armour" {
              let world = worldOf "wizard" 1
              keepsSlot world (cast "Cass casts Mage Armor on Bram" "mage-armor" [ "bram" ]) "wears armour"
              let worn = spendsOne world (cast "Cass casts Mage Armor" "mage-armor" [])
              Expect.isTrue (Active.isUnder "mage-armor" worn.World.Characters[cass]) "the caster"
          }

          test "a Divine Spark that the words send to burn a peaceful person burns, and starts the fight" {
              let world = worldOf "cleric" 2 |> hurt "guard" 5

              let spark intent target =
                  { Actor = cass
                    Intent = intent
                    Kind = UseFeature(FeatureId "divine-spark", Some(CharacterId target)) }

              let burns = spark "Cass burns the guard with holy light" "guard"
              Expect.isTrue ((play [ 3; 2 ] world burns).Events |> List.exists _.IsDamaged) "it burns"
              Expect.isNonEmpty (Combat.partyAttacks 1UL 1 world [ burns ]) "the fight is on"

              let heals = play [ 3 ] world (spark "Cass heals the burned guard with holy light" "guard")
              Expect.equal (healed heals) [ "guard" ] "it heals"
          }

          test "a boon cast on the same page helps the roll it was cast for, whichever was written first" {
              let check who skill =
                  { Actor = CharacterId who
                    Intent = $"{who} tries"
                    Kind = Check("a try", SkillCheck skill, Medium, Normal, None) }

              let first actions =
                  SpellAim.boonsFirst (worldOf "cleric" 1) actions
                  |> List.map (fun action -> Id.character action.Actor)

              let guidance = cast "Cass casts Guidance on Bram" "guidance" [ "bram" ]
              Expect.equal (first [ check "bram" Athletics; guidance ]) [ "cass"; "bram" ] "Guidance comes first"

              Expect.equal
                  (first [ check "mira" Stealth; guidance; check "bram" Athletics ])
                  [ "mira"; "cass"; "bram" ]
                  "nothing moves without need"

              let hush = cast "Cass casts Pass without Trace" "pass-without-trace" []

              Expect.equal
                  (first [ check "mira" Athletics; check "bram" Stealth; hush ])
                  [ "mira"; "cass"; "bram" ]
                  "before the first who sneaks"
          }

          test "a night's sleep ends Concentration, also a night that is broken" {
              let world = worldOf "warlock" 5
              let hexed = (spendsOne world (cast "Cass hexes the wolf" "hex" [ "wolf" ])).World
              let rested = Evolve.fold hexed (Rest.restFor 120 (Rng.fixedRolls [ 3 ]) hexed LongRest)
              Expect.isNone rested.Characters[cass].Concentration "asleep, they hold no spell"
              let short = Evolve.fold hexed (Rest.rest (Rng.fixedRolls [ 3 ]) hexed ShortRest)
              Expect.isSome short.Characters[cass].Concentration "an hour by the fire is no sleep"
          }

          test "a Divine Spark heals unless the words plainly burn the one it is on" {
              let world = worldOf "cleric" 2 |> hurt "guard" 3

              for words in
                  [ "to close the guard's wounds"
                    "on the hurt guard"
                    "on the guard, who was hurt in the wolf's attack"
                    "to save the guard from the burning poison"
                    "to soothe the burns on the guard" ] do
                  let spark =
                      { Actor = cass
                        Intent = $"Cass uses Divine Spark {words}"
                        Kind = UseFeature(FeatureId "divine-spark", Some(CharacterId "guard")) }

                  Expect.equal (healed (play [ 3 ] world spark)) [ "guard" ] words
          }

          test "two casters who hold one person both let go in their sleep" {
              let world = worldOf "bard" 3
              let guard = CharacterId "guard"

              let hold who =
                  ConcentrationStarted(
                      CharacterId who,
                      { Spell = "hold-person"
                        Until = None
                        EndsAfterRound = None
                        Holds = [ { Bearer = guard; Effect = Paralyzed } ] }
                  )

              let held = Evolve.fold world [ ConditionAdded(guard, Paralyzed, None); hold "cass"; hold "bram" ]

              let rested = Evolve.fold held (Rest.rest (Rng.fixedRolls [ 3 ]) held LongRest)
              Expect.isFalse (rested.Characters[guard].Conditions.ContainsKey Paralyzed) "the guard is free"
          }

          test "a spell given to the caster alone goes to a foe only when the words mean that foe" {
              for key, level, spell, words in
                  [ "wizard", 1, "burning-hands", "Cass casts Burning Hands at the crate"
                    "wizard", 1, "magic-missile", "Cass casts Magic Missile at the lantern"
                    "bard", 3, "hold-person", "Cass casts Hold Person on the merchant"
                    "warlock", 1, "hex", "Cass casts Hex on the bandit chief" ] do
                  keepsSlot (worldOf key level) (cast words spell [ "cass" ]) "to aim at"

              keepsSlot (worldOf "warlock" 1) (cast "Cass casts Hex on the bandit" "hex" []) "to aim at"
              let shot = spendsOne (worldOf "warlock" 1) (cast "Cass casts Hex and shoots the wolf" "hex" [])
              Expect.isTrue (Active.isUnder "hex" shot.World.Characters[CharacterId "wolf"]) "whom the act strikes at"
              let hexed = spendsOne (worldOf "warlock" 1) (cast "Cass casts Hex" "hex" [])
              Expect.isTrue (Active.isUnder "hex" hexed.World.Characters[CharacterId "wolf"]) "the only foe"
          }

          test "a spell at one creature with a foe and somebody else named strikes the foe" {
              let world = worldOf "cleric" 1

              for others in [ [ "guard"; "wolf" ]; [ "bram"; "wolf" ] ] do
                  let outcome =
                      spendsOne world (cast "Cass casts Guiding Bolt at the wolf to save them" "guiding-bolt" others)

                  Expect.equal outcome.Attacked (Set.ofList (ids [ "wolf" ])) "the wolf"

              keepsSlot
                  world
                  (cast "Cass turns on the guard and Nan with Guiding Bolt" "guiding-bolt" [ "guard"; "nan" ])
                  "at most 1"
          }

          test "healing with nobody named is for one whom the words plainly mean, and who is hurt" {
              let world = worldOf "cleric" 1 |> hurt "cass" 2
              let on words = cast words "cure-wounds" []
              let healedBy action = healed (spendsOne world action)

              Expect.equal
                  (healedBy (on "Cass casts Cure Wounds on herself while Bram keeps watch"))
                  [ "cass" ]
                  "herself"

              keepsSlot world (on "Cass turns from the wolf and casts Cure Wounds") "needs a target"
              keepsSlot world (on "Cass casts Cure Wounds on the old man who cut himself") "needs a target"
              keepsSlot world (on "Cass casts Cure Wounds on Bram") "needs a target"
              let other = worldOf "cleric" 1 |> hurt "bram" 2
              keepsSlot other (on "Cass stands guard and casts Cure Wounds") "needs a target"
          }

          test "a spell for the caster alone is refused for a companion" {
              keepsSlot
                  (worldOf "wizard" 5)
                  (cast "Cass casts Misty Step to send Bram over the wall" "misty-step" [ "bram" ])
                  "only its caster"
          }

          test
              "a boon with the caster listed beside a friend is the friend's, and one's own comes before one's own roll" {
              let world = worldOf "cleric" 1
              let guided = play [ 4 ] world (cast "Cass casts Guidance on Bram" "guidance" [ "cass"; "bram" ])
              Expect.isTrue (Active.isUnder "guidance" guided.World.Characters[CharacterId "bram"]) "on Bram"

              let own =
                  { Actor = cass
                    Intent = "Cass picks the lock"
                    Kind = Check("the lock", SkillCheck SleightOfHand, Medium, Normal, None) }

              let guidance = cast "Cass casts Guidance on herself" "guidance" [ "cass" ]
              Expect.equal (SpellAim.boonsFirst world [ own; guidance ]) [ guidance; own ] "before the lock"
          }

          test "only whom the words name straight after the spell is its aim (the reader's second pass)" {
              let cleric = worldOf "cleric" 2

              // Somebody else does the burning.
              for words, who in
                  [ "As the wolf attacks the guard, Cass uses Divine Spark on him", "guard"
                    "The fever burns Nan; Cass lays Divine Spark on her", "nan"
                    "The wolf comes to attack the guard, and Cass uses Divine Spark", "guard" ] do
                  let spark =
                      { Actor = cass
                        Intent = words
                        Kind = UseFeature(FeatureId "divine-spark", Some(CharacterId who)) }

                  Expect.equal (healed (play [ 3 ] (hurt who 1 cleric) spark)) [ who ] words

              // A boon stays the caster's.
              for key, spell, words, other in
                  [ "cleric", "shield-of-faith", "Cass casts Shield of Faith to protect herself from the wolf", "wolf"
                    "cleric", "shield-of-faith", "Cass casts Shield of Faith as the wolf closes in", "wolf"
                    "wizard", "mage-armor", "Cass casts Mage Armor and stands beside Mira", "mira"
                    "wizard", "mage-armor", "Cass casts Mage Armor before she faces the guard", "guard" ] do
                  let world = worldOf key 1

                  let world =
                      { world with
                          Characters =
                              world.Characters.Add(
                                  cass,
                                  { world.Characters[cass] with
                                      Spells = Some(Set.ofList [ spell ]) }
                              ) }

                  let done' = spendsOne world (cast words spell [ "cass"; other ])
                  Expect.isTrue (Active.isUnder spell done'.World.Characters[cass]) words

              let both = cleric |> hurt "cass" 2 |> hurt "bram" 2

              for words in
                  [ "Cass casts Cure Wounds on Bram, who cannot heal himself"
                    "Cass mutters to herself and casts Cure Wounds on Bram" ] do
                  Expect.equal (healed (spendsOne both (cast words "cure-wounds" []))) [ "bram" ] words

              keepsSlot
                  both
                  (cast "Cass leans on Bram and casts Cure Wounds on the guard" "cure-wounds" [])
                  "needs a target"

              for words in
                  [ "Cass burns the villagers' ropes to free them with Burning Hands"
                    "Cass casts Burning Hands to light the campfire for them"
                    "Cass uses Burning Hands on the crate beside the wolf" ] do
                  keepsSlot (worldOf "wizard" 1) (cast words "burning-hands" [ "cass" ]) "to aim at"

              let bolt =
                  cast "Cass casts Guiding Bolt at the guard while the wolf sleeps" "guiding-bolt" [ "guard"; "wolf" ]

              Expect.equal (spendsOne cleric bolt).Attacked (Set.ofList (ids [ "guard" ])) "the guard, as the words say"

              let foes = Evolve.fold cleric [ AttitudeChanged(CharacterId "guard", Hostile) ]

              let bolt =
                  cast
                      "Cass casts Guiding Bolt at the wolf over the guard's shoulder"
                      "guiding-bolt"
                      [ "guard"; "wolf" ]

              Expect.equal (spendsOne foes bolt).Attacked (Set.ofList (ids [ "wolf" ])) "the wolf"
              keepsSlot foes (cast "Cass casts Guiding Bolt" "guiding-bolt" [ "guard"; "wolf" ]) "at most 1"
          }

          test "with the caster listed, somebody the act only mentions is not struck" {
              let world = worldOf "wizard" 1

              let saved =
                  cast
                      "Cass casts Thunderwave at the wolf to protect the guard"
                      "thunderwave"
                      [ "cass"; "guard"; "wolf" ]

              let druid = worldOf "druid" 1
              Expect.equal (spendsOne druid saved).Attacked (Set.ofList (ids [ "wolf" ])) "the wolf alone"

              keepsSlot
                  world
                  (cast
                      "Cass casts Burning Hands at the crate while the guard watches"
                      "burning-hands"
                      [ "cass"; "guard" ])
                  toAim
          }

          test "doors and webs are no foes, and a burst aimed at somebody does not go off at nobody" {
              for key, spell, words in
                  [ "druid", "thunderwave", "Cass casts Thunderwave at the shutters to push them open"
                    "wizard", "burning-hands", "Cass casts Burning Hands at the webs that hold them" ] do
                  keepsSlot (worldOf key 1) (cast words spell [ "cass" ]) toAim

              for words in [ "Cass casts Burning Hands at the guard"; "Cass casts Burning Hands at the merchant" ] do
                  keepsSlot (withoutWolf (worldOf "wizard" 1)) (cast words "burning-hands" [ "cass" ]) toAim

              // As the Interpreter wrote it in a saved story.
              spendsOne
                  (withoutWolf (worldOf "wizard" 1))
                  (cast "cast burning-hands to repel the lunging scavengers" "burning-hands" [ "cass" ])
              |> ignore

              let slug = cast "cast burning-hands at the wolf" "burning-hands" [ "cass" ]
              Expect.equal (spendsOne (worldOf "wizard" 1) slug).Attacked (Set.ofList (ids [ "wolf" ])) "by its key"
          }

          test "a spell at a thing does not strike whom the act only mentions (the outside reader)" {
              let calm key level = withoutWolf (worldOf key level)

              for key, level, spell, words, answer in
                  [ "bard", 3, "shatter", "Cass casts Shatter on the lock while the guard looks away", [ "guard" ]
                    "cleric",
                    1,
                    "sacred-flame",
                    "Cass casts Sacred Flame at the torch to distract the guard",
                    [ "guard" ]
                    "bard", 3, "shatter", "Cass casts Shatter on the lock and the guard looks away", [ "guard" ]
                    "bard", 3, "shatter", "Cass casts Shatter on the guard's lantern", [ "guard" ]
                    "bard",
                    3,
                    "shatter",
                    "Cass casts Shatter on the lock while the guard looks away",
                    [ "cass"; "guard" ] ] do
                  let world = calm key level
                  let action = cast words spell answer
                  let outcome = play [ 4 ] world action
                  Expect.isNone (refusal outcome) words
                  Expect.isEmpty outcome.Attacked $"{words}: nobody is struck"
                  Expect.isEmpty (Combat.partyAttacks 1UL 1 world [ action ]) $"{words}: no fight"

              // Somebody the act does not name is in the answer: the player says who is meant.
              keepsSlot
                  (calm "bard" 3)
                  (cast "Cass casts Shatter on the lock and the guard looks away" "shatter" [ "guard"; "nan" ])
                  "nobody here is its target"

              // Nothing says at what: not the guard, and the slot is kept.
              keepsSlot
                  (calm "bard" 3)
                  (cast "Cass casts Shatter to break the lock while the guard looks away" "shatter" [ "guard" ])
                  toAim

              keepsSlot
                  (calm "bard" 3)
                  (cast "Cass casts Hold Person on the lock while the guard looks away" "hold-person" [ "guard" ])
                  "needs a creature"
          }

          test "a spell at peaceful people still strikes them, however the act tells it" {
              for words, answer, struck in
                  [ "Cass casts Shatter on the guard", [ "guard" ], [ "guard" ]
                    "Cass casts Shatter at the frightened guard", [ "guard" ], [ "guard" ]
                    "Cass casts Shatter at the guard and Nan", [ "guard"; "nan" ], [ "guard"; "nan" ]
                    "Cass casts Shatter at the guards by the gate", [ "guard" ], [ "guard" ]
                    "Cass blasts the guard with Shatter", [ "guard" ], [ "guard" ]
                    "As the guard draws his sword, Cass casts Shatter at him", [ "guard" ], [ "guard" ]
                    "While the guard sleeps, Cass casts Shatter at the man", [ "guard" ], [ "guard" ]
                    "As the guard turns, Cass blasts the guard with Shatter", [ "guard" ], [ "guard" ]
                    "Cass casts Shatter at the guard while Nan screams", [ "guard"; "nan" ], [ "guard" ]
                    "Cass casts Shatter at the wolf to protect the guard", [ "guard"; "wolf" ], [ "wolf" ] ] do
                  Expect.equal
                      (spendsOne (worldOf "bard" 3) (cast words "shatter" answer)).Attacked
                      (Set.ofList (ids struck))
                      words
          }

          test "a burst at a thing goes off with the caster alone listed; one at a person does not go off at nobody" {
              for key, spell, words in
                  [ "druid", "thunderwave", "Cass casts Thunderwave at the door"
                    "wizard", "burning-hands", "Cass casts Burning Hands at the webs"
                    "wizard", "burning-hands", "Cass casts Burning Hands at the old rope that holds them" ] do
                  let outcome = spendsOne (withoutWolf (worldOf key 1)) (cast words spell [ "cass" ])
                  Expect.isEmpty outcome.Attacked words

              for aim in [ "him"; "the merchant"; "the villagers"; "the guard"; "Nan"; "the frightened guard" ] do
                  keepsSlot
                      (withoutWolf (worldOf "wizard" 1))
                      (cast $"Cass casts Burning Hands at {aim}" "burning-hands" [ "cass" ])
                      toAim
          }

          test "a boon or healing cast on a friend is the friend's, whomever the answer names" {
              let cleric =
                  let world = hurt "bram" 3 (hurt "cass" 3 (worldOf "cleric" 1))

                  Evolve.fold
                      world
                      [ SpellsSet(
                            cass,
                            world.Characters[cass].Spells |> Option.defaultValue Set.empty |> Set.add "shield-of-faith"
                        ) ]

              for answer in [ []; [ "cass" ]; [ "bram" ]; [ "cass"; "bram" ] ] do
                  let shield = spendsOne cleric (cast "Cass casts Shield of Faith on Bram" "shield-of-faith" answer)

                  Expect.isTrue
                      (Active.isUnder "shield-of-faith" shield.World.Characters[CharacterId "bram"])
                      $"{answer}"

                  Expect.isFalse (Active.isUnder "shield-of-faith" shield.World.Characters[cass]) $"{answer}: not hers"
                  let cure = spendsOne cleric (cast "Cass casts Cure Wounds on Bram" "cure-wounds" answer)
                  Expect.equal (healed cure) [ "bram" ] $"{answer}"

              keepsSlot
                  cleric
                  (cast "Cass casts Cure Wounds on Bram and Mira" "cure-wounds" [ "bram"; "mira" ])
                  "at most 1"

              for both in [ "Bram and herself"; "Bram and Cass" ] do
                  keepsSlot
                      cleric
                      (cast $"Cass casts Cure Wounds on {both}" "cure-wounds" [ "bram"; "cass" ])
                      "at most 1"

              let own = spendsOne cleric (cast "Cass casts Shield of Faith on herself" "shield-of-faith" [])
              Expect.isTrue (Active.isUnder "shield-of-faith" own.World.Characters[cass]) "her own"
          }

          test "a curse at somebody who is not here is not laid on the foe who is" {
              keepsSlot
                  (worldOf "warlock" 1)
                  (cast "Cass casts Hex on the merchant while the wolf watches" "hex" [])
                  toAim
          }

          test "a spell at something that is nobody here does not name whom the words leave out" {
              let world = worldOf "wizard" 1
              let nan = world.Characters.Values |> Seq.find (fun person -> person.Name = "Nan")

              let away =
                  Evolve.fold
                      world
                      [ LocationCreated
                            { world.Locations[world.PartyLocation] with
                                Id = LocationId "far-shed"
                                Exits = [] }
                        CharacterMoved(nan.Id, LocationId "far-shed") ]

              for current in [ world; away ] do
                  keepsSlot
                      current
                      (cast "Cass throws a Fire Bolt at the creature" "fire-bolt" [ Id.character nan.Id ])
                      "nobody here is its target (Cass throws a Fire Bolt at the creature)"

              keepsSlot
                  away
                  (cast "Cass throws a Fire Bolt at Nan" "fire-bolt" [ Id.character nan.Id ])
                  "Nan is not here"
          }

          test "a spell for the caster alone is refused for a friend outside the party" {
              keepsSlot
                  (worldOf "wizard" 5)
                  (cast "Cass casts Misty Step to carry Nan across the gap" "misty-step" [ "nan" ])
                  "only its caster"
          }

          test "the guard dog is not the guard" {
              keepsSlot
                  (worldOf "cleric" 1)
                  (cast "Cass casts Guiding Bolt at the guard dog" "guiding-bolt" [ "guard"; "wolf" ])
                  "at most 1"
          }

          test "a boon does not go back past a rest" {
              let sneaks =
                  { Actor = CharacterId "bram"
                    Intent = "Bram sneaks"
                    Kind = Check("past the guard", SkillCheck Stealth, Medium, Normal, None) }

              let rests =
                  { Actor = CharacterId "bram"
                    Intent = "they sleep"
                    Kind = TakeRest LongRest }

              let acts = [ sneaks; rests; cast "At dawn Cass casts Pass without Trace" "pass-without-trace" [] ]
              Expect.equal (SpellAim.boonsFirst (worldOf "druid" 3) acts) acts "as they were"
          }

          test "a ritual comes after the page's rolls, so that no minute's boon runs out before them" {
              let world = worldOf "druid" 1
              let guidance = cast "Cass casts Guidance on Bram" "guidance" [ "bram" ]
              let speak = cast "Cass speaks with the stag" "speak-with-animals" [ "stag" ]

              let seeks =
                  { Actor = CharacterId "bram"
                    Intent = "Bram looks for tracks"
                    Kind = Check("tracks", SkillCheck Survival, Medium, Normal, None) }

              let rests =
                  { Actor = CharacterId "bram"
                    Intent = "they rest"
                    Kind = TakeRest ShortRest }

              Expect.equal (SpellAim.boonsFirst world [ guidance; speak; seeks ]) [ guidance; seeks; speak ] "last"
              Expect.equal (SpellAim.boonsFirst world [ speak; rests; seeks ]) [ speak; rests; seeks ] "not past a rest"
          }

          test "Detect Magic is a ritual, and lasts its ten minutes from the end of it" {
              let world = Evolve.fold (worldOf "druid" 1) [ SpellsSet(cass, set [ "detect-magic" ]) ]
              let outcome = asRitual world (cast "Cass casts Detect Magic" "detect-magic" [])
              let ends = outcome.World.Characters[cass].Concentration |> Option.bind _.Until
              Expect.equal ends (Some(GameTime(World.minutes world.Clock + 20))) "ten minutes left"

              Expect.equal
                  ([ Minutes 10; Minutes 25; Moments 30; Hours 2 ] |> List.map (Clock.beside 10))
                  [ Moments 6; Minutes 15; Moments 30; Hours 2 ]
                  "the storyteller's time counts the ritual once"

              Expect.equal (Clock.beside 0 (Minutes 10)) (Minutes 10) "no ritual"
          }

          test "Spirit Guardians circle the caster: foes here are struck, and no friend, whoever is listed" {
              let world = Evolve.fold (worldOf "cleric" 5) [ SpellsSet(cass, set [ "spirit-guardians" ]) ]

              let bram = CharacterId "bram"
              let slots (world: World) = world.Characters[cass].Resources[Spellcasting.slotPool 3].Current

              for targets in [ []; [ "cass" ]; [ "bram"; "cass" ] ] do
                  let act = cast "Cass casts Spirit Guardians round the four of them" "spirit-guardians" targets

                  for current, struck in [ world, true; withoutWolf world, false ] do
                      let outcome = play [ 4 ] current act
                      Expect.isNone (refusal outcome) $"{targets}"
                      Expect.equal (slots outcome.World) (slots current - 1) "the slot"
                      Expect.isSome outcome.World.Characters[cass].Concentration "held"

                      let hurt =
                          outcome.World.Characters[CharacterId "wolf"].Hp <> current.Characters[CharacterId "wolf"].Hp

                      Expect.equal hurt struck "the wolf"
                      Expect.equal outcome.World.Characters[bram].Hp current.Characters[bram].Hp "no friend"
          }

          test "a scroll is no weapon: the players are told that the game has no rule for it" {
              let world = worldOf "wizard" 5
              let bram = CharacterId "bram"
              let sword = world.Items.Values |> Seq.find (fun item -> item.Kind.IsWeapon)

              let scroll =
                  { sword with
                      Id = ItemId "scroll-of-fireball"
                      Name = "Scroll of Fireball"
                      Kind = Gear
                      Holder = HeldBy bram }

              let world =
                  { world with
                      Items = world.Items.Add(scroll.Id, scroll) }

              let reads weapon =
                  { Actor = bram
                    Intent = "Bram reads the scroll out at the wolf"
                    Kind = Attack(CharacterId "wolf", Some weapon) }

              let settled = Mechanics.settleScroll world (reads scroll.Id)
              Expect.equal settled.Kind (Impossible Mechanics.noScrolls) "refused"
              Expect.equal (Refusals.forPlayers [ "Bram" ] Mechanics.noScrolls) Mechanics.noScrolls "in these words"
              Expect.equal (Mechanics.settleScroll world (reads sword.Id)) (reads sword.Id) "a sword strikes"
          }

          test "no slot left is the reason, though nobody here is the target either" {
              let world = worldOf "wizard" 1
              let world = Evolve.fold world [ SpellsSet(cass, set [ "magic-missile" ]) ]
              let act = cast "Cass sends darts at the thing in the dark" "magic-missile" [ "bram" ]
              let spent = Evolve.fold world [ ResourceSet(cass, Spellcasting.slotPool 1, 0) ]
              let reason current = refusal (play [ 4 ] current act) |> Option.defaultValue ""
              Expect.stringContains (reason spent) "has no level 1 spell slot left" "spent"
              Expect.isFalse ((reason world).Contains "slot") "with a slot, the target"
          }

          test "a hero lets a spell go in words" {
              let holding spell world =
                  Evolve.fold
                      world
                      [ ConcentrationStarted(
                            cass,
                            { Spell = spell
                              Until = None
                              EndsAfterRound = None
                              Holds = [] }
                        ) ]

              let world = worldOf "bard" 5
              let laughing = holding "hideous-laughter" world

              let lets current (line: string) =
                  Spellcasting.letGo current current line |> List.exists _.IsConcentrationEnded

              for line in
                  [ "Cass lets the laughter go and steps back."
                    "Cass lets go of Hideous Laughter."
                    "Cass drops the spell, and Bram runs in."
                    "Cass steps back and drops her concentration."
                    "Cass stops concentrating on Hideous Laughter." ] do
                  Expect.isTrue (lets laughing line) line
                  Expect.isFalse (lets world line) $"{line} (nothing held)"

              for line in
                  [ "Cass will not let the laughter go."
                    "Cass lets the wolf go."
                    "\"Let the spell go!\" says Bram."
                    "Bram laughs, and the laughter goes on."
                    "Cass drops her sword and lets out a laugh."
                    "Cass doesn’t drop the spell."
                    "Cass refuses to drop the spell."
                    "Cass grits her teeth instead of dropping the spell."
                    "Bram tries to stop the spell the hag is weaving."
                    "Cass stops the spell the hag is weaving."
                    "Cass hits the witch so that she drops the spell." ] do
                  Expect.isFalse (lets laughing line) line

              for spell, line in
                  [ "spiritual-weapon", "Cass drops her weapon and raises her hands."
                    "flame-blade", "Cass drops her blade."
                    "faerie-fire", "Cass stops the fire from spreading."
                    "hold-person", "Cass stops the person at the gate."
                    "silence", "Cass lets the silence go on."
                    "silence", "Cass ends the silence with a cough."
                    "bless", "Cass lets the bless go on." ] do
                  Expect.isFalse (lets (holding spell world) line) line

              Expect.isTrue (lets (holding "silence" world) "Cass ends the Silence spell.") "a plain word with 'spell'"

              let shield =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId "oak-shield"
                      Name = "Oak Shield"
                      Holder = HeldBy cass }

              let warded =
                  { holding "shield-of-faith" world with
                      Items = world.Items.Add(shield.Id, shield) }

              Expect.isTrue (lets warded "Cass lets the Shield of Faith go.") "by its name"
              Expect.isTrue (lets (holding "bless" world) "Cass lets the bless go.") "a name of one word"

              let anew = laughing |> holding "bless"

              Expect.isEmpty
                  (Spellcasting.letGo laughing anew "Cass lets the laughter go and blesses them.")
                  "replaced already"
          }

          test "a ritual needs no slot, but its ten minutes; in a fight it costs one" {
              let world = worldOf "druid" 1
              let speak = cast "Cass speaks with the stag" "speak-with-animals" [ "stag" ]

              let without = Evolve.fold world [ ResourceSet(cass, Spellcasting.slotPool 1, 0) ]

              asRitual without speak |> ignore

              // What lasts a minute is over when the ritual is.
              let bram = CharacterId "bram"
              let active (world: World) = world.Characters[bram].Active |> Option.defaultValue []

              let guided =
                  Evolve.fold
                      without
                      [ FeatureStarted(bram, ClassFeatures.lasting without (Spelled("guidance", cass)) 1) ]

              Expect.isNonEmpty (active guided) "guided"
              Expect.isEmpty (active (asRitual guided speak).World) "no longer"

              let fighting world =
                  Evolve.fold
                      world
                      [ FightBegan
                            { Round = 1
                              Order = []
                              Timers = []
                              StartedOnPage = 1
                              Fled = None
                              Edges = None } ]

              let request: CastSpell.Cast =
                  { Caster = cass
                    Spell = "speak-with-animals"
                    SlotLevel = None
                    Targets = [] }

              let inFight = CastSpell.cast (Rng.fixedRolls [ 4 ]) (fighting world) request
              let events = (Expect.wantOk inFight "cast").Events
              Expect.contains events (ResourceSet(cass, Spellcasting.slotPool 1, slotsLeft world - 1)) "a slot"
              Expect.isFalse (events |> List.exists _.IsTimeAdvanced) "and no minutes"
              Expect.isError (CastSpell.cast (Rng.fixedRolls [ 4 ]) (fighting without) request) "no slot, no spell"
          }

          test "a spell thrown at the foes leaves a captive alone, unless it is cast at them" {
              let world, _ = apply (worldOf "wizard" 1) [ npc "Marlow" (Some "bandit") ]
              let marlow = CharacterId "marlow"
              let world = Evolve.fold world [ AttitudeChanged(marlow, Hostile); TagSet(Character marlow, "tied-up") ]

              let struck intent =
                  (play [ 3 ] world (cast intent "burning-hands" [ "cass" ])).Events
                  |> List.choose (function
                      | Damaged(who, _, _, _, _) -> Some who
                      | _ -> None)
                  |> List.distinct

              Expect.equal (struck "Cass casts Burning Hands") [ CharacterId "wolf" ] "the wolf alone"
              Expect.equal (struck "Cass casts Burning Hands at Marlow") [ marlow ] "as the words say"
          } ]
