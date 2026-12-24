/// #411, a thing the answer hands to the party and makes anew too (docs/design/found-twice.md).
module RPGGen.Core.Tests.FoundTwiceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private lot quantity name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination destination
          Quantity = quantity }

let private made = lot 1
let private take item who = TransferItem(ItemId item, Destination who)

/// The fixture world with a rope and a silver plate on the ground, a knife in Old Tam's hands and a torch in Bram's.
let private beach =
    fst (
        apply
            world
            [ made "Rope" "here"
              made "Silver Plate" "here"
              made "Fishing Knife" "old-tam"
              made "Torch" "bram" ]
    )

/// What code drops of an answer on a page with these words; nothing is left to repair.
let private droppedOn (world: World) said ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage world [] with
                        Said = said } }

    let applied = Decide.applyInOrder context world ops
    Expect.isEmpty applied.Rejected "nothing to repair"
    applied.Idle |> List.map (fun (_, refused) -> refused.Op)

let private dropped = droppedOn beach

[<Tests>]
let tests =
    testList
        "a thing taken is also made anew (#411)"
        [ test "the made one goes, whichever is written first and wherever it is put" {
              for copy in [ made "Rope" "mira"; made "Rope" "here"; made "Rope" "old-tam" ] do
                  Expect.equal (dropped "Mira takes the rope." [ take "rope" "mira"; copy ]) [ copy ] "after"
                  Expect.equal (dropped "Mira takes the rope." [ copy; take "rope" "mira" ]) [ copy ] "before"
          }

          test "so when one name says more, but not for another kind of thing" {
              let longer = made "Old Silver Plate" "mira"
              Expect.equal (dropped "I take the plate." [ take "silver-plate" "mira"; longer ]) [ longer ] "the plate"

              Expect.isEmpty
                  (dropped "I take the plate." [ take "silver-plate" "mira"; made "Silver Ring" "mira" ])
                  "a ring"
          }

          test "only made: it stands, as does a thing made with none there" {
              Expect.isEmpty (dropped "Mira takes the rope." [ made "Rope" "mira" ]) "or the party ends with nothing"

              Expect.isEmpty
                  (dropped "We make torches." [ made "Lantern" "mira"; made "Lantern" "bram" ])
                  "two new ones"
          }

          test "a thing from outside only: a member's own torch passed on, and a new one, are two" {
              Expect.isEmpty (dropped "Pip lights a branch." [ take "torch" "mira"; made "Makeshift Torch" "mira" ]) ""
          }

          test "a second one asked for stands" {
              for said in
                  [ "We buy two ropes."
                    "Mira takes another rope."
                    "Mira takes a second coil of rope."
                    "We take a rope each." ] do
                  Expect.isEmpty (dropped said [ take "rope" "mira"; made "Rope" "mira" ]) said

              Expect.isEmpty
                  (dropped "Mira takes both knives." [ take "fishing-knife" "mira"; made "Fishing Knife" "mira" ])
                  "both knives"
          }

          test "one made for another member is one for them too" {
              Expect.isEmpty (dropped "Ilse hands us rope." [ take "rope" "mira"; made "Rope" "bram" ]) "Bram's own"
          }

          test "a pair of daggers taken and made is two" {
              let armed = fst (apply beach [ made "Dagger" "here" ])

              Expect.isEmpty
                  (droppedOn armed "Mira takes the pair of daggers." [ take "dagger" "mira"; made "Dagger" "mira" ])
                  "a pair"
          }

          test "a coin worth the copy goes as the copy does (#413)" {
              let purse value destination =
                  CreateItem
                      { Name = "Purse"
                        Description = "A purse"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some value
                        Destination = Destination destination
                        Quantity = 1 }

              let rich = fst (apply beach [ purse 1500 "here" ])
              let copy, coin = purse 100 "mira", ChangeGold(CharacterId "mira", 100)
              Expect.equal (droppedOn rich "I take it." [ coin; take "purse" "mira"; copy ]) [ coin; copy ] "both"
          }

          test "a price is no second thing" {
              let copy = made "Rope" "mira"

              Expect.equal
                  (dropped "We pay two gold for the rope, and another for the trouble." [ take "rope" "mira"; copy ])
                  [ copy ]
                  "two gold"
          }

          test "one handed over covers one made, and another number of pieces is another lot" {
              let copy = made "Rope" "mira"
              Expect.equal (dropped "I take it." [ take "rope" "mira"; copy; made "Rope" "mira" ]) [ copy ] "the first"
              Expect.isEmpty (dropped "I take it." [ take "rope" "mira"; lot 2 "Rope" "mira" ]) "two pieces"
          }

          test "with another of the name in reach, the made one may be that one" {
              let two = fst (apply beach [ made "Rope" "here" ])
              Expect.isEmpty (droppedOn two "I take it." [ take "rope" "mira"; made "Rope" "mira" ]) "two lay there"
          }

          test "a thing handed over in vain covers nothing" {
              // The rope is refused: nobody by that name is there.
              let context =
                  { ctx [ 4 ] with
                      Denials =
                          Some
                              { Denials.ofPage beach [] with
                                  Said = "I take it." } }

              let applied = Decide.applyInOrder context beach [ take "rope" "nobody"; made "Rope" "mira" ]
              Expect.isEmpty applied.Idle "the made one stands"
              Expect.hasLength applied.Rejected 1 "and the other is repaired"
          } ]
