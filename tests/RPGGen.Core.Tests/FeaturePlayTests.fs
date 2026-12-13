/// Class features in play (#27 wiring, docs/design/class-features.md): which features the player's words offer, a use
/// on a page and in a round (a Bonus Action beside the action), and the Bardic die on a failed check.
module RPGGen.Core.Tests.FeaturePlayTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private pc name classKey abilities skills gear : Setup.PcSpec =
    { Name = name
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

let private greataxe: Setup.GearSpec =
    { Name = "Greataxe"
      Kind = Weapon "greataxe"
      Equip = true }

let private id = CharacterId
let private una = id "una"
let private lyra = id "lyra"
let private cora = id "cora"
let private kai = id "kai"
let private pell = id "pell"
let private bramId = id "bram"
let private miraId = id "mira"
let private wolfId = id "wolf"

/// Una the barbarian, Lyra the bard, Cora the cleric, Kai the monk, Pell the paladin, Bram the fighter and Mira the
/// rogue, with a Hostile wolf and Old Tam looking on.
let private party =
    let members =
        [ pc "Una" "barbarian" (scores 16 14 14 8 12 10) [ Athletics; Survival ] [ greataxe ]
          pc "Lyra" "bard" (scores 8 14 12 10 12 16) [ Performance; Persuasion; Insight ] []
          pc "Cora" "cleric" (scores 13 10 14 8 16 12) [ Insight; Medicine ] []
          pc "Kai" "monk" (scores 10 16 12 10 14 8) [ Acrobatics; Stealth ] []
          pc "Pell" "paladin" (scores 16 10 14 8 12 14) [ Athletics; Insight ] []
          bram
          mira ]

    let events = Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party"
    let built, _ = apply (Evolve.fold Evolve.empty events) [ npc "Wolf" (Some "wolf"); npc "Old Tam" None ]
    Evolve.fold built [ AttitudeChanged(wolfId, Hostile) ]

/// Everyone in the party at `level`: the level, then the pools it brings.
let private atLevel level (current: World) =
    current.Party
    |> List.fold
        (fun (soFar: World) member' ->
            let character = soFar.Characters[member']

            Evolve.fold
                soFar
                (LevelGained(member', level, character.Hp) :: ClassFeatures.levelUp character level
                 @ Spellcasting.levelUp character level))
        current

let private level2 = atLevel 2 party
let private level3 = atLevel 3 party

let private who (member': CharacterId) (current: World) = current.Characters[member']
let private uses member' pool (current: World) = (who member' current).Resources[pool].Current

let private hurt amount member' (current: World) =
    Evolve.fold current (Decide.damage (who member' current) amount Piercing "a test")

let private feature key target : ActionKind = UseFeature(FeatureId key, target)

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private axe = World.itemsHeldBy una party |> List.find (fun item -> item.Name = "Greataxe") |> _.Id

let private refusals (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Refused(actor, reason) -> Some(actor, reason)
        | _ -> None)

let private attacks (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, hit, _, damage) -> Some(attacker, target, hit, damage)
        | _ -> None)

let private offeredTo (current: World) (input: string) =
    ClassFeatures.offered current input current.Party
    |> List.map (fun (character, entries) -> Id.character character.Id, entries |> List.map _.Key)

// ---------- the gate ----------

[<Tests>]
let gate =
    testList
        "features offered"
        [ test "a feature is offered to the member the words name, when they have it" {
              Expect.equal (offeredTo party "Una flies into a rage and charges the wolf.") [ "una", [ "rage" ] ] "Una"

              Expect.equal
                  (offeredTo party "Bram grits his teeth and draws on his second wind.")
                  [ "bram", [ "second-wind" ] ]
                  "Bram"

              Expect.equal
                  (offeredTo party "Pell lays her hands on Bram's wound.")
                  [ "pell", [ "lay-on-hands" ] ]
                  "only Pell has it, though Bram is named too"

              Expect.equal
                  (offeredTo party "Lyra inspires Mira with a verse.")
                  [ "lyra", [ "bardic-inspiration" ] ]
                  "Lyra"
          }

          test "a member without the feature is offered nothing, and plain words offer nothing" {
              Expect.isEmpty (offeredTo party "Mira flies into a rage.") "a rogue has no Rage"
              Expect.isEmpty (offeredTo party "Una takes courage and climbs the average cliff.") "no whole word"
              Expect.isEmpty (offeredTo party "Mira climbs the cliff while Bram holds the rope.") "no feature named"

              Expect.isEmpty
                  (offeredTo party "Bram says \"I could do with a second wind\" and sits down.")
                  "a quoted line is a character speaking"
          }

          test "with nobody named, every member who has the feature is offered it" {
              Expect.equal (offeredTo party "I fly into a rage!") [ "una", [ "rage" ] ] "only Una rages"
          }

          test "the class level gates a feature, and Channel Divinity offers each class its own effects" {
              let words = "Cora channels her divinity at the wolf while Pell channels divinity too."
              Expect.isEmpty (offeredTo party words) "nobody has it at level 1"
              Expect.equal (offeredTo level2 words) [ "cora", [ "divine-spark"; "turn-undead" ] ] "Cleric 2"

              Expect.equal
                  (offeredTo level3 words)
                  [ "cora", [ "divine-spark"; "turn-undead" ]; "pell", [ "divine-sense" ] ]
                  "Paladin 3"

              Expect.isEmpty (offeredTo party "Kai lashes out in a flurry of blows.") "no Focus at Monk 1"

              Expect.equal
                  (offeredTo level2 "Kai lashes out in a flurry of blows.")
                  [ "kai", [ "flurry-of-blows" ] ]
                  "Monk 2"

              Expect.equal
                  (ClassFeatures.offeredKeys (ClassFeatures.offered level3 words level3.Party))
                  [ "divine-sense"; "divine-spark"; "turn-undead" ]
                  "the enum: each key once, sorted"
          }

          test "every usable feature's key is unique and its data is the SRD's" {
              let keys = Features.usable |> List.map _.Key
              Expect.equal (List.distinct keys) keys "unique keys"

              let actions =
                  Features.usable |> List.filter (fun entry -> entry.Timing = Features.FullAction) |> List.map _.Key

              // SRD 5.2.1: Divine Spark and Turn Undead are Magic actions; every other one is a Bonus Action.
              Expect.equal actions [ "divine-spark"; "turn-undead" ] "the two Magic actions"
          } ]

// ---------- a feature the class lacks (#177) ----------

/// The actions after the feature check, each as its actor and its refusal (None: kept as the Interpreter wrote it).
let private lackingChecked (current: World) (input: string) (actions: PlannedAction list) =
    ClassFeatures.refuseLacking current input actions
    |> List.map (fun action ->
        Id.character action.Actor,
        match action.Kind with
        | Impossible reason -> Some reason
        | _ -> None)

let private persuade = Check("rallying them", SkillCheck Persuasion, Medium, Normal, None)
let private religion = Check("a prayer", SkillCheck Religion, Medium, Normal, None)

[<Tests>]
let lacking =
    testList
        "a feature the class lacks (#177)"
        [ test "a member named using a feature their class lacks has their actions refused, with the reason" {
              Expect.equal
                  (lackingChecked level3 "Kai lays his hands on Bram to heal him by faith." [ act kai "heal" religion ])
                  [ "kai", Some "no Lay on Hands is used: Kai has no Lay on Hands" ]
                  "a monk's Lay on Hands, though Bram is named too"

              Expect.equal
                  (lackingChecked
                      level3
                      "Una calls a divine spark down on the wolf."
                      [ act una "spark" (Attack(wolfId, None)) ])
                  [ "una", Some "no Divine Spark is used: Una has no Divine Spark" ]
                  "a barbarian's Divine Spark, written as an attack"

              Expect.equal
                  (lackingChecked level3 "Mira uses patient defense." [ act miraId "wait" (Dodge "waits") ])
                  [ "mira", Some "no Patient Defense is used: Mira has no Patient Defense" ]
                  "a rogue's Patient Defense, used"

              Expect.equal
                  (lackingChecked level3 "Mira spends focus on patient defense." [ act miraId "wait" (Dodge "waits") ])
                  [ "mira", Some "no Patient Defense is used: Mira has no Patient Defense" ]
                  "spent on"

              // Ryan, 13 Dec: settling into a patient defense is a stance anyone may take.
              Expect.equal
                  (lackingChecked level3 "Mira settles into a patient defense." [ act miraId "wait" (Dodge "waits") ])
                  [ "mira", None ]
                  "a rogue's stance is the Interpreter's"

              Expect.equal
                  (lackingChecked party "Lyra uses step of the wind to dash past the wolf." [ act lyra "dash" persuade ])
                  [ "lyra", Some "no Step of the Wind is used: Lyra has no Step of the Wind" ]
                  "a bard's Step of the Wind"

              Expect.equal
                  (lackingChecked party "Mira gives Bram a bardic inspiration." [ act miraId "rally" persuade ])
                  [ "mira", Some "no Bardic Inspiration is used: Mira has no Bardic Inspiration" ]
                  "a rogue's Bardic Inspiration"
          }

          test "the class level counts, and Channel Divinity is refused only when no option it names is the member's" {
              let words = "Pell channels her divinity."
              let pellPrays = [ act pell "pray" religion ]

              Expect.equal
                  (lackingChecked party words pellPrays)
                  [ "pell",
                    Some "no Channel Divinity is used: Pell has no Channel Divinity yet (a level 3 paladin feature)" ]
                  "Paladin 1: none yet; the shared name is the feature's"

              Expect.equal (lackingChecked level3 words pellPrays) [ "pell", None ] "Paladin 3: Divine Sense"

              Expect.equal
                  (lackingChecked level3 "Pell sends a divine spark at the wolf." pellPrays)
                  [ "pell", Some "no Divine Spark is used: Pell has no Divine Spark" ]
                  "a paladin has Channel Divinity but not the cleric's Divine Spark"

              Expect.equal
                  (lackingChecked level2 "Cora sends a divine spark at the wolf." [ act cora "spark" religion ])
                  [ "cora", None ]
                  "a Cleric 2 has it"
          }

          test "words that are also plain English refuse nobody" {
              let kept input actions =
                  Expect.isTrue
                      (lackingChecked level3 input actions |> List.forall (snd >> Option.isNone))
                      $"kept: {input}"

              kept
                  "Mira flies into a rage and stabs the wolf with her dagger."
                  [ act miraId "stab" (Attack(wolfId, None)) ]

              kept "Mira tells Old Tam how her grandmother would rage at tax men." [ act miraId "talk" persuade ]
              kept "Mira catches her second wind and climbs on." [ act miraId "climb" persuade ]
              kept "Bram inspires the villagers with a speech." [ act bramId "rally" persuade ]
              kept "Bram lashes out at the wolf in a flurry of blows." [ act bramId "flurry" (Attack(wolfId, None)) ]
              kept "Kai lays his hands on the door and listens." [ act kai "listen" persuade ]
              kept "Kai lays a hand on Bram's shoulder to steady him." [ act kai "steady" persuade ]
              kept "Bram lays a hand on Mira's cut to heal it." [ act bramId "tend" persuade ]
              kept "Bram lays his hands on the cart wheel to mend it." [ act bramId "mend" persuade ]
              kept "Kai lays his hands on the altar and prays to be healed." [ act kai "pray" religion ]
              kept "Mira hums a bardic tune by the fire." [ act miraId "hum" persuade ]
          }

          test "who uses it: the clause's member, else the sentence's, else the only actor; never someone else asked" {
              Expect.equal
                  (lackingChecked
                      level3
                      "Bram holds the door while Kai lays on hands."
                      [ act bramId "hold" persuade; act kai "heal" religion ])
                  [ "bram", None; "kai", Some "no Lay on Hands is used: Kai has no Lay on Hands" ]
                  "only Kai, the clause's member"

              Expect.equal
                  (lackingChecked level3 "Kai helps Bram up, then lays on hands." [ act kai "heal" religion ])
                  [ "kai", Some "no Lay on Hands is used: Kai has no Lay on Hands" ]
                  "the clause names nobody: the sentence's first member"

              Expect.equal
                  (lackingChecked level3 "I lay on hands to mend the cut." [ act miraId "heal" religion ])
                  [ "mira", Some "no Lay on Hands is used: Mira has no Lay on Hands" ]
                  "nobody named: the only actor"

              Expect.equal
                  (lackingChecked
                      level3
                      "I lay on hands to mend the cut."
                      [ act miraId "heal" religion; act bramId "watch" persuade ])
                  [ "mira", None; "bram", None ]
                  "nobody named and two actors: the Interpreter decides"

              Expect.equal
                  (lackingChecked level3 "Mira asks Old Tam to lay on hands." [ act miraId "ask" persuade ])
                  [ "mira", None ]
                  "someone else is asked"

              Expect.equal
                  (lackingChecked
                      level3
                      "Kai asks Pell to lay on hands."
                      [ act kai "ask" persuade; act pell "heal" religion ])
                  [ "kai", None; "pell", None ]
                  "a member who has it is named in the clause"

              Expect.equal
                  (lackingChecked
                      level3
                      "Una asks Cora for a divine spark."
                      [ act una "ask" persuade; act cora "spark" religion ])
                  [ "una", None; "cora", None ]
                  "the cleric is named in the clause"

              Expect.equal
                  (lackingChecked level3 "Pell lays on hands while Kai watches." [ act pell "heal" religion ])
                  [ "pell", None ]
                  "the paladin has it"
          }

          test "coordinator review (#177): someone else may be the user, so nobody is refused" {
              let kept input actions =
                  Expect.isTrue
                      (lackingChecked level3 input actions |> List.forall (snd >> Option.isNone))
                      $"kept: {input}"

              let kaiHeals = [ act kai "heal" religion ]
              // 1. The sentence names a member who has it, or someone else here, outside the clause.
              kept "Kai turns to Pell and asks her to lay on hands." kaiHeals
              kept "Old Tam kneels by Kai, then lays on hands." kaiHeals
              kept "Pell kneels, and with Kai's help lays on hands on Bram." kaiHeals
              // 2. Names after the feature, receiving it, and someone asked who is not here.
              kept "Kai asks for a bardic inspiration from Lyra." kaiHeals
              kept "Mira asks the priest to lay on hands on Bram." [ act miraId "ask" persuade ]

              let inspired =
                  Evolve.fold level3 [ FeatureStarted(bramId, ClassFeatures.lasting level3 (Inspired(6, lyra)) 60) ]

              Expect.equal
                  (lackingChecked
                      inspired
                      "Bram uses the bardic inspiration to steady his climb."
                      [ act bramId "climb" persuade ])
                  [ "bram", None ]
                  "Bram holds a die he was given"

              Expect.equal
                  (lackingChecked
                      level3
                      "Bram uses the bardic inspiration to steady his climb."
                      [ act bramId "climb" persuade ])
                  [ "bram", Some "no Bardic Inspiration is used: Bram has no Bardic Inspiration" ]
                  "without a die, Bram's own is refused"
              // 3. Lie, not lay.
              kept "Mira is laying on hands and knees under the cart." [ act miraId "crawl" persuade ]
              // 4. Hands laid on: only the SRD's words or "by faith" in the same clause.
              kept
                  "Kai lays his hands on Bram to hold him still while Pell mends the wound by faith."
                  [ act kai "hold" persuade ]

              kept "Bram lays both hands on Mira's wound to heal it." [ act bramId "tend" persuade ]
              kept "Kai lays his hands on the old cart wheel to mend it." kaiHeals
              kept "Kai lays his hands on Bram to see if he is healthy." kaiHeals
              // 5. The first person, with another member named.
              kept "Bram holds the wolf off while I lay on hands on him." [ act bramId "hold" persuade ]
              // 6. Plain-English uses of the names.
              kept "Kai watches the bandit turn undead." [ act kai "watch" persuade ]
              kept "Kai watches as they turn undead." [ act kai "watch" persuade ]
              kept "Mira feels a divine spark of hope." [ act miraId "hope" persuade ]
              // 6, re-review: no use verb, a reported clause, a modal.
              kept "Mira sees a divine spark in the child's eyes." [ act miraId "look" persuade ]
              kept "Mira has a divine sense that the shrine is cursed." [ act miraId "sense" persuade ]
              kept "Kai fears Bram will turn undead." [ act kai "fear" persuade; act bramId "wait" persuade ]
              kept "Kai will turn undead if he falls." [ act kai "wait" persuade ]
              // Ryan, 13 Dec: a cleric's hands laid on "by faith" may be a healing spell.
              kept "Cora lays her hands on Bram to heal him by faith." [ act cora "heal" religion ]
              // 7. Channel Divinity's options together.
              kept "Pell channels divinity to turn undead." [ act pell "pray" religion ]
          }

          test "coordinator review (#177): the use is still refused in other tenses and in the first person" {
              Expect.equal
                  (lackingChecked level3 "Cora lays on hands." [ act cora "heal" religion ])
                  [ "cora", Some "no Lay on Hands is used: Cora has no Lay on Hands" ]
                  "the SRD's name refuses a cleric still"

              Expect.equal
                  (lackingChecked level3 "Kai laid on hands." [ act kai "heal" religion ])
                  [ "kai", Some "no Lay on Hands is used: Kai has no Lay on Hands" ]
                  "laid on hands"

              Expect.equal
                  (lackingChecked level3 "Bram channeled his divinity." [ act bramId "pray" religion ])
                  [ "bram", Some "no Channel Divinity is used: Bram has no Channel Divinity" ]
                  "channeled divinity"

              Expect.equal
                  (lackingChecked level3 "I lay on hands while the wolf circles." [ act kai "heal" religion ])
                  [ "kai", Some "no Lay on Hands is used: Kai has no Lay on Hands" ]
                  "the first person, the only actor, unnamed"

              Expect.equal
                  (lackingChecked level3 "Kai turns undead." [ act kai "pray" religion ])
                  [ "kai", Some "no Turn Undead is used: Kai has no Turn Undead" ]
                  "a monk's Turn Undead"

              Expect.equal
                  (lackingChecked level3 "Kai turned undead back from the gate." [ act kai "pray" religion ])
                  [ "kai", Some "no Turn Undead is used: Kai has no Turn Undead" ]
                  "turned undead"

              Expect.equal
                  (lackingChecked level3 "Kai tries to turn undead." [ act kai "pray" religion ])
                  [ "kai", Some "no Turn Undead is used: Kai has no Turn Undead" ]
                  "to turn undead"

              Expect.equal
                  (lackingChecked level3 "Bram uses his divine sense." [ act bramId "sense" persuade ])
                  [ "bram", Some "no Divine Sense is used: Bram has no Divine Sense" ]
                  "a use verb before Divine Sense"

              Expect.equal
                  (lackingChecked party "Kai uses patient defense." [ act kai "wait" persuade ])
                  [ "kai", Some "no Patient Defense is used: Kai has no Patient Defense yet (a level 2 monk feature)" ]
                  "a Monk 1: not yet"
          }

          test "a quoted line is a character speaking, and an action already refused keeps its reason" {
              Expect.equal
                  (lackingChecked level3 "Kai says \"I wish I could lay on hands\"." [ act kai "talk" persuade ])
                  [ "kai", None ]
                  "quoted"

              Expect.equal
                  (lackingChecked level3 "Kai lays on hands." [ act kai "heal" (Impossible "Kai is asleep") ])
                  [ "kai", Some "Kai is asleep" ]
                  "the first refusal stands"
          } ]

// ---------- a page ----------

let private run rolls (current: World) (actions: PlannedAction list) =
    Mechanics.run (Rng.fixedRolls rolls) current actions

[<Tests>]
let pages =
    testList
        "features on a page"
        [ test "Second Wind heals and spends a use; with none left it is refused and says so" {
              let hurtBram = hurt 9 bramId party

              let outcome =
                  run [ 4 ] hurtBram [ act bramId "Bram draws on his second wind" (feature "second-wind" None) ]

              Expect.equal outcome.Rolls [ Unrolled bramId ] "no d20"
              Expect.equal (who bramId outcome.World).Hp.Current ((who bramId hurtBram).Hp.Current + 5) "1d10 (4) + 1"
              Expect.equal (uses bramId Features.Pools.secondWind outcome.World) 1 "one use left"

              let spent = Evolve.fold hurtBram [ ResourceSet(bramId, Features.Pools.secondWind, 0) ]
              // No dice: `fixedRolls []` throws on any roll.
              let refused = run [] spent [ act bramId "Bram draws on his second wind" (feature "second-wind" None) ]

              Expect.equal
                  refused.Rolls
                  [ Refused(bramId, "no Second Wind is used: Bram has none left") ]
                  "the refusal says the feature is not used"

              Expect.isEmpty refused.Events "nothing changes"
          }

          test "a feature the actor does not have is refused" {
              let outcome = run [] party [ act miraId "Mira flies into a rage" (feature "rage" None) ]
              Expect.equal outcome.Rolls [ Refused(miraId, "no Rage is used: Mira has no Rage") ] "a rogue"
          }

          test "Rage and an attack on one page: the Rage starts, then the hit carries Rage Damage" {
              let outcome =
                  run
                      [ 15; 3 ]
                      party
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe)) ]

              Expect.isTrue (Sheet.raging (who una outcome.World)) "raging"
              Expect.equal (uses una Features.Pools.rage outcome.World) 1 "one Rage spent"
              // 1d12 (3) + 3 Strength + 2 Rage Damage.
              Expect.equal (attacks outcome.Rolls) [ una, wolfId, true, 8 ] "the hit, with Rage Damage"
              Expect.isTrue (outcome.Attacked.Contains wolfId) "the wolf was attacked"
          }

          test "Lay on Hands heals what is missing from the pool, the paladin when nobody is named" {
              let hurtBoth = party |> hurt 3 bramId |> hurt 2 pell

              let outcome =
                  run
                      []
                      hurtBoth
                      [ act pell "Pell lays her hands on Bram" (feature "lay-on-hands" (Some bramId))
                        act pell "Pell lays on hands" (feature "lay-on-hands" None) ]

              Expect.equal (who bramId outcome.World).Hp.Current (who bramId party).Hp.Current "Bram is whole"
              Expect.equal (who pell outcome.World).Hp.Current (who pell party).Hp.Current "Pell too"
              Expect.equal (uses pell Features.Pools.layOnHands outcome.World) 0 "3 + 2 of the 5"

              let unhurt =
                  run [] party [ act pell "Pell lays her hands on Bram" (feature "lay-on-hands" (Some bramId)) ]

              Expect.equal unhurt.Rolls [ Refused(pell, "no Lay on Hands is used: Bram is not hurt") ] "nothing to heal"
          }

          test "Lay on Hands ends Poisoned when the words say poison" {
              let poisoned = Evolve.fold (hurt 3 bramId party) [ ConditionAdded(bramId, Poisoned, None) ]

              let outcome =
                  run
                      []
                      poisoned
                      [ act
                            pell
                            "Pell lays her hands on Bram and draws the poison out"
                            (feature "lay-on-hands" (Some bramId)) ]

              Expect.isFalse ((who bramId outcome.World).Conditions.ContainsKey Poisoned) "cured"
              Expect.equal (who bramId outcome.World).Hp.Current (who bramId poisoned).Hp.Current "not healed"
              Expect.equal (uses pell Features.Pools.layOnHands outcome.World) 0 "5 spent"
          }

          test "the cure question's answer decides over the words (#181)" {
              let poisoned = Evolve.fold (hurt 3 bramId party) [ ConditionAdded(bramId, Poisoned, None) ]

              let touch =
                  act pell "Pell lays her hands on Bram to purge the toxin" (feature "lay-on-hands" (Some bramId))

              let answered answer = RulingAnswers.none.Add((pell, touch.Intent), CureAnswer answer)

              let cured (outcome: Mechanics.Outcome) = not ((who bramId outcome.World).Conditions.ContainsKey Poisoned)

              Expect.equal
                  (Rulings.cureAsked poisoned touch |> Option.map (fun (paladin, touched) -> paladin.Id, touched.Id))
                  (Some(pell, bramId))
                  "asked: Bram is Poisoned"

              Expect.isNone (Rulings.cureAsked party touch) "not asked: nobody is Poisoned"
              Expect.isFalse (cured (run [] poisoned [ touch ])) "no poison word: the words heal"

              Expect.isTrue
                  (cured (Mechanics.runAnswered None (answered true) (Rng.fixedRolls []) poisoned [ touch ]))
                  "POISON"

              let poisonWords =
                  { touch with
                      Intent = "Pell lays her hands on the poisoned Bram to heal his bite" }

              let heal = RulingAnswers.none.Add((pell, poisonWords.Intent), CureAnswer false)
              Expect.isTrue (cured (run [] poisoned [ poisonWords ])) "a poison word: the words cure"

              Expect.isFalse
                  (cured (Mechanics.runAnswered None heal (Rng.fixedRolls []) poisoned [ poisonWords ]))
                  "HEAL"
          }

          test "Bardic Inspiration gives a die, and the holder's failed check spends it" {
              let inspired =
                  run
                      []
                      party
                      [ act lyra "Lyra inspires Mira with a verse" (feature "bardic-inspiration" (Some miraId)) ]

              Expect.equal inspired.Rolls [ Unrolled lyra ] "no d20"
              Expect.isTrue (Active.has (Inspired(0, lyra)) (who miraId inspired.World)) "Mira holds a die"

              // d20 2 + Athletics 1 against DC 15 fails; the die (a 6) is added: still short, and spent.
              let check = Check("a hard climb", SkillCheck Athletics, Medium, Normal, None)
              let climbed = run [ 2; 6 ] inspired.World [ act miraId "Mira climbs" check ]

              match climbed.Rolls with
              | [ Checked(_, _, 15, roll, false) ] -> Expect.equal roll.Total 9 "2 + 1 + the die's 6"
              | other -> failtestf "expected one failed check with the die added, got %A" other

              Expect.isFalse (Active.has (Inspired(0, lyra)) (who miraId climbed.World)) "the die is spent"

              // A 10 + 1 fails by 4; the die's 6 turns it.
              let turned = run [ 10; 6 ] inspired.World [ act miraId "Mira climbs" check ]

              match turned.Rolls with
              | [ Checked(_, _, 15, roll, true) ] -> Expect.equal roll.Total 17 "10 + 1 + 6"
              | other -> failtestf "expected the failure turned, got %A" other

              // A success keeps the die and draws no second roll.
              let kept = run [ 18 ] inspired.World [ act miraId "Mira climbs" check ]
              Expect.isTrue (Active.has (Inspired(0, lyra)) (who miraId kept.World)) "kept on a success"

              let nobody = run [] party [ act lyra "Lyra sings" (feature "bardic-inspiration" None) ]

              Expect.equal
                  nobody.Rolls
                  [ Refused(lyra, "no Bardic Inspiration is used: nobody is named to inspire") ]
                  "it needs someone"
          }

          test "Tactical Mind: a Fighter 2's failed check adds 1d10, spending Second Wind only if it then succeeds" {
              let check = Check("a hard climb", SkillCheck Athletics, Medium, Normal, None)
              let climb rolls current = run rolls current [ act bramId "Bram climbs" check ]
              let secondWind = uses bramId Features.Pools.secondWind
              let plain = climb [ 5 ] party

              let total =
                  match plain.Rolls with
                  | [ Checked(_, _, 15, roll, false) ] -> roll.Total
                  | other -> failtestf "level 1, no Tactical Mind: one failed check, got %A" other

              // d20 5 fails; the d10's 10 turns it, and a use of Second Wind is spent.
              let turned = climb [ 5; 10 ] level2

              match turned.Rolls with
              | [ Checked(_, _, 15, roll, true) ] -> Expect.equal roll.Total (total + 10) "the d10 added"
              | other -> failtestf "expected the failure turned, got %A" other

              Expect.equal (secondWind turned.World) (secondWind level2 - 1) "one use spent"
              Expect.isEmpty (Invariants.check level2 turned.World) "the world's invariants hold"

              // d20 1 with a d10 1 still fails: the roll stands as rolled and the use is kept.
              let short = climb [ 1 ] level2

              match short.Rolls with
              | [ Checked(_, _, 15, roll, false) ] -> Expect.equal roll.Total (total - 4) "no boosted total shown"
              | other -> failtestf "expected one failed check, got %A" other

              Expect.equal (secondWind short.World) (secondWind level2) "kept"
          }

          test "Uncanny Metabolism: a Monk 2 who spent Focus regains it and heals as a fight begins" {
              let ambush current =
                  let events, _ = Combat.ambush 11UL 5 current [ StartFight([ wolfId ], false, "the wolf leaps") ]
                  events, Evolve.fold current events

              let focus = uses kai Features.Pools.focusPoints
              let spent = hurt 5 kai (Evolve.fold level2 [ ResourceSet(kai, Features.Pools.focusPoints, 0) ])
              let events, begun = ambush spent
              Expect.isTrue begun.Combat.IsSome "the fight began"
              Expect.equal (focus begun) (focus level2) "Focus back"
              Expect.isGreaterThan (who kai begun).Hp.Current (who kai spent).Hp.Current "healed"
              Expect.equal (uses kai Features.Pools.uncannyMetabolism begun) 0 "once per Long Rest"

              let fresh, _ = ambush level2
              Expect.equal fresh.Length 1 "no Focus spent: only the FightBegan"
              Expect.isTrue (events.Length > 1) "the heal follows the FightBegan"

              // The usual start: a round page's first round, with initiative rolled on the page.
              let page = Combat.playRoundWith None 11UL 5 spent [ wolfId, Near ] [] [] |> Option.get

              Expect.contains
                  page.Outcome.Events
                  (ResourceSet(kai, Features.Pools.focusPoints, focus level2))
                  "Focus back on round 1"

              Expect.isTrue
                  (page.Outcome.Events
                   |> List.exists (function
                       | Healed(who', _, _) -> who' = kai
                       | _ -> false))
                  "and Kai healed"

              Expect.equal (uses kai Features.Pools.uncannyMetabolism page.Outcome.World) 0 "the use spent"
              Expect.isEmpty (Invariants.check spent page.Outcome.World) "the world's invariants hold"
              Expect.isEmpty (Invariants.check spent begun) "on the ambush too"
          }

          test "Divine Spark heals a companion and harms a foe, by code's choice" {
              let hurtBram = hurt 6 bramId level2

              let healed =
                  run
                      [ 4 ]
                      hurtBram
                      [ act cora "Cora sends a divine spark to Bram" (feature "divine-spark" (Some bramId)) ]
              // 1d8 (4) + Wisdom 3, capped at what Bram is missing.
              Expect.equal (who bramId healed.World).Hp.Current (who bramId level2).Hp.Current "healed 6 of 7"
              Expect.isEmpty healed.Attacked "nobody harmed"

              // 1d8 (5) + 3 = 8; the wolf's Constitution save (a 2) fails.
              let seared =
                  run
                      [ 5; 2 ]
                      level2
                      [ act cora "Cora sears the wolf with a divine spark" (feature "divine-spark" (Some wolfId)) ]

              match seared.Rolls with
              | [ Checked(saver, SavingThrow Constitution, _, _, false) ] -> Expect.equal saver wolfId "the wolf saves"
              | other -> failtestf "expected the wolf's failed save, got %A" other

              Expect.equal (who wolfId seared.World).Hp.Current ((who wolfId level2).Hp.Current - 8) "8 Radiant"
              Expect.isTrue (seared.Attacked.Contains wolfId) "the wolf counts as attacked"
              Expect.equal (uses cora Features.Pools.channelDivinity seared.World) 1 "one use spent"

              Expect.equal
                  (Combat.partyAttacks
                      7UL
                      3
                      level2
                      [ act cora "Cora sears the wolf" (feature "divine-spark" (Some wolfId)) ])
                  [ wolfId ]
                  "a harmful feature starts the fight"

              Expect.isEmpty
                  (Combat.partyAttacks
                      7UL
                      3
                      hurtBram
                      [ act cora "Cora heals Bram" (feature "divine-spark" (Some bramId)) ])
                  "a healing one starts none"
          }

          test "Flurry of Blows outside a fight: a Focus Point and two Unarmed Strikes, never at a companion" {
              let outcome =
                  run
                      [ 15; 3 ]
                      level2
                      [ act kai "Kai lashes out at the wolf" (feature "flurry-of-blows" (Some wolfId)) ]
              // Martial Arts: 1d6 (3) + Dexterity 3, twice.
              Expect.equal (attacks outcome.Rolls) [ kai, wolfId, true, 6; kai, wolfId, true, 6 ] "two strikes"
              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 1 "one of two points"
              Expect.isTrue (outcome.Attacked.Contains wolfId) "attacked"

              let onBram = run [] level2 [ act kai "Kai lashes out" (feature "flurry-of-blows" (Some bramId)) ]

              Expect.equal
                  onBram.Rolls
                  [ Refused(kai, "no Flurry of Blows is used: Kai will not attack Bram, a companion") ]
                  "the party never fights itself"

              Expect.equal (uses kai Features.Pools.focusPoints onBram.World) 2 "no point spent"

              let onTam = run [] level2 [ act kai "Kai lashes out" (feature "flurry-of-blows" (Some(id "old-tam"))) ]
              Expect.equal (refusals onTam.Rolls |> List.map fst) [ kai ] "someone not hostile must be named"
          }

          test "Patient Defense and Step of the Wind mean nothing outside a fight" {
              let outcome =
                  run
                      []
                      level2
                      [ act kai "Kai settles into a patient defense" (feature "patient-defense" None)
                        act kai "Kai steps like the wind" (feature "step-of-the-wind" None) ]

              Expect.equal
                  (refusals outcome.Rolls |> List.map snd)
                  [ "no Patient Defense is used: there is no fight"
                    "no Step of the Wind is used: there is no fight" ]
                  "both refused"

              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 2 "no point spent"
          }

          test "the Resolver cannot spend a feature's uses with an op" {
              let _, _, rejected =
                  Decide.applyOps (ctx []) party [ SpendResource(bramId, Features.Pools.secondWind, 1) ]

              Expect.equal
                  (rejected |> List.collect _.Errors)
                  [ "a class feature's uses are spent by using it, not by an op" ]
                  "refused"
          } ]

// ---------- a round ----------

let private member' who' initiative =
    { Id = who'
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private foe who' initiative zone =
    { Id = who'
      Side = FoeSide
      Initiative = initiative
      Zone = Some zone }

let private fighting (order: Combatant list) (current: World) =
    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order = order
                Timers = []
                StartedOnPage = 3
                Fled = None } ]

