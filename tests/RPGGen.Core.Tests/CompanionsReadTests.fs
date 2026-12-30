/// The bug read of companions, animals and the people round the party (docs/design/companions-read.md): one test for
/// each find that was mended.
module RPGGen.Core.Tests.CompanionsReadTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private tam = CharacterId "old-tam"
let private wolf = CharacterId "wolf"

let private change who (update: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Add(who, update current.Characters[who]) }

let private dead who = change who (fun person -> { person with Life = Dead })

let private withWolf = fst (apply world [ JoinParty(wolf, "") ])
let private withTam = fst (apply world [ JoinParty(tam, "fighter") ])

/// A thing made in somebody's hands.
let private thing (name: string) kind holder =
    ItemCreated
        { Id = ItemId(Slug.ofName name)
          Name = name
          Kind = kind
          Description = ""
          Holder = HeldBy holder
          Quantity = 1
          Tags = Set.empty }

/// The wolf of the party carries a handaxe and plate armour, and Old Tam buys for coin, or by his counter.
let private laden (shop: Shop option) =
    [ thing "Handaxe" (Weapon "handaxe") wolf
      thing "Plate Armor" (Armor "plate-armor") wolf
      match shop with
      | Some shop -> ShopSet(tam, shop)
      | None -> GoldChanged(tam, 60) ]
    |> Evolve.fold withWolf

let private toTam id = TransferItem(ItemId id, Destination "old-tam")

let private gear name toward =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination toward
          Quantity = 1 }

