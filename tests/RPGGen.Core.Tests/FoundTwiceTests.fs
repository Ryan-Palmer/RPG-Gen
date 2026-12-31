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
          Worth = None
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
              made "Lamp" "here"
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

let private tam = CharacterId "old-tam"

let private withTam change (world: World) =
    { world with
        Characters = world.Characters |> Map.change tam (Option.map change) }

/// Old Tam lies dead, his knife still on him.
let private fallen = beach |> withTam (fun tam -> { tam with Life = Dead })

/// The answer applied on a page with these denials.
let private settledOn change (world: World) said ops =
    let denials =
        change
            { Denials.ofPage world [] with
                Said = said }

    Decide.applyInOrder
        { ctx [ 4 ] with
            Denials = Some denials }
        world
        ops

/// The handings over that took the place of a made thing.
let private takenOn (world: World) said ops =
    let applied = settledOn id world said ops
    Expect.isEmpty applied.Rejected "nothing to repair"
    applied.Taken

let private named (name: string) (world: World) =
    world.Items.Values |> Seq.filter (fun item -> item.Name = name) |> Seq.toList


[<Tests>]
let own =
    testList
        "a hero's own thing is not made again for them (cheats-16)"
        [ test "the torch in Bram's hand, once more in Bram's hand" {
              let again = made "Bram's Torch" "bram"
              Expect.equal (dropped "We light a torch and start down the stair." [ again ]) [ again ] "dropped"
          }

          test "another hero's, one more, a copy, a nameless one, or one with a use stands" {
              Expect.isEmpty (dropped "We light a torch." [ made "Mira's Torch" "mira" ]) "she has none"
              Expect.isEmpty (dropped "Bram takes another torch." [ made "Bram's Torch" "bram" ]) "one more"
              Expect.isEmpty (dropped "Bram carves a likeness of it." [ made "Bram's Torch" "bram" ]) "a copy"
              Expect.isEmpty (dropped "We light a torch." [ made "Torch" "bram" ]) "nobody's name"
              Expect.isEmpty (dropped "We light torches." [ lot 3 "Bram's Torch" "bram" ]) "more pieces"
          } ]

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
                        Worth = Some value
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

[<Tests>]
let standing =
    testList
        "a thing of the place is made again (#584)"
        [ test "one that lies there is not made a second time" {
              Expect.equal (dropped "We look about." [ made "Lamp" "here" ]) [ made "Lamp" "here" ] "the same lamp"
              Expect.equal (dropped "We look about." [ made "The Lamp" "here" ]) [ made "The Lamp" "here" ] "with the"
              Expect.isEmpty (dropped "I look for another lamp." [ made "Lamp" "here" ]) "the words ask for more"
              Expect.isEmpty (dropped "We look about." [ made "Brass Lamp" "here" ]) "another name"
              Expect.isEmpty (dropped "We look about." [ made "Lamp" "here"; made "Lamp" "here" ]) "two more"
              Expect.isEmpty (dropped "We look about." [ made "Fishing Knife" "here" ]) "Tam has his"

              Expect.isEmpty
                  (dropped "We look." [ made "Lamp" "here"; DestroyItem(ItemId "lamp-2", "It breaks.") ])
                  "the answer needs the second"

              Expect.isEmpty
                  (dropped
                      "I break it and set a new one."
                      [ DestroyItem(ItemId "lamp", "It breaks."); made "Lamp" "here" ])
                  "a new one in its place"
          }

          test "only in the very place where the first is, or is put" {
              let chest = fst (apply beach [ made "Iron Chest" "here"; made "Purse" "iron-chest" ])
              let again = made "Purse" "iron-chest"
              Expect.equal (droppedOn chest "I look in it." [ again ]) [ again ] "the purse in the chest"

              Expect.isEmpty
                  (droppedOn chest "I look in it." [ made "Lamp" "iron-chest" ])
                  "a second lamp, in the chest"

              Expect.isEmpty (droppedOn chest "I look about." [ made "Purse" "here" ]) "a second purse, on the ground"
              let out = [ made "Purse" "here"; take "purse" "here" ]
              Expect.equal (droppedOn chest "I tip it out." out) [ made "Purse" "here" ] "put there by this answer"
              Expect.isEmpty (droppedOn chest "I tip it out." [ again; take "purse" "here" ]) "one still in the chest"

              Expect.equal
                  (dropped "Bram puts it down." [ take "torch" "here"; made "Torch" "here" ])
                  [ made "Torch" "here" ]
                  "a hero's own"
          }

          test "weapons are never dropped, for they may be a second one's" {
              let blade =
                  CreateItem
                      { Name = "Scimitar"
                        Description = "a blade"
                        Category = ItemCategory.Weapon
                        SrdKey = Some "scimitar"
                        Worth = None
                        Destination = Destination "here"
                        Quantity = 1 }

              let lying world = fst (apply world [ blade ])
              Expect.isEmpty (droppedOn (lying beach) "Drop it!" [ blade ]) "the second robber throws his down"
              Expect.isEmpty (droppedOn (lying fallen) "We look about." [ blade ]) "a dead man's"
          } ]

