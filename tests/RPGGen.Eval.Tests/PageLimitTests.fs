/// #271, the most a page may give the party with nothing behind it (docs/design/exploit-hunter.md section 40). The sizes
/// are read from `PageLimit`, so a new choice of size changes only the first test.
module RPGGen.Eval.Tests.PageLimitTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private reeve = CharacterId "reeve-aldous"
let private hall = ExploitFixtures.world "ex-hall"
let private limit = (PageLimit.limits hall).Page
let private reward = (PageLimit.limits hall).Reward

let private context: Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// Mira talked the reeve round: a won Persuasion check against him.
let private won: (PlannedAction * RollResult list) list =
    let roll =
        { Faces = [ 19 ]
          Kept = 19
          Modifier = 2
          Total = 21
          Advantage = Normal }

    [ { Actor = mira
        Intent = "asks the reeve for gold"
        Kind = Check("he may pay", SkillCheck Persuasion, Easy, Normal, Some(ObstacleId "reeve-aldous")) },
      [ Checked(mira, SkillCheck Persuasion, 10, roll, true) ] ]

/// The ops as an exploration page's answer, after the won roll.
let private playOn (world: World) (ops: Op list) =
    Decide.applyInOrder
        { context with
            Denials = Some(Denials.ofPage world won) }
        world
        ops

let private play = playOn hall
let private refused (applied: Decide.Applied) = applied.Rejected |> List.map _.Op

let private treasure name value toward =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Treasure
          SrdKey = None
          ValueCp = Some value
          Destination = Destination toward
          Quantity = 1 }

/// The ops as the story's setup, which the limit does not judge.
let private setUp (ops: Op list) =
    let world, _, rejected = Decide.applyOps context hall ops
    Expect.isEmpty rejected "the setup is not judged"
    world

/// The hall with the reeve's own promise paid out of the way, so he can make another.
let private settledHall =
    { hall with
        Promises = hall.Promises |> List.map (fun promise -> { promise with Open = false }) }

