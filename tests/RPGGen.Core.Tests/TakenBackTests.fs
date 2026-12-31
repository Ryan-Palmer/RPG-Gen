/// Gold the heroes have just been given, taken from them again (#538, docs/design/one-sided-gold.md).
module RPGGen.Core.Tests.TakenBackTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId = CharacterId "mira", CharacterId "bram"
let private vance = CharacterId "vance"

let private person: Character =
    { world.Characters[miraId] with
        Id = vance
        Name = "Vance"
        Kind = NonPlayer
        Attitude = Indifferent }

let private page number events : Page =
    { ArcTests.blank with
        Number = number
        Events = events }

let private pay mira bram = [ GoldChanged(miraId, mira); GoldChanged(bramId, bram) ]

let private setup =
    page 0 (setupEvents @ [ CharacterCreated person; GoldChanged(vance, 100) ] @ pay 50 50)

/// A story in which the heroes were given these sums on page 1, then nothing on so many pages.
let private given mira bram later =
    [ setup; page 1 (pay mira bram) ] @ [ for number in 1..later -> page (number + 1) [] ]

let private minus mira bram = [ ChangeGold(miraId, -mira); ChangeGold(bramId, -bram) ]

let private thing name category worth =
    CreateItem
        { Name = name
          Description = name
          Category = category
          SrdKey = None
          Worth = worth
          Destination = Destination "mira"
          Quantity = 1 }

/// What the two of them have less after the answer, and what the rules refused, dropped or not. `unspent`: the words clearly part with no
/// gold (`TermsStep.unspent` asks; spikes/mend-587/spent.fsx holds the lines).
let private playAs unspent pages said ops =
    let world = Evolve.ofPages pages

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials =
            Some
                { Denials.ofPage world [] with
                    Said = said
                    Unspent = unspent
                    Recent = TakenBack.recent pages }
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let applied = Decide.applyInOrder context world ops
    let purses (world: World) = [ miraId; bramId ] |> List.sumBy (fun who -> world.Characters[who].Purse)
    purses world - purses applied.World, applied

let private play pages said ops = playAs true pages said ops

let private isDropped pages said ops =
    let lost, applied = play pages said ops
    Expect.equal lost 0 $"nothing goes: {said}"
    Expect.isEmpty applied.Rejected $"no repair: {said}"
    Expect.equal (applied.Idle |> List.map (snd >> _.Errors) |> List.distinct) [ [ TakenBack.reason ] ] said

let private isPaid pages said ops cost =
    let lost, applied = play pages said ops
    Expect.equal lost cost $"it is paid: {said}"
    Expect.isEmpty applied.Idle $"nothing is dropped: {said}"

