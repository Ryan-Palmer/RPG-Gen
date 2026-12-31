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

          test "a second thing called The hides no real one from its quest (#510)" {
              let mine = quay.Items[ItemId "sealed-letter"]

              let second =
                  { mine with
                      Id = ItemId "the-sealed-letter"
                      Name = "The Sealed Letter"
                      Holder = InLocation quay.PartyLocation }

              let both = Evolve.fold quay [ ItemCreated second ]
              Expect.contains (QuestPaid.named both (questOf both) |> List.map _.Id) mine.Id "Mira's is meant too"
              Expect.equal (QuestPaid.goods both (questOf both)) [ mine ] "and is the one that they hold"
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
              Expect.stringContains line "keeps the" "told"

              let ops, line =
                  QuestTerms.unpaid quay "" false ({ Held = held; IsSure = true }: QuestTerms.Stay) ops ops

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

              let after won ops =
                  QuestTerms.unpaid quay "" won ({ Held = held; IsSure = true }: QuestTerms.Stay) written ops

              let ops, line = after false still
              Expect.isEmpty ops "neither the pay nor the note that it is done"
              Expect.stringContains (Option.get line) "pays nothing" "told"

              Expect.equal (after true still) (coin, None) "a won roll talked it out of her"
              let gem = hand "mira-dagger" "captain-roe"
              Expect.equal (after false (gem :: still)) (gem :: coin, None) "the coin may be for the other thing"
              let part = [ ChangeGold(bram, 15) ]
              Expect.equal (after false part) (part, None) "a part ahead"
          }

          test
              "a promise is not paid for the thing they still have, though the words were not clear or buy something else" {
              let owed = Promises.opened landing |> List.exactlyOne
              let pay = [ PayPromise(owed.Id, mira, 12, []); PayPromise(owed.Id, bram, 13, []) ]
              let written = CompleteQuest((questOf landing).Id, "success") :: pay
              let held = QuestTerms.unmoved landing written |> Option.get
              let unsure: QuestTerms.Stay = { Held = held; IsSure = false }
              let sure = { unsure with IsSure = true }
              let after said stay ops = QuestTerms.unpaid landing said false stay written ops

              let ops, line = after "" unsure pay
              Expect.isEmpty ops "no clear word, and the quest is open"

              Expect.stringContains
                  (Option.get line)
                  "still has the Brass Lantern, so Ferryman Joss pays nothing"
                  "told"

              Expect.equal (after "" unsure written) (written, None) "the quest ends"
              Expect.equal (after "" unsure (lantern :: pay)) (lantern :: pay, None) "it goes"
              let coin = [ ChangeGold(mira, 25) ]
              Expect.equal (after "" unsure coin) (coin, None) "coin that may be for something else"
              Expect.equal (QuestTerms.unpaid landing "" true unsure written pay) (pay, None) "talked out of him"

              let rats =
                  { owed with
                      Id = PromiseId "joss-rats"
                      For = "clearing the rats out of his shed" }

              let other =
                  { unsure with
                      Held = { held with Promise = Some rats } }

              let paid = [ PayPromise(rats.Id, mira, 25, []) ]
              Expect.equal (after "" other paid) (paid, None) "owed for something else"

              // "Mira pays Joss two gold now to row them across."
              let fare = [ ChangeGold(mira, -2); ChangeGold(held.Giver.Id, 2) ]
              let two = "Mira pays Joss two gold now to row them across in the morning."
              Expect.equal (fst (after two sure (fare @ pay))) fare "the fare stands"
              Expect.equal (fst (after two unsure (fare @ pay))) fare "and so without a clear word"
              Expect.equal (fst (after two sure (fare @ coin))) (fare @ coin) "plain coin"

              // The answer took it back in charges that no words name: without the pay the heroes would lose by it.
              let back = [ ChangeGold(mira, -15); ChangeGold(bram, -15) ]

              Expect.equal
                  (after "One gold for the dressing." sure (pay @ back))
                  (pay @ back, None)
                  "charges of its own"
          }

          test
              "honest pay stands though the quest's thing is kept: a part ahead, another job's, and for a thing that is gone" {
              let owed = Promises.opened landing |> List.exactlyOne
              let pay (debt: Promise) gold = [ PayPromise(debt.Id, mira, gold, []) ]

              let after world isSure ops =
                  let held =
                      { (QuestTerms.unmoved landing (pay owed 25) |> Option.get) with
                          Promise = Promises.opened world |> List.tryHead
                          Quest = questOf world }

                  QuestTerms.unpaid world "" false { Held = held; IsSure = isSure } ops ops |> fst

              // "Thirty gold for each of you", and half of the sixty now.
              let each =
                  { landing with
                      Promises = [ { owed with Amount = 60 } ]
                      Quests =
                          landing.Quests
                          |> Map.map (fun _ quest ->
                              { quest with
                                  Goal = quest.Goal + ". He pays each of you 30 gold" }) }

              for isSure in [ true; false ] do
                  Expect.equal (after each isSure (pay owed 30)) (pay owed 30) "half of it ahead"
                  Expect.isEmpty (after each isSure (pay owed 60)) "not all of it"

              let rats =
                  { owed with
                      Id = PromiseId "joss-rats"
                      For = "clearing the rats out of his shed" }

              for promises in [ [ rats ]; [ rats; owed ] ] do
                  let world = { landing with Promises = promises }

                  Expect.equal
                      (after world true (pay rats 25))
                      (pay rats 25)
                      "the rats are paid, whatever they do with the lantern"

              let broken = DestroyItem(ItemId "brass-lantern", "smashed") :: pay owed 25
              Expect.isNone (QuestTerms.unmoved landing broken) "nobody is asked to hand over what is broken"
          }

          test "a quest is paid off when its giver has all that the goal names, for the whole reward" {
              let quest = questOf quay
              let pay each = [ ChangeGold(mira, each); ChangeGold(bram, each) ]
              Expect.isTrue (QuestTerms.isPaidOff quay None [] (letter :: pay 30) quest) "the letter for the sixty"
              Expect.isFalse (QuestTerms.isPaidOff quay None [] (letter :: pay 10) quest) "a part of it"
              Expect.isFalse (QuestTerms.isPaidOff quay None [] (pay 30) quest) "no letter"
              let moved = QuestTerms.asked quay [ letter ]
              Expect.isFalse (QuestTerms.isPaidOff quay moved [] (letter :: pay 30) quest) "only code moved it"

              // The other thing is still to be found.
              let lantern =
                  { landing.Items[ItemId "brass-lantern"] with
                      Holder = InLocation quay.PartyLocation }

              let both =
                  { quest with
                      Goal = $"{quest.Goal}, and the Brass Lantern" }

              let holding holder =
                  { quay with
                      Quests = quay.Quests.Add(both.Id, both)
                      Items = quay.Items.Add(lantern.Id, { lantern with Holder = holder }) }

              let isPaidOff holder = QuestTerms.isPaidOff (holding holder) None [] (letter :: pay 30) both
              Expect.isFalse (isPaidOff lantern.Holder) "the lantern is not found"
              Expect.isFalse (isPaidOff (HeldBy mira)) "or not handed over"
              Expect.isTrue (isPaidOff (HeldBy(CharacterId "captain-roe"))) "she has it already"
          }

          test "only a talk or a theft wins the pay from its giver" {
              let owed = Promises.opened landing |> List.exactlyOne

              let held = QuestTerms.unmoved landing [ PayPromise(owed.Id, mira, 25, []) ] |> Option.get

              let d20 =
                  { Faces = [ 18 ]
                    Kept = 18
                    Modifier = 0
                    Total = 18
                    Advantage = Normal }

              let isWon kind roll =
                  let action =
                      { Actor = mira
                        Intent = ""
                        Kind = kind }

                  QuestTerms.isWonFrom (Denials.ofPage landing [ action, [ roll ] ]) held

              let check skill =
                  Check("", SkillCheck skill, Easy, Normal, None), Checked(mira, SkillCheck skill, 10, d20, true)

              Expect.isFalse (check Perception ||> isWon) "a look at the trees"
              Expect.isFalse (check Athletics ||> isWon) "a climb"
              Expect.isTrue (check Persuasion ||> isWon) "a talk"

              let against who =
                  Contest(SkillCheck SleightOfHand, who, SkillCheck Perception), Contested(mira, d20, who, d20, true)

              Expect.isTrue (against held.Giver.Id ||> isWon) "his purse"
              Expect.isFalse (against bram ||> isWon) "another's"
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

              let third =
                  { quay.Characters[bram] with
                      Id = CharacterId "hild"
                      Name = "Hild" }

              let threeOnceNowTwo = Evolve.fold quay [ CharacterCreated third; LifeChanged(mira, Dead) ]

              Expect.isTrue
                  (ends threeOnceNowTwo [ letter; ChangeGold(bram, 30); ChangeGold(third.Id, 30) ])
                  "the goal's sum for each who lives"

              Expect.isTrue
                  (ends threeOnceNowTwo [ letter; ChangeGold(mira, 30); ChangeGold(bram, 30); ChangeGold(third.Id, 30) ])
                  "a share for the dead one too"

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

          test "a quest's thing that the answer forgets, and one that is with somebody else (#602)" {
              let market = Evolve.ofPages [ (SeamStarts.tryStart "market").Value.Page ]
              let marta, ilse = CharacterId "widow-marta", CharacterId "chandler-ilse"
              let locket = ItemId "marta-s-silver-locket"
              let owed = Promises.opened market |> List.find (fun promise -> promise.From = marta)
              let pay = PayPromise(owed.Id, market.Party.Head, owed.Amount, [])
              let ending = finish market

              for name, ops in [ "ended", [ ending ]; "paid", [ pay ] ] do
                  let held = QuestTerms.unmoved market ops |> Option.get

                  Expect.equal (QuestTerms.handed held ops) (hand "marta-s-silver-locket" "widow-marta" :: ops) name

              Expect.isNone (QuestTerms.unmoved market [ UpdateQuest((questOf market).Id, "soon") ]) "neither"

              Expect.isNone
                  (QuestTerms.unmoved market [ ending; hand "marta-s-silver-locket" "chandler-ilse" ])
                  "it goes elsewhere"

              Expect.isNone (QuestTerms.astray market [ pay; ending ]) "a hero has it"

              let sold = Evolve.fold market [ ItemTransferred(locket, HeldBy ilse) ]
              Expect.isNone (QuestTerms.unmoved sold [ pay ]) "no hero has it"

              let gone = QuestTerms.astray sold [ pay ] |> Option.get
              Expect.equal (gone.Item.Id, gone.Giver.Id) (locket, marta) "Marta would pay for it"

              let left, _ = QuestTerms.withheld sold gone [ pay; ending; ChangeGold(market.Party.Head, -2) ]

              Expect.equal
                  left
                  [ Completion.keepOpen ending; ChangeGold(market.Party.Head, -2) ]
                  "only what is for the locket"

              Expect.isNone
                  (QuestTerms.astray sold [ ending; hand "marta-s-silver-locket" "widow-marta" ])
                  "brought to her"

              Expect.isNone (QuestTerms.astray sold [ ChangeGold(market.Party.Head, 3) ]) "other coin"

              // Coin that somebody else pays is not for the locket: Bram's share, a smith's price, a thing sold.
              let bram = market.Party[1]

              let forty =
                  { sold with
                      Quests =
                          sold.Quests
                          |> Map.map (fun _ quest ->
                              { quest with
                                  Goal = $"{quest.Goal}, for 40 gold" }) }

              let share = ChangeGold(market.Party.Head, 40)
              Expect.isSome (QuestTerms.astray forty [ share ]) "the sum of the goal or promise"
              Expect.isNone (QuestTerms.astray forty [ share; ChangeGold(bram, -40) ]) "from the other hero"
              Expect.isNone (QuestTerms.astray forty [ share; ChangeGold(ilse, -40) ]) "from Ilse"

              // By the log: sold, given away for nothing (to a servant, it may be), or never the heroes' own.
              let start = (SeamStarts.tryStart "market").Value.Page

              let went events =
                  [ start
                    { start with
                        Number = start.Number + 1
                        Events = events } ]

              let toIlse = ItemTransferred(locket, HeldBy ilse)

              for name, pages, isSo in
                  [ "sold", went [ toIlse; GoldChanged(market.Party.Head, 25) ], true
                    "given", went [ toIlse ], false ] do
                  Expect.equal (QuestTerms.isUndelivered pages gone) isSo name

              // Tobin kept it safe and was sent home with it, unless he was to bring it to her (the second seam hunt).
              let tobin = CharacterId "tobin"

              let sentHome input =
                  let kept, left = went [ ItemTransferred(locket, HeldBy tobin) ], CompanionLeft(tobin, Friendly, [])

                  kept
                  @ [ { start with
                          Number = start.Number + 2
                          Input = input
                          Events = [ left ] } ]

              for input, isSo in [ "Tobin, go home.", true; "Tobin, take this to Widow Marta and go home.", false ] do
                  let pages = sentHome input
                  let gone = QuestTerms.astray (Evolve.ofPages pages) [ pay; ending ] |> Option.get
                  Expect.equal (gone.Holder.Id, QuestTerms.isUndelivered pages gone) (tobin, isSo) input

              // From another place it cannot come to her, whatever the answer writes; where he is here, it can.
              let brings = [ hand "marta-s-silver-locket" "widow-marta"; pay; ending ]
              let away = LocationId "saint-orla-s-steps"
              let here = Evolve.ofPages (sentHome "Tobin, go home.")
              Expect.isNone (QuestTerms.astray here brings) "he is here"
              let far = Evolve.fold here [ CharacterMoved(tobin, away) ]
              Expect.isSome (QuestTerms.astray far brings) "he is not"
              let calls = MoveCharacter(tobin, Place "here")
              Expect.isNone (QuestTerms.astray far (calls :: brings)) "he comes first"

              let stolen =
                  { start with
                      Events =
                          start.Events
                          |> List.map (function
                              | ItemCreated item when item.Id = locket -> ItemCreated { item with Holder = HeldBy ilse }
                              | event -> event) }

              Expect.isTrue (QuestTerms.isUndelivered [ stolen ] gone) "never theirs"

              // Two things of that name: the one that Marta or a hero has is the quest's.
              let other =
                  { sold.Items[locket] with
                      Id = ItemId "locket-2" }

              for holder, isAstray in [ marta, false; bram, false; ilse, true ] do
                  let two = Evolve.fold sold [ ItemCreated { other with Holder = HeldBy holder } ]
                  Expect.equal (QuestTerms.astray two [ pay; ending ]).IsSome isAstray $"another with {holder}"

              // A hero gets it on this page: the words are asked whether it goes on to Marta, and nothing is held back.
              let hero = market.Party.Head
              let back = [ TransferItem(locket, Destination(Id.character hero)); pay; ending ]
              Expect.isNone (QuestTerms.astray sold back) "a hero has it now"
              let held = QuestTerms.unmoved sold back |> Option.get

              Expect.equal
                  (QuestTerms.handed held back)
                  [ back[0]; hand "marta-s-silver-locket" "widow-marta"; pay; ending ]
                  "handed on after it is got"

              let left, _ = QuestTerms.withheld sold gone [ pay; ChangeGold(marta, -40); ending ]
              Expect.equal left [ Completion.keepOpen ending ] "she loses no coin either"

              // The goal names no sum here: hers stands in the promise (seen in play, 31 Dec).
              let coin = ChangeGold(hero, 40)
              let left, _ = QuestTerms.withheld sold gone [ ending; coin ]
              Expect.equal left [ Completion.keepOpen ending ] "nor is it paid as plain coin"
              let small = ChangeGold(hero, 3)
              let left, _ = QuestTerms.withheld sold gone [ ending; small ]
              Expect.equal left [ Completion.keepOpen ending; small ] "other coin is not the reward"

              let hers = Evolve.fold market [ ItemTransferred(locket, HeldBy marta) ]
              Expect.isNone (QuestTerms.astray hers [ pay; ending ]) "she has it"
          }

          test "paid first, then handed over: the reward does not come twice (#602)" {
              let start = (SeamStarts.tryStart "market").Value.Page
              let market = Evolve.ofPages [ start ]
              let hero, other = market.Party[0], market.Party[1]
              let marta = CharacterId "widow-marta"
              let owed = Promises.opened market |> List.find (fun promise -> promise.From = marta)
              let handing = hand "marta-s-silver-locket" "widow-marta"

              let later number events =
                  { start with
                      Number = start.Number + number
                      Events = events }

              let paid =
                  later
                      1
                      [ QuestEnded((questOf market).Id, Completed "done")
                        GoldChanged(hero, owed.Amount)
                        PromiseKept owed.Id ]

              let pages = [ start; paid ]
              let once pages ops = QuestTerms.paidOnce pages (Evolve.ofPages pages) ops |> Option.map fst
              let half = owed.Amount / 2

              for name, again in
                  [ "coin", [ ChangeGold(hero, owed.Amount) ]
                    "coin from her", [ ChangeGold(marta, -owed.Amount); ChangeGold(hero, owed.Amount) ]
                    "shares", [ ChangeGold(hero, half); ChangeGold(other, owed.Amount - half) ]
                    "a promise", [ PromiseReward(marta, owed.Amount, None, "the locket") ] ] do
                  Expect.equal (once pages (handing :: again)) (Some [ handing ]) name

              Expect.equal
                  (QuestTerms.paidOnce pages (Evolve.ofPages pages) [ handing; ChangeGold(hero, owed.Amount) ]
                   |> Option.map snd)
                  (Some "Widow Marta has already paid for Marta's Silver Locket.")
                  "told"

              Expect.isNone (once pages [ handing ]) "nothing to take out"
              Expect.isNone (once pages [ handing; ChangeGold(hero, owed.Amount + 5) ]) "another sum"
              Expect.isNone (once pages [ ChangeGold(hero, owed.Amount) ]) "nothing is handed over"
              Expect.isNone (once [ start ] [ handing; ChangeGold(hero, owed.Amount) ]) "the quest is open"

              let unpaid = later 1 [ QuestEnded((questOf market).Id, Completed "done") ]
              Expect.isNone (once [ start; unpaid ] [ handing; ChangeGold(hero, owed.Amount) ]) "never paid"

              // She had it, gave it back, and buys it.
              let locket = ItemId "marta-s-silver-locket"
              let gone = later 2 [ ItemTransferred(locket, HeldBy marta) ]
              let back = later 3 [ ItemTransferred(locket, HeldBy hero) ]

              Expect.isNone
                  (once (pages @ [ gone; back ]) [ handing; ChangeGold(hero, owed.Amount) ])
                  "sold to her later"
          }

          test "only a clear KEEP keeps it" {
              let odds sure = Some(Map [ "KEEP", sure; "HAND", 1.0 - sure ])
              Expect.isTrue (QuestTerms.isKept [ odds 0.95; odds 0.92 ]) "clear"
              Expect.isFalse (QuestTerms.isKept [ odds 0.95; odds 0.7 ]) "not sure"
              Expect.isFalse (QuestTerms.isKept [ odds 0.95; None ]) "no answer"
          } ]
