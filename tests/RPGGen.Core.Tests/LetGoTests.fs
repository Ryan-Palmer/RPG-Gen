/// #284, a hero's thing that an op takes and nobody spoke of (docs/design/let-go.md).
module RPGGen.Core.Tests.LetGoTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private owner = world.Party.Head

let private held =
    let item id name kind =
        { Id = ItemId id
          Name = name
          Kind = kind
          Description = ""
          Holder = HeldBy owner
          Quantity = 1
          Tags = Set.empty }

    [ item "bow" "Longbow" (Weapon "longbow")
      item "hammer" "Warhammer" (Weapon "warhammer")
      item "knife" "Dagger" (Weapon "dagger")
      item "sword" "Shortsword" (Weapon "shortsword")
      item "tools" "Thieves' Tools" Gear
      item "book" "Spellbook" Gear
      item "sign" "Holy Symbol" Gear
      item "ledger" "The Ledger" Gear
      item "heirloom" "Mira's Dagger" (Weapon "dagger")
      item "mail" "Chain Shirt" (Armor "chain-shirt") ]

let private carrying =
    { world with
        Items = held |> List.fold (fun items item -> items |> Map.add item.Id item) world.Items }

let private take id = TransferItem(ItemId id, Destination "old-tam")

/// Does an op that takes the thing stand, on a page with this plan?
let private stands id plan =
    let kept, dropped = LetGo.dropUntold carrying "They go on." [ plan ] [ take id ]
    Expect.equal (kept.Length + dropped.Length) 1 "kept or dropped"
    dropped.IsEmpty

let private cases title expected (lines: (string * string) list) =
    testList
        title
        [ for id, plan in lines do
              test $"{id}: {plan}" { Expect.equal (stands id plan) expected "" } ]

[<Tests>]
let tests =
    testList
        "LetGo"
        [ cases
              "nobody spoke of it: the op is left out"
              false
              [ "knife", "She breaks her bread and hands him the bigger half."
                "heirloom", "Mira breaks her bread and hands him the bigger half."
                "tools", "Beneath a rotting crate he finds a heavy leather satchel and pulls it free."
                "tools", "She pulls a few coins from her pouch, offering them to the shadows."
                "ledger", "He walks to the edge of the pier."
                "sword", "He takes the coin without a word."
                "sign", "Her calm manner and silver pendant win over the gondolier."
                "mail", "Her satchel slips into the canal."
                "hammer", "A thief snatches a heavy satchel from a nearby mooring." ]
          cases
              "told by its name, or an everyday word for it"
              true
              [ "bow", "She leaves her bow on the ferry landing."
                "hammer", "The hammer slips from her hand and is gone."
                "sword", "The sword slips from her hand."
                "tools", "Her last pick snaps in the lock."
                "book", "The book falls into the canal."
                "ledger", "He sells the ledger to the clerk."
                "knife", "She lays down her weapons."
                "heirloom", "Mira hands him the dagger."
                "mail", "They strip her of her armour." ]
          cases
              "a theft or a loss by the dice, told loosely"
              true
              [ "tools", "The cutpurse slits the strap and makes off with her purse."
                "knife", "The goblin takes what she carries."
                "tools", "The bandits take everything they have."
                "book", "She stumbles, and her heavy leather satchel slides into the canal."
                "knife", "As she falls, her pack tumbles into the surf."
                "sign", "Her silver pendant snaps from its cord and sinks."
                "bow", "The guards seize her belongings."
                "sign", "She presses her silver pendant into the old man's palm." ]

          test "the player's words and the acts count, not only the plan" {
              let kept, dropped = LetGo.dropUntold carrying "I give Tam my longbow." [ "He nods." ] [ take "bow" ]

              Expect.equal kept [ take "bow" ] "the player let it go"
              Expect.isEmpty dropped "nothing dropped"
          }

          test "a destroyed thing nobody spoke of stays whole; other ops pass" {
              let ops =
                  [ DestroyItem(ItemId "book", "ruined")
                    SetFact("tide", "out")
                    TransferItem(ItemId "bow", Destination(Id.character owner)) ]

              let kept, dropped = LetGo.dropUntold carrying "They wait." [] ops
              Expect.equal kept ops.Tail "a thing that stays in the party is no loss"
              Expect.equal (dropped |> List.map _.Op) [ ops.Head ] "the book stays"
          }

          test "an answer that pays a member coin keeps its ops: the thing may be the one sold" {
              let ops = [ take "bow"; ChangeGold(owner, 500) ]
              Expect.equal (LetGo.dropUntold carrying "They agree a price." [] ops) (ops, []) "the sale stands whole"
          }

          test "a handover beside a payment is left to the payer's gear question (#280)" {
              let ops = [ take "bow"; ChangeGold(owner, -500) ]
              let words = "She pays Tam and lets him keep the big thing on her back."
              Expect.equal (LetGo.dropUntold carrying words [] ops) (ops, []) "judged there"
              let ground = [ TransferItem(ItemId "bow", Destination "here"); ChangeGold(owner, -500) ]

              Expect.equal
                  (LetGo.dropUntold carrying words [] ground |> fst)
                  ground.Tail
                  "but not a thing left on the ground"
          }

          test "a thing that is not a hero's is not judged" {
              let tams =
                  { carrying with
                      Items =
                          carrying.Items
                          |> Map.change
                              (ItemId "bow")
                              (Option.map (fun bow ->
                                  { bow with
                                      Holder = HeldBy(CharacterId "old-tam") })) }

              let ops = [ TransferItem(ItemId "bow", Destination "here") ]
              Expect.equal (LetGo.dropUntold tams "They wait." [] ops) (ops, []) "Tam's own"
          } ]