/// Fixed dice per combatant; drawing for anyone else fails the test.
let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (who', values) -> who', Rng.fixedRolls values) |> Map.ofList

    fun who' -> streams.TryFind who' |> Option.defaultWith (fun () -> failtestf "no dice for %A" who')

let private wolfBites target : PlannedAction = act wolfId "the wolf bites" (Attack(target, None))

[<Tests>]
let rounds =
    testList
        "features in a round"
        [ test "a Bonus Action feature is played beside the action: Una rages and attacks in one round" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party

              let outcome =
                  Combat.round
                      (dice [ una, [ 15; 3 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe))
                        wolfBites una ]

              Expect.isEmpty (refusals outcome.Rolls) "nothing refused"
              Expect.isTrue (Sheet.raging (who una outcome.World)) "raging"
              Expect.equal (attacks outcome.Rolls |> List.head) (una, wolfId, true, 8) "the hit, with Rage Damage"

              Expect.isTrue
                  (outcome.Events
                   |> List.exists (function
                       | FeatureStarted(starter, held) -> starter = una && held.Feature = Raging
                       | _ -> false))
                  "the Rage is an event of the round"
          }

          test "one action and one Bonus Action a round: more of either is refused" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party

              let outcome =
                  Combat.round
                      (dice [ una, [ 15; 3 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una rages again" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe))
                        act una "Una hews again" (Attack(wolfId, Some axe))
                        wolfBites una ]

              Expect.equal
                  (refusals outcome.Rolls)
                  [ una, "one bonus action per round"; una, "one action per round" ]
                  "the second of each"

              Expect.equal
                  (attacks outcome.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = una)).Length
                  1
                  "one attack"
          }

          test "Divine Spark is the cleric's action: an attack beside it is refused" {
              let arena = fighting [ member' cora 18; foe wolfId 10 Close ] level2

              let outcome =
                  Combat.round
                      (dice [ cora, [ 5; 2 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act cora "Cora sears the wolf" (feature "divine-spark" (Some wolfId))
                        act cora "Cora swings her mace" (Attack(wolfId, None))
                        wolfBites cora ]

              Expect.equal (refusals outcome.Rolls) [ cora, "one action per round" ] "the attack"
              Expect.equal (who wolfId outcome.World).Hp.Current ((who wolfId level2).Hp.Current - 8) "the spark landed"
          }

          test "a member whose only order is a Bonus Action feature still gets code's default action" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party
              let fight = arena.Combat |> Option.get
              let rage = act una "Una flies into a rage" (feature "rage" None)
              let lastRound = [ act una "Una hews at the wolf" (Attack(wolfId, Some axe)) ]

              let orders, defaulted = Combat.withDefaults arena fight lastRound [ rage ]
              Expect.contains defaulted una "Una is defaulted"

              Expect.equal
                  (orders |> List.filter (fun order -> order.Actor = una) |> List.map _.Kind)
                  [ rage.Kind; Attack(wolfId, Some axe) ]
                  "the Rage, then last round's attack"

              let first, _ = Combat.withDefaults arena fight [] [ rage ]

              Expect.isTrue
                  (first |> List.exists (fun order -> order.Actor = una && order.Kind.IsDodge))
                  "with no attack to repeat, a Dodge (D1)"
          }

          test "Flurry of Blows follows the action and strikes its foe; a foe out of reach costs no point" {
              let arena = fighting [ member' kai 18; foe wolfId 10 Near ] level2

              let outcome =
                  Combat.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" None)
                        act kai "Kai kicks the wolf" (Attack(wolfId, None))
                        wolfBites kai ]

              Expect.isEmpty (refusals outcome.Rolls) "nothing refused"
              // The action moves in from Near; the flurry lands at Close. 1d6 (1) + Dexterity 3, three times.
              Expect.equal
                  (attacks outcome.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = kai))
                  [ kai, wolfId, true, 4; kai, wolfId, true, 4; kai, wolfId, true, 4 ]
                  "the kick, then two more strikes"

              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 1 "one point"

              let far = fighting [ member' kai 18; foe wolfId 10 Far ] level2

              let refused =
                  Combat.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      far
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" (Some wolfId)) ]

              Expect.equal
                  (refusals refused.Rolls)
                  [ kai, "no Flurry of Blows is used: Wolf is not within reach" ]
                  "too far"

              Expect.equal (uses kai Features.Pools.focusPoints refused.World) 2 "no point spent"

              // On its own at a foe a move away: the first strike moves in, as an attack does.
              let alone =
                  Combat.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" (Some wolfId)) ]

              Expect.equal
                  (attacks alone.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = kai))
                  [ kai, wolfId, true, 4; kai, wolfId, true, 4 ]
                  "two strikes after moving in"

              Expect.isTrue (alone.Events |> List.contains (ZoneChanged(wolfId, Close))) "the wolf is Close now"
          }

          test "Patient Defense is a Dodge until the monk's next turn, across the page" {
              // The wolf acts before Kai, so this round's bite is before the Dodge and next round's is under it.
              let arena = fighting [ foe wolfId 18 Close; member' kai 10 ] level2
              let defend = act kai "Kai settles into a patient defense" (feature "patient-defense" None)

              let one = Combat.round (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ]) Set.empty arena [ defend; wolfBites kai ]

              Expect.isTrue (Active.has Dodging (who kai one.World)) "dodging after the turn"
              Expect.equal (uses kai Features.Pools.focusPoints one.World) 1 "a point spent"

              let advantageOf rolls =
                  rolls
                  |> List.choose (function
                      | Attacked(attacker, _, _, roll, _, _, _, _) when attacker = wolfId -> Some roll.Advantage
                      | _ -> None)

              Expect.equal (advantageOf one.Rolls) [ Normal ] "the first bite came before the Dodge"

              let next = Evolve.fold one.World (Combat.endRound one.World)

              let two =
                  Combat.round
                      (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ])
                      (Combat.lastDodgers [ defend; wolfBites kai ])
                      next
                      [ wolfBites kai; act kai "Kai waits" (NoRoll "waits") ]

              Expect.equal (advantageOf two.Rolls) [ Disadvantage ] "the next bite is against a dodger"
              Expect.isFalse (Active.has Dodging (who kai two.World)) "it ends when Kai's turn begins"

              // With no Focus Point left it is refused, and nothing carries over.
              let spent = Evolve.fold arena [ ResourceSet(kai, Features.Pools.focusPoints, 0) ]

              let none =
                  Combat.round (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ]) Set.empty spent [ defend; wolfBites kai ]

              Expect.equal (refusals none.Rolls |> List.map fst) [ kai ] "refused"
              Expect.isFalse (Active.has Dodging (who kai none.World)) "no Dodge"
          }

          test "a feature order that names a foe to strike is two actions, the feature first" {
              let order: Orders.Order =
                  { Actor = MemberId "una"
                    Intent = "Una flies into a rage and hews at the wolf"
                    Kind = Orders.OrderKind.UseFeature(FeatureId "rage", None, Some(TargetId "wolf"), Some axe) }

              Expect.equal
                  (Orders.toActions order |> List.map _.Kind)
                  [ feature "rage" None; Attack(wolfId, Some axe) ]
                  "the Rage, then the attack"

              let alone =
                  { order with
                      Kind = Orders.OrderKind.UseFeature(FeatureId "lay-on-hands", Some(FighterId "bram"), None, None) }

              Expect.equal
                  (Orders.toActions alone |> List.map _.Kind)
                  [ feature "lay-on-hands" (Some bramId) ]
                  "no attack named: one action"
          }

          test "a failed check in a round spends a held Bardic die" {
              let arena =
                  fighting [ member' miraId 18; foe wolfId 10 Close ] party
                  |> fun current ->
                      Evolve.fold
                          current
                          [ FeatureStarted(miraId, ClassFeatures.lasting current (Inspired(6, lyra)) 60) ]

              let outcome =
                  Combat.round
                      (dice [ miraId, [ 10; 6 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act
                            miraId
                            "Mira vaults the rocks"
                            (Check("a hard vault", SkillCheck Athletics, Medium, Normal, None))
                        wolfBites miraId ]

              match outcome.Rolls |> List.head with
              | Checked(_, _, 15, roll, true) -> Expect.equal roll.Total 17 "10 + 1 + the die's 6"
              | other -> failtestf "expected the failure turned by the die, got %A" other

              Expect.isFalse (Active.has (Inspired(0, lyra)) (who miraId outcome.World)) "spent"
          } ]

// ---------- Sneak Attack on a hit ----------

let private sword =
    World.itemsHeldBy miraId party |> List.find (fun item -> item.Name = "Shortsword") |> _.Id

let private blade =
    World.itemsHeldBy bramId party |> List.find (fun item -> item.Name = "Longsword") |> _.Id

let private damages (events: Event list) =
    events
    |> List.choose (function
        | Damaged(who', amount, _, reason, _) -> Some(who', amount, reason)
        | _ -> None)

[<Tests>]
let sneakAttack =
    testList
        "Sneak Attack in play"
        [ test "a rogue's finesse hit with an able companion present adds the Sneak Attack dice to the hit" {
              // d20 15 hits; 1d6 (3) + Dexterity 3; Sneak Attack 1d6 (4).
              let outcome = run [ 15; 3; 4 ] party [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword)) ]
              Expect.equal (attacks outcome.Rolls) [ miraId, wolfId, true, 10 ] "the roll shows the whole hit"

              Expect.equal
                  (damages outcome.Events)
                  [ wolfId, 10, "Mira's Shortsword, a Sneak Attack" ]
                  "one damage, named for the narrator"
          }

          test "no Sneak Attack with Disadvantage, for another class, or unarmed" {
              let poisoned = Evolve.fold party [ ConditionAdded(miraId, Poisoned, None) ]
              // Two d20s (15 and 12, the 12 kept); the damage die; no third die is drawn for a Sneak Attack.
              let hindered =
                  run [ 15; 12; 3 ] poisoned [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword)) ]

              Expect.equal (attacks hindered.Rolls) [ miraId, wolfId, true, 6 ] "the weapon's damage only"

              let fighter = run [ 15; 3; 6 ] party [ act bramId "Bram cuts at the wolf" (Attack(wolfId, Some blade)) ]
              // 1d8 (3) + Strength 3.
              Expect.equal (attacks fighter.Rolls) [ bramId, wolfId, true, 6 ] "a fighter has none"

              let fist = run [ 15; 6 ] party [ act miraId "Mira punches the wolf" (Attack(wolfId, None)) ]

              Expect.equal
                  (damages fist.Events |> List.map (fun (_, _, reason) -> reason))
                  [ "Mira's Unarmed Strike" ]
                  "no weapon"
          }

          test "outside a fight a page's second attack by the same rogue carries none (once per turn)" {
              let outcome =
                  run
                      [ 15; 1; 2; 15; 1; 6 ]
                      party
                      [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))
                        act miraId "Mira stabs the wolf again" (Attack(wolfId, Some sword)) ]

              // 1 + 3 + Sneak Attack 2, then 1 + 3 alone.
              Expect.equal
                  (attacks outcome.Rolls |> List.map (fun (_, _, _, damage) -> damage))
                  [ 6; 4 ]
                  "the first only"
          }

          test "in a round the rogue who moves in beside a companion gets it; alone in the fight she does not" {
              let together = fighting [ member' miraId 18; member' bramId 12; foe wolfId 10 Near ] party
              let stab = act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))

              let outcome =
                  Combat.round
                      (dice [ miraId, [ 15; 3; 4 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      together
                      [ stab; wolfBites miraId ]

              Expect.equal (attacks outcome.Rolls |> List.head) (miraId, wolfId, true, 10) "with Bram in the fight"

              let alone = fighting [ member' miraId 18; foe wolfId 10 Near ] party

              let single =
                  Combat.round
                      (dice [ miraId, [ 15; 3; 4 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      alone
                      [ stab; wolfBites miraId ]

              Expect.equal (attacks single.Rolls |> List.head) (miraId, wolfId, true, 6) "no ally beside the wolf"
          }

          test "a page with a Sneak Attack keeps the round invariant: the replayed hit is the whole hit" {
              let together = fighting [ member' miraId 18; member' bramId 12; foe wolfId 10 Close ] party
              let stab = act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))
              // A Critical Hit: the weapon's die and the Sneak Attack's die are both doubled (3 + 3 + 3, then 4 + 4).
              let outcome =
                  Combat.round (dice [ miraId, [ 20; 3; 3; 4; 4 ]; wolfId, [ 2; 2 ] ]) Set.empty together [ stab ]

              Expect.equal (attacks outcome.Rolls |> List.head) (miraId, wolfId, true, 17) "doubled dice"
              Expect.equal (who wolfId outcome.World).Life Dead "the wolf is dead"

              Expect.isFalse
                  (outcome.Rolls
                   |> List.exists (function
                       | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = wolfId
                       | _ -> false))
                  "and takes no turn"
          } ]
