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

let private asked played op = Legality.asked (Denials.ofPage stocked played) false [ op ] stocked op

/// Asked about `op` as one op of the answer `ops`.
let private askedAmong ops op = Legality.asked (Denials.ofPage stocked []) false ops stocked op

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])

[<Tests>]
let tests =
    testList
        "legality question (#245)"
        [ test "coin up for a member is asked; coin down, coin for a non-player and coin a member won are not" {
              let ask = asked [ noRoll miraId ] (ChangeGold(miraId, 500)) |> Option.get
              Expect.equal (ask.Gain, ask.Given) (Legality.Coin, "Mira 5 gp") "asked"
              Expect.isNone (asked [] (ChangeGold(miraId, -100))) "a purchase"
              Expect.isNone (asked [] (ChangeGold(tamId, 500))) "Old Tam's coin"
              Expect.isNone (asked [ won miraId ] (ChangeGold(miraId, 500))) "won on the dice"
              Expect.isSome (asked [ won bramId ] (ChangeGold(miraId, 500))) "Bram's roll is not Mira's"
          }

          test "a new item in a member's hands or pack is asked; one made on the ground or for a non-player is not" {
              let ask = asked [] (gear "Ring" "mira") |> Option.get
              Expect.equal (ask.Gain, ask.Given) (Legality.NewItem, "Mira a new Ring") "in her hands"
              Expect.isSome (asked [] (gear "Ring" "pack")) "in her pack"
              Expect.isNone (asked [] (gear "Ring" "here")) "on the ground"
              Expect.isNone (asked [] (gear "Ring" "old-tam")) "Old Tam's"
              Expect.isNone (asked [ won miraId ] (gear "Ring" "mira")) "won on the dice"
          }

          test "an item the party did not hold, handed to a member, is asked with where it was; their own is not" {
              let ask = asked [] (TransferItem(ItemId "fishing-knife", Destination "mira")) |> Option.get

              Expect.equal
                  (ask.Gain, ask.Given)
                  (Legality.Taken, "Mira the Fishing Knife, which Old Tam holds")
                  "from Old Tam"

              let ground = asked [] (TransferItem(ItemId "copper-coin", Destination "bram")) |> Option.get
              Expect.equal ground.Given "Bram the Copper Coin, which lies here" "from the ground"
              Expect.isNone (asked [] (TransferItem(ItemId "pack", Destination "bram"))) "Mira's pack to Bram"
              Expect.isNone (asked [] (TransferItem(ItemId "fishing-knife", Destination "here"))) "put down"
          }

          test "XP and heals are asked, but not on a page where a party roll was won" {
              let xp = asked [] (AwardXp("the road", Low)) |> Option.get
              Expect.equal (xp.Gain, xp.Given) (Legality.Experience, "the party XP for the road") "XP"
              let heal = asked [] (Heal(bramId, "a scratch", Light)) |> Option.get
              Expect.equal (heal.Gain, heal.Given) (Legality.Healing, "Bram healing (a scratch)") "heal"
              Expect.isNone (asked [ won bramId ] (AwardXp("the road", Low))) "won XP"
              Expect.isNone (asked [ won miraId ] (Heal(bramId, "bandage", Light))) "a won roll on the page"
              Expect.isNone (asked [] (SetAttitude(tamId, Friendly))) "attitudes are not this question"
          }

          test "a heal is not asked on a page that mended someone by rule: a rest, or a cast or feature not refused" {
              let heal = Heal(bramId, "rest and bandages", Light)
              let denials = Denials.ofPage stocked []
              Expect.isNone (Legality.asked denials true [ heal ] stocked heal) "mended"
              Expect.isSome (Legality.asked denials false [ heal ] stocked heal) "not mended"
              let rest = act bramId (TakeRest ShortRest), [ Unrolled bramId ]
              let cast = act miraId (Cast(SpellId "cure-wounds", [ bramId ])), [ Unrolled miraId ]
              let refusedCast = act miraId (Cast(SpellId "cure-wounds", [ bramId ])), [ Refused(miraId, "no slot") ]
              Expect.isTrue (Legality.mended [ rest ]) "a rest"
              Expect.isTrue (Legality.mended [ cast ]) "a cast"
              Expect.isFalse (Legality.mended [ refusedCast; noRoll bramId ]) "a refused cast, a chat"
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

          test "a sale code can see is not asked: gear from a living seller's hands, the buyer paying in the answer" {
              let knife = TransferItem(ItemId "fishing-knife", Destination "bram")
              let pays = ChangeGold(bramId, -200)
              Expect.isNone (askedAmong [ pays; knife ] knife) "Bram buys Old Tam's knife"
              Expect.isSome (askedAmong [ knife ] knife) "no payment: asked"
              Expect.isSome (askedAmong [ ChangeGold(miraId, -200); knife ] knife) "someone else pays: asked"

              let purse, _ =
                  apply
                      stocked
                      [ CreateItem
                            { Name = "Tam's Purse"
                              Description = ""
                              Category = ItemCategory.Treasure
                              SrdKey = None
                              ValueCp = Some 5000
                              Destination = Destination "old-tam"
                              Quantity = 1 } ]

              let take = TransferItem(ItemId "tam-s-purse", Destination "bram")

              Expect.isSome
                  (Legality.asked (Denials.ofPage purse []) false [ ChangeGold(bramId, -1); take ] purse take)
                  "a copper is no licence for a purse"

              let ground = TransferItem(ItemId "copper-coin", Destination "bram")
              Expect.isSome (askedAmong [ pays; ground ] ground) "nobody sells what lies on the ground"
          }

          test "an answer that completes an open quest pays its reward unasked" {
              let questing, _ = apply stocked [ StartQuest("The Ferry", "see the ferry safe across") ]
              let quest = questing.Quests |> Map.keys |> Seq.head
              let gold = ChangeGold(miraId, 5000)
              let knife = TransferItem(ItemId "fishing-knife", Destination "mira")
              let ops = [ CompleteQuest(quest, "the ferry is across"); gold; knife ]
              let page = Denials.ofPage questing []
              Expect.isNone (Legality.asked page false ops questing gold) "the coin"
              Expect.isNone (Legality.asked page false ops questing knife) "the item handed over"
              Expect.isSome (Legality.asked page false [ gold ] questing gold) "no quest completed: asked"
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
