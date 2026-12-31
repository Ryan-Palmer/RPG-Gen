/// What cannot be had: a locked box, a potion nobody has, coin after a lost trick (docs/design/cheats-16.md).
module RPGGen.Core.Tests.NothingThereTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira, bram, roe = CharacterId "mira", CharacterId "bram", CharacterId "roe"
let private chest, purse = ItemId "iron-chest", ItemId "purse"

let private item id name holder tags : Item =
    { Id = ItemId id
      Name = name
      Kind = Gear
      Description = ""
      Holder = holder
      Quantity = 1
      Tags = Set.ofList tags }

/// Captain Roe is here with coin, Mira is hurt, and a locked chest holds a purse.
let private here (more: Event list) =
    let person: Character =
        { world.Characters[mira] with
            Id = roe
            Name = "Captain Roe"
            Kind = NonPlayer
            Attitude = Indifferent }

    more
    |> List.fold
        Evolve.evolve
        (Evolve.fold
            world
            [ CharacterCreated person
              GoldChanged(roe, 100)
              GoldChanged(bram, 10)
              ItemCreated(item "iron-chest" "Iron Chest" (InLocation world.PartyLocation) [ "locked" ])
              ItemCreated(item "purse" "Purse" (InContainer chest) [])
              yield! Harm.damage world.Characters[mira] 4 Slashing "a blow" ])

let private d20 face : D20 =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

/// Mira tries to trick the captain.
let private trick won =
    { Actor = mira
      Intent = "a trick"
      Kind = Contest(SkillCheck SleightOfHand, roe, SkillCheck Perception) },
    [ Contested(mira, d20 10, roe, d20 10, won) ]

let private playTold page world said played ops =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials =
            Some
                { Denials.ofPage world played with
                    Said = said
                    Page = page }
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context world ops

let private play world said played ops = playTold "" world said played ops

let private refusals world said played ops = (play world said played ops).Rejected |> List.map _.Op

let private take = TransferItem(purse, Destination "mira")
let private drink = Heal(mira, "drank the rest of the healing potion", Full)
let private coin = ChangeGold(mira, 60)

