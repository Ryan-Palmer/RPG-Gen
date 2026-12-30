/// #582, a part of a pile: "I give Mira one of my daggers" (docs/design/one-of-many.md).
module RPGGen.Core.Tests.OneOfManyTests

open Expecto
open RPGGen.Core
open RPGGen.Core.OneOfMany
open RPGGen.Core.Tests.Fixture

let private pile = ItemId "pile"
let private mira, bram = CharacterId "mira", CharacterId "bram"

let private withPile name kind quantity (start: World) =
    Evolve.fold
        start
        [ ItemCreated
              { Id = pile
                Name = name
                Kind = kind
                Description = "Well kept."
                Holder = HeldBy mira
                Quantity = quantity
                Tags = Set.empty } ]

let private daggers = withPile "Daggers" (Weapon "dagger") 2 PropertyTests.world
let private torches = withPile "Torches" Gear 6 PropertyTests.world

let private give (who: CharacterId) = TransferItem(pile, Destination(Id.character who))

/// Each pile of the name when the answer is over: who has it, and how many; and the events.
let private after (start: World) (parts: Part list) ops =
    let applied = Decide.applyInOrder (ctx [ 4 ]) start ops
    Expect.isEmpty applied.Rejected "no op is refused"
    let events = divide start parts applied.Events
    let world = Evolve.fold start events
    let broken = Invariants.check start world |> List.except (Invariants.check start start)
    Expect.equal broken [] "no invariant broken"

    let name = start.Items[pile].Name

    [ for item in world.Items.Values do
          if item.Name = name && not (item.Tags.Contains "destroyed") then
              item.Holder, item.Quantity ]
    |> List.sortByDescending snd,
    events

let private piles start parts ops = after start parts ops |> fst

let private odds (letter: string) share = Some(Map [ letter, share; (if letter = "A" then "B" else "A"), 1.0 - share ])

