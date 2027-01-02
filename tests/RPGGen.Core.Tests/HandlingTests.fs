/// Things handled between pages (#652): put on, put away, handed over and laid down by code, and what is refused.
module RPGGen.Core.Tests.HandlingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Handling

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private make name kind holder =
    ItemCreated
        { Id = ItemId(Slug.ofName name)
          Name = name
          Kind = kind
          Description = ""
          Holder = holder
          Quantity = 1
          Tags = Set.empty }

let private world =
    [ make "Great Axe" (Weapon "greataxe") (HeldBy mira)
      make "Long Blade" (Weapon "longsword") (HeldBy mira)
      make "Left Knife" (Weapon "dagger") (HeldBy mira)
      make "Right Knife" (Weapon "dagger") (HeldBy mira)
      make "Round Shield" (Armor "shield") (HeldBy mira)
      make "Old Sack" Gear (HeldBy mira)
      make "Silver Bell" Gear (InContainer(ItemId "old-sack")) ]
    |> Evolve.fold Fixture.world

let private thing name = ItemId(Slug.ofName name)

let private handledSome pieces world name handling =
    let entry = Expect.wantOk (Handling.handle world (thing name) pieces handling) "allowed"
    let after = Evolve.fold world entry.Events
    Expect.isEmpty (Invariants.check world after) "the world stays sound"
    after

let private handled world name handling = handledSome None world name handling

let private refused world name handling = Expect.isError (Handling.handle world (thing name) None handling) "refused"

let private worn world (who: CharacterId) name = world.Characters[who].Equipped.Contains(thing name)

[<Tests>]
let tests =
    testList
        "things handled between pages"
        [ test "a shield counts in the Armour Class as it is put on, and no longer once it is away" {
              // Mira is not trained with a shield, and Bram is.
              let armourClass world = Sheet.armorClass world world.Characters[bram]
              let on = handled (handled world "Round Shield" (Give bram)) "Round Shield" Equip
              Expect.isTrue (worn on bram "Round Shield") "borne"
              let off = handled on "Round Shield" PutAway
              Expect.isFalse (worn off bram "Round Shield") "away"
              Expect.equal (armourClass on) (armourClass off + 2) "a shield's 2"
          }

          test "two hands hold two knives, or one great axe, or a blade and a shield" {
              let knives = handled (handled world "Left Knife" Equip) "Right Knife" Equip

              Expect.isTrue (worn knives mira "Left Knife" && worn knives mira "Right Knife") "both knives"
              let blade = handled (handled knives "Long Blade" Equip) "Round Shield" Equip
              Expect.isFalse (worn blade mira "Left Knife") "the knives go away for the blade"
              Expect.isTrue (worn blade mira "Long Blade" && worn blade mira "Round Shield") "blade and shield"
              let axe = handled blade "Great Axe" Equip
              Expect.isTrue (worn axe mira "Great Axe") "the axe"
              Expect.isFalse (worn axe mira "Long Blade" || worn axe mira "Round Shield") "needs both hands"
              Expect.isFalse (worn (handled axe "Round Shield" Equip) mira "Great Axe") "and a shield takes one back"
          }

          test "a thing is handed over, also out of a sack, but not while it is worn" {
              let given = handled world "Silver Bell" (Give bram)
              Expect.equal given.Items[thing "Silver Bell"].Holder (HeldBy bram) "Bram has it"
              refused (handled world "Long Blade" Equip) "Long Blade" (Give bram)
              refused world "Long Blade" (Give mira)
              refused world "Long Blade" (Give(CharacterId "nobody"))
          }

          test "a thing laid down stays where the party is" {
              let dropped = handled world "Old Sack" Drop
              Expect.equal dropped.Items[thing "Old Sack"].Holder (InLocation world.PartyLocation) "here"
              refused dropped "Old Sack" Equip
              refused dropped "Silver Bell" (Give bram)
          }

          test "one of a stack is given or dropped, joins its like, and the rest stay" {
              let mugs = Evolve.fold world [ QuantitySet(thing "Old Sack", 5) ]
              let own = mugs.Items[thing "Old Sack"]

              let stacks (world: World) holder =
                  world.Items.Values
                  |> Seq.filter (fun item -> item.Name = "Old Sack" && item.Holder = holder)
                  |> Seq.map _.Quantity
                  |> List.ofSeq

              let one = handledSome (Some 1) mugs "Old Sack" (Give bram)
              Expect.equal (stacks one (HeldBy mira), stacks one (HeldBy bram)) ([ 4 ], [ 1 ]) "one went"
              let three = handledSome (Some 2) one "Old Sack" (Give bram)
              Expect.equal (stacks three (HeldBy mira), stacks three (HeldBy bram)) ([ 2 ], [ 3 ]) "one stack of his"
              let laid = handledSome (Some 1) three "Old Sack" Drop

              Expect.equal
                  (stacks laid (HeldBy mira), stacks laid (InLocation world.PartyLocation))
                  ([ 1 ], [ 1 ])
                  "here"

              let all = handledSome (Some 5) mugs "Old Sack" (Give bram)
              Expect.equal all.Items[own.Id].Holder (HeldBy bram) "the whole stack moves as it is"

              for count in [ 0; -1; 6 ] do
                  Expect.isError (Handling.handle mugs own.Id (Some count) (Give bram)) $"{count} of five"

              Expect.isError (Handling.handle mugs own.Id (Some 1) (Give mira)) "she has them"
          }

          test "gear is not put on, and nothing is done for somebody who is down" {
              refused world "Old Sack" Equip

              let change who life =
                  { world with
                      Characters = world.Characters |> Map.change who (Option.map (fun one -> { one with Life = life })) }

              refused (change bram Down) "Silver Bell" (Give bram)
              refused (change mira Down) "Long Blade" Equip
          }

          test "nothing in a fight" {
              let fighting =
                  { world with
                      Combat =
                          Some
                              { Round = 1
                                Order =
                                  [ { Id = mira
                                      Side = PartySide
                                      Initiative = 15
                                      Zone = None } ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              refused fighting "Long Blade" Equip
              refused fighting "Silver Bell" Drop
          }

          test "a deal at a counter is not taken back over a thing that was handled after it" {
              let deal =
                  { Trader = bram
                    Line = Some "bought"
                    Roll = None
                    TakesBack = false
                    Events = [] }

              let entry = Expect.wantOk (Handling.handle world (thing "Silver Bell") None (Give bram)) "allowed"
              Expect.isNone (CounterEntry.lastDeal [ deal; entry ]) "too late"
              Expect.equal (CounterEntry.standing [ deal; entry ]) [ deal; entry ] "both stand"
          } ]
