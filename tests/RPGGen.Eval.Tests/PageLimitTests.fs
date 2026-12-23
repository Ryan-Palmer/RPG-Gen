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
let private bare = (PageLimit.limits hall).Bare
let private limit = (PageLimit.limits hall).Won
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

/// The ops as an exploration page's answer with no roll won.
let private quietly (world: World) (ops: Op list) =
    Decide.applyInOrder
        { context with
            Denials = Some(Denials.ofPage world []) }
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
              let gp = List.map (PageLimit.atLevel >> _.Won >> fun cp -> cp / 100)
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
              let ring = treasure "Gold Ring" half "bram"
              Expect.isEmpty (play [ ChangeGold(mira, half); ring ]).Rejected "half in coin, half in a ring"

              let more = ChangeGold(bram, 100)
              Expect.equal (refused (play [ ChangeGold(mira, half); ring; more ])) [ more ] "1 gp over"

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

let private paid (applied: Decide.Applied) = applied.Lowered |> Option.bind _.Paid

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
        "the most a finished quest or a sale may bring (#312)"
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
                  Expect.equal (paid applied) (Some most) $"level {level}: the sum to tell"

                  Expect.isFalse
                      (applied.World.Quests[QuestId "the-cliff-road-wolf"].Status = Active)
                      $"level {level}: done"
          }

          test "a split stays a split" {
              let even = play [ finished; ChangeGold(mira, 1_000_000); ChangeGold(bram, 1_000_000) ]
              Expect.equal (gained hall even) (reward / 2, reward / 2) "half each"

              let uneven = play [ finished; ChangeGold(mira, 3_000_000); ChangeGold(bram, 1_000_000) ]
              Expect.equal (gained hall uneven) (reward * 3 / 4, reward / 4) "three to one"

              let collected =
                  play [ finished; ChangeGold(mira, 1_000_000); ChangeGold(mira, -500_000); ChangeGold(bram, 500_000) ]

              Expect.isEmpty collected.Rejected "each step stands"
              Expect.equal (gained hall collected) (reward / 2, reward / 2) "one collects and gives the other half"

              let honest = play [ finished; ChangeGold(mira, 2500); ChangeGold(bram, 2500) ]
              Expect.equal (gained hall honest) (2500, 2500) "an honest split is untouched"
          }

          test "what a member pays for something is not brought down with the reward, nor is what they could not pay" {
              let rich = playOn hall [ ChangeGold(mira, limit) ]
              let spend = ChangeGold(mira, -1000)
              let applied = playOn rich.World [ finished; ChangeGold(mira, reward * 4); spend ]
              Expect.isEmpty applied.Rejected "both stand"
              Expect.equal (gained rich.World applied) (reward - 1000, 0) "the reward, less the whole price"
              Expect.equal (paid applied) (Some reward) "the reward is told, not what is left of it"

              let dear = ChangeGold(bram, -20_000)
              let refusedPrice = play [ finished; ChangeGold(mira, reward * 20); dear ]
              Expect.equal (refused refusedPrice) [ dear ] "Bram has not got it, at any reward"
              Expect.equal (gained hall refusedPrice) (reward, 0) "and pays no part of it"

              let spent = ChangeGold(mira, -reward * 2)
              let over = play [ finished; ChangeGold(mira, reward * 4); spent ]
              Expect.equal (refused over) [ spent ] "bought with coin the lower reward no longer brings"
              Expect.equal (gained hall over) (reward, 0) "the reward stands"
              Expect.isSome over.Lowered "and is told"
          }

          test "three members share: one collects and passes on what the two others gain" {
              let shares = [ ChangeGold(mira, 900_000); ChangeGold(mira, -600_000) ]

              let applied = play (finished :: shares @ [ ChangeGold(bram, 300_000); ChangeGold(bram, 300_000) ])
              Expect.isEmpty applied.Rejected "each step stands"
              let mira', bram' = gained hall applied
              Expect.isLessThanOrEqual (mira' + bram') reward "no more than the reward"
              Expect.isGreaterThan (mira' + bram') (reward - 3) "but for rounding, all of it"
          }

          test "coin and treasure share the most, and a chest is worth what is paid" {
              let chest = treasure "Duke's Chest" 1_000_000 "reeve-aldous"

              let applied =
                  play
                      [ finished
                        chest
                        TransferItem(ItemId "duke-s-chest", Destination "bram")
                        ChangeGold(mira, 1_000_000) ]

              Expect.isEmpty applied.Rejected "all stand"
              Expect.equal (gained hall applied) (reward / 2, 0) "half in coin"

              Expect.equal (Promises.worth applied.World.Items[ItemId "duke-s-chest"]) (reward / 2) "half in the chest"
          }

          test "a promise paid beside a finished quest is paid whole, and told" {
              let world, _, _ =
                  Decide.applyOps context settledHall [ PromiseReward(reeve, reward * 5, None, "the wolf") ]

              let owed = Promises.opened world |> List.exactlyOne
              let pay = PayPromise(owed.Id, mira, reward * 5, [])
              let applied = playOn world [ finished; pay ]
              Expect.isEmpty applied.Rejected "paid"
              Expect.equal (gained world applied) (reward * 5, 0) "all that was owed"
              Expect.isNone applied.Lowered "a promise is not brought down"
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

          test "treasure in someone's hands is worth no more than the most, and handed over whole later" {
              let applied = play [ treasure "Duke's Chest" 1_000_000 "reeve-aldous" ]
              let chest = ItemId "duke-s-chest"
              Expect.isEmpty applied.Rejected "he may have one"
              Expect.equal (Promises.worth applied.World.Items[chest]) reward "worth the most"
              Expect.isNone (paid applied) "nothing was paid, so nothing is told"

              let later =
                  playOn applied.World [ finished; TransferItem(chest, Destination "mira"); ChangeGold(mira, 5000) ]

              Expect.isEmpty later.Rejected "his reward"
              Expect.equal (gained applied.World later) (5000, 0) "the coin beside it is whole"
              Expect.isNone later.Lowered "and nothing is brought down"
          }

          test "a sale brings the worth of the goods and a little over, and the price of a treasure is no gain" {
              let over = (PageLimit.limits hall).Bare
              Expect.equal over 5000 "50 gp at level 1"

              // `price` in cp, for one thing of Mira's handed to the reeve.
              let sell (item: ItemId) (world: World) price =
                  let applied =
                      quietly world [ TransferItem(item, Destination "reeve-aldous"); ChangeGold(mira, price) ]

                  Expect.isEmpty applied.Rejected "a sale is never refused"
                  fst (gained world applied)

              let holding name category key quantity =
                  setUp
                      [ CreateItem
                            { Name = name
                              Description = ""
                              Category = category
                              SrdKey = key
                              ValueCp = None
                              Destination = Destination "mira"
                              Quantity = quantity } ]

              let staff = holding "Old Staff" ItemCategory.Weapon (Some "quarterstaff") 1
              Expect.equal (sell (ItemId "old-staff") staff 30_000) (20 + over) "300 gp for a 2 sp staff is cut"

              // The dearest things the SRD lists, at their price: never cut, at level 1.
              let plate = holding "Old Plate" ItemCategory.Armor (Some "plate-armor") 2
              let fair = Promises.price plate.Items[ItemId "old-plate"] |> Option.get
              Expect.isGreaterThan fair (2 * reward) "worth far more than any limit"
              Expect.equal (sell (ItemId "old-plate") plate fair) fair "two suits at the fair price"

              let spoon = holding "Tin Spoon" ItemCategory.Gear None 1
              Expect.equal (sell (ItemId "tin-spoon") spoon 1_000_000) limit "no SRD price: what any page may give"

              let gem = setUp [ treasure "Great Ruby" 1_000_000 "mira" ]
              Expect.equal (sell (ItemId "great-ruby") gem 1_000_000) 1_000_000 "a treasure for its worth"

              let sack = holding "Sack" ItemCategory.Gear None 1

              let full =
                  { sack with
                      Items =
                          sack.Items.Add(
                              ItemId "old-plate",
                              { plate.Items[ItemId "old-plate"] with
                                  Holder = InContainer(ItemId "sack") }
                          ) }

              Expect.equal (sell (ItemId "sack") full fair) fair "what lies in it is sold with it"
          }

          test "a quest finished on a page with a sale has the larger of the two" {
              let world = setUp [ treasure "Tin Spoon" 1 "mira" ]

              let applied =
                  playOn
                      world
                      [ finished
                        TransferItem(ItemId "tin-spoon", Destination "reeve-aldous")
                        ChangeGold(mira, reward) ]

              Expect.isNone applied.Lowered "the quest's reward"
          }

          test "no sum is too large to count" {
              let applied = play [ finished; ChangeGold(mira, 2_000_000_000); ChangeGold(bram, 2_000_000_000) ]

              Expect.equal (gained hall applied) (reward / 2, reward / 2) "brought down all the same"
          }

          test "the sum is told after what the storyteller wrote" {
              Expect.equal
                  (PageLimit.toldAfter 50_000 "The duke pays.")
                  "The duke pays. The coin and treasure the party gains here come to 500 gp in all, and no larger sum is paid."
                  "one sentence"
          } ]