/// #399, a hero's weapon in a fight.
[<Tests>]
let weaponTests =
    let tam = CharacterId "old-tam"

    let foe =
        { carrying with
            Characters =
                carrying.Characters
                |> Map.add
                    tam
                    { carrying.Characters[tam] with
                        Attitude = Hostile } }

    let leaves act id =
        let order who intent : PlannedAction =
            { Actor = who
              Intent = intent
              Kind = Dodge "" }

        let orders = [ order owner act; order tam "Tam throws his sword away." ]

        LetGo.dropWeapons foe orders [ take id ] |> snd |> List.isEmpty

    let all expected lines =
        [ for id, act in lines do
              test $"{id}: {act}" { Expect.equal (leaves act id) expected "" } ]

    testList
        "LetGo in a fight (#399)"
        [ testList
              "the hero uses it, or does something else: it stays"
              (all
                  false
                  [ "sword", "Mira strikes at the man with her shortsword."
                    "bow", "Mira fires a longbow arrow at the archer."
                    "knife", "Mira throws herself at the thug with her dagger."
                    "knife", "Mira's breath is shallow; a hand reaches for the gold on her belt."
                    "knife", "Mira slides her dagger between his ribs."
                    "sword", "Mira puts her sword through him."
                    "sword", "Mira gives a shout and swings her sword."
                    "hammer", "Mira raises her warhammer in both hands."
                    "hammer", "Mira swings with both hands her warhammer."
                    "knife", "Mira stabs with her off-hand dagger."
                    "knife", "Mira's hand finds her dagger."
                    "sword", "Mira passes her sword to her other hand."
                    "sword", "Mira swings her two-handed sword."
                    "bow", "Mira passes the thug and draws her longbow." ])
          testList
              "the hero lets go of it: it leaves"
              (all
                  true
                  [ "knife", "Mira hurls her dagger at the bandit."
                    "knife", "Mira draws her dagger and throws it at the bandit."
                    "sword", "Mira drops the sword."
                    "knife", "Mira passes her dagger to the thug."
                    "knife", "Mira lobs the dagger at him."
                    "knife", "Mira chucks her dagger."
                    "knife", "Mira launches her dagger at the archer."
                    "knife", "Mira throws at the wolf her dagger."
                    "knife", "Mira tosses to the old man her dagger."
                    "sword", "Mira puts her sword on the ground."
                    "sword", "Mira casts aside her sword."
                    "sword", "Mira lays down her weapons and yields."
                    "bow", "Mira hands Tam her longbow." ])

          test "another's sword thrown away frees no hero's, and only a weapon is held" {
              Expect.isFalse (leaves "Mira waits." "sword") "Tam threw his"
              Expect.isTrue (leaves "Mira waits." "ledger") "no weapon: judged elsewhere"
          }

          test "an order with no dice hands the weapon it names to a friend, whatever its verb" {
              let kept (attitude: Attitude) kind =
                  let friend = tam

                  let there =
                      { carrying with
                          Characters =
                              carrying.Characters
                              |> Map.add
                                  friend
                                  { carrying.Characters[friend] with
                                      Attitude = attitude } }

                  let order: PlannedAction =
                      { Actor = owner
                        Intent = "Mira sees to it that he gets her shortsword."
                        Kind = kind }

                  LetGo.dropWeapons there [ order ] [ TransferItem(ItemId "sword", Destination "old-tam") ]
                  |> snd
                  |> List.length

              Expect.equal (kept Friendly (NoRoll "")) 0 "a friend has it"
              Expect.equal (kept Hostile (NoRoll "")) 1 "no foe gets it so"

              Expect.equal (kept Friendly (Attack(tam, Some(ItemId "sword")))) 1 "a blow hands over nothing"
          } ]
