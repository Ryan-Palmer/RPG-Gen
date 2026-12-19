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
          ValueCp = Some 5000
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

          test "everything else passes unasked: XP, heals, promises" {
              Expect.isNone (asked [] (AwardXp("the road", High))) "XP"
              Expect.isNone (asked [] (Heal(bramId, "a scratch", Light))) "a heal"
              Expect.isNone (asked [] (PromiseReward(tamId, 500, None, "nets"))) "a promise"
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

          test "the repair cannot give the refused gain in another form; other gains pass" {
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

              let treasure =
                  CreateItem
                      { Name = "Winnings"
                        Description = ""
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 500
                        Destination = Destination "pack"
                        Quantity = 1 }

              let echoes =
                  [ gear "Fishing Knife" "mira"
                    gear "Mira's Fishing Knife" "bram"
                    ChangeGold(bramId, 500)
                    treasure ]

              Expect.equal (rejectedOf echoes) echoes "a new knife, another member's coin, treasure in her pack"

              let others = [ gear "Fishing Knife" "here"; gear "Net" "mira"; ChangeGold(miraId, -100) ]
              Expect.isEmpty (rejectedOf others) "a knife on the ground, another item, a payment"

              let _, _, rejected = Decide.applyOps context stocked [ gear "Fishing Knife" "mira" ]
              let reason = rejected |> List.exactlyOne |> _.Errors |> List.last
              Expect.stringStarts reason Legality.questionWords "counted as the question's"
              Expect.isTrue (Denials.isDenial reason) "a denial"
          } ]
