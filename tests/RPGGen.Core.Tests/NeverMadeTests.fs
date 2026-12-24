/// #474, a dropped move that may stand for a new thing (docs/design/never-made-gift.md).
module RPGGen.Core.Tests.NeverMadeTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private hero, other = world.Party[0], world.Party[1]

let private sword =
    { Id = ItemId "sword"
      Name = "Shortsword"
      Kind = Weapon "shortsword"
      Description = ""
      Holder = HeldBy hero
      Quantity = 1
      Tags = Set.empty }

let private outsider =
    world.Characters.Values |> Seq.find (fun person -> not (List.contains person.Id world.Party))

let private lamp =
    { sword with
        Id = ItemId "their-lamp"
        Name = "Lamp"
        Kind = Gear
        Holder = HeldBy outsider.Id }

let private carrying =
    { world with
        Items = [ sword; lamp ] |> List.fold (fun items item -> items |> Map.add item.Id item) world.Items }

let private move who =
    { Op = TransferItem(sword.Id, Destination(Id.character who))
      Errors = [ "nobody spoke of it" ] }

let private bread =
    CreateItem
        { Name = "Heel of Bread"
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination(Id.character other)
          Quantity = 1 }

[<Tests>]
let tests =
    testList
        "a thing never made (#474)"
        [ test "a hero's thing dropped on its way to a member may stand for a new thing" {
              let hints = NeverMade.hints carrying [ ChangeGold(other, 1) ] [ move other ]
              Expect.equal (hints |> List.map _.Op) [ (move other).Op ] "the move"
              Expect.stringContains (String.concat " " hints.Head.Errors) "nobody spoke of it" "the reason stays"
              Expect.stringContains (String.concat " " hints.Head.Errors) "CreateItem" "and what to do instead"
          }

          test "not when the answer makes or gives a thing, pays a promise, or the hero is the one who gives" {
              let given = TransferItem(lamp.Id, Destination(Id.character hero))

              for ops, why in
                  [ [ bread ], "made"
                    [ given ], "one that exists"
                    [ PayPromise(PromiseId "p", other, 5, []) ], "a share of the reward" ] do
                  Expect.isEmpty (NeverMade.hints carrying ops [ move other ]) why

              Expect.isEmpty (NeverMade.hints carrying [] [ move outsider.Id ]) "what a hero pays or gives"
              Expect.isEmpty (NeverMade.hints carrying [] []) "nothing dropped"

              Expect.isEmpty
                  (NeverMade.hints
                      carrying
                      []
                      [ { Op = DestroyItem(sword.Id, "gone")
                          Errors = [] } ])
                  "nothing moved"
          }

          test "the second answer counts only if it gives something new to the party and loses nothing for it" {
              let fact, coin = SetFact("tide", "out"), ChangeGold(other, -1)

              let theirs =
                  match bread with
                  | CreateItem spec ->
                      CreateItem
                          { spec with
                              Destination = Destination(Id.character outsider.Id) }
                  | op -> op

              for first, second, made, why in
                  [ [ fact ], [ bread ], true, "a fact about bread becomes bread"
                    [ coin; fact ], [ bread; coin ], true, "the coin stays"
                    [ coin; fact ], [ bread; fact ], false, "the coin is lost"
                    [], [ theirs ], false, "bread in the giver's own hands"
                    [], [ (move other).Op ], false, "a hero's own sword again" ] do
                  Expect.equal (NeverMade.isMade carrying first second) made why

              Expect.isTrue (NeverMade.movesAgain [ move other ] [ bread; (move other).Op ]) "the sword goes after all"
              Expect.isFalse (NeverMade.movesAgain [ move other ] [ bread ]) "it stays"
          } ]
