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
                    "Dungeoneer's Pack", "Bram throws one of his two flasks of oil at the wolf.", "oil", 1
                    "Explorer's Pack", "Bram lights one of his ten torches.", "torches", 1
                    "Explorer's Pack", "Bram lights a torch in the dark.", "torches", 1
                    "Explorer's Pack", "Bram lights the torch and goes in.", "torches", 1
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
                    "Bram counts the rations."
                    "Bram strikes the bandit holding the torch."
                    "Bram throws his cloak over the burning oil."
                    "Bram tosses the merchant a coin for the oil."
                    "Bram rolls past the caltrops and stabs the goblin."
                    "Bram lights the fire using his torch."
                    "Bram lights the torches on the wall."
                    "Bram lights the torch on the wall."
                    "Bram lights the torch again."
                    "Bram fills his lantern with oil from the barrel." ] do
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

          test "/use counts, and says no when none is left" {
              for said, thing in [ "oil", "oil"; "torch", "torches"; "caltrops", "caltrops" ] do
                  let world = kitted "Dungeoneer's Pack"

                  let action =
                      match Commands.parse world bram $"/use {said}" with
                      | Ok [ action ] -> action
                      | other -> failtestf "%s: %A" said other

                  Expect.equal
                      (Packs.usedUp world action.Intent [ action ] [])
                      [ PackUsed(pack, thing, 1) ]
                      action.Intent
          }

          test "a comrade's empty pack is empty for a hero without one, and light is still theirs" {
              let world =
                  Evolve.fold (without "Dungeoneer's Pack" "oil" 2) [ PackUsed(pack, "torches", 10); TimeAdvanced 90 ]

              let line = "Mira throws a flask of oil at the wolf."
              let check line words = Objects.checkAction "" world world.Characters[mira] line (act mira line) words
              Expect.isSome (check line None) "none left"
              Expect.equal (check "Mira holds her light high." (Some "her light")) None "her light"
          }

          test "nothing else is refused for what has gone" {
              for thing, input, count in
                  [ "caltrops", "Bram shoots the goblin caught in the caltrops.", 1
                    "caltrops", "Bram gathers up his caltrops.", 1
                    "torches", "Bram holds his torch high.", 10
                    "torches", "Bram lights the torch.", 10 ] do
                  let world = without "Dungeoneer's Pack" thing count
                  let wolf = CharacterId "wolf"

                  for kind in [ NoRoll ""; Attack(wolf, None) ] do
                      let order = { act bram input with Kind = kind }
                      let words = Some $"his {thing}"
                      Expect.equal (Objects.checkAction "" world world.Characters[bram] input order None) None input
                      Expect.equal (Objects.checkAction "" world world.Characters[bram] input order words) None input
          }

          test "a torch of the hero's own, in a bag too, goes before the pack's" {
              let sack =
                  { (kitted "Sack").Items[pack] with
                      Id = ItemId "sack" }

              let torch =
                  { sack with
                      Id = ItemId "torch"
                      Name = "Torch"
                      Holder = InContainer sack.Id }

              let world = Evolve.fold (without "Explorer's Pack" "torches" 10) [ ItemCreated sack; ItemCreated torch ]
              let line = "Bram lights a torch."
              Expect.equal (Packs.refusal world world.Characters[bram] line (act bram line)) None "not refused"
              Expect.equal (Packs.usedUp world line [ act bram line ] []) [] "nor counted"
          }

          test "scattered caltrops can be gathered up, once" {
              let line = "Bram gathers up the caltrops."
              let world = without "Dungeoneer's Pack" "caltrops" 1
              let back = Packs.usedUp world line [ act bram line ] []
              Expect.equal back [ PackUsed(pack, "caltrops", -1) ] "back"
              let after = Evolve.fold world back
              Expect.contains (Packs.told after after.Items[pack]) "caltrops" "told"
              Expect.equal (Packs.usedUp after line [ act bram line ] []) [] "none lies there"
          }

          test "the last torch can be lit again while it burns, and no new one can when it has burnt out" {
              let world = without "Explorer's Pack" "torches" 10
              let line = "Bram lights his torch."
              let refused world = Packs.refusal world world.Characters[bram] line (act bram line)
              Expect.equal (refused world) None "burning"
              Expect.isSome (refused (Evolve.fold world [ TimeAdvanced 61 ])) "burnt out"
          } ]
