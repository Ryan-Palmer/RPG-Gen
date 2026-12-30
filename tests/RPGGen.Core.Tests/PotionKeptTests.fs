/// A hero's healing potion is used only when the player wants it (#585, docs/design/potion-kept.md).
module RPGGen.Core.Tests.PotionKeptTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId = CharacterId "mira", CharacterId "bram"
let private potionId = ItemId "potion-of-healing"

let private bottle destination =
    CreateItem
        { Name = "Potion of Healing"
          Description = "a red bottle"
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination destination
          Quantity = 1 }

/// Mira lies dying, and Bram has a potion.
let private fallen =
    let held = fst (apply world [ bottle "bram" ])

    { held with
        Characters =
            held.Characters.Add(
                miraId,
                { held.Characters[miraId] with
                    Hp =
                        { held.Characters[miraId].Hp with
                            Current = 0 }
                    Life = Down }
            ) }

let private poured = Heal(miraId, "Bram uses a potion of healing on Mira", Light)
let private handed = TransferItem(potionId, Destination "mira")
let private emptied = DestroyItem(potionId, "drunk")

let private judge unwanted ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage fallen [] with
                        Unwanted = unwanted } }

    Decide.applyInOrder context fallen ops

[<Tests>]
let tests =
    testList
        "a potion nobody asked for (#585)"
        [ test "asked about only when a potion of the heroes' own heals one of them" {
              let asked world ops = PotionKept.asked world "Bram waits." ops |> List.map _.Id

              Expect.equal (asked fallen [ poured ]) [ miraId ] "poured"
              Expect.equal (asked fallen [ handed; poured; emptied ]) [ miraId ] "handed over first, once"
              Expect.isEmpty (asked fallen [ handed ]) "only handed over"
              Expect.isEmpty (asked fallen [ emptied ]) "poured away"
              Expect.isEmpty (asked fallen [ Heal(miraId, "Cure Wounds", Light) ]) "a spell"
              Expect.isEmpty (asked world [ poured ]) "they hold none"

              Expect.isEmpty
                  (asked fallen [ Heal(miraId, "Old Tam gives her his own healing potion", Light) ])
                  "somebody else's"
          }

          test "the cure is refused with the potion, and the rest stands" {
              let why = PotionKept.reason "Mira"
              let fact = SetFact("tide", "rising")
              let applied = judge (Some why) [ fact; handed; poured; emptied ]

              Expect.equal (applied.Rejected |> List.map _.Op) [ handed; poured; emptied ] "all of it"
              Expect.equal (applied.Rejected |> List.collect _.Errors |> List.distinct) [ why ] "why"
              Expect.equal applied.World.Items[potionId].Holder (HeldBy bramId) "Bram keeps it"
              Expect.equal applied.World.Characters[miraId].Hp.Current 0 "she lies there"
              Expect.isTrue (applied.World.Facts.ContainsKey "tide") "the fact"

              Expect.isFalse
                  ((judge (Some why) [ Heal(bramId, "Second Wind", Light) ]).Rejected
                   |> List.exists (_.Errors >> List.contains why))
                  "another cure is not this rule's"
          }

          test "a healer who is there, by the words, is not asked about" {
              Expect.isEmpty (PotionKept.asked fallen "Tam, help her!" [ poured ]) "Old Tam is named"
          }

          test "a potion that is only handed over stands, whatever the question said" {
              let applied = judge (Some(PotionKept.reason "Mira")) [ handed ]

              Expect.isFalse
                  (applied.Rejected |> List.exists (_.Errors >> List.contains (PotionKept.reason "Mira")))
                  "nothing is lost by it"
          }

          test "a potion given to a friend needs no roll, whatever the plan says (#609)" {
              let act kind intent =
                  { Actor = bramId
                    Intent = intent
                    Kind = Check("to save her", kind, Medium, Normal, None) }

              let isRolled world kind intent = (Mechanics.settlePouring world [ act kind intent ]).Head.Kind.IsCheck
              let pours = "tries to pour a healing potion into Mira's mouth"
              Expect.isFalse (isRolled fallen (SkillCheck Medicine) pours) "Medicine"
              Expect.isFalse (isRolled fallen (AbilityCheck Wisdom) pours) "Wisdom"

              for words in
                  [ "Bram attempts to administer the healing potion to the unconscious Mira."
                    "tries to stabilize Mira with a healing potion"
                    "Bram kneels down and uses a potion to stop Mira's bleeding."
                    "Bram opens the potion and carefully feeds it to Mira"
                    "gives Mira the potion before she bleeds out" ] do
                  Expect.isFalse (isRolled fallen (SkillCheck Medicine) words) words

              for words in
                  [ "binds Mira's wounds"
                    "puts the potion away and binds Mira's wounds"
                    "leaves the potion in his pack and tends Mira"
                    "gives Mira water and saves the potion for later"
                    "brews a healing potion from the herbs"
                    "helps his unconscious friend drink the healing potion"
                    "studies Mira to learn what was in the potion" ] do
                  Expect.isTrue (isRolled fallen (SkillCheck Medicine) words) words

              let attack =
                  { act (SkillCheck Medicine) "swings" with
                      Kind = Attack(miraId, None) }

              Expect.isTrue
                  (Mechanics.settlePouring fallen [ act (SkillCheck Medicine) pours; attack ]).Head.Kind.IsCheck
                  "a fight begins, and a check may save her in its first round"

              Expect.isTrue
                  (isRolled fallen (SkillCheck Medicine) "tends Mira without using the potion")
                  "it stays shut"

              Expect.isTrue
                  (isRolled fallen (SkillCheck Investigation) "searches the pack for a healing potion")
                  "a search"

              Expect.isTrue
                  (isRolled fallen (SkillCheck SleightOfHand) "lifts a healing potion off the priest")
                  "a theft"

              let bare = Evolve.fold fallen [ ItemDestroyed(ItemId "potion-of-healing", "drunk") ]
              Expect.isTrue (isRolled bare (SkillCheck Medicine) pours) "nobody has one"
          }

          test "a potion that is wanted heals" {
              let applied = judge None [ poured ]
              Expect.isEmpty applied.Rejected "nothing refused"
              Expect.isGreaterThan applied.World.Characters[miraId].Hp.Current 0 "she wakes"
          }

          test "the question that asks what heals a hero leaves the heroes' own potion to this one" {
              Expect.isNone (FirstAid.asked fallen "Mira is fine" [] poured) "their potion"
              Expect.isSome (FirstAid.asked world "Mira is fine" [] poured) "they hold none"
          } ]