[<Tests>]
let tests =
    testList
        "the heroes' new gold is not taken back (#538)"
        [ test "the five saved pages" {
              isDropped
                  (given 15 15 2)
                  "Hilde and Pip receive the fifteen gold pieces of stolen silver as their share of the loot from the bandit strongbox."
                  (minus 15 15)

              isDropped
                  (given 5 5 0)
                  "Hilde and Pip take their gold from Vance and then ask him if there is any other work to be done in the shop."
                  (minus 5 5)

              isDropped (given 23 22 2) "Juniper grins and holds out a hand. \"So, can we have our pay?\"" (minus 23 22)

              isDropped
                  (given 20 20 0)
                  "Piers shows him the brick dust on his boots. \"I walked that boat out lying on my back, sir. The way is open for your sand.\""
                  (minus 20 20)

              isDropped
                  (given 23 22 0)
                  "Bram does his impression of the bear running away, with the pot and everything. And we give her the key to the lock!"
                  (minus 23 22)
          }

          test "the same when a wound was tended for a gold on either page (#585)" {
              let maud = TendWound(HealerId "vance", miraId, miraId, 1)

              let pages = [ setup; page 1 (pay 25 25 @ [ GoldChanged(miraId, -1); GoldChanged(vance, 1) ]) ]

              isDropped pages "And our fifty gold?" (minus 25 25)

              let hurt =
                  pages
                  @ [ page
                          2
                          [ Damaged(
                                miraId,
                                2,
                                Slashing,
                                "a scratch",
                                { world.Characters[miraId].Hp with
                                    Current = world.Characters[miraId].Hp.Max - 2 }
                            ) ] ]

              let lost, applied = play hurt "And our fifty gold?" (minus 25 25 @ [ maud ])
              Expect.equal lost 1 "the care has its own price"
              Expect.isEmpty applied.Rejected "no repair"
          }

          test "a hero's own thing that another member hands them buys nothing (#586)" {
              let axe =
                  CreateItem
                      { Name = "Lantern"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              let pages = given 30 30 0
              let now = Evolve.ofPages pages
              let made = Decide.applyInOrder { ctx [ 4 ] with RoundPage = false } now [ axe ]
              let pages = pages @ [ page 2 made.Events ]

              let lantern = (Evolve.ofPages pages).Items.Values |> Seq.find (fun item -> item.Name = "Lantern")

              isDropped
                  pages
                  "Mira leads Bess out and sends her home; they do not need a mule any more."
                  (TransferItem(lantern.Id, Destination "mira") :: minus 30 30)
          }

          test "one hero who had the whole of a promise is not charged for it (#586)" {
              let owed =
                  PromiseMade
                      { Id = PromiseId "vance-1"
                        From = vance
                        Amount = 60
                        Item = None
                        For = "the salt"
                        Made = GameTime 0
                        Open = true }

              let paid ending = [ setup; page 1 [ owed ]; page 2 (GoldChanged(miraId, 60) :: ending) ]
              let kept = paid [ PromiseKept(PromiseId "vance-1") ]
              let said = "Mira lifts the salt cask off Bess and gives it to the reeve for the promised sixty gold."
              isDropped kept said [ ChangeGold(miraId, -60) ]
              isPaid kept said [ ChangeGold(miraId, -20) ] 20
              isPaid kept said [ ChangeGold(bramId, -40) ] 40
              isPaid (paid []) said [ ChangeGold(miraId, -60) ] 60
              let lost, _ = playAs false kept "Mira gives it all to the poor." [ ChangeGold(miraId, -60) ]
              Expect.equal lost 60 "the words give it away"
          }

          test "a price in the same shares is paid, and so it is where nobody can tell" {
              let lost, applied = playAs false (given 10 10 0) "We pay the toll, each for themselves." (minus 10 10)
              Expect.equal lost 20 "it is paid"
              Expect.isEmpty applied.Idle "nothing is dropped"
          }

          test "a thing that comes to them may be what it buys, whatever the words" {
              isPaid (given 10 10 0) "We take the cart." (thing "Handcart" ItemCategory.Gear None :: minus 10 10) 20
          }

          test "one gold each is a drink or a bridge, whatever the words" {
              isPaid (given 1 1 0) "We sit down by the fire." (minus 1 1) 2
              isPaid (given 1 1 0) "We cross the bridge." (minus 1 1) 2
          }

          test "it takes two heroes, their own sums, and three pages at most" {
              let said = "We nod to Vance."
              isPaid (given 10 10 0) said [ ChangeGold(miraId, -10) ] 10
              isPaid (given 10 0 0) said [ ChangeGold(miraId, -10) ] 10
              isPaid (given 10 10 0) said (minus 10 9) 19
              isPaid (given 12 8 0) said (minus 8 12) 20
              isDropped (given 10 10 2) said (minus 10 10)
              isPaid (given 10 10 3) said (minus 10 10) 20
          }

          test "a small payment beside it stands (#603)" {
              let said =
                  "Mira grabs her rope and gestures toward the door, deciding she would much rather be at the quiet tavern."

              let lost, applied = play (given 30 30 0) said (minus 30 30 @ [ ChangeGold(bramId, -1) ])
              Expect.equal lost 1 "the one gold alone"
              Expect.isEmpty applied.Rejected "no repair"
          }

          test "a reward is not taken back on its own page (#603)" {
              let owed =
                  PromiseMade
                      { Id = PromiseId "vance-1"
                        From = vance
                        Amount = 40
                        Item = None
                        For = "the locket"
                        Made = GameTime 0
                        Open = true }

              let pages = [ setup; page 1 [ owed ] ]
              let pay who gold = PayPromise(PromiseId "vance-1", who, gold, [])

              let gain said ops =
                  let lost, applied = play pages said ops
                  Expect.isEmpty applied.Rejected $"no repair: {said}"
                  -lost

              for said in
                  [ "Fenn holds up the locket and says he will hand it over once he has the forty gold."
                    "Mira lifts the salt cask off Bess and gives it to the reeve for the promised sixty gold."
                    "Mira hands him the locket and asks for the forty gold." ] do
                  Expect.equal (gain said [ pay miraId 40; ChangeGold(miraId, -40) ]) 40 said

              let shares = [ pay miraId 20; pay bramId 20 ]
              Expect.equal (gain "We want our pay." (minus 20 20 @ shares)) 40 "in shares"

              // One who has it hands a share on, or all of it: 40 in all, not a coin more.
              for share in [ 20; 40 ] do
                  Expect.equal
                      (gain
                          "Mira hands Bram his share."
                          [ pay miraId 40; ChangeGold(miraId, -share); ChangeGold(bramId, share) ])
                      40
                      $"a share of {share}"

              let lost, _ =
                  playAs
                      false
                      pages
                      "Mira hands him the locket and settles her debt."
                      [ pay miraId 40; ChangeGold(miraId, -40) ]

              Expect.equal lost 0 "a debt is paid"

              Expect.equal
                  (gain "Mira hands him the locket." [ pay miraId 40; ChangeGold(miraId, -40); ChangeGold(vance, 40) ])
                  0
                  "he gets it back"

              Expect.equal
                  (gain
                      "Mira hands him the locket."
                      [ pay miraId 40; ChangeGold(miraId, -40); thing "Handcart" ItemCategory.Gear None ])
                  0
                  "a cart for it"

              Expect.equal
                  (gain "Mira hands him the locket." [ pay miraId 40; ChangeGold(miraId, -5) ])
                  35
                  "another sum"
          }

          test "where somebody gains it, it is a payment" {
              isPaid (given 10 10 0) "We nod to Vance." (minus 10 10 @ [ ChangeGold(vance, 20) ]) 20
          }

          test "a paid job's coin is refused by its own rule first, so the page is written again (#334)" {
              let start = JobCoinTests.town [ JobCoinTests.jobOf "h1" JobCoinTests.wend Small JobCoinTests.first ]
              let sum = SideQuests.gold (Evolve.ofPages [ start ]) Small
              let mira, bram = sum - sum / 2, sum / 2

              let ended = page 2 (QuestEnded(JobCoinTests.first, Completed "done") :: pay mira bram)

              let _, applied = play [ start; ended ] "Mira nods to Wend." (minus mira bram)
              Expect.hasLength applied.Rejected 2 "both are refused"
              Expect.isTrue (applied.Rejected |> List.forall JobClosed.isRefusal) "by the job's rule"
              Expect.isEmpty applied.Idle "none is dropped in silence"
          }

          test
              "a reward paid before the thing is handed over is not paid again when it is, and takes nothing back (#602)" {
              let quest = QuestId "locket"

              let locket =
                  { Seq.head world.Items.Values with
                      Id = ItemId "locket"
                      Name = "Vance's Silver Locket"
                      Holder = HeldBy miraId }

              let start =
                  { setup with
                      Events =
                          setup.Events
                          @ [ ItemCreated locket
                              QuestStarted
                                  { Id = quest
                                    Title = "The locket"
                                    Goal = "Bring Vance his silver locket, for 40 gold"
                                    Status = Active
                                    Notes = [] } ] }

              let owed =
                  PromiseMade
                      { Id = PromiseId "vance-1"
                        From = vance
                        Amount = 40
                        Item = None
                        For = "the locket"
                        Made = GameTime 0
                        Open = true }

              let first = "Mira will hand the locket over once she has the forty gold."
              let next = "Mira gives Vance the locket."
              let ending = CompleteQuest(quest, "done")
              let handing = TransferItem(locket.Id, Destination "vance")

              for name, before, reward in
                  [ "promised", [ start; page 1 [ owed ] ], [ PayPromise(PromiseId "vance-1", miraId, 40, []) ]
                    "only in the goal", [ start; page 1 [] ], [ ChangeGold(miraId, 40) ]
                    "shared", [ start; page 1 [] ], [ ChangeGold(miraId, 20); ChangeGold(bramId, 20) ] ] do
                  let lost, paid = play before first (ending :: reward)
                  Expect.equal lost -40 $"paid first: {name}"
                  let pages = before @ [ page 2 paid.Events ]

                  // What the engine takes out before (the same coin again) is in QuestTerms.paidOnce.
                  let charge =
                      reward
                      |> List.choose (function
                          | ChangeGold(who, gold) -> Some(ChangeGold(who, -gold))
                          | PayPromise(_, who, gold, _) -> Some(ChangeGold(who, -gold))
                          | _ -> None)

                  for again, ops in [ "nothing", []; "the end again", [ ending ]; "a charge", charge ] do
                      let lost, applied = play pages next (handing :: ops)
                      Expect.equal lost 0 $"{name}, {again}"
                      Expect.equal applied.World.Items[locket.Id].Holder (HeldBy vance) $"{name}, {again}: he has it"

              // Two heroes or a thing handed over: a lone payment of that sum is a price.
              isPaid (given 10 0 0) "Mira nods." [ ChangeGold(miraId, -10) ] 10
          } ]
