/// Which of two like things an answer means (docs/design/which-thing.md).
module RPGGen.Core.Tests.WhichThingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private lantern (id: string) name holder =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = Gear
          Description = ""
          Holder = holder
          Quantity = 1
          Tags = Set.empty }

let private joss = CharacterId "ferryman-joss"

/// Bram has a lantern, Joss is here, and one more lantern hangs on a post.
let private mill =
    let people, _ = apply world [ npc "Ferryman Joss" None ]

    Evolve.fold
        people
        [ lantern "own" "Lantern" (HeldBy(CharacterId "bram"))
          lantern "hooded" "Hooded Lantern" (InLocation people.PartyLocation) ]

let private move id toward = TransferItem(ItemId id, Destination toward)
let private meant world said ops = (WhichThing.settle world said ops).Ops

[<Tests>]
let tests =
    testList
        "Which of two like things (#582)"
        [ test "the lantern from the post is not the one in Bram's hand" {
              let said = "Mira unhooks the lantern from the post while the miller has her back turned."
              Expect.equal (meant mill said [ move "own" "mira" ]) [ move "hooded" "mira" ] "the one on the post"
              let held = Evolve.fold mill [ ItemTransferred(ItemId "hooded", HeldBy joss) ]
              Expect.equal (meant held said [ move "own" "mira" ]) [ move "hooded" "mira" ] "the miller's"
          }

          test "a hero's own thing goes where the words send it" {
              for said, world, ops in
                  [ "Mira takes the lantern from the post, and Bram gives her his.", mill, [ move "own" "mira" ]
                    "Mira takes the lantern.", mill, [ move "own" "mira" ]
                    "Mira takes the lantern from the pack.", mill, [ move "own" "mira" ]
                    "Mira unhooks the lantern from the post.", mill, [ move "own" "mira"; move "hooded" "mira" ]
                    "Mira unhooks the lantern from the post.", mill, [ move "own" "ferryman-joss" ]
                    "Mira unhooks the lantern from the post.",
                    Evolve.fold mill [ lantern "third" "Brass Lantern" (InLocation mill.PartyLocation) ],
                    [ move "own" "mira" ] ] do
                  Expect.equal (meant world said ops) ops said
          }

          test "Joss gets the lantern that he asked for, and not Bram's own beside it" {
              let quest, _ =
                  apply
                      (Evolve.fold mill [ lantern "brass" "Brass Lantern" (HeldBy(CharacterId "bram")) ])
                      [ StartQuest("Joss's Lantern", "Bring Ferryman Joss's stolen brass lantern back to him") ]

              let both = [ move "brass" "ferryman-joss"; move "own" "ferryman-joss" ]

              let settled =
                  WhichThing.settle quest "Bram gives the ferryman his lantern and won't take a coin for it." both

              Expect.equal settled.Ops [ move "brass" "ferryman-joss" ] "one"
              Expect.equal settled.Told "The Lantern stays with Bram." "and the page is told"

              for said in [ "Bram gives him both lanterns."; "Bram gives him the lantern and his own too." ] do
                  Expect.equal (meant quest said both) both said

              Expect.equal (meant mill "Bram gives him his lantern." both) both "no quest asks for it"
          } ]