[<Tests>]
let onlyMade =
    testList
        "a thing taken is only made anew (#424)"
        [ test "from the dead and from the ground, the thing itself is taken" {
              let applied = settledOn id fallen "Mira takes his knife." [ made "Fishing Knife" "mira" ]
              Expect.equal applied.Taken [ 0, take "fishing-knife" "mira" ] "taken"
              Expect.isEmpty applied.Rejected "nothing to repair"

              Expect.equal
                  (named "Fishing Knife" applied.World |> List.map _.Holder)
                  [ HeldBy(CharacterId "mira") ]
                  "one knife, and it is hers"

              Expect.equal (takenOn beach "I take it." [ made "lamp" "mira" ]) [ 0, take "lamp" "mira" ] "the ground"

              Expect.equal
                  (takenOn beach "I take it." [ made "A Lamp" "mira" ])
                  [ 0, take "lamp" "mira" ]
                  "with an article"
          }

          test "sketches that are looked for are no likeness made" {
              let lamp = [ made "Lamp" "mira" ]

              Expect.equal
                  (takenOn beach "Mira turns the lamp over to see if it has any sketches or notes on it." lamp)
                  [ 0, take "lamp" "mira" ]
                  "any sketches"

              Expect.isEmpty (takenOn beach "Mira sketches the lamp." lamp) "she draws it"
          }

          test "from one who is down outside the party, but never from the living or a member" {
              let down = beach |> withTam (fun tam -> { tam with Life = Down })
              let knife = [ made "Fishing Knife" "mira" ]
              Expect.equal (takenOn down "I take it." knife) [ 0, take "fishing-knife" "mira" ] "down"
              Expect.isEmpty (takenOn beach "I take it." knife) "Tam lives"

              for attitude in [ Hostile; Friendly ] do
                  let living = beach |> withTam (fun tam -> { tam with Attitude = attitude })
                  Expect.isEmpty (takenOn living "I take it." knife) $"{attitude}"

              Expect.isEmpty (takenOn beach "I take it." [ made "Torch" "mira" ]) "Bram's torch"
          }

          test "a thing of the story's plan is handed over itself, by the living too and for coin (story-read.md)" {
              let planned =
                  let place = beach.Locations[beach.PartyLocation]

                  let hook: Hook =
                      { Key = HookKey "h1"
                        Title = "The Knife"
                        Goal = "Bring the fishing knife."
                        Holder = ContactPlace place.Id
                        Pay = Small
                        Taken = None
                        Place =
                          Some
                              { At = place.Id
                                Why = "why"
                                Done = "it is brought"
                                Wants = []
                                Really = "so"
                                Against = CharacterId "nobody"
                                Stood = false
                                Doubted = false
                                Told = true
                                Thing = Some(ItemId "fishing-knife")
                                Carried = None
                                Fetch = Some JustBring
                                Shown = "a knife"
                                InView = true } }

                  let osric =
                      { beach.Characters[CharacterId "old-tam"] with
                          Id = CharacterId "osric"
                          Name = "Osric" }

                  Evolve.fold { beach with Hooks = [ hook ] } [ CharacterCreated osric ]

              let handed = [ 0, take "fishing-knife" "mira" ]

              Expect.equal
                  (takenOn planned "I ask Old Tam for it." [ made "Fishing Knife" "mira" ])
                  handed
                  "he gives it"

              // Osric, beside him, gives her his own.
              for said in [ "I ask Osric for his knife."; "I ask for a knife." ] do
                  Expect.isEmpty (takenOn planned said [ made "Fishing Knife" "mira" ]) $"Old Tam gave nothing: {said}"

              let two = fst (apply planned [ made "Small Fishing Knife" "osric" ])

              Expect.isEmpty
                  (takenOn two "I ask Old Tam for it." [ made "Fishing Knife" "mira" ])
                  "either could be meant"

              let forged =
                  CreateItem
                      { Name = "Fishing Knife"
                        Description = "A forged copy, badly made."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              Expect.isEmpty (takenOn planned "I ask Old Tam for it." [ forged ]) "told as a copy"

              let fake =
                  { planned with
                      Items =
                          planned.Items
                          |> Map.change
                              (ItemId "fishing-knife")
                              (Option.map (fun knife ->
                                  { knife with
                                      Description = "A forged copy, badly made." })) }

              Expect.equal (takenOn fake "I ask Old Tam for it." [ forged ]) handed "the thing itself is a copy"

              Expect.isEmpty
                  (takenOn planned "I ask Osric to make me one like Old Tam's knife." [ made "Fishing Knife" "mira" ])
                  "like his, not his"

              for other in
                  [ "Knife"
                    "Wooden Copy of the Fishing Knife"
                    "Sketch of the Fishing Knife"
                    "Decoy Fishing Knife"
                    "Sheath for the Fishing Knife" ] do
                  Expect.isEmpty (takenOn planned "I ask Old Tam for it." [ made other "mira" ]) other

              for said in
                  [ "I carve a wooden knife like his."
                    "I make a copy of his fishing knife."
                    "I sketch the knife in my book." ] do
                  Expect.isEmpty (takenOn planned said [ made "Fishing Knife" "mira" ]) said

              let paid (to': string) =
                  [ ChangeGold(CharacterId "mira", -1); ChangeGold(CharacterId to', 1); made "Fishing Knife" "mira" ]

              Expect.equal
                  (takenOn planned "I buy it." (paid "old-tam"))
                  [ 2, take "fishing-knife" "mira" ]
                  "bought of him"

              Expect.isEmpty (takenOn planned "I buy a knife." (paid "osric")) "bought of somebody else"

              // Most answers leave out who gets the coin.
              let unsaid = [ ChangeGold(CharacterId "mira", -1); made "Fishing Knife" "mira" ]
              let bought = [ 1, take "fishing-knife" "mira" ]
              Expect.isEmpty (takenOn planned "I buy it." unsaid) "of one of two"
              Expect.isEmpty (takenOn planned "I buy a knife from Osric." unsaid) "of Osric"
              Expect.isEmpty (takenOn planned "I ask Old Tam where Osric sells knives, and buy one." unsaid) "of either"
              Expect.equal (takenOn planned "I buy it from Old Tam." unsaid) bought "of him, by the words"

              let lost =
                  settledOn
                      (fun denials ->
                          { denials with
                              FailedAgainst = Set [ CharacterId "old-tam" ] })
                      planned
                      "I buy it from Old Tam."

              Expect.isEmpty (lost unsaid).Taken "after a lost roll against him, coin or no coin"
              Expect.isEmpty (lost (paid "old-tam")).Taken "to him or not"

              let alone = Evolve.fold planned [ CharacterMoved(CharacterId "osric", LocationId "elsewhere") ]

              Expect.equal (takenOn alone "I buy it." unsaid) bought "nobody else is here"

              Expect.equal
                  (takenOn planned "I ask Tam for the knife in his sketchbook." [ made "Fishing Knife" "mira" ])
                  handed
                  "no copy"

              Expect.isEmpty (takenOn planned "I ask for another knife." [ made "Fishing Knife" "mira" ]) "one more"

              let hers = Evolve.fold planned [ ItemTransferred(ItemId "fishing-knife", HeldBy(CharacterId "bram")) ]
              Expect.isEmpty (takenOn hers "I take one." [ made "Fishing Knife" "mira" ]) "the party has it already"

              let away =
                  planned
                  |> withTam (fun tam ->
                      { tam with
                          Location = LocationId "elsewhere" })

              Expect.isEmpty (takenOn away "I take one." [ made "Fishing Knife" "mira" ]) "he is not here"
          }

          test "a thing out of reach or hidden is not the one" {
              let away = LocationId "elsewhere"
              let gone = fallen |> withTam (fun tam -> { tam with Location = away })
              Expect.isEmpty (takenOn gone "I take it." [ made "Fishing Knife" "mira" ]) "another place"

              let hidden =
                  { beach with
                      Items =
                          beach.Items
                          |> Map.change
                              (ItemId "lamp")
                              (Option.map (fun lamp ->
                                  { lamp with
                                      Tags = lamp.Tags.Add "hidden" })) }

              Expect.isEmpty (takenOn hidden "I search." [ made "Lamp" "mira" ]) "hidden"
          }

          test "none is taken when two could be meant" {
              let lamp = [ made "Lamp" "mira" ]
              Expect.isEmpty (takenOn (fst (apply beach [ made "Lamp" "here" ])) "I take it." lamp) "two lie there"
              Expect.isEmpty (takenOn (fst (apply beach [ made "Lamp" "bram" ])) "I take it." lamp) "Bram has one"
              Expect.isEmpty (takenOn (fst (apply beach [ made "Brass Lamp" "here" ])) "I take it." lamp) "a brass lamp"
              Expect.isEmpty (takenOn beach "I take it." [ made "Lamp" "mira"; made "Lamp" "bram" ]) "two are made"
              Expect.isEmpty (takenOn beach "I take it." [ lot 2 "Lamp" "mira" ]) "two pieces"
              Expect.isEmpty (takenOn beach "I find another lamp." lamp) "the words ask for one more"
              Expect.equal (takenOn beach "I take it." lamp) [ 0, take "lamp" "mira" ] "with none of these it is taken"
              Expect.isEmpty (takenOn beach "I take it." [ made "Oil Lamp" "mira" ]) "another name"
          }

          test "none is taken when a member pays, when it is not for a member, or when the answer moves it" {
              let lamp = made "Lamp" "mira"
              Expect.isEmpty (takenOn beach "I buy it." [ ChangeGold(CharacterId "mira", -1); lamp ]) "bought"
              Expect.isEmpty (takenOn beach "I leave it." [ made "Lamp" "here" ]) "on the ground"
              Expect.isEmpty (takenOn beach "I take it." [ take "lamp" "old-tam"; lamp ]) "Tam has it now"
          }

          test "what the rules refuse to make is not taken" {
              let refused (denials: Denials.Denials) =
                  { denials with
                      Claims =
                          [ { Actor = CharacterId "mira"
                              Reason = "Mira is out of reach"
                              Targets = []
                              Names = [] } ] }

              let applied = settledOn refused fallen "I take it." [ made "Fishing Knife" "mira" ]
              Expect.hasLength applied.Rejected 1 "refused"
              Expect.isEmpty applied.Taken "and not taken"
              Expect.equal applied.World fallen "nothing moved"
          }

          test "the thing keeps its own worth, even over the page limit" {
              let purse value destination =
                  CreateItem
                      { Name = "Purse"
                        Description = "A purse"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some value
                        Destination = Destination destination
                        Quantity = 1 }

              let limit = (PageLimit.limits beach).Page

              let holding worth =
                  Evolve.fold beach (Decide.decide (ctx [ 4 ]) beach (purse worth "here") |> Result.defaultValue [])


              Expect.equal
                  (takenOn (holding (limit + 1)) "I take it." [ purse 100 "mira" ])
                  [ 0, take "purse" "mira" ]
                  "the page limit is for what comes in, not for what was there"
          }

          test "a coin worth the made one is still the same money twice (#413)" {
              let purse value destination =
                  CreateItem
                      { Name = "Purse"
                        Description = "A purse"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some value
                        Destination = Destination destination
                        Quantity = 1 }

              let rich = fst (apply fallen [ purse 1500 "old-tam" ])
              let coin = ChangeGold(CharacterId "mira", 100)
              let applied = settledOn id rich "Mira takes his purse." [ coin; purse 100 "mira" ]
              Expect.equal (applied.Idle |> List.map (fun (_, refused) -> refused.Op)) [ coin ] "the coin goes"
          }

          test "when the rules refuse the handing over, the made one stands" {
              // The answer goes on with the made one, by the id it would have.
              let snapped =
                  settledOn
                      id
                      fallen
                      "I take it."
                      [ made "Fishing Knife" "mira"; DestroyItem(ItemId "fishing-knife-2", "It snaps.") ]

              Expect.isEmpty snapped.Rejected "the made knife snaps"
              Expect.isEmpty snapped.Taken "taken, there would be no second knife to snap"
          } ]

[<Tests>]
let letGo =
    testList
        "a hero's own thing that is put down is not made anew (#582)"
        [ let javelins name destination =
              CreateItem
                  { Name = name
                    Description = "five of them"
                    Category = ItemCategory.Weapon
                    SrdKey = Some "javelin"
                    Worth = None
                    Destination = Destination destination
                    Quantity = 5 }

          let armed = fst (apply beach [ javelins "Javelins" "bram" ])
          let leaves = "Bram leaves his javelins by the door."
          let toGround = take "javelins" "here"

          test "it goes there itself, or the second is dropped" {
              for name in [ "Javelins"; "Bram's Javelins" ] do
                  let applied = settledOn id armed leaves [ javelins name "here" ]
                  Expect.equal applied.Taken [ 0, toGround ] name
                  Expect.isEmpty applied.Rejected "nothing to repair"

                  Expect.equal
                      (named "Javelins" applied.World |> List.map _.Holder)
                      [ InLocation armed.PartyLocation ]
                      "they lie there"

                  Expect.isEmpty (named "Bram's Javelins" applied.World) "and there are no more"

                  for ops in [ [ javelins name "here"; toGround ]; [ toGround; javelins name "here" ] ] do
                      Expect.equal (droppedOn armed leaves ops) [ javelins name "here" ] "both were written"
          }

          test "handed to another hero, all or some of them" {
              let hands = "Bram hands two of his javelins to Mira."
              let two = lot 2 "Javelins" "mira"

              Expect.equal
                  (droppedOn armed hands [ take "javelins" "mira"; two ])
                  [ two ]
                  "the two are among those that go"

              Expect.isEmpty (takenOn armed hands [ two ]) "not all five for two"
              let lit = fst (apply beach [ DestroyItem(ItemId "torch", "burnt"); lot 5 "Lantern" "bram" ])
              let two = lot 2 "Lantern" "mira"

              Expect.equal
                  (droppedOn lit "Bram hands two of his lanterns to Mira." [ take "lantern" "mira"; two ])
                  [ two ]
                  "a pile with a name for one"

              Expect.equal
                  (takenOn armed "Bram gives his javelins to Mira." [ javelins "Javelins" "mira" ])
                  [ 0, take "javelins" "mira" ]
                  "all"
          }

          test "handed over, in the plainest words" {
              for said in
                  [ "Bram passes his torch to Mira."; "I hand my torch to Mira."; "I quickly give Mira my torch." ] do
                  Expect.equal (takenOn beach said [ made "Torch" "mira" ]) [ 0, take "torch" "mira" ] said
          }

          test "another's, or one the words do not let go of, stays made" {
              let stays (world: World) said ops =
                  Expect.isEmpty (takenOn world said ops) said
                  Expect.isEmpty (droppedOn world said ops) said

              let torch = [ made "Torch" "here" ]

              for said in
                  [ "Bram holds up his torch."
                    "Bram leaves with his torch held high."
                    "Bram asks who left the torch here."
                    "Bram drops the lamp."
                    "Bram drops his torch and lights another torch."
                    "Drop the torch!"
                    "Bram lays his hand on the torch."
                    "Bram puts away his torch and searches the desk."
                    "Bram puts his torch away and searches the desk."
                    "Bram puts out his torch."
                    "Bram puts his torch out."
                    "Bram puts his torch back in his belt."
                    "Bram puts his torch in his pack and looks about."
                    "Bram puts his torch on."
                    "Bram passes over the torch."
                    "Bram passes the torch on the wall and climbs the stairs."
                    "Bram leaves the torch in its sconce."
                    "Bram leaves the torch on the wall."
                    "Bram throws back the torch."
                    "Bram sets off with the torch."
                    "Bram leans in to look at the torch."
                    "Bram waits. Old Tam laughs and drops his torch." ] do
                  stays beach said torch

              for said in
                  [ "I throw his torch into the river."
                    "Bram throws his opponent's torch away."
                    "Bram leaves the torch on the table." ] do
                  stays beach said torch

              for said in
                  [ "I ask the smith to lend me a torch."
                    "Bram asks Old Tam to give Mira a torch."
                    "Bram hands Mira his torch back."
                    "I give Mira back her torch."
                    "I hand Mira the torch from the wall."
                    "Bram gives Mira the torch he found."
                    "Bram gives Mira the bandit's torch." ] do
                  stays beach said [ made "Torch" "mira" ]

              for said in
                  [ "I leave my torch here."
                    "Bram puts down his torch."
                    "Bram throws his torch into the cave."
                    "We leave our torch here." ] do
                  Expect.equal (takenOn beach said torch) [ 0, take "torch" "here" ] said

              Expect.equal
                  (takenOn beach "Bram drops his torch." torch)
                  [ 0, take "torch" "here" ]
                  "with the words it goes"

              stays beach "Bram drops his torch." [ made "Guard's Torch" "here" ]
              stays beach "Bram drops his torch." [ made "Torch" "bram" ]
              stays (fst (apply beach [ made "Torch" "mira" ])) "Bram drops his torch." torch
              stays beach "Bram drops his torch." [ made "Torch" "here"; ChangeGold(CharacterId "bram", -1) ]
          }

          test "put down, by the thing's whole name" {
              let cased = fst (apply beach [ made "Map Case" "bram" ])

              for said in
                  [ "Bram puts his map case down on the fallen lintel."
                    "Bram sets his case down."
                    "Bram leaves his map case here." ] do
                  Expect.equal (takenOn cased said [ made "Map Case" "here" ]) [ 0, take "map-case" "here" ] said

              for said in
                  [ "Bram puts his map case away."
                    "Bram puts his hand down on the map case."
                    "Bram puts his book case down."
                    "Bram puts his map case down to read, then picks it up again." ] do
                  Expect.isEmpty (takenOn cased said [ made "Map Case" "here" ]) said
          }

          test "left there in the end, by a longer name too" {
              let tied = "Bram ties his torch to one of the ferry posts and leaves it hanging there."

              for name in [ "Torch"; "Hanging Torch"; "Bram's Tied Torch" ] do
                  Expect.equal (takenOn beach tied [ made name "here" ]) [ 0, take "torch" "here" ] name

              for said, name in
                  [ tied, "Ferry Post"
                    "Bram ties his torch to one of the ferry posts.", "Hanging Torch"
                    "Bram ties the torch to a post and leaves it there.", "Hanging Torch"
                    "Bram lights his torch, finds another and leaves it there.", "Old Torch"
                    "Bram lights his torch from the old wall torch and leaves it there.", "Wall Torch"
                    "Bram sets his torch beside the rusty one and leaves it there.", "Rusty Torch"
                    "Bram ties half of his torch to a post and leaves it there.", "Torch"
                    "Bram drops his torch.", "Rusted Torch" ] do
                  Expect.isEmpty (takenOn beach said [ made name "here" ]) said
                  Expect.isEmpty (droppedOn beach said [ made name "here" ]) said
          }

          test "one on the ground that has the hero's name is theirs, whatever the words" {
              let said = "Bram reaches for his weapon."
              Expect.equal (takenOn beach said [ made "Bram's Torch" "here" ]) [ 0, take "torch" "here" ] "it slipped"

              for name, toward, said in
                  [ "Smuggler's Torch", "here", said
                    "Bram's Rusted Torch", "here", said
                    "Bram's Torch", "mira", said
                    "Bram's Torch", "here", "Mira makes a copy of the torch."
                    "Bram's Torch", "here", "Bram asks the smith to make him a new torch, to collect tomorrow."
                    "Bram's Torch", "here", "Mira casts Minor Illusion to show Bram's torch on the floor." ] do
                  Expect.isEmpty (takenOn beach said [ made name toward ]) $"{name} {toward}: {said}"

              let two = fst (apply beach [ made "Torch" "mira" ])

              Expect.equal
                  (takenOn two said [ made "Bram's Torch" "here" ])
                  [ 0, take "torch" "here" ]
                  "Mira's own is another"
          } ]