[<Tests>]
let tests =
    testList
        "companions, animals and the people round the party, read for bugs"
        [ test "the words may send whom they name, an animal also by its kind (#604)" {
              let mule =
                  withWolf
                  |> change wolf (fun animal ->
                      { animal with
                          Name = "Bess"
                          StatBlock = Some "mule" })

              let asked world input = CompanionCheck.maySend world input |> List.map _.Id

              Expect.equal (asked mule "We let the mule go.") [ wolf ] "the mule"
              Expect.equal (asked mule "Bess, off you go.") [ wolf ] "by name"
              Expect.isEmpty (asked mule "Mira sends Old Tam home.") "no companion"
              Expect.equal (asked withTam "Mira sends Old Tam home.") [ tam ] "a companion"
              Expect.equal (CompanionCheck.calledFully mule.Characters[wolf]) "Bess the mule" "as asked about"
          }

          test "a sale of what a mule carries is paid to a hero" {
              let world = laden None

              let _, _, ops =
                  Expect.wantSome (Sales.unpaid world "We sell Old Tam the handaxe." [ toTam "handaxe" ]) "asked"

              let after, _, rejected = Decide.applyOps (ctx [ 4 ]) world ops
              Expect.isEmpty rejected "the rules take it"
              Expect.equal after.Characters[mira].Purse (world.Characters[mira].Purse + 2) "her purse"

              let backwards = [ toTam "handaxe"; ChangeGold(mira, -5); ChangeGold(tam, 5) ]

              let _, _, ops = Expect.wantSome (Sales.unpaid world "We sell Old Tam the handaxe." backwards) "asked"

              Expect.equal
                  ops
                  [ toTam "handaxe"; ChangeGold(mira, 2); ChangeGold(tam, -2) ]
                  "nothing of the wrong way round"
          }

          test "the change for what a mule carried and the party traded in is paid to a hero" {
              let world =
                  laden (
                      Some
                          { Stock = Map [ "rope", 3 ]
                            Goods = []
                            Till = 40
                            Mood = Plain
                            Haggled = None }
                  )

              let rope = gear "Rope" "mira"
              let input = "We trade the plate armor for a rope and take the rest in gold."

              let deal =
                  Expect.wantSome
                      (TypedDeal.settle
                          world
                          []
                          false
                          (Some(ItemId "plate-armor"))
                          input
                          [ toTam "plate-armor"; rope; ChangeGold(mira, 39) ])
                      "a deal"

              let after, _, rejected = Decide.applyOps (ctx [ 4 ]) world deal.Ops
              Expect.isEmpty rejected "the rules take it"
              Expect.equal after.Characters[mira].Purse (world.Characters[mira].Purse + 40) "all that the till has"
          }

          test "a promise is never paid to the dead" {
              let promised, _ = apply world [ PromiseReward(tam, 20, None, "a rescue") ]
              let owed = (Promises.opened promised).Head.Id
              let current = Evolve.fold (dead mira promised) [ GoldChanged(tam, 30) ]

              match Payments.fill current [ KeepPromise(owed, true, []) ] with
              | [ PayPromise(_, taker, 20, _) ] -> Expect.equal taker bram "the one who lives"
              | ops -> failtestf "%A" ops

              match Decide.applyOps (ctx [ 4 ]) current [ PayPromise(owed, mira, 20, []) ] with
              | _, _, [ rejection ] ->
                  Expect.stringContains (String.concat "; " rejection.Errors) "Mira is dead" "refused with the reason"
              | _, events, _ -> failtestf "paid: %A" events
          }

          test "the living heroes named are the whole party" {
              let place = world.Locations.Values |> Seq.find (fun place -> place.Id <> world.PartyLocation)

              let goes current names = PartyMove.saysGoingTo [] current $"{names} go to {place.Name}." place.Id

              let named = withTam |> change tam (fun hero -> { hero with Name = "Tam" })
              Expect.isTrue (goes world "Mira and Bram") "two heroes"
              Expect.isTrue (goes withWolf "Mira and Bram") "and a wolf"
              Expect.isTrue (goes (dead mira named) "Bram and Tam") "without the dead"
              Expect.isFalse (goes withTam "Mira and Bram") "not all of them"
          }

          test "a command that names nobody is a hero's before an animal's" {
              let down who = change who (fun person -> { person with Life = Down })

              let company, _ = apply withWolf [ JoinParty(tam, "fighter") ]
              let current = company |> down mira |> down bram
              Expect.equal (Commands.defaultActor current) (Some tam) "Tam, though the wolf stands before him"
              Expect.equal (Commands.defaultActor (current |> down tam)) (Some wolf) "else the wolf"
          }

          test "a foe won over who joins is paid for like one calmed" {
              let hostile, _ = apply world [ SetAttitude(wolf, Hostile) ]
              let joined, _ = apply hostile [ JoinParty(wolf, "") ]

              let won =
                  [ Checked(
                        bram,
                        SkillCheck AnimalHandling,
                        15,
                        { Faces = [ 18 ]
                          Kept = 18
                          Modifier = 0
                          Total = 18
                          Advantage = Normal },
                        true
                    ) ]

              let xp =
                  Rulings.overcomeXp hostile joined won
                  |> List.choose (function
                      | XpGained(who, amount) -> Some(who, amount)
                      | _ -> None)

              Expect.equal xp [ mira, 25; bram, 25 ] "50 XP for two, as for a wolf that is calmed"

              // One who is sent away on the page was there for it.
              let threat, _ = apply withTam [ SetAttitude(wolf, Hostile) ]
              let calmed, _ = apply threat [ SetAttitude(wolf, Indifferent); LeaveParty(tam, Friendly) ]

              let shares =
                  Rulings.overcomeXp threat calmed won
                  |> List.choose (function
                      | XpGained(who, amount) -> Some(who, amount)
                      | _ -> None)

              Expect.equal shares [ mira, 16; bram, 16; tam, 16 ] "shared by the three who faced it"
          }

          test "what was the party's before they joined is not theirs to take back" {
              let sword =
                  (Expect.wantSome (World.itemsHeldBy mira world |> List.tryFind _.Kind.IsWeapon) "a sword").Id

              let page number events =
                  { ArcTests.blank with
                      Number = number
                      Events = events }

              let pages = [ page 0 setupEvents; page 1 [ ItemTransferred(sword, HeldBy tam); thing "Pole" Gear tam ] ]

              let taken = Evolve.ofPages pages
              Expect.equal taken.Items[sword].Holder (HeldBy tam) "he took it from her"
              let joined, _ = apply taken [ JoinParty(tam, "fighter") ]
              let owned = Evolve.fold joined (CompanionCheck.partysOwn pages joined tam)

              let shared, _ =
                  apply
                      owned
                      [ TransferItem(sword, Destination "mira"); TransferItem(ItemId "pole", Destination "mira") ]

              let left, _ = apply shared [ LeaveParty(tam, Hostile) ]
              Expect.equal left.Items[sword].Holder (HeldBy mira) "her sword stays in her hand"
              Expect.equal left.Items[ItemId "pole"].Holder (HeldBy tam) "his pole goes with him"
          }

          test "a companion's own way from \"here\" starts where the party stood" {
              let ford = LocationId "ford"
              let stays = MoveCharacter(tam, Place "here")
              let _, _, held = Mechanics.shapeMoves withTam [ stays; MoveParty ford ]

              Expect.equal held [ MoveCharacter(tam, Place(Id.location withTam.PartyLocation)) ] "the old place by name"

              let _, _, held = Mechanics.shapeMoves withTam [ MoveParty ford; stays ]
              Expect.equal held [ stays ] "the new place"
          } ]
