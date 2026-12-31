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

/// #620: what somebody helpless is given, a hero must have put there.
[<Tests>]
let helplessTests =
    let tam = CharacterId "old-tam"

    let after events = Evolve.fold carrying events
    let dead = after [ LifeChanged(tam, Dead) ]
    let bound = after [ ConditionAdded(tam, Unconscious, None) ]

    let beaten =
        let hurt = carrying.Characters[tam]

        { carrying with
            PaidFoes = Set.singleton tam
            Characters =
                carrying.Characters
                |> Map.add
                    tam
                    { hurt with
                        Attitude = Indifferent
                        Hp =
                            { hurt.Hp with
                                Current = hurt.Hp.Max - 1 } } }

    let stands (current: World) id input plan =
        LetGo.dropUntold current input [ plan ] [ take id ] |> snd |> List.isEmpty

    let search =
        "He goes through Tam's pockets and boots.", "Bram searches the man's belongings for valuables."

    testList
        "a search takes and never gives (#620)"
        [ for title, current in [ "dead", dead; "knocked out", bound; "beaten", beaten ] do
              test title {
                  for id in [ "hammer"; "mail"; "knife"; "tools" ] do
                      Expect.isFalse (stands current id (fst search) (snd search)) id

                  Expect.isFalse
                      (stands current "knife" "She binds his head." "She pulls a clean strip of linen from her pack.")
                      "a strip of linen is no loss"

                  for id, words in
                      [ "knife", "She lays her dagger in his hands."
                        "sword", "She leaves her blade with him."
                        "sign", "She lays her pendant on his chest."
                        "bow", "We give the bandits their weapons back and let them go."
                        "hammer", "Mira lays her own weapons on his chest."
                        "mail", "She takes off her armour and buckles it onto him."
                        "mail", "I put my armour on him."
                        "sword", "We leave him our weapons."
                        "book", "I give him everything I have."
                        "ledger", "I give him all my belongings." ] do
                      Expect.isTrue (stands current id words "They go on.") words
              }

          test "pay in the same answer changes nothing: coin found on him is no price" {
              let found = [ take "hammer"; ChangeGold(owner, 300) ]

              Expect.equal (LetGo.dropUntold bound (fst search) [ snd search ] found |> fst) found.Tail "she keeps it"
          }

          test "a sale to him, or one that somebody else pays for, stands" {
              let sold = [ take "hammer"; ChangeGold(owner, 300) ]
              Expect.equal (LetGo.dropUntold beaten "I sell him the lot for three gold." [] sold) (sold, []) "sold"
          }

          test "one who can take a thing is judged as before" {
              Expect.isTrue (stands carrying "hammer" "He takes all their gear." "He grins.") "a thief"
          } ]

/// #399, a hero's weapon in a fight.
[<Tests>]
let weaponTests =
    let blow = Attack(CharacterId "old-tam", Some(ItemId "sword"))

    let order who kind intent : PlannedAction =
        { Actor = who
          Intent = intent
          Kind = kind }

    let leaves orders lines id = LetGo.dropWeapons carrying orders lines [ take id ] |> snd |> List.isEmpty

    let all expected kind lines =
        [ for id, act in lines do
              test $"{id}: {act}" { Expect.equal (leaves [ order owner kind act ] [] id) expected "" } ]

    testList
        "LetGo in a fight (#399)"
        [ testList
              "a plain blow: it stays"
              (all
                  false
                  blow
                  [ "sword", "Mira strikes at the man with her shortsword."
                    "bow", "Mira fires a longbow arrow at the archer."
                    "bow", "Mira looses an arrow at the archer."
                    "sword", "Mira swings her two-handed sword."
                    "sword", "Mira strikes with her handaxe."
                    "sword", "Mira keeps attacking the thug." ])
          testList
              "the hero lets go of it, or may do: it leaves"
              (all
                  true
                  blow
                  [ "knife", "Mira hurls her dagger at the bandit."
                    "knife", "Mira draws her dagger and throws it at the bandit."
                    "knife", "Mira lunges and lobs the dagger at him."
                    "knife", "Mira attacks by launching at the wolf her dagger."
                    "knife", "Mira whips her dagger through the air at the wolf."
                    "sword", "Mira strikes once and drops the sword."
                    "hammer", "Mira swings with both hands her warhammer." ])
          testList
              "no blow: the page judges it, as before"
              (all
                  true
                  (Dodge "")
                  [ "sword", "Mira lays down her weapons and yields."
                    "bow", "Mira hands Tam her longbow."
                    "sword", "Mira sees to it that he gets her shortsword." ])

          test "with a second order, no order, or a page that tells of the loss, it leaves" {
              let strike = order owner blow "Mira strikes at the man with her shortsword."
              let shove = order owner (Dodge "") "Mira steps back."
              let tams = order (CharacterId "old-tam") blow "Tam throws his sword away."
              Expect.isTrue (leaves [ strike; shove ] [] "sword") "not only a blow"
              Expect.isTrue (leaves [ tams ] [] "sword") "she has no order"
              Expect.isFalse (leaves [ strike; tams ] [] "sword") "Tam's own order says nothing of hers"

              Expect.isTrue (leaves [ strike ] [ "Mira falls. Her shortsword slips from her grip." ] "sword") "told"

              Expect.isFalse
                  (leaves [ strike ] [ "Mira strikes with her shortsword. The man falls." ] "sword")
                  "not of the sword"

              Expect.isTrue (leaves [ strike ] [] "ledger") "no weapon: judged elsewhere"
          } ]
