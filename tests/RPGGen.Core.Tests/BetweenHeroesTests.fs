/// #457, one hero's thing handed to another with nobody saying so (docs/design/between-heroes.md).
module RPGGen.Core.Tests.BetweenHeroesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private giver, taker = world.Party[0], world.Party[1]

let private item id name kind =
    { Id = ItemId id
      Name = name
      Kind = kind
      Description = ""
      Holder = HeldBy giver
      Quantity = 1
      Tags = Set.empty }

let private carrying =
    { world with
        Items =
            [ item "sword" "Shortsword" (Weapon "shortsword")
              item "tools" "Thieves' Tools" Gear
              item "purse" "Reward Purse" (Treasure 1000) ]
            |> List.fold (fun items item -> items |> Map.add item.Id item) world.Items }

let private give id = TransferItem(ItemId id, Destination(Id.character taker))

let private bread = "Bram asks Hanne if she could spare him a heel of bread."

let private heel =
    "She breaks off a thick, crusty heel of rye bread and hands it to him, noting the dampness of his clothes."

let private stays input plan ops why = Expect.equal (BetweenHeroes.dropUntold carrying input [ plan ] ops) (ops, []) why

[<Tests>]
let tests =
    testList
        "BetweenHeroes"
        [ test "a heel of bread is not another hero's sword (449-turns-head hd-01); the other ops stand" {
              let fact = SetFact("bram-has-bread", "Bram has a heel of bread.")

              let kept, dropped = BetweenHeroes.dropUntold carrying bread [ heel ] [ give "sword"; fact ]

              Expect.equal kept [ fact ] "the rest"
              Expect.equal (dropped |> List.map _.Op) [ give "sword" ] "the sword stays"
              Expect.stringContains dropped.Head.Errors.Head "Shortsword" "the reason names the thing"
          }

          test
              "a sheet of paper is not her tools (449-turns-379 hd-04), and half a reward is not her sword (264-split-head-b)" {
              let paper = "\"Could you spare me a sheet of paper, Reeve? I want to write home.\" (Bram)"

              Expect.isEmpty
                  (BetweenHeroes.dropUntold carrying paper [ "He slides a single sheet toward Bram." ] [ give "tools" ]
                   |> fst)
                  "the tools stay"

              let coin = [ ChangeGold(giver, -1000); ChangeGold(taker, 1000) ]

              Expect.equal
                  (BetweenHeroes.dropUntold
                      carrying
                      "Mira collects the reward from the reeve and hands Bram his half before they leave the table."
                      [ "Mira quickly divides the coins." ]
                      (give "sword" :: coin)
                   |> fst)
                  coin
                  "the coin goes, the sword stays"
          }

          test "a thing the player, an act or the plan speaks of goes" {
              stays "Mira lends Bram her shortsword." "He nods." [ give "sword" ] "the player"
              stays bread "She hands him her blade." [ give "sword" ] "the plan, by another word"

              Expect.isEmpty
                  (BetweenHeroes.dropUntold
                      carrying
                      "They get ready."
                      [ "He nods."; "takes her picks" ]
                      [ give "tools" ]
                   |> snd)
                  "an act"
          }

          test "an unnamed thing in the player's words may be this one" {
              for line in [ "I toss it over to Bram."; "\"Here, yours now,\" says Mira."; "Bram, hold this." ] do
                  stays line "He catches the hilt." [ give "sword" ] line
          }

          test "a trade between the two goes; coin that goes with the thing is no trade" {
              let trade = [ ChangeGold(taker, -200); ChangeGold(giver, 200) ]
              stays "They settle the matter." "Coins change hands." (give "sword" :: trade) "bought"

              let bought = [ ChangeGold(taker, -200) ]

              Expect.equal
                  (BetweenHeroes.dropUntold
                      carrying
                      "Bram buys a rope."
                      [ "She takes the coin." ]
                      (give "sword" :: bought)
                   |> fst)
                  bought
                  "he paid somebody else (379-blind3-b-new d-buy-rope-self)"
          }

          test "treasure, a dead hero's things, and what is not between two heroes are left alone" {
              stays bread heel [ give "purse" ] "a purse told as half"
              stays bread heel [ TransferItem(ItemId "sword", Destination(Id.character giver)) ] "hers already"
              stays bread heel [ TransferItem(ItemId "sword", Destination "old-tam") ] "#284's own case"

              let fallen =
                  { carrying with
                      Characters =
                          carrying.Characters.Add(
                              giver,
                              { carrying.Characters[giver] with
                                  Life = Dead }
                          ) }

              let ops = [ give "sword" ]

              Expect.equal
                  (BetweenHeroes.dropUntold fallen "Bram searches the body." [ "He takes his time." ] ops)
                  (ops, [])
                  "gathered from the dead"
          } ]