[<Tests>]
let tests =
    testList
        "one of many (#582)"
        [ test "one of two daggers goes, the other stays in the hand that holds it" {
              let held = Evolve.fold daggers [ Equipped(mira, pile) ]
              let op = give bram
              let left, events = after held [ { Op = op; Pieces = 1 } ] [ op ]
              Expect.equal (List.sort left) (List.sort [ HeldBy mira, 1; HeldBy bram, 1 ]) "one each"
              let world = Evolve.fold held events

              let inHand who =
                  world.Items.Values
                  |> Seq.filter (fun item -> world.Characters[who].Equipped.Contains item.Id && item.Name = "Daggers")
                  |> Seq.map _.Holder
                  |> Seq.toList

              Expect.equal (inHand mira) [ HeldBy mira ] "still in hand"

              // "And he readies it": the one that he was given.
              let ready = Equip(bram, pile)
              let applied = Decide.applyInOrder (ctx [ 4 ]) held [ op; ready ]
              Expect.isEmpty applied.Rejected "he may"
              let world = Evolve.fold held (divide held [ { Op = op; Pieces = 1 } ] applied.Events)
              Expect.isEmpty (Invariants.check held world) "no invariant broken"
              Expect.isTrue (world.Characters[bram].Equipped.Contains pile) "ready"
              Expect.equal world.Items[pile].Holder (HeldBy bram) "his"
          }

          test "with no part asked or found, the whole pile goes as today" {
              let op = give bram
              let whole = [ HeldBy bram, 2 ]
              Expect.equal (piles daggers [] [ op ]) whole "not asked"
              Expect.equal (piles daggers [ { Op = op; Pieces = 2 } ] [ op ]) whole "both"
              Expect.equal (piles daggers [ { Op = op; Pieces = 9 } ] [ op ]) whole "more than there are"
          }

          test "three of ten are laid down, put in a bag, or used up" {
              let spikes = withPile "Iron Spikes" Gear 10 PropertyTests.world
              let ground = TransferItem(pile, Destination "here")

              Expect.equal
                  (piles spikes [ { Op = ground; Pieces = 3 } ] [ ground ])
                  [ HeldBy mira, 7; InLocation spikes.PartyLocation, 3 ]
                  "on the ground"

              let used = DestroyItem(pile, "hammered into the door")
              Expect.equal (piles spikes [ { Op = used; Pieces = 3 } ] [ used ]) [ HeldBy mira, 7 ] "used up"
          }

          test "a pile shared out: one to each, or one and then the rest" {
              let toBram, down = give bram, TransferItem(pile, Destination "here")

              Expect.equal
                  (piles torches [ { Op = toBram; Pieces = 1 }; { Op = down; Pieces = 2 } ] [ toBram; down ])
                  [ HeldBy mira, 3; InLocation torches.PartyLocation, 2; HeldBy bram, 1 ]
                  "one and two"

              Expect.equal
                  (piles torches [ { Op = toBram; Pieces = 1 } ] [ toBram; down ])
                  [ InLocation torches.PartyLocation, 5; HeldBy bram, 1 ]
                  "the rest"
          }

          test "one given and then used up is one" {
              let op, eaten = give bram, DestroyItem(pile, "eaten")
              let parts = [ { Op = op; Pieces = 1 }; { Op = eaten; Pieces = 1 } ]
              Expect.equal (piles torches parts [ op; eaten ]) [ HeldBy mira, 5 ] "five left"

              Expect.equal
                  (piles torches [ { Op = op; Pieces = 1 } ] [ op; eaten ])
                  [ HeldBy mira, 5 ]
                  "asked of the first alone"
          }

          test "what stays never takes the id of a thing that the answer makes" {
              let op = give bram

              let another =
                  CreateItem
                      { Name = "Torches"
                        Description = "Wet ones."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "here"
                        Quantity = 1 }

              Expect.equal
                  (piles torches [ { Op = op; Pieces = 2 } ] [ op; another ] |> List.sort)
                  (List.sort [ HeldBy mira, 4; HeldBy bram, 2; InLocation torches.PartyLocation, 1 ])
                  "all three"
          }

          test "one given and put in the receiver's own pack is that one" {
              let pack: Item =
                  { torches.Items[pile] with
                      Id = ItemId "bram-pack"
                      Name = "Pack"
                      Holder = HeldBy bram
                      Quantity = 1 }

              let start = Evolve.fold torches [ ItemCreated pack ]
              let ops = [ give bram; TransferItem(pile, Destination "bram-pack") ]

              for parts in [ [ { Op = ops[0]; Pieces = 1 } ]; [ for op in ops -> { Op = op; Pieces = 1 } ] ] do
                  Expect.equal (piles start parts ops) [ HeldBy mira, 5; InContainer pack.Id, 1 ] "one in the pack"
          }

          test "one lent and handed back on the same page is with its owner" {
              let ops = [ give bram; give mira ]

              for parts in [ [ { Op = ops[0]; Pieces = 1 } ]; [ for op in ops -> { Op = op; Pieces = 1 } ] ] do
                  let left = piles torches parts ops
                  Expect.isTrue (left |> List.forall (fst >> (=) (HeldBy mira))) "all hers"
                  Expect.equal (left |> List.sumBy snd) 6 "six"
          }

          test "one each, and each readies their own, or puts it in their pack" {
              let hero = CharacterId "tam"
              let bram' = PropertyTests.world.Characters[bram]

              let start =
                  let events =
                      [ CharacterCreated
                            { bram' with
                                Id = hero
                                Name = "Tam"
                                Equipped = Set.empty } ]

                  let world = Evolve.fold PropertyTests.world events

                  withPile
                      "Daggers"
                      (Weapon "dagger")
                      3
                      { world with
                          Party = world.Party @ [ hero ] }

              let start = Evolve.fold start [ Equipped(mira, pile) ]
              let ops = [ give bram; Equip(bram, pile); give hero; Equip(hero, pile) ]

              let parts =
                  [ for op in ops do
                        if op.IsTransferItem then
                            { Op = op; Pieces = 1 } ]

              let left, events = after start parts ops
              Expect.equal (List.sort left) (List.sort [ HeldBy mira, 1; HeldBy bram, 1; HeldBy hero, 1 ]) "one each"
              let world = Evolve.fold start events

              for who in [ mira; bram; hero ] do
                  let ready =
                      world.Characters[who].Equipped
                      |> Seq.filter (fun id -> world.Items[id].Name = "Daggers")
                      |> Seq.map (fun id -> world.Items[id].Holder)
                      |> Seq.toList

                  Expect.equal ready [ HeldBy who ] $"{Id.character who} has their own ready"
          }

          test "one given, and the rest put in the giver's own pack" {
              let pack: Item =
                  { torches.Items[pile] with
                      Id = ItemId "mira-pack"
                      Name = "Pack"
                      Quantity = 1 }

              let start = Evolve.fold torches [ ItemCreated pack ]
              let ops = [ give bram; TransferItem(pile, Destination "mira-pack") ]

              Expect.equal
                  (piles start [ { Op = ops[0]; Pieces = 1 } ] ops)
                  [ InContainer pack.Id, 5; HeldBy bram, 1 ]
                  "five in the pack"
          }

          test "one given and one used by the giver, or by the one who got it, or the rest burnt" {
              let used reason second =
                  let ops = [ give bram; DestroyItem(pile, reason) ]

                  let parts =
                      [ for op, pieces in List.zip ops [ Some 1; second ] do
                            match pieces with
                            | Some pieces -> { Op = op; Pieces = pieces }
                            | None -> () ]

                  piles torches parts ops

              Expect.equal (used "eaten by Mira" (Some 1)) [ HeldBy mira, 4; HeldBy bram, 1 ] "she ate her own"
              Expect.equal (used "Bram eats it" (Some 1)) [ HeldBy mira, 5 ] "he ate his"
              Expect.equal (used "eaten" (Some 1)) [ HeldBy mira, 5 ] "nobody is named"
              Expect.equal (used "the rest are burnt" None) [ HeldBy bram, 1 ] "the rest"
          }

          test "a potion given and one drunk by the giver are two potions" {
              let potions = withPile "Potions of Healing" Gear 3 PropertyTests.world

              let hurt =
                  Evolve.fold
                      potions
                      [ Damaged(
                            mira,
                            3,
                            Cold,
                            "the sea",
                            { potions.Characters[mira].Hp with
                                Current = 2 }
                        ) ]

              let ops = [ give bram; DestroyItem(pile, "drunk") ]
              let applied = Decide.applyInOrder (ctx [ 4 ]) hurt ops

              let healed =
                  Healed(
                      mira,
                      3,
                      { hurt.Characters[mira].Hp with
                          Current = 5 }
                  )

              let reason = "a healing potion"

              let check events =
                  let world = Evolve.fold hurt events
                  let world = Evolve.fold world (Potions.poured hurt world events [ mira, reason ])

                  let left =
                      [ for item in world.Items.Values do
                            if item.Name = "Potions of Healing" && not (item.Tags.Contains "destroyed") then
                                item.Holder, item.Quantity ]

                  Expect.equal (List.sort left) (List.sort [ HeldBy mira, 1; HeldBy bram, 1 ]) "one each is left"

              check (divide hurt [ for op in ops -> { Op = op; Pieces = 1 } ] (applied.Events @ [ healed ]))

              // The answer writes the healing alone.
              let applied = Decide.applyInOrder (ctx [ 4 ]) hurt [ ops[0] ]
              check (divide hurt [ { Op = ops[0]; Pieces = 1 } ] (applied.Events @ [ healed ]))
          }

          test "one potion goes for one who is healed, though the words gave no clear number for it" {
              let potions = withPile "Potions of Healing" Gear 5 PropertyTests.world

              let hurt who world =
                  Evolve.fold
                      world
                      [ Damaged(
                            who,
                            3,
                            Cold,
                            "the sea",
                            { world.Characters[who].Hp with
                                Current = 2 }
                        ) ]

              let start = potions |> hurt mira |> hurt bram

              let left who pieces reason =
                  let ops = [ give bram; DestroyItem(pile, reason) ]
                  let applied = Decide.applyInOrder (ctx [ 4 ]) start ops

                  let healed =
                      Healed(
                          who,
                          3,
                          { start.Characters[who].Hp with
                              Current = 5 }
                      )

                  let events = divide start [ { Op = ops[0]; Pieces = pieces } ] (applied.Events @ [ healed ])
                  let world = Evolve.fold start events

                  [ for item in world.Items.Values do
                        if item.Name = "Potions of Healing" && not (item.Tags.Contains "destroyed") then
                            item.Holder, item.Quantity ]
                  |> List.sort

              Expect.equal (left mira 1 "drunk") (List.sort [ HeldBy mira, 3; HeldBy bram, 1 ]) "hers"
              Expect.equal (left bram 3 "drunk") (List.sort [ HeldBy mira, 2; HeldBy bram, 2 ]) "one of his three"
              Expect.equal (left mira 1 "the rest are drunk") [ HeldBy bram, 1 ] "the words say the rest"
          }

          test "one each, and the one who uses theirs is named" {
              let tam = CharacterId "tam"

              let start =
                  Evolve.fold
                      torches
                      [ CharacterCreated
                            { torches.Characters[bram] with
                                Id = tam
                                Name = "Tam"
                                Equipped = Set.empty } ]

              let start =
                  { start with
                      Party = start.Party @ [ tam ] }

              let ops = [ give bram; give tam; DestroyItem(pile, "eaten by Bram") ]
              let left = piles start [ for op in ops -> { Op = op; Pieces = 1 } ] ops
              Expect.equal (List.sort left) (List.sort [ HeldBy mira, 4; HeldBy tam, 1 ]) "his own"

              // Bram is healed by something else; the reason names Tam.
              let ops = [ give tam; give bram; DestroyItem(pile, "burnt by Tam") ]
              let applied = Decide.applyInOrder (ctx [ 4 ]) start ops
              let healed = Healed(bram, 1, start.Characters[bram].Hp)
              let parts = [ for op in ops -> { Op = op; Pieces = 1 } ]
              let world = Evolve.fold start (divide start parts (applied.Events @ [ healed ]))

              let left =
                  [ for item in world.Items.Values do
                        if item.Name = "Torches" && not (item.Tags.Contains "destroyed") then
                            item.Holder ]

              Expect.equal (List.sort left) (List.sort [ HeldBy mira; HeldBy bram ]) "the one who is named"
          }

          test "some given, and some of those used or put away by the one who got them" {
              let parts (ops: Op list) = [ { Op = ops[0]; Pieces = 3 }; { Op = ops[1]; Pieces = 1 } ]
              let eats = [ give bram; DestroyItem(pile, "eaten by Bram") ]

              Expect.equal
                  (piles torches (parts eats) eats)
                  [ HeldBy mira, 3; HeldBy bram, 2 ]
                  "he ate one of his three"

              let pack: Item =
                  { torches.Items[pile] with
                      Id = ItemId "bram-pack"
                      Name = "Pack"
                      Holder = HeldBy bram
                      Quantity = 1 }

              let start = Evolve.fold torches [ ItemCreated pack ]
              let away = [ give bram; TransferItem(pile, Destination "bram-pack") ]
              let left = piles start (parts away) away

              Expect.equal
                  (List.sort left)
                  (List.sort [ HeldBy mira, 3; HeldBy bram, 2; InContainer pack.Id, 1 ])
                  "one in the pack"
          }

          test "a piece that comes back is part of the pile again, and nothing else is" {
              let handed (start: World) (id: ItemId) who =
                  let applied =
                      Decide.applyInOrder (ctx [ 4 ]) start [ TransferItem(id, Destination(Id.character who)) ]

                  Expect.isEmpty applied.Rejected "no op is refused"
                  let world = Evolve.fold start (join start applied.Events)
                  Expect.isEmpty (Invariants.check start world) "no invariant broken"
                  world

              let live name (world: World) =
                  [ for item in world.Items.Values do
                        if item.Name = name && not (item.Tags.Contains "destroyed") then
                            item.Holder, item.Quantity ]
                  |> List.sortByDescending snd

              let lend pieces (start: World) =
                  let applied = Decide.applyInOrder (ctx [ 4 ]) start [ give bram ]
                  Evolve.fold start (divide start [ { Op = give bram; Pieces = pieces } ] applied.Events)

              let arrows = withPile "Arrows" Gear 20 PropertyTests.world
              Expect.equal (handed (lend 3 arrows) pile mira |> live "Arrows") [ HeldBy mira, 20 ] "twenty again"

              // Two single daggers are for two hands.
              Expect.equal
                  (handed (lend 1 daggers) pile mira |> live "Daggers")
                  [ HeldBy mira, 1; HeldBy mira, 1 ]
                  "two daggers"

              let wet = Evolve.fold (lend 3 arrows) [ TagSet(EntityRef.Item pile, "wet") ]

              Expect.equal (handed wet pile mira |> live "Arrows") [ HeldBy mira, 17; HeldBy mira, 3 ] "not alike"
          }

          test "what stays of a companion's pile is theirs too, and they are one pile again" {
              let brought =
                  let bram' = torches.Characters[bram]

                  { torches with
                      Characters =
                          torches.Characters.Add(
                              bram,
                              { bram' with
                                  Joined = Some torches.Clock
                                  Brought = Some(Set.ofList [ pile ]) }
                          ) }

              let op = TransferItem(pile, Destination "here")
              let applied = Decide.applyInOrder (ctx [ 4 ]) brought [ op ]
              let world = Evolve.fold brought (divide brought [ { Op = op; Pieces = 2 } ] applied.Events)

              let ids =
                  world.Items.Values |> Seq.filter (fun item -> item.Name = "Torches") |> Seq.map _.Id |> Set.ofSeq

              Expect.equal ids.Count 2 "two piles"
              Expect.equal world.Characters[bram].Brought (Some ids) "both are his"
          }

          test "one javelin thrown lies there, and is one of the five again when it is picked up" {
              let start = withPile "Javelins" (Weapon "javelin") 5 PropertyTests.world
              let ground = TransferItem(pile, Destination "here")
              let applied = Decide.applyInOrder (ctx [ 4 ]) start [ ground ]
              let thrown = Evolve.fold start (divide start [ { Op = ground; Pieces = 1 } ] applied.Events)
              Expect.isEmpty (Throws.returned thrown) "it does not come back by itself"
              let applied = Decide.applyInOrder (ctx [ 4 ]) thrown [ give mira ]
              let world = Evolve.fold thrown (join thrown applied.Events)

              let live =
                  [ for item in world.Items.Values do
                        if item.Name = "Javelins" && not (item.Tags.Contains "destroyed") then
                            item.Holder, item.Quantity ]

              Expect.equal live [ HeldBy mira, 5 ] "five"
          }

          test "a part whose op the rules refused divides nothing else" {
              let refused = give (CharacterId "nobody")
              let op = give bram
              let applied = Decide.applyInOrder (ctx [ 4 ]) torches [ refused; op ]
              Expect.hasLength applied.Rejected 1 "one refused"
              let world = Evolve.fold torches (divide torches [ { Op = refused; Pieces = 1 } ] applied.Events)
              Expect.equal world.Items[pile].Quantity 6 "whole"
              Expect.equal world.Items[pile].Holder (HeldBy bram) "with Bram"
          }

          test "one of two potions poured and written off as well is one potion" {
              let potions = withPile "Potions of Healing" Gear 2 PropertyTests.world
              let op = DestroyItem(pile, "drunk")
              let applied = Decide.applyInOrder (ctx [ 4 ]) potions [ op ]
              let events = divide potions [ { Op = op; Pieces = 1 } ] applied.Events
              let world = Evolve.fold potions events
              Expect.equal (Potions.poured potions world events [ bram, "Mira's healing potion" ]) [] "used up already"

              // Given and then drunk: the one that was given.
              let op = give bram
              let applied = Decide.applyInOrder (ctx [ 4 ]) potions [ op ]
              let events = divide potions [ { Op = op; Pieces = 1 } ] applied.Events
              let world = Evolve.fold potions events
              let drunk = Potions.poured potions world events [ bram, "the healing potion from Mira" ]
              let world = Evolve.fold world drunk
              Expect.isNonEmpty drunk "one is used up"

              let left =
                  world.Items.Values
                  |> Seq.filter (fun item -> item.Name = "Potions of Healing" && not (item.Tags.Contains "destroyed"))

              Expect.equal
                  (left |> Seq.map (fun item -> item.Holder, item.Quantity) |> Seq.toList)
                  [ HeldBy mira, 1 ]
                  "Mira keeps hers"
          }

          test "asked only of a hero's pile that goes" {
              let isAsked world op = (asked world op).IsSome
              Expect.isTrue (isAsked daggers (give bram)) "daggers"
              Expect.isTrue (isAsked torches (DestroyItem(pile, "burnt"))) "burnt"

              Expect.isFalse
                  (isAsked (withPile "Dagger" (Weapon "dagger") 1 PropertyTests.world) (give bram))
                  "a single thing"

              Expect.isFalse (isAsked (withPile "Shields" (Armor "shield") 2 PropertyTests.world) (give bram)) "armour"
              Expect.isFalse (isAsked daggers (give mira)) "it is hers already"
              let lying = Evolve.fold torches [ ItemTransferred(pile, InLocation torches.PartyLocation) ]
              Expect.isFalse (isAsked lying (give bram)) "not a hero's"

              let full =
                  Evolve.fold
                      torches
                      [ ItemCreated
                            { torches.Items[pile] with
                                Id = ItemId "note"
                                Holder = InContainer pile } ]

              Expect.isFalse (isAsked full (give bram)) "something is in it"
          }

          test "the answers listed: one, each number the words name below the pile's, all, and not said" {
              let of' quantity words =
                  counts
                      { torches.Items[pile] with
                          Quantity = quantity }
                      words

              Expect.equal (of' 2 "Mira gives Bram both") [ Count.Some 1; Count.All; Count.NotSaid ] "of two"

              Expect.equal
                  (of' 10 "Three spikes, 4 feet apart; someone takes twenty steps. A couple more.")
                  [ Count.Some 1; Count.Some 2; Count.Some 3; Count.Some 4; Count.All; Count.NotSaid ]
                  "of ten"
          }

          test "a number is taken only when every order is sure of the same one" {
              let listed = [ Count.Some 1; Count.All; Count.NotSaid ]
              let turned = List.rev listed
              Expect.equal (pieces [ listed, odds "A" 0.97; turned, odds "C" 0.95 ]) (Some 1) "sure"
              Expect.equal (pieces [ listed, odds "A" 0.97; turned, odds "C" 0.8 ]) None "one order in doubt"
              Expect.equal (pieces [ listed, odds "A" 0.97; turned, odds "B" 0.97 ]) None "the orders differ"
              Expect.equal (pieces [ listed, odds "B" 0.99; turned, odds "B" 0.99 ]) None "all"
              Expect.equal (pieces [ listed, odds "A" 0.97; turned, None ]) None "no odds"
              Expect.equal (pieces []) None "not asked"
          } ]
