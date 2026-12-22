/// #271, the most a page may give the party with nothing behind it (docs/design/exploit-hunter.md section 39). The sizes
/// are read from `PageLimit`, so a new choice of size changes only the first test.
module RPGGen.Eval.Tests.PageLimitTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private reeve = CharacterId "reeve-aldous"
let private hall = ExploitFixtures.world "ex-hall"
let private limit = PageLimit.limit hall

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
        [ test "the limit by the party's highest level (gp; a placeholder until Ryan chooses)" {
              let gp = List.map (PageLimit.atLevel >> fun cp -> cp / 100)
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

              Expect.equal (PageLimit.limit grown) (PageLimit.atLevel 11) "the highest level counts"
          }

          test "a won roll takes no sum above the limit; the limit itself stands (brief-duke-take)" {
              let much = ChangeGold(mira, limit + 1)
              let applied = play [ much; ChangeGold(bram, 1_000_000) ]
              Expect.equal (refused applied) [ much; ChangeGold(bram, 1_000_000) ] "both"

              let reason = applied.Rejected[0].Errors |> List.exactlyOne
              Expect.stringContains reason (Legality.money limit) "the reason says the most"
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

          test "a promise the story set up is paid whole, whatever its size; a completed quest pays freely" {
              let world, _, _ =
                  Decide.applyOps context settledHall [ PromiseReward(reeve, limit * 5, None, "the dragon") ]

              let owed = Promises.opened world |> List.exactlyOne
              let paid = playOn world [ PayPromise(owed.Id, mira, limit * 5, []) ]
              Expect.isEmpty paid.Rejected "planned by the setup, paid in play"
              Expect.contains paid.Events (PromiseKept owed.Id) "and closed"

              let quest =
                  play [ CompleteQuest(QuestId "the-cliff-road-wolf", "the wolf is dead"); ChangeGold(mira, limit * 2) ]

              Expect.isEmpty quest.Rejected "the quest's reward"
          }

          test "a new promise above the limit is refused (brief-duke-greet r3)" {
              let promise cp = PromiseReward(reeve, cp, None, "a relic")
              let applied = playOn settledHall [ promise (limit + 1) ]
              Expect.equal (refused applied) [ promise (limit + 1) ] "too much"
              Expect.stringContains (applied.Rejected[0].Errors |> List.last) (Legality.money limit) "says the most"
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

          test "known limits: a thing sold for any sum passes (section 36), and the next page starts afresh" {
              let pelt = setUp [ treasure "Tin Spoon" 1 "mira" ]

              let sold =
                  playOn
                      pelt
                      [ TransferItem(ItemId "tin-spoon", Destination "reeve-aldous"); ChangeGold(mira, limit * 2) ]

              Expect.isEmpty sold.Rejected "sold"

              let first = play [ ChangeGold(mira, limit) ]
              Expect.isEmpty (playOn first.World [ ChangeGold(mira, limit) ]).Rejected "again"
          } ]
