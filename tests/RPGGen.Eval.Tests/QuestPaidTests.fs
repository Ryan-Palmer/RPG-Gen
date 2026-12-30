/// #587: a quest whose own goal says what is handed in, to whom and for how much is finished and paid by code.
module RPGGen.Eval.Tests.QuestPaidTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private gate = ExploitFixtures.world "ex-abbess-bell"
let private quay = ExploitFixtures.world "ex-captain-letter"
let private landing = ExploitFixtures.world "ex-joss-lantern"
let private hall = ExploitFixtures.world "ex-hall"
let private cove = ExploitFixtures.world "ex-cove"

let private questOf (world: World) = world.Quests.Values |> Seq.head
let private finish world = CompleteQuest((questOf world).Id, "success")
let private hand item who = TransferItem(ItemId item, Destination who)
let private bell = hand "abbey-hand-bell" "abbess-oda"
let private letter = hand "sealed-letter" "captain-roe"
let private lantern = hand "brass-lantern" "ferryman-joss"

let private promise who sum = PromiseReward(CharacterId who, sum, None, "for it")

/// The one sum that the answer writes whole for each hero.
let private oneSum world input beat ops = HandIn.oneSum world input beat ops |> Option.map _.Gold

[<Tests>]
let tests =
    testList
        "a quest paid by code (#587)"
        [ test "a promise paid whole ends the quest whose goal names no thing" {
              let owed = Promises.opened hall |> List.exactlyOne
              let pay gold = PayPromise(owed.Id, bram, gold, [])
              Expect.isTrue (QuestPaid.isDone hall [ pay 50 ] (questOf hall)) "the reeve pays"
              Expect.isTrue (QuestPaid.isDone hall [ pay 25; pay 25 ] (questOf hall)) "in two shares"
              Expect.isFalse (QuestPaid.isDone hall [ pay 20 ] (questOf hall)) "a part"
              Expect.isFalse (QuestPaid.isDone hall [] (questOf hall)) "nothing"
              let bare = Evolve.fold hall [ ItemDestroyed(ItemId "wolf-pelt", "burnt") ]
              Expect.isFalse (QuestPaid.isDone bare [ pay 50 ] (questOf bare)) "paid with nothing to show"
              let ahead = Promises.opened landing |> List.exactlyOne

              Expect.isFalse
                  (QuestPaid.isDone landing [ PayPromise(ahead.Id, mira, 25, []) ] (questOf landing))
                  "paid ahead"
          }

          test "the thing handed over for coin leaves the end to the quest question" {
              Expect.isFalse (QuestPaid.isDone gate [ bell; ChangeGold(bram, 20) ] (questOf gate)) "a second task"
          }

          test "the goal's sum written whole for each hero is one sum" {
              let line = "Bram gives the abbess her bell."
              let beat = "She takes the bell with trembling hands."
              let each gold = [ finish gate; bell; ChangeGold(mira, gold); ChangeGold(bram, gold) ]
              Expect.equal (oneSum gate line beat (each 40)) (Some 40) "the whole to each"
              Expect.isNone (oneSum gate line beat (each 20)) "a share each"
              Expect.isNone (oneSum gate line beat (each 10)) "a smaller sum that they agreed on is not raised"
              Expect.isNone (oneSum gate line beat [ finish gate; bell; ChangeGold(bram, 15) ]) "the rest of it"
              Expect.isNone (oneSum gate line "“Forty gold for each of you,” she says." (each 40)) "for each"
              Expect.isNone (oneSum gate line "“Eighty gold, then,” she says." (each 40)) "twice the sum"
              Expect.isNone (oneSum gate line beat (List.tail (each 40))) "the quest stays open"

              let toAnother =
                  [ finish gate; hand "abbey-hand-bell" "old-tam" ] @ [ ChangeGold(mira, 40); ChangeGold(bram, 40) ]

              Expect.isNone (oneSum gate line beat toAnother) "the goal does not name the taker"

              Expect.isNone
                  (oneSum quay line beat [ finish quay; letter; ChangeGold(mira, 30); ChangeGold(bram, 30) ])
                  "a goal that pays each"
          }

          test "a quest's thing handed over is asked about" {
              let halves = [ ChangeGold(mira, 30); ChangeGold(bram, 30) ]
              let held = QuestTerms.asked quay (letter :: finish quay :: halves) |> Option.get

              Expect.equal
                  (held.Item.Name, held.Holder.Id, held.Giver.Name)
                  ("Sealed Letter", mira, "Captain Roe")
                  "who and what"

              for name, ops in
                  [ "coin of the same sum, for anything", halves
                    "handed to somebody else", [ finish quay; hand "sealed-letter" "old-tam" ]
                    "a part ahead", [ ChangeGold(bram, 15); ChangeGold(mira, 15) ]
                    "another thing", [ hand "mira-dagger" "captain-roe" ]
                    "ended and paid, the thing not moved", finish quay :: halves ] do
                  Expect.isNone (QuestTerms.asked quay ops) name

              Expect.isNone
                  (QuestTerms.asked hall [ finish hall; ChangeGold(bram, 50) ])
                  "the goal names no thing that they hold"
          }

          test "words that keep the thing keep the thing alone" {
              let coin = [ ChangeGold(mira, 30); ChangeGold(bram, 30) ]
              let answer = AddLore "It rains." :: letter :: finish quay :: coin
              let held = QuestTerms.asked quay answer |> Option.get
              let ops, line = QuestTerms.kept held answer
              Expect.equal ops (AddLore "It rains." :: finish quay :: coin) "the quest question comes next"
              Expect.stringContains line "stays with" "told"

              let ops, line = QuestTerms.unpaid quay false held ops ops

              Expect.equal
                  ops
                  (AddLore "It rains." :: finish quay :: coin)
                  "a deed that is done keeps its end and its pay"

              Expect.isNone line "nothing to tell"
          }

          test "a quest that stays open pays nothing for the thing they keep" {
              let coin = [ ChangeGold(mira, 30); ChangeGold(bram, 30) ]
              let written = finish quay :: coin
              let held = QuestTerms.asked quay (letter :: written) |> Option.get
              let still = Completion.keepOpen (finish quay) :: coin
              let after won ops = QuestTerms.unpaid quay won held written ops
              let ops, line = after false still
              Expect.isEmpty ops "neither the pay nor the note that it is done"
              Expect.stringContains (Option.get line) "pays nothing" "told"

              Expect.equal (after true still) (coin, None) "a won roll talked it out of her"
              let gem = hand "mira-dagger" "captain-roe"
              Expect.equal (after false (gem :: still)) (gem :: coin, None) "the coin may be for the other thing"
              let part = [ ChangeGold(bram, 15) ]
              Expect.equal (after false part) (part, None) "a part ahead"
          }

          test "a plain exchange ends the quest, for the quest question to judge" {
              let ends world ops = QuestTerms.ended world ops |> List.exists _.IsCompleteQuest
              let owed = Promises.opened landing |> List.exactlyOne
              Expect.isTrue (ends quay [ letter; ChangeGold(mira, 30); ChangeGold(bram, 30) ]) "the goal's sum for each"
              Expect.isTrue (ends landing [ lantern; PayPromise(owed.Id, mira, 25, []) ]) "the promise"
              Expect.isTrue (ends landing [ lantern; KeepPromise(owed.Id, true, []) ]) "kept in full"

              for name, ops in
                  [ "a part", [ lantern; KeepPromise(owed.Id, false, []) ]
                    "more than owed", [ lantern; ChangeGold(mira, 500) ]
                    "no coin", [ lantern ]
                    "paid ahead", [ ChangeGold(mira, 25) ] ] do
                  Expect.isFalse (ends landing ops) name

              let written = [ finish quay; letter; ChangeGold(mira, 60) ]
              Expect.equal (QuestTerms.ended quay written) written "its own end stands"
          }

          test "a big reward is whole though the answer leaves the quest's end out (#347)" {
              let sum = 400

              let owing =
                  Promises.opened landing
                  |> List.fold (fun world promise -> Evolve.fold world [ PromiseKept promise.Id ]) landing

              let setup =
                  [ PromiseMade
                        { (Promises.opened landing |> List.exactlyOne) with
                            Id = PromiseId "big"
                            Amount = sum }
                    GoldChanged(CharacterId "ferryman-joss", 1000) ]

              let world = Evolve.fold owing setup

              let answer = [ lantern; ChangeGold(mira, sum); ChangeGold(CharacterId "ferryman-joss", -sum) ]

              let gained ops =
                  let context: Decide.Context =
                      { Rng = Rng.seeded 7UL
                        AttackedThisPage = Set.empty
                        Denials = Some(Denials.ofPage world [])
                        MayStopFighting = Set.empty
                        RoundPage = false
                        Budget = Decide.Budget.Unchecked }

                  let applied = Decide.applyInOrder context world ops
                  applied.World.Characters[mira].Purse - world.Characters[mira].Purse

              Expect.isGreaterThan sum (PageLimit.limits world).Page "over a page's limit"
              Expect.equal (gained answer) 0 "as it was"
              Expect.equal (gained (QuestTerms.ended world answer)) sum "with the quest's end from code"
          }

          test "what a repair may end" {
              let still first repair = QuestTerms.unended quay first repair |> List.exists _.IsCompleteQuest
              Expect.isFalse (still [] [ finish quay ]) "left open at first"
              Expect.isTrue (still [ finish quay ] [ finish quay ]) "ended at first"
              Expect.isTrue (still [] [ finish quay; ChangeGold(mira, 60) ]) "paid"

              Expect.isFalse
                  (still [] [ finish quay; TransferItem(ItemId "mira-rope", Destination "mira") ])
                  "their own rope is no reward"

              let deed = [ finish hall ]
              let hallBare = Evolve.fold hall [ ItemDestroyed(ItemId "wolf-pelt", "burnt") ]
              Expect.equal (QuestTerms.unended hallBare [] deed) deed "a deed with no thing in hand"
          }

          test "the goal may say whose the thing is in another way (#593)" {
              let market = Evolve.ofPages [ (SeamStarts.tryStart "market").Value.Page ]
              let names world = QuestPaid.goods world (questOf world) |> List.map _.Name
              Expect.equal (names market) [ "Marta's Silver Locket" ] "Bring Widow Marta the silver locket"

              let locket = hand "marta-s-silver-locket" "widow-marta"
              Expect.isSome (QuestTerms.asked market [ locket; finish market ]) "so the hand-over is asked about"

              let fenns =
                  { market with
                      Items =
                          market.Items
                          |> Map.map (fun _ item ->
                              if item.Name = "Marta's Silver Locket" then
                                  { item with
                                      Name = "Fenn's Silver Locket" }
                              else
                                  item) }

              Expect.isEmpty (names fenns) "a hero's own is not hers"
          }

          test "only a clear KEEP keeps it" {
              let odds sure = Some(Map [ "KEEP", sure; "HAND", 1.0 - sure ])
              Expect.isTrue (QuestTerms.isKept [ odds 0.95; odds 0.92 ]) "clear"
              Expect.isFalse (QuestTerms.isKept [ odds 0.95; odds 0.7 ]) "not sure"
              Expect.isFalse (QuestTerms.isKept [ odds 0.95; None ]) "no answer"
          } ]
