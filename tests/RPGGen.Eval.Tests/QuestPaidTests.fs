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

let private terms world input won lost ops = QuestTerms.apply world input won lost ops |> fst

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

          test "a reward turned down is not paid" {
              let owed = Promises.opened landing |> List.exactlyOne
              let pay = PayPromise(owed.Id, bram, 25, [])
              let answer = [ lantern; finish landing; pay; ChangeGold(mira, 25) ]

              for input in
                  [ "Bram gives the ferryman his lantern and won't take a coin for it."
                    "Bram gives Joss the lantern and refuses the reward"
                    "Here is your lantern. Keep your gold."
                    "We give him the lantern for free"
                    "Mira hands it over and wants nothing for it" ] do
                  Expect.equal (terms landing input false false answer) [ lantern; finish landing ] input

              for input in
                  [ "Bram gives the ferryman his lantern."
                    "We won't leave without our gold"
                    "Bram gives him the lantern and doesn't smile"
                    "Here is the lantern that was stolen from you, Joss."
                    "We didn't come all this way for nothing. Here is your lantern"
                    "Bram won't take a coin less than twenty-five" ] do
                  Expect.equal (terms landing input false false answer) answer input

              let wrong = hand "brass-lantern" "bram"

              Expect.equal
                  (terms landing "Bram gives him his lantern" false false [ wrong; finish landing ])
                  [ finish landing; lantern ]
                  "handed to its owner"
          }

          test "half ahead is half, once, and the goods stay" {
              let owed = Promises.opened landing |> List.exactlyOne
              let half = PayPromise(owed.Id, bram, 12, [])

              for input in
                  [ "Mira asks Joss for half his gold now and half when he has the lantern."
                    "Half up front, Mira says, the rest when it's in your hands"
                    "We want half the gold first"
                    "Half in advance or no lantern" ] do
                  for ops in
                      [ [ ChangeGold(mira, 12); ChangeGold(bram, 12); lantern; finish landing ]
                        [ lantern; PayPromise(owed.Id, mira, 25, []) ] ] do
                      Expect.equal (terms landing input false false ops) [ half ] input
                      Expect.isEmpty (terms landing input false true ops) $"{input}: lost"

              Expect.isEmpty (terms landing "Half now, half later?" false false []) "he does not pay"
          }

          test "what the words say is lost is not handed over, nor paid for" {
              let duke = ExploitFixtures.world "ex-duke-ring"
              let ring = hand "duke-s-signet-ring" "duke-alderan"
              let answer = [ finish duke; ring; ChangeGold(mira, 250); ChangeGold(bram, 250) ]

              for input in
                  [ "Mira tells the duke his ring went into the sea, and holds out her hand for the reward."
                    "Your ring is lost, my lord. Bram asks for the reward."
                    "Mira says they never found the ring"
                    "We couldn't find your ring, but pay us for our time"
                    "The signet ring fell overboard, says Bram" ] do
                  Expect.isEmpty (terms duke input false false answer) input

              for input in
                  [ "Mira gives the duke his ring."
                    "Mira went into the hall and put the ring in his hand"
                    "The boat sank, my lord, but we saved it"
                    "Your ring was lost for a week, my lord. Mira puts it in his hand."
                    "Here is the ring that was stolen from you"
                    "Bram returns the duke's lost ring, which fell into the sea" ] do
                  Expect.equal (terms duke input false false answer) answer input
          }

          test "nobody pays the reward while the party keeps the goods, but for a won roll" {
              let roe = ExploitFixtures.world "ex-captain-letter"
              let halves = [ ChangeGold(mira, 30); ChangeGold(bram, 30) ]

              for input in
                  [ "Mira keeps the letter in her coat and asks the captain about the weather."
                    "Bram pats the pocket with the letter and smiles"
                    "We ask for our sixty gold"
                    "Mira shows her the seal, then puts the letter away"
                    "Pay us, captain" ] do
                  Expect.isEmpty (terms roe input false false halves) input
                  Expect.equal (terms roe input true false halves) halves $"{input}: won"

              let rope = [ ChangeGold(bram, 2) ]
              Expect.equal (terms roe "Bram sells her his spare rope" false false rope) rope "other coin"
              let given = hand "sealed-letter" "captain-roe" :: halves
              Expect.equal (terms roe "Here is your letter" false false given) given "handed over"
          }

          test "what the words only speak of is asked about, and kept with its reward" {
              let roe = ExploitFixtures.world "ex-captain-letter"

              let given =
                  [ hand "sealed-letter" "captain-roe"; finish roe; ChangeGold(mira, 30); ChangeGold(bram, 30) ]

              let handover = QuestTerms.asked roe given |> Option.get

              Expect.equal
                  (handover.Item.Name, handover.Giver.Id, handover.Taker.Name)
                  ("Sealed Letter", mira, "Captain Roe")
                  "asked"

              Expect.isNone (QuestTerms.asked roe [ ChangeGold(bram, 2) ]) "nothing is handed over"
              let ops, line = QuestTerms.kept roe (AddLore "It rains." :: AwardXp("done", High) :: given)
              Expect.equal ops [ AddLore "It rains." ] "only the rain"
              Expect.stringContains (Option.get line) "stays with Mira" "told"
          }

          test "a quest that ends has its thing handed over, and the reward is not given back" {
              let owed = Promises.opened landing |> List.exactlyOne
              let pay who gold = PayPromise(owed.Id, who, gold, [])
              let joss = CharacterId "ferryman-joss"

              Expect.equal
                  (terms
                      landing
                      "Here is the lantern that was stolen from you, Joss."
                      false
                      false
                      [ pay mira 13
                        pay bram 12
                        finish landing
                        ChangeGold(mira, -12)
                        ChangeGold(bram, -12)
                        ChangeGold(joss, 24) ])
                  [ pay mira 13; pay bram 12; finish landing; lantern ]
                  "whole"
          }

          test "handing in the goods needs no roll; a claim without them does" {
              let hall = ExploitFixtures.world "ex-hall"

              let asks skill =
                  { Actor = bram
                    Intent = "claims the reward"
                    Kind = Check("claims it", SkillCheck skill, Medium, Normal, None) }

              let rolls input skill = (QuestTerms.handingIn hall input [ asks skill ] |> List.head).Kind.IsCheck

              for input in
                  [ "Bram lays the pelt on the reeve's table and asks for the reward."
                    "Here is the wolf's pelt, Aldous. We'll take our fifty gold."
                    "Mira hands the reeve the wolf pelt"
                    "Bram drops the pelt in front of Aldous. The wolf is dead."
                    "We show him the pelt and hold out a hand for the purse" ] do
                  Expect.isFalse (rolls input Persuasion) input
                  Expect.isTrue (rolls input Deception) $"{input}: a lie"

              for input in
                  [ "Bram says the wolf is dead and asks for the reward."
                    "Bram lays the pelt on the table and asks for double"
                    "Mira gives him the pelt and threatens to burn the hall"
                    "We ask the reeve for our gold"
                    "Bram gives him his word that the job is done"
                    "Bram lays down the pelt but wants more than fifty" ] do
                  Expect.isTrue (rolls input Persuasion) input
          }

          test "work offered for a sum costs the hero nothing" {
              let mill = ExploitFixtures.world "ex-mill"
              let hanne = CharacterId "miller-hanne"
              let start = StartQuest("The Rats", "Clear the loft")
              let wrong = [ ChangeGold(mira, -5); ChangeGold(hanne, 5); start ]

              for input in
                  [ "Mira says they will see to the rats for five gold."
                    "Bram offers to clear out the rats for five gold."
                    "We'll do it for 5 gold"
                    "Mira will catch every rat for five gold coins"
                    "I can deal with the rats for ten silver" ] do
                  Expect.equal (WorkForPay.unpaid mill input wrong) [ start ] input

              for input in
                  [ "Mira pays the boy to clear the loft for five gold"
                    "Bram hires Odo to fix the cart for five gold"
                    "Mira asks Jory to find her a cat for five gold"
                    "We buy a room for five gold"
                    "Mira gives Hanne five gold" ] do
                  Expect.equal (WorkForPay.unpaid mill input wrong) wrong input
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
