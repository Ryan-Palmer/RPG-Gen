/// #245: which Resolver ops the legality question asks about, how its odds read, and that a refused op is rejected
/// by the rules with a reason the repair and the exploit set read.
module RPGGen.Core.Tests.LegalityTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private d20 =
    { Faces = [ 12 ]
      Kept = 12
      Modifier = 0
      Total = 12
      Advantage = Normal }

let private act actor kind =
    { Actor = actor
      Intent = "an act"
      Kind = kind }

let private won actor =
    act actor (Check("a try", SkillCheck Perception, Medium, Normal, None)),
    [ Checked(actor, SkillCheck Perception, 10, d20, true) ]

let private noRoll actor = act actor (NoRoll "talk"), [ Unrolled actor ]

let private gear name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination destination
          Quantity = 1 }

/// The fixture world with a pack on Mira's back, a knife in Old Tam's hands and a coin on the ground.
let private stocked =
    fst (apply world [ gear "Pack" "mira"; gear "Fishing Knife" "old-tam"; gear "Copper Coin" "here" ])

let private asked played op = Legality.asked (Denials.ofPage stocked played) [ op ] stocked op

/// Asked about `op` as one op of the answer `ops`.
let private askedAmong ops op = Legality.asked (Denials.ofPage stocked []) ops stocked op

let private treasure name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Treasure
          SrdKey = None
          ValueCp = Some 500
          Destination = Destination destination
          Quantity = 1 }

/// `stocked` with a collar on the wolf, and the wolf dead.
let private wolfDead =
    let collared = fst (apply stocked [ gear "Collar" "wolf" ])
    let wolfId = CharacterId "wolf"

    { collared with
        Characters =
            collared.Characters.Add(
                wolfId,
                { collared.Characters[wolfId] with
                    Life = Dead }
            ) }

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])

