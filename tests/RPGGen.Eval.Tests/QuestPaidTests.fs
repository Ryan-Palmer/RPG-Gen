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

let private coins (ops: Op list) =
    ops
    |> List.choose (function
        | ChangeGold(who, gold) -> Some(who, gold)
        | _ -> None)

let private paid world input beat ops = QuestPaid.reward world input beat ops |> Option.map (fst >> coins)

let private shares gold = Some [ mira, gold; bram, gold ]

[<Tests>]
let tests =
    testList
        "a quest paid by code (#587)"
        [ test "the thing in the giver's hands, or their promise paid whole, ends the quest" {
              let coin = ChangeGold(bram, 20)
              Expect.isTrue (QuestPaid.isDone gate [ bell; coin ] (questOf gate)) "the bell"
              Expect.isTrue (QuestPaid.isDone quay [ letter; coin ] (questOf quay)) "the letter"
              Expect.isTrue (QuestPaid.isDone landing [ lantern; coin ] (questOf landing)) "the lantern"

              Expect.isFalse
                  (QuestPaid.isDone gate [ bell ] (questOf gate))
                  "given with no pay: there may be more to do"

              let goal text =
                  { gate with
                      Quests = gate.Quests |> Map.map (fun _ quest -> { quest with Goal = text }) }

              let owing = goal "Bring the Abbey Hand Bell and the 40 gold we owe to Abbess Oda"
              let line = "Bram gives her the bell and the money"

              Expect.isNone
                  (paid owing line "She nods." [ finish gate; bell; ChangeGold(bram, -40) ])
                  "a debt that they bring is not turned round"

              let owed = Promises.opened hall |> List.exactlyOne
              let pay gold = PayPromise(owed.Id, bram, gold, [])
              Expect.isTrue (QuestPaid.isDone hall [ pay 50 ] (questOf hall)) "the reeve pays"
              Expect.isTrue (QuestPaid.isDone hall [ pay 25; pay 25 ] (questOf hall)) "in two shares"
              Expect.isFalse (QuestPaid.isDone hall [ pay 20 ] (questOf hall)) "a part"
              let bare = Evolve.fold hall [ ItemDestroyed(ItemId "wolf-pelt", "burnt") ]
              Expect.isFalse (QuestPaid.isDone bare [ pay 50 ] (questOf bare)) "paid with nothing to show"

              let both =
                  { gate with
                      Quests =
                          gate.Quests
                          |> Map.map (fun _ quest ->
                              { quest with
                                  Goal = $"{quest.Goal}, with Mira's Thieves' Tools" }) }

              Expect.isFalse (QuestPaid.isDone both [ bell; coin ] (questOf both)) "one of two things"
              Expect.isFalse (QuestPaid.isDone hall [] (questOf hall)) "nothing"

              let ahead = Promises.opened landing |> List.exactlyOne

              Expect.isFalse
                  (QuestPaid.isDone landing [ PayPromise(ahead.Id, mira, 25, []) ] (questOf landing))
                  "paid ahead"
          }

          test "another thing, or another taker, ends nothing" {
              Expect.isFalse (QuestPaid.isDone gate [ hand "abbey-hand-bell" "mira" ] (questOf gate)) "to Mira"

              Expect.isFalse
                  (QuestPaid.isDone gate [ hand "mira-thieves-tools" "abbess-oda" ] (questOf gate))
                  "her tools"
          }

          test "the goal's sum is paid once, however the answer has it" {
              let line = "Bram gives the abbess her bell."
              let beat = "She takes the bell with trembling hands."

              for name, ops in
                  [ "the whole to each", [ ChangeGold(mira, 40); ChangeGold(bram, 40) ]
                    "both", [ ChangeGold(bram, 40); ChangeGold(mira, 40); promise "abbess-oda" 40 ]
                    "one share only", [ ChangeGold(bram, 20) ]
                    "taken from them",
                    [ ChangeGold(mira, -20); ChangeGold(bram, -20); ChangeGold(CharacterId "abbess-oda", 40) ] ] do
                  Expect.equal (paid gate line beat ([ finish gate; bell ] @ ops)) (shares 20) name

              for name, ops in
                  [ "to one", [ ChangeGold(bram, 40) ]; "shared", [ ChangeGold(mira, 10); ChangeGold(bram, 30) ] ] do
                  Expect.isNone (paid gate line beat ([ finish gate; bell ] @ ops)) name
          }

          test "a goal that pays each pays each" {
              let line = "Mira holds on to the letter until she sees the money."

              for ops in
                  [ [ ChangeGold(mira, -30); ChangeGold(bram, -30); ChangeGold(CharacterId "captain-roe", 60) ]
                    [ ChangeGold(mira, 30) ] ] do
                  Expect.equal (paid quay line "She laughs." ([ finish quay; letter ] @ ops)) (shares 30) $"%A{ops}"

              Expect.isNone
                  (paid quay line "She laughs." [ finish quay; letter; ChangeGold(mira, 30); ChangeGold(bram, 30) ])
                  "right already"
          }

          test "code leaves the pay alone where it cannot tell" {
              let twice = [ ChangeGold(mira, 40); ChangeGold(bram, 40) ]
              let ops = [ finish gate; bell ] @ twice

              for input in
                  [ "Bram gives her the bell and won't take a coin"
                    "Bram gives her the bell and tells her to keep the gold"
                    "Bram gives her the bell for free"
                    "Bram gives her the bell for half the sum" ] do
                  Expect.isNone (paid gate input "She nods." ops) input

              let line = "Bram gives the abbess her bell."
              Expect.isNone (paid gate line "“Forty gold for each of you,” she says." ops) "she gives more"
              Expect.isNone (paid gate line "She nods." (bell :: twice)) "the quest stays open"
              Expect.isNone (paid gate line "She nods." [ finish gate; bell; promise "abbess-oda" 40 ]) "only promised"

              Expect.isNone
                  (paid gate line "She nods." [ finish gate; bell; ChangeGold(bram, 20); promise "abbess-oda" 20 ])
                  "a part now"

              Expect.isNone
                  (paid gate line "“The rest tomorrow.”" [ finish gate; bell; ChangeGold(bram, 20) ])
                  "a part, by her words"

              Expect.isNone
                  (paid gate line "She nods." (ops @ [ ChangeGold(CharacterId "old-tam", 40) ]))
                  "somebody else is paid"

              Expect.isNone
                  (paid gate line "She nods." [ finish gate; bell; ChangeGold(bram, 40); ChangeGold(mira, -40) ])
                  "both ways"

              Expect.isNone (paid gate line "She nods." [ finish gate; promise "abbess-oda" 40 ]) "no goods"

              Expect.isNone
                  (paid gate line "“Come back tomorrow for it.”" [ finish gate; bell; promise "abbess-oda" 40 ])
                  "put off"

              Expect.isNone (paid gate line "She nods." [ finish gate; bell ]) "no pay in sight"
              Expect.isNone (paid gate line "She nods." [ finish gate; bell; ChangeGold(bram, 7) ]) "another sum"

              Expect.isNone
                  (paid landing line "He nods." [ finish landing; lantern; ChangeGold(mira, 25) ])
                  "no sum in the goal"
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

          test "words that keep the thing keep the quest and the whole reward" {
              let answer =
                  [ AddLore "It rains."
                    letter
                    finish quay
                    ChangeGold(mira, 30)
                    ChangeGold(bram, 30)
                    AwardXp("done", High) ]

              let held = QuestTerms.asked quay answer |> Option.get
              let ops, line = QuestTerms.kept quay false held answer
              Expect.equal ops [ AddLore "It rains." ] "only the rain"
              Expect.stringContains line "pays nothing" "told"

              let ops, line = QuestTerms.kept quay true held answer

              Expect.equal
                  ops
                  [ AddLore "It rains."; ChangeGold(mira, 30); ChangeGold(bram, 30) ]
                  "a won roll talked it out of her"

              Expect.isFalse (line.Contains "nothing") "told"

              let gem = hand "mira-dagger" "captain-roe"
              let ops, _ = QuestTerms.kept quay false held (gem :: answer)
              Expect.isTrue (ops |> List.exists _.IsChangeGold) "the coin may be for the other thing"

              let part = [ letter; ChangeGold(bram, 15) ]
              Expect.equal (QuestTerms.kept quay false held part |> fst) [ ChangeGold(bram, 15) ] "a part ahead"
          }

          test "a roll about pay is asked about where the goods and the payer are here" {
              let act actor kind =
                  { Actor = actor
                    Intent = "claims the reward"
                    Kind = kind }

              let talks skill = act bram (Check("claims it", SkillCheck skill, Medium, Normal, None))
              let due = QuestTerms.due hall [ talks Persuasion ] |> Option.get
              Expect.equal (due.Item.Name, due.Payer.Name) ("Wolf Pelt", "Reeve Aldous") "proof of the deed"
              let unrolled = QuestTerms.unrolled hall due [ talks Persuasion; act mira (NoRoll "easy") ]
              Expect.isTrue (unrolled |> List.forall _.Kind.IsNoRoll) "no dice"

              Expect.isNone (QuestTerms.due hall [ talks Athletics ]) "another roll"

              Expect.isNone
                  (QuestTerms.due hall [ act (CharacterId "reeve-aldous") (talks Persuasion).Kind ])
                  "not a member's"

              let bare = Evolve.fold hall [ ItemDestroyed(ItemId "wolf-pelt", "burnt") ]
              Expect.isNone (QuestTerms.due bare [ talks Persuasion ]) "a claim without the thing"

              let odds sure = Some(Map [ "HAND", sure; "OTHER", 1.0 - sure ])
              Expect.isTrue (QuestTerms.isDue [ odds 0.95; odds 0.92 ]) "clear"
              Expect.isFalse (QuestTerms.isDue [ odds 0.95; odds 0.7 ]) "not sure"
          } ]