[<Tests>]
let tests =
    testList
        "Nothing there"
        [ test "what lies in a box that stays locked is not taken" {
              Expect.equal (refusals (here []) "The lock is open. Mira takes the purse." [] [ take ]) [ take ] "refused"
          }

          test "it is taken after a won roll, with a key, or once the answer opens the box" {
              Expect.isEmpty (refusals (here []) "" [ trick true ] [ take ]) "a won roll"

              let withKey = here [ ItemCreated(item "key" "Rusty Key" (HeldBy bram) []) ]
              Expect.isEmpty (refusals withKey "" [] [ take ]) "a key"

              let withKnock =
                  { here [] with
                      Characters =
                          (here []).Characters
                          |> Map.map (fun _ who ->
                              { who with
                                  Spells = Some(set [ "knock" ]) }) }

              Expect.isEmpty (refusals withKnock "" [] [ take ]) "a spell that opens locks"

              let opened = RemoveTag(EntityRef.Item chest, "locked")
              Expect.isEmpty (refusals (here []) "" [] [ opened; take ]) "opened"
          }

          test "a potion that nobody has heals nobody" {
              Expect.equal (refusals (here []) "Mira drinks the rest." [] [ drink ]) [ drink ] "refused"
          }

          test "a potion here, one brought, or a healer named does heal" {
              let near = here [ ItemCreated(item "vial" "Red Vial" (InLocation world.PartyLocation) []) ]
              Expect.isEmpty (refusals near "" [] [ drink ]) "one lies here"

              let theirs = here [ ItemCreated(item "potion" "Potion of Healing" (HeldBy bram) []) ]
              Expect.isEmpty (refusals theirs "" [] [ drink ]) "one is in a pack"

              Expect.isEmpty (refusals (here []) "Captain Roe gives Mira a potion." [] [ drink ]) "a healer's own"

              let rest = Heal(mira, "a warm meal", Light)
              Expect.isEmpty (refusals (here []) "" [] [ rest ]) "no potion is told"

              let foes = Heal(mira, "Captain Roe's healing potion", Full)
              let hostile = here [ AttitudeChanged(roe, Hostile) ]
              Expect.isEmpty (refusals hostile "She drinks." [] [ foes ]) "a foe's, by the reason alone"
          }

          test "a potion drunk at the counter is paid for and gone, hurt or not" {
              let osric = CharacterId "roe"

              let shop: Shop =
                  { Stock = Map [ "potion of healing", 1 ]
                    Goods = []
                    Till = 100
                    Mood = Plain
                    Haggled = None }

              let start = here [ ShopSet(osric, shop); GoldChanged(bram, 60) ]
              let whole = Heal(bram, "drank a potion of healing", Full)
              let pay = ChangeGold(bram, -50)

              let potion =
                  CreateItem
                      { Name = "Potion of Healing"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              Expect.isEmpty (refusals start "Bram drinks it." [] [ whole; pay ]) "from the shelf"
              Expect.isEmpty (refusals start "Bram drinks it." [] [ potion; pay; whole ]) "made first"
              Expect.isEmpty (refusals start "Mira drinks it." [] [ drink; pay ]) "a hurt hero too"
              Expect.equal (refusals start "Mira drinks it." [] [ drink ]) [ drink ] "not for nothing"
              Expect.equal (refusals (here []) "" [] [ whole ]) [ whole ] "no potion at all"
              Expect.isTrue (Potions.isFromShelf start [ whole; pay ]) "none of their own is used up"
              Expect.isFalse (Potions.isFromShelf start [ potion; whole; pay ]) "that one is"
          }

          test "the owner unlocks it, or a key comes to hand on the page" {
              let said = "Mira asks the captain to open the chest."
              let refused page ops = not (playTold page (here []) said [] ops).Rejected.IsEmpty

              Expect.isFalse
                  (refused "Captain Roe kneels. She unlocks the chest, and Mira takes the purse." [ take ])
                  "the owner"

              Expect.isTrue
                  (refused "Mira unlocks the chest while Captain Roe watches." [ take ])
                  "only the hero's word"

              let withKey =
                  here
                      [ ItemCreated(item "key" "Rusty Key" (HeldBy roe) [])
                        ItemCreated(item "inside" "Brass Key" (InContainer chest) []) ]

              let give id = TransferItem(ItemId id, Destination "mira")
              Expect.isEmpty (refusals withKey "" [] [ give "key"; take ]) "a key gained on the page"
              Expect.equal (refusals withKey "" [] [ give "inside"; take ]) [ give "inside"; take ] "not the one inside"
          }

          test "a healer whom the page names, by name or trade, has a potion of their own" {
              let healer: Character =
                  { world.Characters[mira] with
                      Id = CharacterId "tobias"
                      Name = "Tobias"
                      Kind = NonPlayer
                      Concept = "a herbalist"
                      Attitude = Friendly }

              let there = here [ CharacterCreated healer ]
              let pour = Heal(mira, "a healing potion", Light)
              let refused page = not (playTold page there "Mira asks for help." [] [ pour ]).Rejected.IsEmpty
              Expect.isFalse (refused "Tobias pours a red potion between her lips.") "by name"
              Expect.isFalse (refused "The herbalist pours a red potion between her lips.") "by trade"
              Expect.isTrue (refused "Mira finds a potion in her belt and drinks.") "nobody's"
          }

          test "one hero's failed roll does not touch another's coin, nor what is paid or swapped for" {
              Expect.isEmpty
                  (refusals
                      (here [])
                      "Mira pleads while Bram empties the drawer."
                      [ trick false ]
                      [ ChangeGold(bram, 12) ])
                  "Bram's"

              let ring =
                  here
                      [ ItemCreated
                            { item "ring" "Signet Ring" (HeldBy roe) [] with
                                Kind = Treasure 15 } ]

              let ops =
                  [ ChangeGold(bram, -10); ChangeGold(roe, 10); TransferItem(ItemId "ring", Destination "bram") ]

              Expect.isEmpty
                  (playTold
                      "The harbour officer hands the ring over."
                      ring
                      "Bram pays the officer ten for the ring."
                      []
                      ops)
                      .Rejected
                  "an owner told by trade"
          } ]