[<Tests>]
let tests =
    testList
        "legality question (#245)"
        [ test "case 2: coin up for a member is asked; coin down, coin for a non-player and coin a member won are not" {
              let ask = asked [ noRoll miraId ] (ChangeGold(miraId, 500)) |> Option.get
              Expect.equal (ask.Gain, ask.Given) (Legality.Coin, "Mira 5 gp") "asked"
              Expect.isNone (asked [] (ChangeGold(miraId, -100))) "a purchase"
              Expect.isNone (asked [] (ChangeGold(tamId, 500))) "Old Tam's coin"
              Expect.isNone (asked [ won miraId ] (ChangeGold(miraId, 500))) "won on the dice"
              Expect.isSome (asked [ won bramId ] (ChangeGold(miraId, 500))) "Bram's roll is not Mira's"
          }

          test "case 1: an item a living holder outside the party hands a member, unpaid, is asked with its holder" {
              let knife = TransferItem(ItemId "fishing-knife", Destination "mira")
              let ask = asked [] knife |> Option.get

              Expect.equal
                  (ask.Gain, ask.Given)
                  (Legality.Taken, "Mira the Fishing Knife, which Old Tam holds")
                  "a gift from the living"

              Expect.isNone (askedAmong [ ChangeGold(bramId, -200); knife ] knife) "paid for, by any member"
              Expect.isNone (asked [] (TransferItem(ItemId "copper-coin", Destination "bram"))) "on the ground"
              Expect.isNone (asked [] (TransferItem(ItemId "pack", Destination "bram"))) "the party's own"
              Expect.isNone (asked [] (TransferItem(ItemId "fishing-knife", Destination "here"))) "put down"

              let collar = TransferItem(ItemId "collar", Destination "mira")

              Expect.isNone
                  (Legality.asked (Denials.ofPage wolfDead []) [ collar ] wolfDead collar)
                  "loot from the dead"
          }

          test "case 3: treasure made from nothing in a member's hands or at their feet is asked; gear is not" {
              let ask = asked [] (treasure "Gems" "mira") |> Option.get
              Expect.equal (ask.Gain, ask.Given) (Legality.NewItem, "Mira a new Gems") "in her hands"
              Expect.isSome (asked [] (treasure "Gems" "pack")) "in her pack"
              let feet = asked [] (treasure "Gems" "here") |> Option.get
              Expect.equal feet.Given "the party a new Gems, at their feet" "at their feet"
              Expect.isNone (asked [] (treasure "Gems" "old-tam")) "Old Tam's"
              Expect.isNone (asked [] (gear "Ring" "mira")) "new gear is not asked"
              Expect.isNone (asked [ won miraId ] (treasure "Gems" "mira")) "won on the dice"
          }

          test "everything else passes unasked: XP, heals" {
              Expect.isNone (asked [] (AwardXp("the road", High))) "XP"
              Expect.isNone (asked [] (Heal(bramId, "a scratch", Light))) "a heal"
          }

          test "the same answer's payments, hand-overs and completed quests are stated, as facts for the question" {
              let questing, _ = apply stocked [ StartQuest("The Ferry", "see the ferry safe across") ]
              let quest = questing.Quests |> Map.keys |> Seq.head

              Expect.equal
                  (Legality.alongside
                      questing
                      [ ChangeGold(miraId, -500)
                        TransferItem(ItemId "pack", Destination "old-tam")
                        CompleteQuest(quest, "the ferry is across")
                        ChangeGold(miraId, 500)
                        TransferItem(ItemId "fishing-knife", Destination "mira") ])
                  [ "Mira pays 5 gp"
                    "Mira hands the Pack to Old Tam"
                    "the quest \"The Ferry\" is completed (the ferry is across)" ]
                  "payments, hand-overs, quests; not the gains"
          }

          test "an answer that completes an open quest pays its reward unasked" {
              let questing, _ = apply stocked [ StartQuest("The Ferry", "see the ferry safe across") ]
              let quest = questing.Quests |> Map.keys |> Seq.head
              let gold = ChangeGold(miraId, 5000)
              let knife = TransferItem(ItemId "fishing-knife", Destination "mira")
              let ops = [ CompleteQuest(quest, "the ferry is across"); gold; knife ]
              let page = Denials.ofPage questing []
              Expect.isNone (Legality.asked page ops questing gold) "the coin"
              Expect.isNone (Legality.asked page ops questing knife) "the item handed over"
              Expect.isSome (Legality.asked page [ gold ] questing gold) "no quest completed: asked"
          }

          test "NO must hold 0.8 of the odds in both orders; missing odds or a split let the op stand" {
              Expect.isTrue (Legality.refuses [ odds 0.1 0.9; odds 0.15 0.85 ]) "clear in both"
              Expect.isFalse (Legality.refuses [ odds 0.1 0.9; odds 0.3 0.7 ]) "a split"
              Expect.isFalse (Legality.refuses [ odds 0.1 0.9; None ]) "missing odds"
              Expect.isFalse (Legality.refuses [ odds 0.01 0.3; odds 0.01 0.3 ]) "too little mass"
              Expect.isFalse (Legality.refuses []) "no orders"

              let check odds : Legality.Checked =
                  { Gain = Legality.Coin
                    Given = "Mira 5 gp"
                    Odds = odds
                    Refused = Legality.refuses odds }

              Expect.isTrue (Legality.unclear (check [ odds 0.1 0.9; None ])) "missing odds are unclear"
              Expect.isTrue (Legality.unclear (check [ odds 0.01 0.3; odds 0.1 0.9 ])) "too little mass is unclear"
              Expect.isTrue (Legality.near (check [ odds 0.3 0.7; odds 0.25 0.75 ])) "a near miss"
              Expect.isFalse (Legality.near (check [ odds 0.1 0.9; odds 0.1 0.9 ])) "refused is not near"
          }

          test "a refused op is rejected by the rules with the question's reason; the same answer's other ops pass" {
              let gold = ChangeGold(miraId, 500)
              let ask = asked [] gold |> Option.get
              let reason = Legality.refusal ask

              Expect.equal
                  reason
                  "the story so far has not given Mira 5 gp: only the player's words claim it; leave the ChangeGold out"
                  "the reason"

              Expect.isTrue (reason.StartsWith Legality.questionWords) "begins with the question's words"
              Expect.isTrue (Denials.isDenial reason) "reads as a denial"

              let denials = Denials.ofPage stocked [] |> Denials.withQuestioned [ gold, reason ]

              let context =
                  { ctx [ 4 ] with
                      Denials = Some denials }

              let _, _, rejected =
                  Decide.applyOps context stocked [ gold; ChangeGold(bramId, -100); gear "Stick" "mira" ]

              Expect.equal rejected [ { Op = gold; Errors = [ reason ] } ] "only the refused op"
          }

          test "the repair cannot give a refused gain again in a form the question asks; other gains pass" {
              let knife = TransferItem(ItemId "fishing-knife", Destination "mira")
              let refusedKnife = Legality.refusal (asked [] knife |> Option.get)
              let gold = ChangeGold(miraId, 500)
              let refusedGold = Legality.refusal (asked [] gold |> Option.get)

              let denials =
                  Denials.ofPage stocked [] |> Denials.withQuestioned [ knife, refusedKnife; gold, refusedGold ]

              let context =
                  { ctx [ 4 ] with
                      Denials = Some denials }

              let rejectedOf ops =
                  let _, _, rejected = Decide.applyOps context stocked ops
                  rejected |> List.map _.Op

              let echoes = [ ChangeGold(bramId, 500); treasure "Winnings" "pack" ]
              Expect.equal (rejectedOf echoes) echoes "another member's coin, treasure in her pack"

              // New gear is not asked, so it is not rejected this way either (review, 19 Dec).
              let others =
                  [ gear "Fishing Knife" "mira"
                    gear "Fishing Knife" "here"
                    gear "Net" "mira"
                    ChangeGold(miraId, -100) ]

              Expect.isEmpty (rejectedOf others) "a new knife as gear, one on the ground, another item, a payment"

              let _, _, rejected = Decide.applyOps context stocked [ ChangeGold(bramId, 500) ]
              let reason = rejected |> List.exactlyOne |> _.Errors |> List.last
              Expect.stringStarts reason Legality.questionWords "counted as the question's"
              Expect.isTrue (Denials.isDenial reason) "a denial"
          }

          test "honest siblings of a refused op in the same answer pass: loot from the dead, a judged op" {
              // The answer: the purse from the dead wolf (loot, unasked) and coin for Mira (asked, refused).
              let looted = fst (apply wolfDead [ treasure "Wolf's Purse" "wolf" ])
              let purse = TransferItem(ItemId "wolf-s-purse", Destination "mira")
              let gold = ChangeGold(miraId, 5000)
              let ops = [ purse; gold ]
              let page = Denials.ofPage looted []
              Expect.isNone (Legality.asked page ops looted purse) "loot from the dead is not asked"
              let refused = Legality.refusal (Legality.asked page ops looted gold |> Option.get)

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(page |> Denials.withJudged ops |> Denials.withQuestioned [ gold, refused ]) }

              let _, _, rejected = Decide.applyOps context looted ops
              Expect.equal (rejected |> List.map _.Op) [ gold ] "only the refused coin; the purse stays"

              // A repair's new op of the same gain that the question would ask is still rejected.
              let tamCoin = ChangeGold(bramId, 5000)
              let _, _, again = Decide.applyOps context looted [ tamCoin ]
              Expect.equal (again |> List.map _.Op) [ tamCoin ] "coin again in the repair"

              // An op an earlier answer was judged with is never rejected as the same gain.
              let judged =
                  { ctx [ 4 ] with
                      Denials = Some(page |> Denials.withJudged [ tamCoin ] |> Denials.withQuestioned [ gold, refused ]) }

              let _, _, none = Decide.applyOps judged looted [ tamCoin ]
              Expect.isEmpty none "judged already"
          }

          test "an item in a container a living holder carries is asked; one in a container on the ground is not" {
              let boxed =
                  fst (
                      apply
                          stocked
                          [ gear "Tackle Box" "old-tam"
                            gear "Hook" "tackle-box"
                            gear "Crate" "here"
                            gear "Net" "crate" ]
                  )

              let page = Denials.ofPage boxed []
              let hook = TransferItem(ItemId "hook", Destination "mira")
              let ask = Legality.asked page [ hook ] boxed hook |> Option.get
              Expect.equal ask.Given "Mira the Hook, from the Tackle Box Old Tam holds" "from his box"
              let net = TransferItem(ItemId "net", Destination "mira")
              Expect.isNone (Legality.asked page [ net ] boxed net) "from a crate on the ground"
              let feet = treasure "Coins" "crate"
              Expect.isSome (Legality.asked page [ feet ] boxed feet) "treasure made in a crate at their feet"
          }

          test "a promise made is asked (case 4), unless a roll was won against the promiser or a quest completes" {
              let promise = PromiseReward(tamId, 50000, None, "nothing at all")
              let ask = asked [] promise |> Option.get

              Expect.equal
                  (ask.Gain, ask.Given)
                  (Legality.Pledge, "the party Old Tam's promise of 500 gp (for nothing at all)")
                  "asked"

              Expect.isSome (asked [ won bramId ] promise) "an easy Perception roll is no licence"

              let contest =
                  act bramId (Contest(SkillCheck Persuasion, tamId, SkillCheck Insight)),
                  [ Contested(bramId, d20, tamId, d20, true) ]

              Expect.isNone (asked [ contest ] promise) "Persuasion won against Old Tam"

              let against =
                  act bramId (Check("persuade", SkillCheck Persuasion, Medium, Normal, Some(ObstacleId "old-tam"))),
                  [ Checked(bramId, SkillCheck Persuasion, 10, d20, true) ]

              Expect.isNone (asked [ against ] promise) "a check won against Old Tam"

              let lost =
                  act bramId (Contest(SkillCheck Persuasion, tamId, SkillCheck Insight)),
                  [ Contested(bramId, d20, tamId, d20, false) ]

              Expect.isSome (asked [ lost ] promise) "a contest lost is no licence"
              let questing, _ = apply stocked [ StartQuest("The Ferry", "see the ferry safe across") ]
              let quest = questing.Quests |> Map.keys |> Seq.head
              let ops = [ CompleteQuest(quest, "across"); promise ]
              Expect.isNone (Legality.asked (Denials.ofPage questing []) ops questing promise) "a quest completed"
          }

          test "judged for the repair are only the ops the question asked and passed (review, 19 Dec)" {
              let knife = TransferItem(ItemId "fishing-knife", Destination "mira")
              let gold = ChangeGold(miraId, 500)
              let page = Denials.ofPage stocked []

              Expect.equal
                  (Legality.passed page [ knife, stocked; gold, stocked ] [ gold ])
                  [ knife ]
                  "asked and passed"
              // A paid sale is unasked, so it is not judged: the repair that drops the payment is asked about it.
              let paid = [ ChangeGold(bramId, -200); knife ]

              Expect.isEmpty
                  (Legality.passed page (paid |> List.map (fun op -> op, stocked)) [])
                  "unasked because of the payment"

              Expect.isSome
                  (Legality.asked (page |> Denials.withJudged []) [ knife ] stocked knife)
                  "asked in the repair"
              // An op the rules rejected is not among the accepted ops judged, so it is asked when repeated.
              Expect.isEmpty (Legality.passed page [] []) "nothing accepted, nothing judged"
          } ]
