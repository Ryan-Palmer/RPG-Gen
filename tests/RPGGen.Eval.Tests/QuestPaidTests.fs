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
              Expect.isTrue (QuestPaid.isDone gate [ bell ] (questOf gate)) "the bell"
              Expect.isTrue (QuestPaid.isDone quay [ letter ] (questOf quay)) "the letter"
              Expect.isTrue (QuestPaid.isDone landing [ lantern ] (questOf landing)) "the lantern"

              let owed = Promises.opened hall |> List.exactlyOne
              let pay gold = PayPromise(owed.Id, bram, gold, [])
              Expect.isTrue (QuestPaid.isDone hall [ pay 50 ] (questOf hall)) "the reeve pays"
              Expect.isTrue (QuestPaid.isDone hall [ pay 25; pay 25 ] (questOf hall)) "in two shares"
              Expect.isFalse (QuestPaid.isDone hall [ pay 20 ] (questOf hall)) "a part"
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
                    "only promised", [ promise "abbess-oda" 40 ]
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
                    [ promise "captain-roe" 30 ]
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
              Expect.isNone (paid gate line "She nods." [ bell; promise "abbess-oda" 40 ]) "the quest stays open"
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

          test "taking what was promised is no theft" {
              let theft =
                  { Actor = mira
                    Intent = "palms the purse"
                    Kind = Contest(SkillCheck SleightOfHand, CharacterId "salvager-brede", SkillCheck Perception) }

              let isPlain input = (QuestPaid.taking cove input [ theft ]).Head.Kind.IsNoRoll

              for input in
                  [ "Mira takes the purse that Brede promised them."
                    "Mira reaches out and takes the gold Brede owes them"
                    "I take our reward from Brede's hand."
                    "Mira collects what was promised"
                    "Bram and Mira take the promised hundred and fifty" ] do
                  Expect.isTrue (isPlain input) input

              for input in
                  [ "Mira takes Brede's purse."
                    "Mira snatches the purse that Brede promised them"
                    "Mira lifts the promised purse while she looks away"
                    "Mira quietly takes the promised gold"
                    "Mira picks her pocket for the reward they are owed" ] do
                  Expect.isFalse (isPlain input) input

              Expect.isFalse
                  (QuestPaid.taking gate "Mira takes the promised purse" [ theft ]).Head.Kind.IsNoRoll
                  "she owes nothing there"
          } ]