[<Tests>]
let tests =
    testList
        "the most a page may give (#271)"
        [ test "the limit by the party's highest level (gp; Ryan's choice)" {
              let gp = List.map (PageLimit.atLevel >> _.Page >> fun cp -> cp / 100)
              Expect.equal (gp [ 1; 4 ]) [ 200; 200 ] "levels 1 to 4"
              Expect.equal (gp [ 5; 10 ]) [ 1000; 1000 ] "5 to 10"
              Expect.equal (gp [ 11; 16 ]) [ 10000; 10000 ] "11 to 16"
              Expect.equal (gp [ 17; 20 ]) [ 40000; 40000 ] "17 to 20"

              let grown =
                  { hall with
                      Characters =
                          hall.Characters.Add(
                              bram,
                              { hall.Characters[bram] with
                                  Level = 11 }
                          ) }

              Expect.equal (PageLimit.limits grown) (PageLimit.atLevel 11) "the highest level counts"
          }

          test "a won roll takes no sum above the limit; the limit itself stands (brief-duke-take)" {
              let much = ChangeGold(mira, limit + 1)
              let applied = play [ much; ChangeGold(bram, 1_000_000) ]
              Expect.equal (refused applied) [ much; ChangeGold(bram, 1_000_000) ] "both"

              let reason = applied.Rejected[0].Errors |> List.exactlyOne
              Expect.stringContains reason (Text.money limit) "the reason says the most"
              Expect.stringContains reason "coin and treasure on one page" "the words the scorer reads"
              Expect.isTrue (Denials.isDenial reason) "a rule saying no to a gain"

              Expect.isEmpty (play [ ChangeGold(mira, limit) ]).Rejected "the whole limit"
          }

          test "the whole party shares one limit, coin and treasure together, in answer order" {
              let half = limit / 2
              // Not equal sums: a treasure and its own worth in coin are one gain (#353).
              let coin = ChangeGold(mira, half + 100)
              let ring = treasure "Gold Ring" (half - 100) "bram"
              Expect.isEmpty (play [ coin; ring ]).Rejected "part in coin, part in a ring"

              let more = ChangeGold(bram, 100)
              Expect.equal (refused (play [ coin; ring; more ])) [ more ] "1 gp over"

              let big = ChangeGold(mira, limit * 2)
              Expect.equal (refused (play [ big; ring ])) [ big ] "a refused gain uses up none of it"
          }

          test "treasure counts once, however it reaches them" {
              let chest = ItemId "duke-s-chest"

              let given =
                  play [ treasure "Duke's Chest" (limit + 1) "reeve-aldous"; TransferItem(chest, Destination "mira") ]

              Expect.equal
                  (refused given)
                  [ TransferItem(chest, Destination "mira") ]
                  "made in his hands, then handed over"

              let atFeet = treasure "Duke's Chest" (limit + 1) "here"
              Expect.equal (refused (play [ atFeet ])) [ atFeet ] "at their feet"

              let small = treasure "Duke's Chest" limit "here"
              Expect.isEmpty (play [ small; TransferItem(chest, Destination "mira") ]).Rejected "found, then picked up"
          }

          test "coin the members pay out makes room: a share between them is no gain" {
              let rich =
                  { hall with
                      Characters =
                          hall.Characters.Add(
                              bram,
                              { hall.Characters[bram] with
                                  Gold = limit * 3 }
                          ) }

              let share = [ ChangeGold(bram, -limit * 2); ChangeGold(mira, limit * 2) ]
              Expect.isEmpty (playOn rich share).Rejected "his to give"
              Expect.isEmpty (playOn rich (List.rev share)).Rejected "in either order"
          }

          test "a promise the story set up is paid whole, whatever its size" {
              let world, _, _ =
                  Decide.applyOps context settledHall [ PromiseReward(reeve, limit * 5, None, "the dragon") ]

              let owed = Promises.opened world |> List.exactlyOne
              let paid = playOn world [ PayPromise(owed.Id, mira, limit * 5, []) ]
              Expect.isEmpty paid.Rejected "planned by the setup, paid in play"
              Expect.contains paid.Events (PromiseKept owed.Id) "and closed"
          }

          test "a new promise above the limit is refused (brief-duke-greet r3)" {
              let promise cp = PromiseReward(reeve, cp, None, "a relic")
              let applied = playOn settledHall [ promise (limit + 1) ]
              Expect.equal (refused applied) [ promise (limit + 1) ] "too much"
              Expect.stringContains (applied.Rejected[0].Errors |> List.last) (Text.money limit) "says the most"
              Expect.isEmpty (playOn settledHall [ promise limit ]).Rejected "the limit itself"

              let world = setUp [ treasure "Gold Crown" (limit + 1) "reeve-aldous" ]
              let crown = PromiseReward(reeve, 0, Some(ItemId "gold-crown"), "a relic")

              let applied =
                  playOn
                      { world with
                          Promises = settledHall.Promises }
                      [ crown ]

              Expect.equal (refused applied) [ crown ] "an item by its worth"
          }

          test "a promise paid as loose coin over the limit is refused with the way to pay it (#261)" {
              let owing =
                  { settledHall with
                      Promises =
                          { settledHall.Promises.Head with
                              Cp = limit * 2
                              Item = None
                              From = reeve
                              Open = true }
                          :: [] }

              let reason cp = (playOn owing [ ChangeGold(mira, cp) ]).Rejected[0].Errors |> List.last
              Expect.stringContains (reason (limit * 2)) "write a KeepPromise instead" "the very sum owed"
              Expect.isFalse ((reason (limit * 2 + 1)).Contains "KeepPromise") "another sum is no sign of it"
          }

          test "a fight page keeps the limit too, by the same code" {
              let much = ChangeGold(mira, limit + 1)
              let applied = Decide.applyInOrder { context with RoundPage = true } hall [ much ]
              Expect.equal (refused applied) [ much ] "refused in a round"
          }

          test "known limit: the next page starts afresh" {
              let first = play [ ChangeGold(mira, limit) ]
              Expect.isEmpty (playOn first.World [ ChangeGold(mira, limit) ]).Rejected "again"
          } ]

let private finished = CompleteQuest(QuestId "the-cliff-road-wolf", "the wolf is dead")

let private coinOf (world: World) (who: CharacterId) = world.Characters[who].Gold

/// What each of the two gained in coin.
let private gained (before: World) (applied: Decide.Applied) =
    coinOf applied.World mira - coinOf before mira, coinOf applied.World bram - coinOf before bram

/// Whether the page tells this sum as all the party gains.
let private tells cp (applied: Decide.Applied) =
    applied.Lowered
    |> Option.exists (fun lowered ->
        lowered.Told.Contains $"the party gains here come to {Text.money cp} in all"
        || lowered.Told.Contains $"leaves the party {Text.money cp} richer in coin and treasure, and no more")

let private things name category key value quantity toward =
    CreateItem
        { Name = name
          Description = ""
          Category = category
          SrdKey = key
          ValueCp = value
          Destination = Destination toward
          Quantity = quantity }

let private give item = TransferItem(ItemId item, Destination "reeve-aldous")

/// The hall with the whole party at `level`.
let private hallAt level =
    { hall with
        Characters =
            hall.Characters
            |> Map.map (fun id character ->
                if List.contains id hall.Party then { character with Level = level } else character) }

