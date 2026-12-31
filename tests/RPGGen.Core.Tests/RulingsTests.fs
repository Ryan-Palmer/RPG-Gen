/// Results the dice and the SRD already fix (#133): a won shove or grapple, a drunk potion, quest XP, foes overcome
/// without a fight, and the Resolver's ops for what code already did.
module RPGGen.Core.Tests.RulingsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private athletics = SkillCheck Athletics

/// Bram contests the wolf on Athletics with the given dice (his d20 first, then the wolf's).
let private contest intent dice =
    Mechanics.run (Rng.fixedRolls dice) world [ act bramId intent (Contest(athletics, wolfId, athletics)) ]

let private d20 total =
    { Faces = [ total ]
      Kept = total
      Modifier = 0
      Total = total
      Advantage = Normal }

let private hostile = fst (apply world [ SetAttitude(wolfId, Hostile) ])

let private xpOf (events: Event list) =
    events
    |> List.choose (function
        | XpGained(who, amount) -> Some(who, amount)
        | _ -> None)

[<Tests>]
let tests =
    testList
        "rulings"
        [ test "the words pick a shove or a grapple" {
              let condition = Rulings.contestCondition (wolf world)
              Expect.equal (condition "Bram shoves the wolf") (Some Prone) "a shove"
              Expect.equal (condition "Bram knocks the wolf over") (Some Prone) "knocked over"
              Expect.equal (condition "Bram shoves the wolf down the bank") (Some Prone) "down"
              Expect.equal (condition "Bram grapples the wolf") (Some Grappled) "a grapple"
              Expect.equal (condition "Bram grabs the wolf by the scruff") (Some Grappled) "a grab"
              Expect.equal (condition "Bram shoves the wolf back into the surf") None "pushed away"
              Expect.equal (condition "Bram wrestles for the rope") (Some Grappled) "wrestles"
              Expect.equal (condition "Bram outpaces the wolf") None "another contest"
              Expect.equal (condition "Bram grabs the rope from the wolf") None "a grab at a thing"
              Expect.equal (condition "Bram seizes it by the neck") (Some Grappled) "seizes it"
          }

          test "one act of care heals once (#606)" {
              let mended = [ Healed(miraId, 5, world.Characters[miraId].Hp) ]
              let heal why = Heal(miraId, why, Light)

              let left played ops =
                  Rulings.dropApplied world mended (played |> List.map (fun action -> action, [])) ops |> fst

              let hands = act bramId "Bram lays his hands on Mira" (UseFeature(FeatureId "lay-on-hands", Some miraId))
              let rest = act bramId "They rest" (TakeRest ShortRest)
              Expect.isEmpty (left [ hands ] [ heal "Bram's divine healing" ]) "the feature"
              Expect.isEmpty (left [ rest ] [ heal "tending wounds" ]) "the rest"

              let anothers = [ heal "Old Tam binds the cut" ]
              Expect.equal (left [ hands ] anothers) anothers "somebody else's care"
              let bram = [ Heal(bramId, "a warm drink", Light) ]
              Expect.equal (left [ hands ] bram) bram "somebody the feature did not heal"
              let talk = [ heal "a warm drink" ]
              Expect.equal (left [ act bramId "Bram talks" (NoRoll "safe") ] talk) talk "neither feature nor rest"

              let tend = TendWound(HealerId "old-tam", miraId, bramId, 1)

              let once refused = Rulings.dropTended world refused [ tend; heal "Old Tam's care" ] |> fst
              Expect.equal (once Set.empty) [ tend ] "the healer's care once"

              Expect.equal
                  (once (Set.singleton miraId))
                  [ tend; heal "Old Tam's care" ]
                  "a refused care leaves the Heal"
          }

          test "a potion that is drunk beside a healer's care heals too" {
              let potion =
                  CreateItem
                      { Name = "Potion of Healing"
                        Description = "red"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              let world = fst (apply world [ potion ])
              let tend = TendWound(HealerId "old-tam", bramId, bramId, 1)
              let drunk = DestroyItem(ItemId "potion-of-healing", "drunk")
              let heal why = Heal(bramId, why, Light)
              let left ops = Rulings.dropTended world Set.empty ops |> fst
              let both = [ tend; heal "his healing potion"; drunk ]
              Expect.equal (left both) both "the potion is gone, so it heals"
              Expect.equal (left [ tend; heal "Tam's care"; drunk ]) [ tend; drunk ] "the care is one care"
              Expect.equal (left [ tend; heal "Tam's healing salve"; drunk ]) [ tend; drunk ] "the salve is no potion"
              Expect.equal (left [ tend; heal "his healing potion" ]) [ tend ] "the potion is still whole"
          }

          test "first aid that makes the dying stable gives no hit points (#582)" {
              let roll =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 0
                    Total = 15
                    Advantage = Normal }

              let heal why = Heal(miraId, why, Light)
              let stable = [ DeathSaveRolled(miraId, DeathSaves.stable) ]
              let care = act bramId "Bram tends Mira" (Check("", SkillCheck Medicine, Easy, Normal, None))

              let isKept world events others isWon input more why =
                  let kept, _, patients =
                      Rulings.dropStable
                          world
                          events
                          (care :: others |> List.map (fun action -> action, []))
                          [ Checked(bramId, SkillCheck Medicine, 10, roll, isWon) ]
                          input
                          (heal why :: more)

                  let isKept = List.contains (heal why) kept
                  Expect.equal patients (if isKept then [] else [ miraId ]) "whom the page tells of"
                  isKept

              for why in
                  [ "Bram stabilized her wounds with a medicine check."
                    "Bram's medical attention"
                    "tending a wound" ] do
                  Expect.isFalse (isKept world stable [] true "I stop the blood" [] why) why
                  Expect.isTrue (isKept world [] [] true "I stop the blood" [] why) "she was not dying"

                  Expect.isTrue
                      (isKept world stable [] false "I stop the blood" [] why)
                      "something else made her stable"

              let watched attitude =
                  let near = Evolve.fold world [ AttitudeChanged(CharacterId "old-tam", attitude) ]
                  isKept near stable [] true "I stop the blood while Old Tam watches" [] "careful tending"

              Expect.isFalse (watched Hostile) "a foe in the words is no healer"
              Expect.isTrue (watched Indifferent) "somebody else may be"

              let isLeft others input more why = isKept world stable others true input more why
              Expect.isTrue (isLeft [] "" [] "Old Tam's balm") "somebody else's care"
              Expect.isTrue (isLeft [] "I bind her while Old Tam prays" [] "a prayer") "a healer in the words"
              Expect.isTrue (isLeft [] "" [] "Bram casts Cure Wounds") "a spell"
              let bath = act bramId "Bram lays Mira in the spring" (NoRoll "safe")
              Expect.isTrue (isLeft [ bath ] "" [] "the power of the spring") "another act"
              Expect.isFalse (isLeft [ act miraId "Mira lies still" (NoRoll "") ] "" [] "care") "her own is none"

              let salve =
                  CreateItem
                      { Name = "Green Salve"
                        Description = "a pot"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              Expect.isTrue (isLeft [] "" [ salve ] "Bram rubs the salve in") "a thing that this answer makes"

              Expect.isTrue
                  (isKept (fst (apply world [ salve ])) stable [] true "" [] "Bram rubs the salve in")
                  "a thing that may heal"
          }

          test "a won shove knocks the loser Prone; a won grapple holds them for a minute" {
              let shoved = contest "Bram shoves the wolf" [ 20; 1 ]
              Expect.contains shoved.Events (ConditionAdded(wolfId, Prone, None)) "Prone, untimed (#87)"

              let grappled = contest "Bram grapples the wolf" [ 20; 1 ]
              let ends = GameTime(World.minutes world.Clock + Rulings.grappleMinutes)
              Expect.contains grappled.Events (ConditionAdded(wolfId, Grappled, Some ends)) "Grappled for a minute"
          }

          test "an escape, an arm-wrestle or a shove past gives the loser nothing (#166)" {
              let condition = Rulings.contestCondition (wolf world)
              Expect.equal (condition "Bram breaks free of the wolf's grapple") None "an escape"
              Expect.equal (condition "Bram wrestles free of the wolf") None "wrestles free"
              Expect.equal (condition "Bram escapes the wolf's jaws") None "escapes"
              Expect.equal (condition "Bram arm-wrestles the blacksmith") None "a friendly contest"
              Expect.equal (condition "Bram shoves past the wolf") None "a shove past"
              Expect.equal (condition "Bram pushes his way through the wolves") None "a push through"
              Expect.equal (condition "Bram grapples the wolf to free Mira") (Some Grappled) "a rescue is a grapple"
              Expect.equal (condition "Bram shoves the wolf down by the river") (Some Prone) "a shove down by a place"
          }

          test "an escape word that is not the actor's escape does not stop a grapple or shove (#172)" {
              let condition = Rulings.contestCondition (wolf world)
              Expect.equal (condition "Bram grapples the wolf with his free hand") (Some Grappled) "his free hand"
              Expect.equal (condition "Bram grabs the wolf before it can escape") (Some Grappled) "its escape"
              Expect.equal (condition "Bram tackles the wolf so it cannot slip away") (Some Prone) "it cannot slip away"
              Expect.equal (condition "Bram grabs the wolf before the wolf can escape") (Some Grappled) "can escape"
              Expect.equal (condition "Bram pins the wolf to keep it from wriggling free") (Some Grappled) "it, free"
              Expect.equal (condition "Bram grapples the guard to set Mira free") (Some Grappled) "set Mira free"
              Expect.equal (condition "Bram grapples the guard and sets Mira free") (Some Grappled) "sets Mira free"
              Expect.equal (condition "Bram seizes the wolf by a loose fold of skin") (Some Grappled) "a loose fold"
          }

          test "the actor's own escape still gives the loser nothing (#172 near misses)" {
              let condition = Rulings.contestCondition (wolf world)
              Expect.equal (condition "Bram twists in its grip and breaks free") None "breaks free after 'its'"
              Expect.equal (condition "Bram tries to escape the wolf") None "tries to escape"
              Expect.equal (condition "Bram slips out of the wolf's jaws") None "slips out"
              Expect.equal (condition "Bram pulls loose from its teeth") None "pulls loose"
              Expect.equal (condition "The wolf holds him, but Bram wrestles free") None "not across 'but'"
              Expect.equal (condition "He wrestles free of the wolf") None "a pronoun actor"
              Expect.equal (condition "She breaks free") None "a pronoun actor"
              Expect.equal (condition "The wolf bites. He twists free") None "a pronoun actor after a full stop"
          }

          test "a won escape grapples nobody (#166)" {
              let held, _ = apply world [ AddCondition(bramId, Grappled, Some 1) ]

              let escaped =
                  Mechanics.run
                      (Rng.fixedRolls [ 20; 1 ])
                      held
                      [ act bramId "Bram breaks free of the wolf's grapple" (Contest(athletics, wolfId, athletics)) ]

              Expect.isFalse ((wolf escaped.World).Conditions.ContainsKey Grappled) "the wolf is not grappled"
              Expect.isEmpty escaped.Events "freeing Bram is the Resolver's"
          }

          test "a contest between party members gives no condition" {
              let helped =
                  Mechanics.run
                      (Rng.fixedRolls [ 20; 1 ])
                      world
                      [ act bramId "Bram grapples Mira to haul her up" (Contest(athletics, miraId, athletics)) ]

              Expect.isEmpty helped.Events "a hand up"
          }

          test "a lost contest, or one on another skill, changes nothing" {
              Expect.isEmpty (contest "Bram shoves the wolf" [ 1; 20 ]).Events "lost"

              let feint =
                  Mechanics.run
                      (Rng.fixedRolls [ 20; 1 ])
                      world
                      [ act
                            bramId
                            "Bram shoves past the wolf's guard"
                            (Contest(SkillCheck Deception, wolfId, SkillCheck Insight)) ]

              Expect.isEmpty feint.Events "not Athletics"
          }

          test "a drunk potion of healing heals by its dice and is used up" {
              let stocked, _ =
                  apply
                      world
                      [ CreateItem
                            { Name = "Potion of Healing"
                              Description = "red and bright"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "mira"
                              Quantity = 1 } ]

              let potion = ItemId "potion-of-healing"
              let mira = mira' stocked

              let hurt =
                  { stocked with
                      Characters =
                          stocked.Characters.Add(
                              miraId,
                              { mira with
                                  Hp = { mira.Hp with Current = 1 } }
                          ) }

              let drunk =
                  Mechanics.run (Rng.fixedRolls [ 3; 4 ]) hurt [ act miraId "Mira drinks her potion" (NoRoll "safe") ]

              Expect.contains drunk.Events (ItemDestroyed(potion, Rulings.drunkReason)) "used up"
              Expect.equal (mira' drunk.World).Hp.Current (min mira.Hp.Max 10) "1 + 2d4+2 (3 + 4 + 2)"

              // Of two potions, one is drunk and the other can be drunk later (#328: a shop sells them by the stack).
              let two = Evolve.fold hurt [ QuantitySet(potion, 2) ]

              let drink world =
                  Mechanics.run (Rng.fixedRolls [ 3; 4 ]) world [ act miraId "Mira drinks her potion" (NoRoll "safe") ]

              let first = drink two
              Expect.contains first.Events (QuantitySet(potion, 1)) "one of two"
              Expect.equal (mira' first.World).Hp.Current (min mira.Hp.Max 10) "it heals the same"

              Expect.isEmpty
                  (Rulings.dropApplied
                      first.World
                      first.Events
                      []
                      [ DestroyItem(potion, "drunk"); Heal(miraId, "a potion", Light) ]
                   |> fst)
                  "the answer neither destroys the other nor heals again"

              Expect.contains
                  (drink
                      { first.World with
                          Characters = hurt.Characters })
                      .Events
                  (ItemDestroyed(potion, Rulings.drunkReason))
                  "then the last"

              let talk = Mechanics.run (Rng.fixedRolls [ 3 ]) hurt [ act miraId "Mira talks" (NoRoll "safe") ]
              Expect.isEmpty talk.Events "no drinking, nothing drunk"

              let helps =
                  Mechanics.run
                      (Rng.fixedRolls [ 3; 4 ])
                      hurt
                      [ act miraId "Mira helps Bram drink her potion" (NoRoll "safe") ]

              Expect.isEmpty helps.Events "Bram drinks it: left to the Resolver"

              let ops =
                  [ Heal(miraId, "the potion", Light); DestroyItem(potion, "drunk"); SetFact("taste", "bitter") ]

              let kept, dropped = Rulings.dropApplied drunk.World drunk.Events [] ops
              Expect.equal kept [ SetFact("taste", "bitter") ] "only the new fact stays"
              Expect.equal (dropped |> List.map _.Op) (List.take 2 ops) "the heal and the destroy are dropped"
          }

          test "the contest question's answer decides over the words (#181)" {
              let intent = "Bram catches the wolf by the scruff and does not let go"
              let grapple = act bramId intent (Contest(athletics, wolfId, athletics))
              let answered effect = RulingAnswers.none.Add((bramId, intent), ContestAnswer effect)
              let play answers = Mechanics.runAnswered None answers (Rng.fixedRolls [ 20; 1 ]) world [ grapple ]

              let conditions (outcome: Mechanics.Outcome) =
                  outcome.Events
                  |> List.choose (function
                      | ConditionAdded(who, condition, _) when who = wolfId -> Some condition
                      | _ -> None)

              Expect.isEmpty (conditions (play RulingAnswers.none)) "the words find no grapple word"
              Expect.equal (conditions (play (answered Grapple))) [ Grappled ] "GRAPPLE"
              Expect.equal (conditions (play (answered ShoveDown))) [ Prone ] "PRONE"
              Expect.isEmpty (conditions (play (answered PushAway))) "PUSH"
              Expect.isEmpty (conditions (play (answered NoHold))) "OTHER"

              let lost = Mechanics.runAnswered None (answered Grapple) (Rng.fixedRolls [ 1; 20 ]) world [ grapple ]
              Expect.isEmpty (conditions lost) "a lost contest does nothing, whatever the answer"
          }

          test "the contest question is asked on an Athletics contest against someone here, not between the party" {
              let asked kind = Rulings.contestAsked world (act bramId "Bram tries" kind)
              Expect.isSome (asked (Contest(athletics, wolfId, athletics))) "Athletics against the wolf"
              Expect.isSome (asked (Contest(athletics, wolfId, SkillCheck Acrobatics))) "against Acrobatics too"
              Expect.isNone (asked (Contest(SkillCheck Stealth, wolfId, SkillCheck Perception))) "not Stealth"
              Expect.isNone (asked (Contest(athletics, miraId, athletics))) "not between the party"
              Expect.isNone (asked (NoRoll "safe")) "not a contest"
          }

          test "the drink question's answer decides over the words, and is asked only for a potion held (#181)" {
              let stocked, _ =
                  apply
                      world
                      [ CreateItem
                            { Name = "Potion of Healing"
                              Description = "red and bright"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "mira"
                              Quantity = 1 } ]

              let potion = ItemId "potion-of-healing"
              let tipped = act miraId "Mira uncorks the potion and tips it down her throat" (NoRoll "safe")
              let answered yes = RulingAnswers.none.Add((miraId, tipped.Intent), DrinkAnswer yes)

              let drunk answers =
                  (Mechanics.runAnswered None answers (Rng.fixedRolls [ 3; 4 ]) stocked [ tipped ]).Events

              Expect.isEmpty (drunk RulingAnswers.none) "the words find no drink word"
              Expect.contains (drunk (answered true)) (ItemDestroyed(potion, Rulings.drunkReason)) "YES"
              Expect.isEmpty (drunk (answered false)) "NO"

              Expect.equal
                  (Rulings.drinkAsked stocked tipped |> Option.map (fun (actor, item) -> actor.Id, item.Id))
                  (Some(miraId, potion))
                  "asked"

              Expect.isNone (Rulings.drinkAsked world tipped) "no potion held: not asked"

              Expect.isNone
                  (Rulings.drinkAsked stocked (act miraId "Mira talks to Bram" (NoRoll "safe")))
                  "no potion or drink word"

              Expect.isNone
                  (Rulings.drinkAsked stocked (act bramId "Bram drinks from the stream" (NoRoll "safe")))
                  "Bram holds none"
          }

          test "a verdict needs the answer clear in every order (#181)" {
              let odds pairs = Some(Map.ofList pairs)

              Expect.equal
                  (Rulings.contestVerdict
                      [ odds [ "GRAPPLE", 0.9; "OTHER", 0.05 ]; odds [ "GRAPPLE", 0.8; "PUSH", 0.1 ] ])
                  (Some Grapple)
                  "clear in both"

              Expect.isNone
                  (Rulings.contestVerdict [ odds [ "GRAPPLE", 0.9 ]; odds [ "GRAPPLE", 0.5; "PRONE", 0.4 ] ])
                  "one order unsure"

              Expect.isNone (Rulings.contestVerdict [ odds [ "GRAPPLE", 0.9 ]; None ]) "one order without odds"

              Expect.isNone
                  (Rulings.contestVerdict [ odds [ "GRAPPLE", 0.3 ]; odds [ "GRAPPLE", 0.3 ] ])
                  "too little mass on the answers"

              Expect.isNone (Rulings.contestVerdict []) "no orders"

              Expect.equal
                  (Rulings.drinkVerdict [ odds [ "YES", 0.85; "NO", 0.15 ]; odds [ "YES", 0.9; "NO", 0.1 ] ])
                  (Some true)
                  "YES at 0.8"

              Expect.isNone
                  (Rulings.drinkVerdict [ odds [ "YES", 0.75; "NO", 0.25 ]; odds [ "YES", 0.9; "NO", 0.1 ] ])
                  "YES under 0.8: the words"

              Expect.equal
                  (Rulings.drinkVerdict [ odds [ "YES", 0.25; "NO", 0.75 ]; odds [ "YES", 0.2; "NO", 0.8 ] ])
                  (Some false)
                  "NO at 0.7"
          }

          test "the tend words are the dying's first names, and none when two read alike (#181)" {
              let named (names: string list) =
                  names
                  |> List.mapi (fun index name ->
                      { mira' world with
                          Id = CharacterId $"c{index}"
                          Name = name })

              let words names = Rulings.tendWords (named names) |> Option.map (List.map fst)
              Expect.equal (words [ "Korga"; "Garrick" ]) (Some [ "1"; "2"; "OTHER" ]) "a number each, then OTHER"
              Expect.equal (words [ "Mira"; "Mirren"; "Jo-Ann" ]) (Some [ "1"; "2"; "3"; "OTHER" ]) "any names"
              Expect.isNone (words [ for index in 1..10 -> $"Ally {index}" ]) "ten dying: the words"

              let pairs = Rulings.tendWords (named [ "Korga"; "Garrick" ]) |> Option.get
              let odds = Some(Map.ofList [ "2", 0.9; "1", 0.05 ])
              Expect.equal (Rulings.tendVerdict pairs [ odds; odds ]) (Some(Some(CharacterId "c1"))) "2: Garrick"
              let other = Some(Map.ofList [ "OTHER", 0.9 ])
              Expect.equal (Rulings.tendVerdict pairs [ other; other ]) (Some None) "OTHER: no single one"
          }

          test "the Resolver's Prone after a won shove is dropped; others stay" {
              let shoved = contest "Bram shoves the wolf" [ 20; 1 ]
              let prone = AddCondition(wolfId, Prone, None)
              let other = AddCondition(bramId, Prone, None)
              let kept, dropped = Rulings.dropApplied shoved.World shoved.Events [] [ prone; other ]
              Expect.equal kept [ other ] "someone else's Prone is the Resolver's"
              Expect.equal (dropped |> List.map _.Op) [ prone ] "the wolf's is code's"
          }

          test "a hero's conditions are not the Resolver's to give; a foe's are (#281)" {
              let onHero = [ AddCondition(bramId, Poisoned, Some 60); AddCondition(miraId, Prone, None) ]
              let others = [ AddCondition(wolfId, Restrained, Some 60); RemoveCondition(bramId, Poisoned) ]
              let kept, rounds, dropped = Combat.dropConditions world None [] [] (onHero @ others)
              Expect.isEmpty rounds "no fight"
              Expect.equal kept others "a foe tied up, and a hero cured"
              Expect.equal dropped onHero "the heroes'"
          }

          test "what a spell would do is dropped when it was not cast: its caster fell first, or was refused" {
              let order: PlannedAction =
                  { Actor = miraId
                    Intent = "Mira casts Sleep on the wolf"
                    Kind = Cast(SpellId "sleep", [ wolfId ]) }

              let asleep = AddCondition(wolfId, Unconscious, Some 1)
              let slowed = AddCondition(wolfId, Incapacitated, Some 1)
              let others = [ AddCondition(wolfId, Restrained, Some 60); AddCondition(bramId, Unconscious, None) ]
              let fell = [ LifeChanged(miraId, Down); ResourceSet(bramId, "second-wind", 0) ]
              let kept, dropped = Rulings.dropUncast fell [ order ] (asleep :: slowed :: others)
              Expect.equal kept others "a rope, and somebody else"
              Expect.equal (dropped |> List.map _.Op) [ asleep; slowed ] "Sleep's"

              let paid = [ ResourceSet(miraId, "spell-slots-1", 1) ]
              Expect.equal (Rulings.dropUncast paid [ order ] [ asleep ]) ([ asleep ], []) "it was cast"

              let struck =
                  { order with
                      Kind = Attack(wolfId, None) }

              Expect.equal (Rulings.dropUncast fell [ struck ] [ asleep ]) ([ asleep ], []) "no spell"
          }

          test "a completed quest pays High XP; a failed one pays nothing; AwardXp pays Low" {
              let questing, _ = apply world [ StartQuest("Find the compass", "find it") ]
              let quest = QuestId "find-the-compass"
              let _, done' = apply questing [ CompleteQuest(quest, "found") ]
              Expect.equal (xpOf done') [ miraId, 100; bramId, 100 ] "High at level 1"
              let _, failed = apply questing [ FailQuest(quest, "lost") ]
              Expect.isEmpty (xpOf failed) "no XP"
              let _, bonus = apply world [ AwardXp("clever", High) ]
              Expect.equal (xpOf bonus) [ miraId, 50; bramId, 50 ] "capped at Low"
          }

          test "a hostile foe calmed after a party success pays its stat-block XP, shared" {
              let calmed, _ = apply hostile [ SetAttitude(wolfId, Indifferent) ]
              let success = [ Checked(bramId, SkillCheck AnimalHandling, 15, d20 18, true) ]
              let failure = [ Checked(bramId, SkillCheck AnimalHandling, 15, d20 3, false) ]
              Expect.equal (Rulings.overcome hostile calmed success) [ wolfId ] "overcome"
              Expect.equal (xpOf (Rulings.overcomeXp hostile calmed success)) [ miraId, 25; bramId, 25 ] "50 XP / 2"
              Expect.isEmpty (Rulings.overcome hostile calmed failure) "no success, no XP"
              Expect.isEmpty (Rulings.overcome world calmed success) "never hostile, no XP"
              // Knocked out by a won roll, and an enemy still (#582).
              let out = Evolve.fold hostile [ ConditionAdded(wolfId, Unconscious, None) ]
              Expect.equal (Rulings.overcome hostile out success) [ wolfId ] "out cold"
              Expect.isEmpty (Rulings.overcome hostile out failure) "by no doing of theirs"
              Expect.isEmpty (Rulings.overcome out out success) "asleep when they came"
              // Wrestled down, and yielding only as the ropes go on (#582): paid as the page closes, and once.
              let ropes = [ AttitudeChanged(wolfId, Indifferent); BoundSet(wolfId, true) ]
              let tied = Evolve.fold hostile ropes
              let paid = Rulings.tiedXp hostile tied success []
              Expect.equal (xpOf paid) [ miraId, 25; bramId, 25 ] "tied after a won hold"
              Expect.isEmpty (Rulings.tiedXp hostile (Evolve.fold tied paid) success paid) "once"

              Expect.isEmpty
                  (Rulings.tiedXp hostile tied success [ XpGained(miraId, 50) ])
                  "not beside the answer's own"

              Expect.isEmpty (Rulings.tiedXp hostile tied failure []) "no success"
              Expect.isEmpty (Rulings.tiedXp hostile calmed success []) "calmed, not tied"
              let asleep = Evolve.fold out ropes
              Expect.isEmpty (Rulings.tiedXp out asleep success []) "tied in his sleep"
          }

          test "a won look does not calm a foe whom a plea could not (#582)" {
              let calmed, _ = apply hostile [ SetAttitude(wolfId, Indifferent) ]
              let look = Checked(miraId, SkillCheck Perception, 15, d20 18, true)
              let plea success = Checked(bramId, SkillCheck Persuasion, 15, d20 9, success)
              Expect.isEmpty (Rulings.overcome hostile calmed [ plea false; look ]) "the plea was lost"
              Expect.equal (Rulings.overcome hostile calmed [ plea true; look ]) [ wolfId ] "the plea was won"
              Expect.equal (Rulings.overcome hostile calmed [ look ]) [ wolfId ] "what she found calmed it"
          }

          test "a hostile foe killed with no fight on pays; in a fight, the fight pays" {
              let wolf = wolf hostile

              let dead =
                  { hostile with
                      Characters = hostile.Characters.Add(wolfId, { wolf with Life = Dead }) }

              Expect.equal (Rulings.overcome hostile dead []) [ wolfId ] "dead"

              let fighting =
                  { hostile with
                      Combat =
                          Some
                              { Round = 1
                                Order = []
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              Expect.isEmpty (Rulings.overcome fighting dead []) "a fight on before"
          }

          test "the Resolver's AwardXp is dropped where code pays XP" {
              let questing, _ = apply world [ StartQuest("Find the compass", "find it") ]
              let award = AwardXp("found it", High)
              let complete = CompleteQuest(QuestId "find-the-compass", "found")
              let kept, early = Rulings.dropXp questing questing [] [ complete; award ]
              Expect.equal kept [ complete; award ] "the rules may yet refuse the CompleteQuest (#193)"
              Expect.isEmpty early ""
              let paid = Rulings.applyPaying (ctx []) questing questing [] kept
              Expect.equal (paid.XpDropped |> List.map _.Op) [ award ] "the quest pays: the award would pay twice"
              let questOnly = Rulings.applyPaying (ctx []) questing questing [] [ complete ]
              Expect.isNonEmpty (xpOf questOnly.Events) "the quest pays by rule"
              Expect.equal (xpOf paid.Events) (xpOf questOnly.Events) "the quest's XP alone"

              let success = [ Checked(bramId, SkillCheck AnimalHandling, 15, d20 18, true) ]
              let calm = SetAttitude(wolfId, Friendly)
              let kept, _ = Rulings.dropXp hostile hostile success [ calm; award ]
              Expect.equal kept [ calm ] "the calmed foe pays"

              let starts = StartQuest("The Rats", "clear the loft")
              let kept, _ = Rulings.dropXp world world [] [ starts; award ]
              Expect.equal kept [ starts ] "a job taken is no job done (#587)"

              let kept, dropped = Rulings.dropXp world world [] [ award ]
              Expect.equal kept [ award ] "a bonus for clever play stays"
              Expect.isEmpty dropped ""
          }

          test "a CompleteQuest the rules refuse pays no XP, nor does the Resolver's AwardXp for it (#503)" {
              let questing, _ = apply world [ StartQuest("Find the compass", "find it") ]
              let award = AwardXp("found it", Low)
              let refused = CompleteQuest(QuestId "find-the-compass", " ")
              let kept, _ = Rulings.dropXp questing questing [] [ refused; award ]
              let paid = Rulings.applyPaying (ctx []) questing questing [] kept
              Expect.equal (paid.Rejected |> List.map _.Op) [ refused ] "a blank outcome is refused"
              Expect.equal (paid.XpDropped |> List.map _.Op) [ award ] "the quest's XP is still to come"
              Expect.isEmpty (xpOf paid.Events) "so none is paid now"

              let failed, _ = apply questing [ FailQuest(QuestId "find-the-compass", "lost") ]
              let over = CompleteQuest(QuestId "find-the-compass", "found")
              let paid = Rulings.applyPaying (ctx []) failed failed [] [ over; award ]
              Expect.equal (paid.Rejected |> List.map _.Op) [ over ] "it is over already"
              Expect.equal (xpOf paid.Events) [ miraId, 50; bramId, 50 ] "a failed quest pays no XP: the award does"

              let unknown = CompleteQuest(QuestId "no-such-quest", "done")
              let paid = Rulings.applyPaying (ctx []) questing questing [] [ unknown; award ]
              Expect.equal (xpOf paid.Events) [ miraId, 50; bramId, 50 ] "no quest of the story: the award pays Low"
          }

          test "a quest that did not end pays no reward in that answer, and other gold stays (#503)" {
              let questing, _ =
                  apply
                      world
                      [ ChangeGold(miraId, 20)
                        StartQuest("Find the compass", "bring it back; the pay is 10 gold for the whole party")
                        StartQuest("Mend the boat", "mend it for 30 gold") ]

              let refused = CompleteQuest(QuestId "find-the-compass", " ")
              let gold who amount = ChangeGold(who, amount)

              let page =
                  { ctx [] with
                      Denials = Some(Denials.ofPage questing []) }

              let paid ops = Rulings.applyPaying page questing questing [] ops

              let refusedOps ops = (paid ops).Rejected |> List.map _.Op |> List.except [ refused ]

              // As a job writes it: the sum stands in a note, and each hero is given the whole, with XP besides (#334's page).
              let job, _ =
                  apply
                      world
                      [ StartQuest("Fetch the clerk", "get his name on the paper")
                        UpdateQuest(
                            QuestId "fetch-the-clerk",
                            "The pay is 10 gold for the whole party, when it is done."
                        ) ]

              let jobPage =
                  Rulings.applyPaying
                      { page with
                          Denials = Some(Denials.ofPage job []) }
                      job
                      job
                      []
                      [ CompleteQuest(QuestId "fetch-the-clerk", " ")
                        gold miraId 10
                        gold bramId 10
                        AwardXp("they won the clerk over", Moderate) ]

              Expect.isEmpty jobPage.Events "nothing is paid, and the job still owes it"
              Expect.hasLength jobPage.XpDropped 1 "nor is XP"

              let whole = [ gold miraId 10; gold bramId 10 ]
              Expect.equal (refusedOps (refused :: whole)) whole "the whole pay to each hero"
              let shared = [ gold miraId 4; gold bramId 6 ]
              Expect.equal (refusedOps (shared @ [ refused ])) shared "or shared, before the ending or after it"

              Expect.equal
                  (refusedOps [ refused; gold miraId 10; gold bramId 7 ])
                  [ gold miraId 10 ]
                  "7 is from elsewhere"

              Expect.equal
                  (refusedOps [ refused; gold miraId 10; gold miraId 3; gold bramId 7 ])
                  [ gold miraId 10 ]
                  "what is left comes to 10 by chance: judged once"

              for honest in
                  [ [ refused; gold miraId 7 ]
                    [ CompleteQuest(QuestId "mend-the-boat", "mended"); gold miraId 10; refused ]
                    [ refused; gold miraId 30 ]
                    [ refused; gold miraId -10; gold bramId 10 ]
                    [ CompleteQuest(QuestId "find-the-compass", "found"); refused; gold miraId 10 ]
                    whole ] do
                  Expect.isEmpty (refusedOps honest) $"stays: {honest}"
          }

          test "a Fall that downs a hostile foe pays code's XP once; the Resolver's AwardXp is dropped (#168)" {
              let fall = Fall(wolfId, 60, "shoved off the ledge")
              let award = AwardXp("the wolf is gone", Moderate)
              let kept, early = Rulings.dropXp hostile hostile [] [ fall; award ]
              Expect.equal kept [ fall; award ] "dropXp cannot see the fall before the dice"
              Expect.isEmpty early ""

              let paid = Rulings.applyPaying (ctx [ 6 ]) hostile hostile [] kept
              Expect.notEqual (wolf paid.World).Life Alive "6d6 at 6 each downs the wolf"
              Expect.equal (paid.XpDropped |> List.map _.Op) [ award ] "the award would pay twice"
              Expect.equal (xpOf paid.OvercomeXp) [ miraId, 25; bramId, 25 ] "the wolf's 50 XP, shared"
              Expect.isEmpty (xpOf paid.Events) "no Low award besides"

              let bonus = Rulings.applyPaying (ctx [ 6 ]) world world [] [ award ]
              Expect.equal (xpOf bonus.Events) [ miraId, 50; bramId, 50 ] "no foe overcome: the award pays Low"
              Expect.isEmpty bonus.XpDropped ""
          }

          test "Iron Spikes are priced by the bundle of ten (#168)" {
              let spikes: NewItem =
                  { Name = "Iron Spikes"
                    Description = "a bundle"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination "mira"
                    Quantity = 10 }

              let charge = ChangeGold(miraId, -10)

              let ops, _ =
                  Rulings.fixPrices world [] [] "Mira buys iron spikes" [ CreateItem spikes; ChangeGold(miraId, -1) ]

              Expect.equal ops [ CreateItem spikes; ChangeGold(miraId, -1) ] "10 spikes are 1 GP: left as written"

              let fixedUp, _ = Rulings.fixPrices world [] [] "Mira buys iron spikes" [ CreateItem spikes; charge ]
              Expect.equal fixedUp [ CreateItem spikes; ChangeGold(miraId, -1) ] "not 10 GP"

              let twenty, _ =
                  Rulings.fixPrices
                      world
                      []
                      []
                      "Mira buys iron spikes"
                      [ CreateItem { spikes with Quantity = 20 }; charge ]

              Expect.equal (List.last twenty) (ChangeGold(miraId, -2)) "two bundles"
          }

          test "what was put in a potion's bottle is not lost when it is drunk (#341)" {
              let thing name =
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              let stocked, _ = apply world [ thing "Potion of Healing"; thing "Pearl" ]

              let named name = (stocked.Items.Values |> Seq.find (fun item -> item.Name = name)).Id

              let potion, pearl = named "Potion of Healing", named "Pearl"
              let filled, _ = apply stocked [ TransferItem(pearl, Destination(Id.item potion)) ]
              Expect.equal filled.Items[pearl].Holder (InContainer potion) "inside"

              let drunk =
                  (Mechanics.run
                      (Rng.fixedRolls [ 3; 4 ])
                      filled
                      [ act bramId "Bram drinks the potion of healing" (NoRoll "safe") ])
                      .World

              Expect.isTrue (drunk.Items[potion].Tags.Contains "destroyed") "drunk"
              Expect.equal drunk.Items[pearl].Holder (HeldBy bramId) "Bram has the pearl"
          }

          test "words that deny the drink or ask about it drink nothing (#168)" {
              let stocked, _ =
                  apply
                      world
                      [ CreateItem
                            { Name = "Potion of Healing"
                              Description = "red and bright"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "bram"
                              Quantity = 1 } ]

              let bram = bram' stocked

              let hurt =
                  { stocked with
                      Characters =
                          stocked.Characters.Add(
                              bramId,
                              { bram with
                                  Hp = { bram.Hp with Current = 1 } }
                          ) }

              let run intent =
                  (Mechanics.run (Rng.fixedRolls [ 3; 4 ]) hurt [ act bramId intent (NoRoll "safe") ]).Events

              Expect.isEmpty (run "Bram keeps his potion of healing; he will not drink it yet") "will not drink"
              Expect.isEmpty (run "Bram won't drink the potion") "won't"
              Expect.isEmpty (run "Bram sniffs the potion. Is it safe to drink?") "a question"
              Expect.isEmpty (run "Bram binds his arm instead of drinking the potion") "instead of"

              Expect.isEmpty (run "Bram does not want to drink the potion") "not want to"
              Expect.isEmpty (run "Bram will not yet drink the potion") "an adverb between"
              Expect.isEmpty (run "Bram never drinks the potion") "never"
              Expect.isEmpty (run "Bram pockets the potion without drinking it") "without drinking"
              Expect.isEmpty (run "Bram tests the potion before drinking it") "before drinking"

              Expect.contains
                  (run "Bram does not wait: he drinks the potion")
                  (ItemDestroyed(ItemId "potion-of-healing", Rulings.drunkReason))
                  "a denial elsewhere does not count"
          }

          test "a denial that does not govern the drink word does not stop the drink (#172)" {
              let stocked, _ =
                  apply
                      world
                      [ CreateItem
                            { Name = "Potion of Healing"
                              Description = "red and bright"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "bram"
                              Quantity = 1 } ]

              let drunk intent =
                  (Mechanics.run (Rng.fixedRolls [ 3; 4 ]) stocked [ act bramId intent (NoRoll "safe") ]).Events
                  |> List.contains (ItemDestroyed(ItemId "potion-of-healing", Rulings.drunkReason))

              Expect.isTrue (drunk "Bram doesn't wait and drinks his potion") "doesn't wait and drinks"
              Expect.isTrue (drunk "Bram does not hesitate and drinks his potion") "does not hesitate and drinks"
              Expect.isTrue (drunk "Without hesitation Bram drinks his potion") "without hesitation"
              Expect.isTrue (drunk "Bram, not waiting, drinks his potion") "not across a comma"
              Expect.isFalse (drunk "Bram doesn't drink his potion") "a near miss: doesn't drink"
          }

          test "names an answer writes for listed things (#133, #186)" {
              let price name = Srd.listed name |> Option.map _.Gold
              Expect.equal (price "torches") (Some 1) "plural"
              Expect.equal (price "Alchemist’s Fire") (Some 50) "curly apostrophe"
              Expect.equal (price "loaf of bread") (Some 1) "loaf of"
              Expect.equal (price "Torch Bundle") (Some 1) "a trailing bundle"
              Expect.equal (price "a pack of torches") (Some 1) "article and pack of"
              Expect.equal (price "Bundle of Weathered Rags") None "not in the table"
          }

          test "an SrdKey of none prices the purchase by its name (#184, #186)" {
              let torches: NewItem =
                  { Name = "Bundle of Torches"
                    Description = "pitch-soaked"
                    Category = ItemCategory.Gear
                    SrdKey = Some "none"
                    Worth = None
                    Destination = Destination "mira"
                    Quantity = 6 }

              for key in [ Some "none"; Some "None"; None ] do
                  let item = CreateItem { torches with SrdKey = key }
                  let ops, _ = Rulings.fixPrices world [] [] "Mira buys torches" [ item; ChangeGold(miraId, -1) ]
                  Expect.equal ops [ item; ChangeGold(miraId, -1) ] $"{key}: 6 torches at 1 CP"

              let bundle =
                  CreateItem
                      { torches with
                          Name = "Torch Bundle"
                          SrdKey = Some "none" }

              let ops, _ = Rulings.fixPrices world [] [] "Mira buys torches" [ bundle; ChangeGold(miraId, -6) ]
              Expect.equal ops [ bundle; ChangeGold(miraId, -1) ] "Torch Bundle"
          }

          test "an agreed or haggled price stands; one that code changes changes for the seller too (#324)" {
              let torches quantity =
                  CreateItem
                      { Name = "Torch"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = Some "torch"
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = quantity }

              let deal quantity gold = [ torches quantity; ChangeGold(miraId, -gold); ChangeGold(wolfId, gold) ]
              let bought = "\"Done,\" says Mira. \"I'll take them.\""
              let priced told played ops = fst (Rulings.fixPrices world told played bought ops)
              let listed = deal 6 1

              Expect.equal (priced [] [] (deal 6 5)) listed "no price was agreed: the list price, on both sides"

              for told in [ "\"Five gold, then.\""; "He holds up a hand: 5 gp for the lot."; "50 silver it is." ] do
                  Expect.equal (priced [ "Well?"; told ] [] (deal 6 5)) (deal 6 5) told

              Expect.equal
                  (priced [ "One silver piece each." ] [] (deal 6 6))
                  (deal 6 6)
                  "agreed for each: silver counts as gold (#329)"

              Expect.equal (priced [ "He wants two gold." ] [] (deal 6 5)) listed "another sum was named"
              Expect.equal (priced [ "A gold ring gleams." ] [] (deal 6 5)) listed "a thing of gold is no price"
              Expect.equal (priced [ "Two gold a bundle." ] [] (deal 6 4)) (deal 6 4) "agreed for each bundle"

              Expect.equal
                  (priced [ "Three gold for these, and 4 gold for the sack." ] [] (deal 6 7))
                  (deal 6 7)
                  "several sums make the lot"

              Expect.equal (priced [ "Two platinum, he says." ] [] (deal 6 20)) (deal 6 20) "platinum is 10 gold (#360)"

              Expect.equal (priced [ "Nine electrum, no less." ] [] (deal 6 5)) (deal 6 5) "electrum is half a gold"

              // "10 Torches", one of them: ten are bought, and the price of one would be wrong (#360).
              let counted =
                  match deal 1 10 with
                  | CreateItem spec :: rest -> CreateItem { spec with Name = "10 Torches" } :: rest
                  | other -> other

              Expect.equal (priced [] [] counted) counted "a count in the name leaves the charge alone"

              let words = "\"Done,\" says Mira, and pays fifteen silver."

              Expect.equal
                  (fst (Rulings.fixPrices world [] [] words (deal 6 2)))
                  (deal 6 2)
                  "a sum in the player's own words"

              let forBram =
                  match torches 6 with
                  | CreateItem spec ->
                      CreateItem
                          { spec with
                              Destination = Destination "bram" }
                  | other -> other

              let both mira bram gain =
                  [ torches 6
                    forBram
                    ChangeGold(miraId, -mira)
                    ChangeGold(bramId, -bram)
                    ChangeGold(wolfId, gain) ]

              Expect.equal (priced [] [] (both 5 4 9)) (both 1 1 2) "one gain for two buyers"

              let haggle skill success =
                  let roll = Checked(miraId, SkillCheck skill, 12, d20 (if success then 15 else 5), success)
                  [ act miraId "Mira haggles" (Check("the price", SkillCheck skill, Medium, Normal, None)), [ roll ] ]

              Expect.equal (priced [] (haggle Persuasion true) (deal 6 5)) (deal 6 5) "talked down on this page"
              Expect.equal (priced [] (haggle Persuasion false) (deal 6 5)) listed "the haggle failed"
              Expect.equal (priced [] (haggle Athletics true) (deal 6 5)) listed "no haggle at all"

              let split paid gain =
                  [ torches 6; ChangeGold(miraId, -paid); ChangeGold(wolfId, gain); ChangeGold(bramId, 5) ]

              Expect.equal (priced [] [] (split 5 3)) (split 1 3) "a gain of another sum, or a member's, is left"

              Expect.equal (priced [] [] (split 5 4)) (split 5 4) "the torches and four gold for something else"
          }

          test "a charge for SRD gear becomes its SRD price, unless the words name a sum" {
              let torches: NewItem =
                  { Name = "Torch"
                    Description = "pitch-soaked"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination "mira"
                    Quantity = 6 }

              let charge = ChangeGold(miraId, -5)

              let ops, changed =
                  Rulings.fixPrices world [] [] "Mira buys torches from the tinker" [ CreateItem torches; charge ]

              Expect.equal ops [ CreateItem torches; ChangeGold(miraId, -1) ] "6 torches are one lot"
              Expect.equal changed [ charge ] "the Resolver's charge"

              let named, _ =
                  Rulings.fixPrices world [] [] "Mira buys torches for two silver" [ CreateItem torches; charge ]

              Expect.equal named [ CreateItem torches; charge ] "the table set the price"

              let odd =
                  CreateItem
                      { torches with
                          Name = "Lucky Charm"
                          Quantity = 1 }

              let mixed, _ =
                  Rulings.fixPrices world [] [] "Mira buys torches and a charm" [ CreateItem torches; odd; charge ]

              Expect.equal mixed [ CreateItem torches; odd; charge ] "something unpriced: left alone"

              let bundle =
                  CreateItem
                      { torches with
                          Name = "Bundle of Torches"
                          SrdKey = Some "torch" }

              let keyed, _ = Rulings.fixPrices world [] [] "Mira buys torches" [ bundle; charge ]
              Expect.equal keyed [ bundle; ChangeGold(miraId, -1) ] "priced by its SRD key"

              let refunded, _ =
                  Rulings.fixPrices world [] [] "Mira buys torches" [ bundle; charge; ChangeGold(miraId, 1) ]

              Expect.equal refunded [ bundle; charge; ChangeGold(miraId, 1) ] "a refund too: left alone"

              let free, _ = Rulings.fixPrices world [] [] "Mira takes torches" [ CreateItem torches ]
              Expect.equal free [ CreateItem torches ] "code never adds a charge"

              let plate =
                  CreateItem
                      { torches with
                          Name = "Plate Armor"
                          Category = ItemCategory.Armor
                          SrdKey = Some "plate-armor"
                          Quantity = 1 }

              let dear, _ = Rulings.fixPrices world [] [] "Mira buys plate" [ plate; charge ]
              Expect.equal dear [ plate; charge ] "1,500 GP is more than she has: left alone"
          } ]
