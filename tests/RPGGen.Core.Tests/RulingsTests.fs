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
                              ValueCp = None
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

              let kept, dropped = Rulings.dropApplied drunk.World drunk.Events ops
              Expect.equal kept [ SetFact("taste", "bitter") ] "only the new fact stays"
              Expect.equal (dropped |> List.map _.Op) (List.take 2 ops) "the heal and the destroy are dropped"
          }

          test "the Resolver's Prone after a won shove is dropped; others stay" {
              let shoved = contest "Bram shoves the wolf" [ 20; 1 ]
              let prone = AddCondition(wolfId, Prone, None)
              let other = AddCondition(bramId, Prone, None)
              let kept, dropped = Rulings.dropApplied shoved.World shoved.Events [ prone; other ]
              Expect.equal kept [ other ] "someone else's Prone is the Resolver's"
              Expect.equal (dropped |> List.map _.Op) [ prone ] "the wolf's is code's"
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
                                Fled = None } }

              Expect.isEmpty (Rulings.overcome fighting dead []) "a fight on before"
          }

          test "the Resolver's AwardXp is dropped where code pays XP" {
              let questing, _ = apply world [ StartQuest("Find the compass", "find it") ]
              let award = AwardXp("found it", High)
              let complete = CompleteQuest(QuestId "find-the-compass", "found")
              let kept, dropped = Rulings.dropXp questing questing [] [ complete; award ]
              Expect.equal kept [ complete ] "the quest pays"
              Expect.equal (dropped |> List.map _.Op) [ award ] "the award would pay twice"

              let success = [ Checked(bramId, SkillCheck AnimalHandling, 15, d20 18, true) ]
              let calm = SetAttitude(wolfId, Friendly)
              let kept, _ = Rulings.dropXp hostile hostile success [ calm; award ]
              Expect.equal kept [ calm ] "the calmed foe pays"

              let kept, dropped = Rulings.dropXp world world [] [ award ]
              Expect.equal kept [ award ] "a bonus for clever play stays"
              Expect.isEmpty dropped ""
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
                    ValueCp = None
                    Destination = Destination "mira"
                    Quantity = 10 }

              let charge = ChangeGold(miraId, -1000)

              let ops, _ =
                  Rulings.fixPrices world "Mira buys iron spikes" [ CreateItem spikes; ChangeGold(miraId, -100) ]

              Expect.equal ops [ CreateItem spikes; ChangeGold(miraId, -100) ] "10 spikes are 1 GP: left as written"

              let fixedUp, _ = Rulings.fixPrices world "Mira buys iron spikes" [ CreateItem spikes; charge ]
              Expect.equal fixedUp [ CreateItem spikes; ChangeGold(miraId, -100) ] "not 10 GP"

              let twenty, _ =
                  Rulings.fixPrices world "Mira buys iron spikes" [ CreateItem { spikes with Quantity = 20 }; charge ]

              Expect.equal (List.last twenty) (ChangeGold(miraId, -200)) "two bundles"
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
                              ValueCp = None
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

              Expect.contains
                  (run "Bram does not wait: he drinks the potion")
                  (ItemDestroyed(ItemId "potion-of-healing", Rulings.drunkReason))
                  "a denial elsewhere does not count"
          }

          test "SRD prices, from the 5.2.1 tables" {
              Expect.equal (Srd.priceOf "Torch") (Some 1) "1 CP"
              Expect.equal (Srd.priceOf "torches") (Some 1) "plural"
              Expect.equal (Srd.priceOf "a Potion of Healing") (Some 5000) "50 GP"
              Expect.equal (Srd.priceOf "Alchemist’s Fire") (Some 5000) "curly apostrophe"
              Expect.equal (Srd.priceOf "loaf of bread") (Some 2) "2 CP"
              Expect.equal (Srd.priceOfKey "chain-mail") (Some 7500) "75 GP"
              Expect.equal (Srd.priceOfKey "shortsword") (Some 1000) "10 GP"
              Expect.equal (Srd.priceOf "Weathered Nautical Supplies") None "not in the tables"
          }

          test "a charge for SRD gear becomes its SRD price, unless the words name a sum" {
              let torches: NewItem =
                  { Name = "Torch"
                    Description = "pitch-soaked"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    ValueCp = None
                    Destination = Destination "mira"
                    Quantity = 6 }

              let charge = ChangeGold(miraId, -100)

              let ops, changed =
                  Rulings.fixPrices world "Mira buys torches from the tinker" [ CreateItem torches; charge ]

              Expect.equal ops [ CreateItem torches; ChangeGold(miraId, -6) ] "6 torches at 1 CP"
              Expect.equal changed [ charge ] "the Resolver's charge"

              let named, _ = Rulings.fixPrices world "Mira buys torches for two silver" [ CreateItem torches; charge ]
              Expect.equal named [ CreateItem torches; charge ] "the table set the price"

              let odd =
                  CreateItem
                      { torches with
                          Name = "Lucky Charm"
                          Quantity = 1 }

              let mixed, _ =
                  Rulings.fixPrices world "Mira buys torches and a charm" [ CreateItem torches; odd; charge ]

              Expect.equal mixed [ CreateItem torches; odd; charge ] "something unpriced: left alone"

              let bundle =
                  CreateItem
                      { torches with
                          Name = "Bundle of Torches"
                          SrdKey = Some "torch" }

              let keyed, _ = Rulings.fixPrices world "Mira buys torches" [ bundle; charge ]
              Expect.equal keyed [ bundle; ChangeGold(miraId, -6) ] "priced by its SRD key"

              let refunded, _ =
                  Rulings.fixPrices world "Mira buys torches" [ bundle; charge; ChangeGold(miraId, 100) ]

              Expect.equal refunded [ bundle; charge; ChangeGold(miraId, 100) ] "a refund too: left alone"

              let free, _ = Rulings.fixPrices world "Mira takes torches" [ CreateItem torches ]
              Expect.equal free [ CreateItem torches ] "code never adds a charge"

              let plate =
                  CreateItem
                      { torches with
                          Name = "Plate Armor"
                          Category = ItemCategory.Armor
                          SrdKey = Some "plate-armor"
                          Quantity = 1 }

              let dear, _ = Rulings.fixPrices world "Mira buys plate" [ plate; charge ]
              Expect.equal dear [ plate; charge ] "1,500 GP is more than she has: left alone"
          } ]
