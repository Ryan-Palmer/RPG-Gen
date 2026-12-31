/// What the heroes use up of the packs from their kits (docs/design/pack-counts.md).
module RPGGen.Core.Tests.PacksTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private pack = ItemId "pack"

/// Bram has the pack, Mira is beside him.
let private kitted name =
    let item: Item =
        { Id = pack
          Name = name
          Description = ""
          Kind = Gear
          Holder = HeldBy bram
          Quantity = 1
          Tags = Set.empty }

    Evolve.fold world [ ItemCreated item ]

let private act actor intent : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = NoRoll "" }

let private spent name (input: string) = Packs.usedUp (kitted name) input [ act bram input ] []

/// The world after so many of a thing have gone.
let private without name thing count = Evolve.fold (kitted name) [ PackUsed(pack, thing, count) ]

[<Tests>]
let tests =
    testList
        "what leaves a pack"
        [ test "the words use a thing up" {
              for name, input, thing, count in
                  [ "Dungeoneer's Pack", "Bram throws a flask of oil at the wolf.", "oil", 1
                    "Dungeoneer's Pack", "Bram tries to throw a flask of oil at the wolf.", "oil", 1
                    "Burglar's Pack", "Bram pours two flasks of oil over the stairs.", "oil", 2
                    "Dungeoneer's Pack", "Bram scatters the caltrops behind them.", "caltrops", 1
                    "Burglar's Pack", "Bram drops his ball bearings on the stair.", "ball bearings", 1
                    "Explorer's Pack", "We light a torch and start down the stair.", "torches", 1
                    "Burglar's Pack", "Bram lights three candles.", "candles", 3
                    "Explorer's Pack", "We eat two of the rations and sleep.", "rations", 2
                    "Priest's Pack", "Bram splashes the holy water over the dead man.", "holy water", 1
                    "Scholar's Pack", "Bram writes a note on a sheet of parchment.", "parchment", 1 ] do
                  Expect.equal (spent name input) [ PackUsed(pack, thing, count) ] input
          }

          test "other words use nothing up" {
              for input in
                  [ "Bram holds the torch high."
                    "Bram reads the map by the light of a torch."
                    "Bram searches his belt for a light source like a torch."
                    "Bram casts light or holds up a torch."
                    "Bram does not light a torch."
                    "Bram wants to throw a flask of oil at it."
                    "Bram says, \"I throw oil at wolves.\""
                    "Do we light a torch?"
                    "Bram throws a stone at the oil."
                    "Bram throws the oil lamp at the wolf."
                    "Bram counts the rations." ] do
                  Expect.equal (spent "Dungeoneer's Pack" input) [] input
          }

          test "an act that was not played, or is another's, uses nothing up" {
              let world = kitted "Dungeoneer's Pack"
              let line = "Bram throws a flask of oil at the wolf."

              let stopped =
                  { act bram line with
                      Kind = Impossible "no" }

              Expect.equal (Packs.usedUp world line [ stopped ] []) [] "not possible"
              Expect.equal (Packs.usedUp world line [ act bram line ] [ Refused(bram, "no") ]) [] "refused"
              let theirs = "The bandit throws a flask of oil at the door."
              Expect.equal (Packs.usedUp world theirs [ act bram "Bram ducks" ] []) [] "not a hero's"
          }

          test "a comrade's pack serves, and no more goes than it has" {
              let world = kitted "Dungeoneer's Pack"
              let line = "Mira throws five flasks of oil at the wolf."
              Expect.equal (Packs.usedUp world line [ act mira line ] []) [ PackUsed(pack, "oil", 2) ] "Bram's"
          }

          test "what is left is told, and what is gone is not" {
              let told name thing count = Packs.told (without name thing count) (kitted name).Items[pack]

              Expect.contains (told "Explorer's Pack" "torches" 0) "10 torches" "new"
              Expect.contains (told "Explorer's Pack" "oil" 1) "oil (1 flask)" "one left"
              Expect.isFalse (told "Dungeoneer's Pack" "caltrops" 1 |> List.contains "caltrops") "gone"
              let spent = without "Explorer's Pack" "oil" 2
              Expect.stringContains (Packs.toldUse spent pack "oil" 1) "1 of the oil used up, 0 left" "the page"
          }

          test "what is used up cannot be used again, and the rest can" {
              let line = "Bram throws a flask of oil at the wolf."

              let ruled world = Objects.checkAction "" world world.Characters[bram] line (act bram line) None

              Expect.equal (ruled (without "Dungeoneer's Pack" "oil" 1)) None "one left"
              Expect.isSome (ruled (without "Dungeoneer's Pack" "oil" 2)) "none left"
          }

          test "the last torch is in hand while it burns" {
              let item = (kitted "Explorer's Pack").Items[pack]
              let world = without "Explorer's Pack" "torches" 10
              Expect.isTrue (Objects.packHolds world item "torch") "burning"
              let later = Evolve.fold world [ TimeAdvanced 61 ]
              Expect.isFalse (Objects.packHolds later item "torch") "burnt out"
          } ]