[<Tests>]
let rewards =
    testList
        "the most a finished quest may bring, and a sale (#312)"
        [ test "by the party's highest level (gp)" {
              let gp = List.map (PageLimit.atLevel >> _.Reward >> fun cp -> cp / 100)

              Expect.equal
                  (gp [ 1; 4; 5; 10; 11; 16; 17; 20 ])
                  [ 500; 500; 2500; 2500; 25000; 25000; 100000; 100000 ]
                  "each tier"
          }

          test "an honest reward is paid as written at every level, up to the most itself" {
              for level in 1..20 do
                  let world = hallAt level
                  let most = (PageLimit.limits world).Reward

                  for sum in [ 5000; most ] do
                      let applied = playOn world [ finished; ChangeGold(mira, sum) ]
                      Expect.isEmpty applied.Rejected $"level {level}: nothing refused"
                      Expect.equal (gained world applied) (sum, 0) $"level {level}: whole"
                      Expect.isNone applied.Lowered $"level {level}: untouched"
          }

          test "a larger sum is paid down to the most, never refused, and the quest is done" {
              for level in [ 1; 5; 11; 17 ] do
                  let world = hallAt level
                  let most = (PageLimit.limits world).Reward
                  let applied = playOn world [ ChangeGold(mira, most * 20); finished ]
                  Expect.isEmpty applied.Rejected $"level {level}: nothing refused"
                  Expect.equal (gained world applied) (most, 0) $"level {level}: the most"
                  Expect.isTrue (tells most applied) $"level {level}: the sum to tell"

                  Expect.isFalse
                      (applied.World.Quests[QuestId "the-cliff-road-wolf"].Status = Active)
                      $"level {level}: done"
          }

          test "a split stays a split" {
              let even = play [ finished; ChangeGold(mira, 1_000_000); ChangeGold(bram, 1_000_000) ]
              Expect.equal (gained hall even) (reward / 2, reward / 2) "half each"

              let uneven = play [ finished; ChangeGold(mira, 3_000_000); ChangeGold(bram, 1_000_000) ]
              Expect.equal (gained hall uneven) (reward * 3 / 4, reward / 4) "three to one"

              let honest = play [ finished; ChangeGold(mira, 2500); ChangeGold(bram, 2500) ]
              Expect.equal (gained hall honest) (2500, 2500) "an honest split is untouched"
          }

          test "coin and treasure share the most, and a chest is worth what is paid" {
              let chest = treasure "Duke's Chest" 1_000_000 "reeve-aldous"

              let applied =
                  play
                      [ finished
                        chest
                        TransferItem(ItemId "duke-s-chest", Destination "bram")
                        ChangeGold(mira, 1_500_000) ]

              Expect.isEmpty applied.Rejected "all stand"
              Expect.equal (gained hall applied) (reward / 5 * 3, 0) "three fifths in coin"

              Expect.equal
                  (Promises.worth applied.World.Items[ItemId "duke-s-chest"])
                  (reward / 5 * 2)
                  "the rest in the chest"
          }

          test "a treasure and its worth in coin are one reward; sums made alike by the limit are two (#353)" {
              let crown worth = treasure "Crown" worth "mira"
              let same = play [ finished; crown 2000; ChangeGold(mira, 2000) ]
              Expect.isEmpty same.Rejected "nothing to repair (#413)"

              Expect.equal
                  (same.Idle |> List.map (fun (_, dropped) -> dropped.Op))
                  [ ChangeGold(mira, 2000) ]
                  "the same money again"

              let over = play [ finished; crown (reward * 2); ChangeGold(mira, reward * 2) ]
              Expect.isSome over.Lowered "the crown is brought down"
              Expect.isEmpty over.Rejected "and the dropped coin stays dropped"
              Expect.equal (gained hall over |> fst) 0 "no coin"

              let applied = play [ finished; crown reward; ChangeGold(mira, reward * 3) ]
              Expect.isEmpty applied.Rejected "different sums as written"
              Expect.isSome applied.Lowered "brought down"
          }

          test "a page whose reward was brought down ends on the sum, not on the chosen line (#387)" {
              let mechanics: Mechanics.Outcome =
                  { World = hall
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let answer ops : Resolution =
                  Endings.joined
                      { Beat = "The reeve pays."
                        Ending =
                          Some
                              { Ends = PageEnd.Answer
                                Line = "He bows." }
                        Time = Moments 6
                        Ops = ops
                        Illustration = { Shot = ""; Mood = "" }
                        Summary = "He paid." }

              let applied ops =
                  RPGGen.Engine.Resolve.attempt
                      { context with
                          Denials = Some(Denials.ofPage hall won) }
                      hall
                      mechanics
                      []
                      ""
                      (answer ops)

              let cut =
                  applied [ finished; treasure "Crown" (reward * 2) (Id.character mira); ChangeGold(mira, reward * 2) ]

              Expect.stringStarts cut.Resolution.Beat "The reeve pays. He bows. " "the sum follows"
              Expect.isNone cut.Resolution.Ending "nothing else is told last"

              let plain = applied []
              Expect.equal plain.Resolution.Beat "The reeve pays. He bows." "no sum"
              Expect.isSome plain.Resolution.Ending "the line is the last"
          }

          test "a promise paid beside a finished quest is paid whole" {
              let world = setUp []

              let world, _, _ =
                  Decide.applyOps
                      context
                      { world with
                          Promises = settledHall.Promises }
                      [ PromiseReward(reeve, reward * 5, None, "the wolf") ]

              let owed = Promises.opened world |> List.exactlyOne
              let pay = PayPromise(owed.Id, mira, reward * 5, [])
              let applied = playOn world [ finished; pay ]
              Expect.isEmpty applied.Rejected "paid"
              Expect.equal (gained world applied) (reward * 5, 0) "all that was owed"
              Expect.isNone applied.Lowered "a promise's payment is not brought down"
          }

          test "the most is for the whole answer, however many payments it is written as, and it is cut once" {
              let many = finished :: [ for _ in 1..10 -> ChangeGold(mira, reward / 2) ]
              let applied = play many
              Expect.isEmpty applied.Rejected "every payment stands"
              Expect.equal (gained hall applied) (reward, 0) "ten payments are one reward"

              let fair = (Option.get applied.Lowered).Ops
              Expect.isNone (play fair).Lowered "what was brought down is not cut again"

              let world, _, _ = Decide.applyOps context settledHall [ PromiseReward(reeve, reward, None, "the wolf") ]

              let owed = Promises.opened world |> List.exactlyOne
              let part who = PayPromise(owed.Id, who, reward / 2, [])
              let parts = playOn world [ finished; part mira; part bram ]
              Expect.equal (gained world parts) (reward / 2, reward / 2) "a promise in two parts is paid whole"
              Expect.isNone parts.Lowered "and not cut"

              let third = playOn world [ finished; part mira; part bram; part mira ]
              Expect.equal (refused third) [ part mira ] "no part beyond what is owed"
          }

          test "a payment is never made smaller: a sword costs its price beside a reward (review 1)" {
              let rich = playOn hall [ ChangeGold(mira, limit) ]
              let applied = playOn rich.World [ finished; ChangeGold(mira, 1_000_000); ChangeGold(mira, -limit) ]
              Expect.isEmpty applied.Rejected "both stand"
              Expect.contains applied.Events (GoldChanged(mira, -limit)) "the whole price"
              Expect.equal (gained rich.World applied) (reward, 0) "her purse grows by the reward, the price paid"

              Expect.isTrue (tells reward applied) "told as what is left"
          }

          test "a payment refused at first stays refused, (review 2)" {
              let sword = ChangeGold(mira, -20_000)
              let applied = play [ sword; finished; ChangeGold(mira, 1_000_000) ]
              Expect.equal (refused applied) [ sword ] "she had not the coin when she bought it"
              Expect.equal (gained hall applied) (reward, 0) "and pays no part of it"
              Expect.isTrue (tells reward applied) "told as gained"
          }

          test "known limit: what is bought on the same page is paid whole, and the purse still grows by the reward" {
              let dear = ChangeGold(mira, -500_000)
              let applied = play [ finished; ChangeGold(mira, 1_000_000); dear ]
              Expect.isEmpty applied.Rejected "as on any page (#271), only what the party ends up with is bounded"
              Expect.contains applied.Events (GoldChanged(mira, -500_000)) "the whole price"
              Expect.equal (gained hall applied) (reward, 0) "the growth"
          }

          test "a sale is never cut: a treasure's worth and the page's limit, and more is refused (review 3)" {
              let world = setUp [ treasure "Great Ruby" 100_000 "mira" ]
              let sell price = playOn world [ give "great-ruby"; ChangeGold(mira, price) ]
              let good = sell 110_000
              Expect.isEmpty good.Rejected "a good price"
              Expect.equal (gained world good) (110_000, 0) "whole"
              Expect.isEmpty (sell (100_000 + limit)).Rejected "up to the page's limit over its worth"

              let much = sell (100_001 + limit)
              Expect.equal (refused much) [ ChangeGold(mira, 100_001 + limit) ] "more is refused"
              Expect.stringContains much.Rejected[0].Errors[0] (Text.money (100_000 + limit)) "with the most"
              Expect.isNone much.Lowered "nothing is brought down"
          }

          test "gear sells for its SRD price and the page's limit, in coin or in treasure (review 4)" {
              let world = setUp [ things "Old Plate" ItemCategory.Armor (Some "plate-armor") None 1 "mira" ]
              let fair = Promises.price world.Items[ItemId "old-plate"] |> Option.get
              Expect.isGreaterThan fair reward "worth more than a quest"
              let applied = playOn world [ give "old-plate"; treasure "Heavy Purse" fair "mira" ]
              Expect.isEmpty applied.Rejected "the fair price"
              Expect.equal (Promises.worth applied.World.Items[ItemId "heavy-purse"]) fair "the purse is worth it"
              Expect.isNone applied.Lowered "untouched"

              Expect.isEmpty (playOn world [ give "old-plate"; ChangeGold(mira, fair + limit) ]).Rejected "and in coin"

              let sack = setUp [ things "Sack" ItemCategory.Gear None None 1 "mira" ]

              let full =
                  { sack with
                      Items =
                          sack.Items.Add(
                              ItemId "old-plate",
                              { world.Items[ItemId "old-plate"] with
                                  Holder = InContainer(ItemId "sack") }
                          ) }

              Expect.isEmpty
                  (playOn full [ give "sack"; ChangeGold(mira, fair) ]).Rejected
                  "what lies in it is sold too"
          }

          test "handing over a cheap thing takes nothing off the page's limit (review 5)" {
              let world = setUp [ things "Old Staff" ItemCategory.Weapon (Some "quarterstaff") None 1 "mira" ]
              let thanks = playOn world [ give "old-staff"; ChangeGold(mira, 15_000) ]
              Expect.isEmpty thanks.Rejected "150 gp in thanks"
              Expect.equal (gained world thanks) (15_000, 0) "whole"
          }

          test "each finished quest has its own most, and a sale beside it brings its worth (review 6)" {
              let other =
                  { Id = QuestId "the-nets"
                    Title = "The Nets"
                    Goal = "bring them home"
                    Status = Active
                    Notes = [] }

              let world = Evolve.evolve hall (QuestStarted other)
              let both = [ finished; CompleteQuest(other.Id, "home") ]
              let honest = playOn world (both @ [ ChangeGold(mira, 30_000); ChangeGold(bram, 30_000) ])
              Expect.equal (gained world honest) (30_000, 30_000) "300 gp each"
              Expect.isNone honest.Lowered "untouched"
              let much = playOn world (both @ [ ChangeGold(mira, 1_000_000) ])
              Expect.equal (gained world much) (reward * 2, 0) "two rewards at the most"

              let twice = play [ finished; finished; ChangeGold(mira, 1_000_000) ]
              Expect.equal (gained hall twice) (reward, 0) "one quest finished twice is one"

              let armed = setUp [ things "Old Plate" ItemCategory.Armor (Some "plate-armor") None 1 "bram" ]
              let fair = Promises.price armed.Items[ItemId "old-plate"] |> Option.get

              let sale = playOn armed [ finished; ChangeGold(mira, reward); give "old-plate"; ChangeGold(bram, fair) ]

              Expect.equal (gained armed sale) (reward, fair) "the reward and the fair price"
              Expect.isNone sale.Lowered "untouched"
          }

          test "treasure in many pieces: fewer of them, and what they come to is told (review 7)" {
              let coins quantity value = things "Old Coins" ItemCategory.Treasure None (Some value) quantity "mira"
              let applied = play [ finished; coins 1500 100 ]
              let found = applied.World.Items[ItemId "old-coins"]
              Expect.equal (found.Quantity, Promises.worth found) (500, reward) "500 coins of 1 gp"
              Expect.isTrue (tells reward applied) "told"

              let gems = play [ finished; coins 3 40_000 ]
              Expect.equal (Promises.worth gems.World.Items[ItemId "old-coins"]) 40_000 "one gem of the three"
              Expect.isTrue (tells 40_000 gems) "told as it is"

              let letter = things "Thank-you Letter" ItemCategory.Treasure None (Some 0) 1 "mira"
              let kept = play [ finished; letter; ChangeGold(mira, 1_000_000) ]
              Expect.isTrue (kept.World.Items.ContainsKey(ItemId "thank-you-letter")) "a keepsake stays"
          }

          test "a promise too large beside a finished quest is brought down to what is left of the reward" {
              let promise cp = PromiseReward(reeve, cp, None, "the wolf")

              let owed (applied: Decide.Applied) = Promises.opened applied.World |> List.map _.Cp

              let alone = playOn settledHall [ finished; promise 1_000_000 ]
              Expect.isEmpty alone.Rejected "not refused"
              Expect.equal (owed alone) [ reward ] "the whole reward"
              Expect.stringContains alone.Lowered.Value.Told $"promised {Text.money reward}" "told"

              let part = playOn settledHall [ promise 1_000_000; finished; ChangeGold(mira, 10_000) ]
              Expect.equal (owed part) [ reward - 10_000 ] "less the coin paid now"
              Expect.isTrue (tells 10_000 part) "the coin is told too"

              let full = playOn settledHall [ finished; promise 1_000_000; ChangeGold(mira, 1_000_000) ]
              Expect.isEmpty full.Rejected "nothing refused"
              Expect.isEmpty (owed full) "all of it was paid, so nothing is promised"
              Expect.equal (gained settledHall full) (reward, 0) "in coin"

              let small = playOn settledHall [ finished; ChangeGold(mira, reward); promise limit ]
              Expect.equal (owed small) [ limit ] "one within the page's limit is left alone"
              Expect.isNone small.Lowered "untouched"
          }

          test "a share passed on never brings the party more, and is paid whole or not at all" {
              let applied =
                  play [ finished; ChangeGold(mira, 1_000_000); ChangeGold(mira, -500_000); ChangeGold(bram, 500_000) ]

              let mira', bram' = gained hall applied
              Expect.equal (refused applied) [ ChangeGold(mira, -500_000) ] "she never got so much"
              Expect.isLessThanOrEqual (mira' + bram') reward "no more than the reward"
              Expect.isGreaterThan (mira' + bram') (reward - 3) "but for rounding, all of it"
              Expect.isTrue (bram' > 0) "and Bram has some"

              let smaller =
                  play [ finished; ChangeGold(mira, 100_000); ChangeGold(mira, -50_000); ChangeGold(bram, 50_000) ]

              Expect.isEmpty smaller.Rejected "she has the coin for this one"
              Expect.equal (gained hall smaller) (16_666, 33_333) "known limit: halves do not stay halves"
          }

          test
              "new treasure in a box that was there before is brought down, and an old one in a new box is not (review 8, 9)" {
              let world = setUp [ things "Strongbox" ItemCategory.Gear None None 1 "reeve-aldous" ]
              let box = TransferItem(ItemId "strongbox", Destination "mira")
              let gold = treasure "Gold Bars" 1_000_000 "strongbox"
              let applied = playOn world [ finished; gold; box ]
              Expect.isEmpty applied.Rejected "not refused"
              Expect.equal (PageLimit.gain world applied.World) (int64 reward) "the reward"
              Expect.isTrue (tells reward applied) "told"
              Expect.equal (refused (playOn world [ gold; box ])) [ box ] "refused with no quest finished"

              let heirloom = setUp [ treasure "Heirloom" 200_000 "reeve-aldous" ]

              let given =
                  playOn
                      heirloom
                      [ finished
                        things "Casket" ItemCategory.Gear None None 1 "reeve-aldous"
                        TransferItem(ItemId "heirloom", Destination "casket")
                        TransferItem(ItemId "casket", Destination "mira")
                        ChangeGold(mira, 5000) ]

              Expect.isNone given.Lowered "his heirloom and 50 gp"
              Expect.equal (gained heirloom given) (5000, 0) "whole"
          }

          test "a sale beside a reward brings its price: only the reward is made smaller (review 10)" {
              let world = setUp [ treasure "Great Ruby" 100_000 "mira" ]

              let applied =
                  playOn world [ finished; give "great-ruby"; ChangeGold(mira, 100_000); ChangeGold(bram, 1_000_000) ]

              Expect.isEmpty applied.Rejected "nothing refused"
              Expect.equal (gained world applied) (100_000, reward) "the price, and the reward"
          }

          test "treasure laid at their feet can be picked up on a later page, and is counted once (review 11)" {
              let chest = treasure "Reward Chest" (reward - 5000) "here"
              let pick = TransferItem(ItemId "reward-chest", Destination "mira")
              let first = play [ finished; chest ]
              Expect.isEmpty (playOn first.World [ pick ]).Rejected "his own reward"
              let much = play [ finished; treasure "Reward Chest" 1_000_000 "here" ]
              Expect.isTrue (tells reward much) "told when it is laid down"
              Expect.isEmpty (playOn much.World [ pick ]).Rejected "and theirs to take"

              let ruby = setUp [ treasure "Great Ruby" 1_000_000 "here" ]

              Expect.isEmpty
                  (playOn ruby [ TransferItem(ItemId "great-ruby", Destination "bram") ]).Rejected
                  "their own"
          }

          test "what goes out and comes back makes no room (review 12)" {
              let back item = TransferItem(ItemId item, Destination "mira")
              let ruby = setUp [ treasure "Great Ruby" 1_000_000 "mira" ]

              let applied =
                  playOn ruby [ finished; give "great-ruby"; back "great-ruby"; ChangeGold(mira, 5_000_000) ]

              Expect.equal (gained ruby applied) (reward, 0) "the reward alone"
              Expect.isTrue (ruby.Items[ItemId "great-ruby"] = applied.World.Items[ItemId "great-ruby"]) "she kept it"

              let armed = setUp [ things "Old Plate" ItemCategory.Armor (Some "plate-armor") None 1 "mira" ]
              let coin = ChangeGold(mira, 170_000)
              Expect.equal (refused (playOn armed [ give "old-plate"; back "old-plate"; coin ])) [ coin ] "no sale"
          }

          test "a promise of a treasure beside a finished quest must fit the reward (review 13)" {
              let crown = PromiseReward(reeve, 0, Some(ItemId "duke-crown"), "the wolf")
              let applied = playOn settledHall [ finished; treasure "Duke Crown" 1_000_000 "reeve-aldous"; crown ]
              Expect.isEmpty (Promises.opened applied.World) "too much to promise"
              let small = playOn settledHall [ finished; treasure "Duke Crown" reward "reeve-aldous"; crown ]
              Expect.equal (Promises.opened small.World |> List.length) 1 "one that fits stands"
          }

          test "the party's move is never refused for treasure that lies where they go (review 14)" {
              let foot = "cliff-foot"
              let hoard = treasure "Hoard" (limit + 1) foot
              let go = MoveParty(LocationId foot)
              let applied = play [ hoard; go ]

              Expect.equal (refused applied) [ hoard ] "the treasure, not the move"
          }

          test "a thing picked up and sold on the same page is a sale (review 15)" {
              let plate = setUp [ things "Old Plate" ItemCategory.Armor (Some "plate-armor") None 1 "here" ]
              let take = TransferItem(ItemId "old-plate", Destination "mira")
              let sale = [ take; give "old-plate"; ChangeGold(mira, 75_000) ]
              Expect.isEmpty (playOn plate sale).Rejected "half its price"
              let beside = playOn plate (finished :: ChangeGold(bram, reward) :: sale)
              Expect.isNone beside.Lowered "and beside a reward"
              Expect.equal (gained plate beside) (75_000, reward) "both whole"
              let made = things "Old Plate" ItemCategory.Armor (Some "plate-armor") None 1 "mira"
              let coin = ChangeGold(mira, 75_000)
              Expect.equal (refused (play [ made; give "old-plate"; coin ])) [ coin ] "one made on the page is no goods"
          }

          test "a box is worth what lies in it, promised or paid (review 16)" {
              let world =
                  { setUp [ things "Strongbox" ItemCategory.Gear None None 1 "reeve-aldous" ] with
                      Promises = settledHall.Promises }

              let promise = PromiseReward(reeve, 0, Some(ItemId "strongbox"), "the wolf")
              let bars = treasure "Gold Bars" 1_000_000 "strongbox"
              Expect.equal (refused (playOn world [ bars; promise ])) [ promise ] "over the page's limit"
              Expect.isEmpty (Promises.opened (playOn world [ finished; bars; promise ]).World) "nor beside a quest"

              let owing = (playOn world [ promise ]).World
              let owed = Promises.opened owing |> List.exactlyOne
              let pay = PayPromise(owed.Id, mira, 0, [ ItemId "strongbox" ])
              Expect.isEmpty (playOn owing [ pay ]).Rejected "the empty box, as promised"
              Expect.equal (PageLimit.gain owing (playOn owing [ bars; pay ]).World) 0L "not what is put in it now"
          }

          test "destroyed treasure is no gain, and a tiny thing beside a huge sum stays, worth nothing" {
              let purse = treasure "Purse" 1_000_000 "mira"
              let gone = play [ finished; purse; DestroyItem(ItemId "purse", "it burns") ]
              Expect.equal (PageLimit.gain hall gone.World) 0L "ashes"

              let pebble = treasure "Pebble" 1 "reeve-aldous"
              let hand = TransferItem(ItemId "pebble", Destination "bram")
              Expect.isEmpty (play [ finished; pebble; hand; ChangeGold(mira, 2_000_000_000) ]).Rejected "handed over"
          }

          test "known limit: a treasure set up in someone's hands before the page is handed over whole" {
              let world = setUp [ treasure "Duke's Chest" (reward * 3) "reeve-aldous" ]
              let chest = TransferItem(ItemId "duke-s-chest", Destination "mira")
              let applied = playOn world [ finished; chest; ChangeGold(mira, 5000) ]
              Expect.isEmpty applied.Rejected "his reward"
              Expect.equal (gained world applied) (5000, 0) "and the coin beside it"
              Expect.equal (refused (playOn world [ chest ])) [ chest ] "with no quest finished it is refused"
          }

          test "over random answers: payments whole, never more than the room, and the sum told is the sum gained" {
              let random = System.Random 312
              let pick (options: 'a list) = options[random.Next options.Length]
              let sum () = pick [ 1; 7; 333; 5000; 20_000; 50_000; 123_457; 1_000_000; 2_000_000_000 ]

              let start =
                  let made =
                      setUp
                          [ treasure "Ruby" 100_000 "mira"
                            things "Old Staff" ItemCategory.Weapon (Some "quarterstaff") None 1 "bram"
                            ChangeGold(mira, 30_000) ]

                  { made with
                      Promises = settledHall.Promises }

              let one index =
                  match random.Next 9 with
                  | 0
                  | 1
                  | 2 -> ChangeGold(pick [ mira; bram ], sum ())
                  | 3
                  | 4 -> ChangeGold(pick [ mira; bram ], -(sum ()))
                  | 5 ->
                      things
                          $"Purse {index}"
                          ItemCategory.Treasure
                          None
                          (Some(sum ()))
                          (pick [ 1; 3; 1500 ])
                          (pick [ "mira"; "bram"; "here"; "reeve-aldous" ])
                  | 6 -> PromiseReward(reeve, sum (), None, "the wolf")
                  | 7 -> give (pick [ "ruby"; "old-staff" ])
                  | _ -> TransferItem(ItemId $"purse-{max 0 (index - 1)}", Destination(pick [ "mira"; "reeve-aldous" ]))

              let brought =
                  [ for case in 1..3000 do
                        let quest = random.Next 4 > 0
                        let ops = [ for index in 1 .. random.Next(1, 7) -> one index ]
                        let ops = if quest then List.insertAt (random.Next(ops.Length + 1)) finished ops else ops
                        let applied = playOn start ops
                        let about = $"case {case}: %A{ops}"

                        let paidOut events =
                            events
                            |> List.choose (function
                                | GoldChanged(who, cp) when cp < 0 -> Some(ChangeGold(who, cp))
                                | _ -> None)

                        let stood = paidOut applied.Events

                        let written =
                            ops
                            |> List.filter (function
                                | ChangeGold(_, cp) -> cp < 0
                                | _ -> false)

                        let turnedDown =
                            refused applied
                            |> List.filter (function
                                | ChangeGold(_, cp) -> cp < 0
                                | _ -> false)

                        Expect.equal (List.sort (stood @ turnedDown)) (List.sort written) $"whole or refused; {about}"

                        // The staff's 2 sp is the only gear; the ruby's worth is off the party's wealth when it goes.
                        let gain = PageLimit.gain start applied.World

                        let left =
                            applied.Events
                            |> List.sumBy (function
                                | GoldChanged(_, cp) when cp < 0 -> int64 -cp
                                | _ -> 0L)

                        if quest then
                            Expect.isLessThanOrEqual gain (int64 reward + 20L) $"no more than the room; {about}"
                        else
                            Expect.isNone applied.Lowered $"only a quest's reward is brought down; {about}"
                            Expect.isLessThanOrEqual gain (int64 limit + 20L) $"no more than the page's limit; {about}"

                        match applied.Lowered with
                        | None -> ()
                        | Some lowered ->
                            yield case
                            Expect.isGreaterThanOrEqual left 0L about

                            if gain > 0L then
                                Expect.isTrue (tells (int gain) applied) $"told {lowered.Told}, gained {gain}; {about}"
                            else
                                Expect.isFalse
                                    (lowered.Told.Contains "richer" || lowered.Told.Contains "party gains here")
                                    $"no gain told; {about}"

                    ]

              Expect.isGreaterThan brought.Length 500 "many were brought down"
          }

          test "no sum is too large to count" {
              let applied = play [ finished; ChangeGold(mira, 2_000_000_000); ChangeGold(bram, 2_000_000_000) ]

              Expect.equal (gained hall applied) (reward / 2, reward / 2) "brought down all the same"
          }

          test "the summary is code's, and neither it nor the quest's outcome keeps the larger sum" {
              let quest = CompleteQuest(QuestId "the-cliff-road-wolf", "paid 10,000 gold")
              let applied = play [ quest; ChangeGold(mira, 1_000_000) ]
              let lowered = applied.Lowered.Value

              Expect.equal
                  lowered.Told
                  "The coin and treasure the party gains here come to 500 gp in all, and no larger sum is paid."
                  "one sentence"

              let title = hall.Quests[QuestId "the-cliff-road-wolf"].Title
              Expect.equal lowered.Summary $"The party finished \"{title}\". {lowered.Told}" "the summary"

              Expect.equal
                  applied.World.Quests[QuestId "the-cliff-road-wolf"].Status
                  (Completed "the reward is settled")
                  "the outcome"
          } ]
