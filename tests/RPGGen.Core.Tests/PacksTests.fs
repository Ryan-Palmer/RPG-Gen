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
                    "Dungeoneer's Pack", "Bram scatters some caltrops behind them.", "caltrops", 1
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

          test "what is here, was found or bought, or goes back in the pack is no loss, and no empty pack forbids it" {
              for name, thing, input in
                  [ "Explorer's Pack", "torches", "Bram lights a torch on the wall."
                    "Explorer's Pack", "torches", "Bram lights one of the torches on the wall."
                    "Explorer's Pack", "torches", "Bram lights a torch in the sconce by the door."
                    "Explorer's Pack", "torches", "Bram lights all the torches in the hall."
                    "Explorer's Pack", "torches", "Bram lights a torch he found in the guardroom."
                    "Explorer's Pack", "torches", "Bram lights a torch taken from the guardroom."
                    "Explorer's Pack", "torches", "Bram lights a torch lying on the floor."
                    "Explorer's Pack", "torches", "Bram buys three torches and lights a torch."
                    "Explorer's Pack", "torches", "Bram makes a torch out of a branch and lights the torch."
                    "Burglar's Pack", "candles", "Bram lights a candle at the altar for his mother."
                    "Explorer's Pack", "rations", "We share the rations we found."
                    "Explorer's Pack", "oil", "Bram throws the oil the smith gave him."
                    "Explorer's Pack", "oil", "Bram buys a flask of oil and throws oil at the door."
                    "Explorer's Pack", "oil", "Bram pours the oil out of the lamp."
                    "Explorer's Pack", "oil", "Bram empties the oil barrel."
                    "Explorer's Pack", "oil", "If the wolf comes near, Bram throws oil at it."
                    "Dungeoneer's Pack", "caltrops", "Bram drops the caltrops back in his pack."
                    "Burglar's Pack", "ball bearings", "Bram drops the ball bearings into Mira's hand."
                    "Burglar's Pack", "ball bearings", "Bram rolls a ball bearing down the stair to test the slope."
                    "Burglar's Pack", "ball bearings", "Bram drops three ball bearings down the well."
                    "Priest's Pack", "holy water", "Bram sprinkles the holy water of the font on his head."
                    "Scholar's Pack", "parchment", "Bram writes his name on the parchment." ] do
                  Expect.equal (spent name input) [] input
                  let world = Evolve.fold (without name thing 10) [ TimeAdvanced 90 ]
                  Expect.equal (Packs.refusal world world.Characters[bram] input (act bram input)) None input
          }

          test "with no torch or food left they still go on, and are told of it" {
              let empty =
                  Evolve.fold
                      (without "Explorer's Pack" "torches" 10)
                      [ PackUsed(pack, "rations", 10); TimeAdvanced 90 ]

              let refused line = Packs.refusal empty empty.Characters[bram] line (act bram line)

              for line, thing in
                  [ "We light a torch and start down the stair.", "torches"
                    "We light a torch. We go down.", "torches"
                    "We wait until dark, then light a torch.", "torches"
                    "We eat our rations and sleep.", "rations" ] do
                  Expect.equal (refused line) None line
                  Expect.equal (Packs.lacking empty line [ act bram line ]) [ thing ] line
                  Expect.equal (Packs.usedUp empty line [ act bram line ] []) [] line

              for line in
                  [ "Bram lights a torch."
                    "Bram, quickly, lights a torch."
                    "Bram lights a torch and throws it at the wolf."
                    "Bram lights a torch and sets fire to the webs." ] do
                  Expect.isSome (refused line) line

              let full = kitted "Explorer's Pack"
              let line = "We light a torch and start down the stair."
              Expect.equal (Packs.lacking full line [ act bram line ]) [] "one is lit"
          }

          test "a full pack in a bag, or on the ground here, serves when the hero's own is empty" {
              let line = "Bram lights a torch."

              for holder in [ InContainer(ItemId "sack"); InLocation world.PartyLocation ] do
                  let empty = Evolve.fold (without "Explorer's Pack" "torches" 10) [ TimeAdvanced 90 ]

                  let sack =
                      { empty.Items[pack] with
                          Id = ItemId "sack"
                          Name = "Sack" }

                  let other =
                      { empty.Items[pack] with
                          Id = ItemId "other"
                          Holder = holder }

                  let now = Evolve.fold empty [ ItemCreated sack; ItemCreated other ]
                  Expect.equal (Packs.refusal now now.Characters[bram] line (act bram line)) None $"%A{holder}"

                  Expect.equal
                      (Packs.usedUp now line [ act bram line ] [])
                      [ PackUsed(other.Id, "torches", 1) ]
                      $"%A{holder}"
          }

          test "a lamp is no flask of oil" {
              let lamp =
                  { (kitted "Oil Lamp").Items[pack] with
                      Id = ItemId "lamp" }

              let world = Evolve.fold (kitted "Explorer's Pack") [ ItemCreated lamp ]
              let line = "Bram throws a flask of oil at the wolf."
              Expect.equal (Packs.usedUp world line [ act bram line ] []) [ PackUsed(pack, "oil", 1) ] "from the pack"
          }

          test "given away and taken back it holds what it held, and another one bought is full" {
              let tam = CharacterId "old-tam"
              let used = without "Explorer's Pack" "torches" 4
              let told world id = Packs.told world world.Items[id]
              let back = Evolve.fold used [ ItemTransferred(pack, HeldBy tam); ItemTransferred(pack, HeldBy bram) ]
              Expect.contains (told back pack) "6 torches" "lent"

              // Bought into the same stack, as the counter does it, and as a thing of its own.
              Expect.contains (told (Evolve.fold used [ QuantitySet(pack, 2) ]) pack) "16 torches" "one stack"

              let second =
                  { used.Items[pack] with
                      Id = ItemId "second" }

              let two = Evolve.fold used [ ItemCreated second; PackUsed(pack, "torches", 5) ]
              let line = "Bram lights three torches."

              Expect.equal
                  (Packs.usedUp two line [ act bram line ] [] |> List.sort)
                  [ PackUsed(pack, "torches", 1); PackUsed(second.Id, "torches", 2) ]
                  "the last of the one, then the other"
          }

          test "a companion lights their own torch, and a hero without a pack one of theirs" {
              let tam = CharacterId "old-tam"

              // One of the guard: they join with a pack of their own.
              let world =
                  { world with
                      Characters =
                          world.Characters.Add(
                              tam,
                              { world.Characters[tam] with
                                  StatBlock = Some "guard" }
                          ) }

              let _, joined = apply world [ JoinParty(tam, "fighter") ]
              let world = Evolve.fold world joined
              let theirs = World.itemsHeldBy tam world |> List.find _.Name.EndsWith("Pack")
              Expect.contains world.Party tam "he has joined"

              for who, line in [ tam, "Old Tam lights a torch."; mira, "Mira lights a torch." ] do
                  Expect.equal (Packs.usedUp world line [ act who line ] []) [ PackUsed(theirs.Id, "torches", 1) ] line
          }

          test "taken out of the pack first, then used as \"it\" or \"them\", it is used up" {
              for name, input, thing, count in
                  [ "Dungeoneer's Pack",
                    "Bram takes both flasks of oil out of his pack, pours them into a ditch and lights them.",
                    "oil",
                    2
                    "Dungeoneer's Pack",
                    "Bram takes another flask of oil out of his pack and pours it on the fire.",
                    "oil",
                    1
                    "Burglar's Pack", "Bram pulls out three flasks of oil and throws one at the wolf.", "oil", 1
                    "Explorer's Pack", "Bram takes a torch from his pack and lights it.", "torches", 1
                    "Explorer's Pack", "Bram gets two rations out of his pack. He shares them with Mira.", "rations", 2
                    "Burglar's Pack", "Bram throws all his oil at the door.", "oil", 7 ] do
                  Expect.equal (spent name input) [ PackUsed(pack, thing, count) ] input

              for input in
                  [ "Bram takes a flask of oil out of his pack and holds it."
                    "Bram takes a torch from his pack and looks at the wall."
                    "Bram takes a torch from the wall and lights it."
                    "Bram takes out a flask of oil the smith gave him and throws it." ] do
                  Expect.equal (spent "Dungeoneer's Pack" input) [] input
          }

          test "a thing out of the pack is given by itself, and the pack stays" {
              for name, input, thing, count, made in
                  [ "Dungeoneer's Pack",
                    "Bram takes the caltrops out of his pack and hands them to Mira.",
                    "caltrops",
                    1,
                    "Caltrops"
                    "Dungeoneer's Pack", "Bram gives Mira two torches.", "torches", 2, "Torch"
                    "Dungeoneer's Pack", "Bram hands a flask of oil from his pack to Mira.", "oil", 1, "Oil"
                    "Explorer's Pack", "Bram gives his tinderbox to Mira.", "tinderbox", 1, "Tinderbox" ] do
                  let start = kitted name
                  let events = Packs.usedUp start input [ act bram input ] []
                  Expect.contains events (PackTaken(pack, thing, count)) input
                  let after = Evolve.fold start events
                  Expect.equal after.Items[pack].Holder (HeldBy bram) "the pack"
                  let theirs = World.itemsHeldBy mira after |> List.tryFind (fun item -> item.Name = made)
                  Expect.equal (theirs |> Option.map _.Quantity) (Some count) $"{input}: Mira has it"

              let start = kitted "Dungeoneer's Pack"
              let gave (line: string) = Evolve.fold start (Packs.usedUp start line [ act bram line ] [])
              let after = gave "Bram gives his rope to Mira."
              Expect.isFalse (Packs.told after after.Items[pack] |> List.contains "rope") "the rope has left the pack"

              let candle = "Bram takes a candle out of his pack, lights it and hands it to Mira."
              let events = Packs.usedUp (kitted "Burglar's Pack") candle [ act bram candle ] []

              Expect.equal
                  (events |> List.filter (fun event -> event.IsPackTaken || event.IsPackUsed))
                  [ PackTaken(pack, "candles", 1) ]
                  "one candle"

              let sold = gave "Bram sells his rope."
              Expect.exists (World.itemsHeldBy bram sold) (fun item -> item.Name = "Rope") "to sell"

              // Somebody else may say no, or pay for it: it is in his hand, for the answer to move.
              let after = gave "Bram gives Old Tam a torch."
              Expect.exists (World.itemsHeldBy bram after) (fun item -> item.Name = "Torch") "in his hand"

              for input in
                  [ "Bram gives his pack to Mira."
                    "Bram gives the rope a tug."
                    "Bram gives Mira the torch he found."
                    "Bram hands Mira the end of the rope." ] do
                  Expect.equal (spent "Dungeoneer's Pack" input) [] input
          }

          test "what the pack has no more is not given, though a comrade has one" {
              let line = "Bram takes the caltrops out of his pack again and hands them to Mira."
              let empty = without "Dungeoneer's Pack" "caltrops" 1

              let hers =
                  { empty.Items[pack] with
                      Id = ItemId "hers"
                      Holder = HeldBy mira }

              for world in [ empty; Evolve.fold empty [ ItemCreated hers ] ] do
                  let why = Objects.checkAction "" world world.Characters[bram] line (act bram line) None
                  Expect.equal why (Some "Bram has no caltrops left") "refused"
                  Expect.equal (Packs.usedUp world line [ act bram line ] []) [] "and nothing goes"

              let gathered = "Bram gathers up the caltrops and hands them to Mira."
              Expect.equal (Packs.refusal empty empty.Characters[bram] gathered (act bram gathered)) None "picked up"
              let after = Evolve.fold empty (Packs.usedUp empty gathered [ act bram gathered ] [])
              Expect.exists (World.itemsHeldBy mira after) (fun item -> item.Name = "Caltrops") "Mira has them"
              Expect.isFalse (Packs.holds after after.Items[pack] |> List.contains "caltrops") "and the pack has not"
          }

          test "the hero's own goes before a comrade's loose one" {
              let loose =
                  { (kitted "Oil").Items[pack] with
                      Id = ItemId "flask"
                      Holder = HeldBy mira }

              let world = Evolve.fold (kitted "Dungeoneer's Pack") [ ItemCreated loose ]
              let line = "Bram throws a flask of oil at the wolf."
              Expect.equal (Packs.usedUp world line [ act bram line ] []) [ PackUsed(pack, "oil", 1) ] "his"
          }

          test "the answer never moves the pack for a thing in it, and never writes over the pack" {
              let start = kitted "Dungeoneer's Pack"
              let line = "Bram gives Old Tam the caltrops from his pack."
              let world = Evolve.fold start (Packs.usedUp start line [ act bram line ] [])
              let made = World.itemsHeldBy bram world |> List.find (fun item -> item.Name = "Caltrops")
              let toTam = Destination "old-tam"
              let settle world line ops = Packs.keepPacks world [] line ops
              let kept, left = settle world line [ TransferItem(pack, toTam) ]
              Expect.equal kept [ TransferItem(made.Id, toTam) ] "the caltrops go"
              Expect.isEmpty left "in the pack's place"

              let kept, left = settle world line [ TransferItem(made.Id, toTam); TransferItem(pack, toTam) ]
              Expect.equal kept [ TransferItem(made.Id, toTam) ] "once"
              Expect.equal left.Length 1 "not the pack"

              let kept, left = settle start "Bram gives Old Tam his pack." [ TransferItem(pack, toTam) ]
              Expect.equal (kept.Length, left.Length) (1, 0) "the pack itself"

              let kept, left =
                  settle start "Bram gives Old Tam all he has, his rope too." [ TransferItem(pack, toTam) ]

              Expect.equal (kept.Length, left.Length) (1, 0) "everything"
              let written = UpdateDescription(EntityRef.Item pack, "contains 9 torches")
              let kept, left = settle start line [ written ]
              Expect.equal (kept.Length, left.Length) (0, 1) "the count is code's"
              let after = Evolve.fold start [ DescriptionUpdated(EntityRef.Item pack, "contains 9 torches") ]
              Expect.equal after.Items[pack].Description "" "an older story's too"
          }

          test "/use without a name is for the hero who acted last, if they have the thing" {
              let hers =
                  { (kitted "Dungeoneer's Pack").Items[pack] with
                      Id = ItemId "hers"
                      Holder = HeldBy mira }

              let both = Evolve.fold (kitted "Dungeoneer's Pack") [ ItemCreated hers ]

              let doer last world line =
                  Commands.ofInputAfter last world line |> Option.map (Result.map (List.map _.Actor))

              Expect.equal (doer (Some mira) both "/use oil") (Some(Ok [ mira ])) "her own"
              Expect.equal (doer (Some mira) both "bram: /use oil") (Some(Ok [ bram ])) "the one named"
              let usual = Commands.ofInput both "/use oil"
              Expect.equal (Commands.ofInputAfter None both "/use oil") usual "nobody acted"
              let only = kitted "Dungeoneer's Pack"

              Expect.equal
                  (doer (Some mira) only "/use oil")
                  (Commands.ofInput only "/use oil" |> Option.map (Result.map (List.map _.Actor)))
                  "she has none"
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

              Expect.stringContains
                  (Packs.toldUse "used up" spent pack "oil" 1)
                  "1 of the oil used up, 0 left"
                  "the page"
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