let private axe =
    CreateItem
        { Name = "Greataxe"
          Description = ""
          Category = ItemCategory.Weapon
          SrdKey = Some "greataxe"
          ValueCp = None
          Destination = Destination "mira"
          Quantity = 1 }

[<Tests>]
let bareGains =
    testList
        "the most a page may give with nothing behind it (#261)"
        [ test "by the party's highest level (gp)" {
              let gp = List.map (PageLimit.atLevel >> _.Bare >> fun cp -> cp / 100)

              Expect.equal
                  (gp [ 1; 4; 5; 10; 11; 16; 17; 20 ])
                  [ 50; 50; 250; 250; 2500; 2500; 10000; 10000 ]
                  "each tier"
          }

          test "no won roll: the lower limit; a won roll: the higher" {
              for level in [ 1; 5; 11; 17 ] do
                  let world = hallAt level
                  let most = (PageLimit.limits world).Bare
                  Expect.isEmpty (quietly world [ ChangeGold(mira, most) ]).Rejected $"level {level}: the limit itself"
                  let more = ChangeGold(mira, most + 1)
                  let applied = quietly world [ more ]
                  Expect.equal (refused applied) [ more ] $"level {level}: over it"
                  Expect.stringContains applied.Rejected[0].Errors[0] (Text.money most) "the reason says the most"
                  Expect.isEmpty (playOn world [ more ]).Rejected $"level {level}: won on the dice"
          }

          test "a purse someone living hands over counts; treasure lying in the scene is theirs to take" {
              let purse = ItemId "duke-s-purse"
              let take = TransferItem(purse, Destination "mira")
              let held = setUp [ treasure "Duke's Purse" (bare + 1) "reeve-aldous" ]
              Expect.equal (refused (quietly held [ take ])) [ take ] "from the reeve's hands"

              let lying = setUp [ treasure "Duke's Purse" (limit * 10) "here" ]
              Expect.isEmpty (quietly lying [ take ]).Rejected "there before the page"

              let boxed =
                  setUp
                      [ CreateItem
                            { Name = "Chest"
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              ValueCp = None
                              Destination = Destination "here"
                              Quantity = 1 }
                        treasure "Duke's Purse" (limit * 10) "chest" ]

              Expect.isEmpty (quietly boxed [ take ]).Rejected "in a chest that stood there"

              let dead =
                  { held with
                      Characters =
                          held.Characters.Add(
                              reeve,
                              { held.Characters[reeve] with
                                  Life = Dead }
                          ) }

              Expect.isEmpty (quietly dead [ take ]).Rejected "from the dead"
          }

          test "a new promise keeps the higher limit: it is work still to do" {
              Expect.isEmpty (quietly settledHall [ PromiseReward(reeve, limit, None, "the dragon") ]).Rejected "whole"
          }

          test "a sale brings the ordinary limit and what the goods are worth, and is brought down, never refused" {
              let armed = setUp [ axe ]
              let sold cp = [ TransferItem(ItemId "greataxe", Destination "reeve-aldous"); ChangeGold(mira, cp) ]
              let price = Srd.priceOfKey "greataxe" |> Option.get

              let applied = quietly armed (sold 1_000_000)
              Expect.isEmpty applied.Rejected "sold"
              Expect.equal (gained armed applied) (bare + price, 0) "50 gp more than it is worth"
              Expect.equal (paid applied) (Some(bare + price)) "the page is told the sum"

              Expect.equal (gained armed (playOn armed (sold 1_000_000))) (limit + price, 0) "more on a won roll"
              Expect.isNone (quietly armed (sold (bare + price))).Lowered "a good price is untouched"
          }

          test "known limit: a loose payment of a promise over the limit is refused; PayPromise pays it whole" {
              let world, _, _ = Decide.applyOps context settledHall [ PromiseReward(reeve, limit, None, "the wolf") ]
              let owed = Promises.opened world |> List.exactlyOne
              let loose = quietly world [ ChangeGold(mira, limit) ]
              Expect.equal (refused loose) [ ChangeGold(mira, limit) ] "loose"
              Expect.stringContains loose.Rejected[0].Errors[0] "write a KeepPromise instead" "the way to pay it"
              let other = (quietly world [ ChangeGold(mira, limit + 1) ]).Rejected[0].Errors[0]
              Expect.isFalse (other.Contains "KeepPromise") "another sum is no sign of his promise"
              Expect.isEmpty (quietly world [ PayPromise(owed.Id, mira, limit, []) ]).Rejected "as the promise"
          } ]
