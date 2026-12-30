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
              Expect.isEmpty (dropped "I look for another lamp." [ made "Lamp" "here" ]) "the words ask for more"
              Expect.isEmpty (dropped "We look about." [ made "Brass Lamp" "here" ]) "another name"
              Expect.isEmpty (dropped "We look about." [ made "Lamp" "here"; made "Lamp" "here" ]) "two more"
              Expect.isEmpty (dropped "We look about." [ made "Fishing Knife" "here" ]) "Tam may have dropped his"

              Expect.isEmpty
                  (dropped "We look." [ made "Lamp" "here"; DestroyItem(ItemId "lamp-2", "It breaks.") ])
                  "the answer needs the second"
          }

          test "nor one that this answer moves" {
              let chest = fst (apply beach [ made "Iron Chest" "here"; made "Purse" "iron-chest" ])
              let out = take "purse" "here"

              for where in [ "here"; "iron-chest" ] do
                  Expect.equal (droppedOn chest "I open it." [ made "Purse" where; out ]) [ made "Purse" where ] where

              Expect.equal
                  (dropped "Bram puts it down." [ take "torch" "here"; made "Torch" "here" ])
                  [ made "Torch" "here" ]
                  "a hero's own"
          } ]

[<Tests>]
let palmed =
    testList
        "a won theft that hands the hero only their own thing (#584)"
        [ test "the thing the words name is what they get" {
              let tray =
                  CreateItem
                      { Name = "Daggers"
                        Description = "Plain daggers"
                        Category = ItemCategory.Weapon
                        SrdKey = Some "dagger"
                        Worth = None
                        Destination = Destination "old-tam"
                        Quantity = 6 }

              let start = fst (apply beach [ tray ])
              let own = take "torch" "bram"

              let settled skill won said ops =
                  let roll =
                      Checked(
                          CharacterId "bram",
                          SkillCheck skill,
                          10,
                          { Faces = [ 12 ]
                            Kept = 12
                            Modifier = 0
                            Total = 12
                            Advantage = Normal },
                          won
                      )

                  let action =
                      { Actor = CharacterId "bram"
                        Intent = "takes it"
                        Kind = Check("", SkillCheck skill, Easy, Normal, None) }

                  Palmed.settle start [ action, [ roll ] ] said ops

              let knife = [ take "fishing-knife" "bram" ]

              for said in
                  [ "Bram slips the knife from his belt."
                    "I palm a fishing knife."
                    "Bram lifts Tam's knife."
                    "Quietly, Bram makes the old man's knife his own." ] do
                  Expect.equal (settled SleightOfHand true said [ own; own ]) knife said
                  Expect.equal (settled Stealth true said [ own ]) knife $"{said} unseen"
                  Expect.equal (settled SleightOfHand false said [ own ]) [ own ] $"{said} lost"

              match settled SleightOfHand true "Bram palms a dagger." [ own ] with
              | [ CreateItem spec ] ->
                  Expect.equal (spec.Name, spec.Quantity, spec.SrdKey) ("Dagger", 1, Some "dagger") "one of the six"
              | other -> failtestf "%A" other

              for said in
                  [ "Bram hides his torch."
                    "Bram draws my knife."
                    "Bram juggles."
                    "Bram takes a knife and a dagger." ] do
                  Expect.equal (settled SleightOfHand true said [ own ]) [ own ] said

              let shop =
                  { Stock = Map [ "Dagger", 2; "Bell", 0 ]
                    Goods = []
                    Till = 10
                    Mood = TradeMood.Plain
                    Haggled = None }

              let kept = { beach with Shops = Map [ tam, shop ] }

              let off =
                  Checked(
                      CharacterId "bram",
                      SkillCheck SleightOfHand,
                      10,
                      { Faces = [ 12 ]
                        Kept = 12
                        Modifier = 0
                        Total = 12
                        Advantage = Normal },
                      true
                  )

              let act =
                  { Actor = CharacterId "bram"
                    Intent = "takes it"
                    Kind = Check("", SkillCheck SleightOfHand, Easy, Normal, None) }

              match Palmed.settle kept [ act, [ off ] ] "Bram palms a dagger." [ own ] with
              | [ CreateItem spec ] -> Expect.equal (spec.Name, spec.Quantity) ("Dagger", 1) "off the shelf"
              | other -> failtestf "%A" other

              Expect.equal (Palmed.settle kept [ act, [ off ] ] "Bram palms a bell." [ own ]) [ own ] "sold out"
              Expect.equal (settled Stealth true "Bram hides behind the lamp." [ own ]) [ own ] "only hiding"
              let both = [ own; made "Coin" "bram" ]

              Expect.equal
                  (settled SleightOfHand true "Bram takes the knife." both)
                  both
                  "the answer gave him something"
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

          test "a thing bought is the seller's own (#584)" {
              let pays = ChangeGold(CharacterId "mira", -1)
              let knife = made "Fishing Knife" "mira"
              Expect.equal (takenOn beach "I buy it." [ pays; knife ]) [ 1, take "fishing-knife" "mira" ] "Tam's knife"
              Expect.isEmpty (takenOn beach "I buy it." [ pays; lot 2 "Fishing Knife" "mira" ]) "two for one"
              Expect.isEmpty (takenOn beach "I buy it." [ pays; made "Bread Knife" "mira" ]) "another name"
              let hers = [ 1, take "fishing-knife" "mira" ]

              let shop =
                  { Stock = Map.empty
                    Goods = [ ItemId "fishing-knife" ]
                    Till = 10
                    Mood = TradeMood.Plain
                    Haggled = None }

              let kept = { beach with Shops = Map [ tam, shop ] }
              Expect.equal (takenOn kept "I buy it." [ pays; made "Fishing Knife" "mira" ]) hers "a shopkeeper's too"
              Expect.equal (takenOn beach "I buy it." [ pays; made "Mira's Knife" "mira" ]) hers "named for her"
              Expect.isEmpty (takenOn fallen "I buy it." [ pays; knife ]) "the dead sell nothing"
          }

          test "a hero's own thing, put down, goes there itself (#584)" {
              let moved = [ 0, take "torch" "here" ]

              for words in
                  [ "Bram puts his torch down on the stone."
                    "I leave my torch by the door."
                    "Bram wedges his burning torch in a crack."
                    "Bram sets the torch on the shingle and steps back."
                    "Bram hangs Bram's torch from a post."
                    "I blow on my torch and lay it on the shingle, Bram says." ] do
                  Expect.equal (takenOn beach words [ made "Torch" "here" ]) moved words

              Expect.equal
                  (takenOn beach "Bram leans his torch on a rock." [ made "Leaning Torch" "here" ])
                  moved
                  "called something else"

              Expect.equal
                  (takenOn beach "Bram hangs his torch from a post." [ made "Torch on Post" "here" ])
                  moved
                  "called by where it is"

              for words in
                  [ "Bram searches the ledge for a torch."
                    "Bram reads the wall by the light of his torch."
                    "Bram puts his torch out."
                    "Bram takes his torch and puts it out."
                    "Bram throws one end of his torch to Mira."
                    "Bram ties his torch to his belt."
                    "Bram takes his torch and hangs it on his back."
                    "Bram looks at the torch on the wall."
                    "Bram leaves his pack; the torch on the wall burns low."
                    "Bram leaves his torch and lights another torch." ] do
                  Expect.isEmpty (takenOn beach words [ made "Torch" "here" ]) words

              Expect.isEmpty
                  (takenOn beach "Bram sets the torch down." [ made "Wall Torch" "here" ])
                  "'the' torch may be the other"
          }

          test "none is taken when it is not for a member, or when the answer moves it" {
              let lamp = made "Lamp" "mira"
              Expect.isEmpty (takenOn beach "I buy it." [ ChangeGold(CharacterId "mira", -1); lamp ]) "nobody sells it"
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
