/// Slips in the Resolver's answer that code mends (docs/design/rehearsal-small.md).
module RPGGen.Core.Tests.AnswerSlipsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private item name place =
    CreateItem
        { Name = name
          Description = "A thing."
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination place
          Quantity = 1 }

let private person name place carrying =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.They
          Concept = "a merchant"
          Visual = "a stout figure behind a stall"
          Description = ""
          StatBlock = None
          Attitude = Friendly
          Place = Place place
          Carrying = carrying }

let private market enters =
    CreateLocation
        { Name = "The Market Square"
          Description = "Stalls under wet canvas."
          Visual = "stalls in the mist"
          ConnectTo = Some(Place "here")
          WayThere = "through the archway"
          WayBack = "through the archway"
          PartyEntersNow = enters }

let private foe name place attitude =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.They
          Concept = "a fanatic"
          Visual = "a hooded figure"
          Description = ""
          StatBlock = Some "bandit"
          Attitude = attitude
          Place = Place place
          Carrying = [] }

/// The world with a lane two ways from where the party stands, and its id.
let private awayFrom () =
    let lane =
        { Name = "Gallows Lane"
          Description = "A narrow lane."
          Visual = "a narrow lane"
          ConnectTo = Some(Place "here")
          WayThere = "down the lane"
          WayBack = "back up the lane"
          PartyEntersNow = false }

    let made, _, rejected = Decide.applyOps (ctx []) world [ CreateLocation lane ]
    Expect.isEmpty rejected "the lane is made"
    made, "gallows-lane"

let private fought (world: World) ops =
    let after, _, rejected = Decide.applyOps (ctx []) world ops
    Expect.isEmpty rejected "the rules take it all"
    after

let private here = Id.location world.PartyLocation

let private after ops =
    let after, _, rejected = Decide.applyOps (ctx []) world (AnswerSlips.mend world ops)
    Expect.isEmpty rejected "the rules take it all"
    after

let private whereIs name (world: World) = world.Characters.Values |> Seq.find (fun one -> one.Name = name) |> _.Location

[<Tests>]
let tests =
    testList
        "slips in the answer"
        [ test "somebody found in a new place is there, whatever place the answer names, and in whatever order" {
              for ops in
                  [ [ market true; person "Vendor" here [] ]
                    [ person "Vendor" here []; market true ]
                    [ person "Vendor" "here" []; market true ] ] do
                  let after = after ops
                  Expect.notEqual after.PartyLocation world.PartyLocation "the party has gone in"
                  Expect.equal (whereIs "Vendor" after) after.PartyLocation "they stand where the party stands"
          }

          test "who was there, or stands on a way that goes on or back, is not moved" {
              let stays ops why = Expect.equal (AnswerSlips.mend world ops) ops why
              stays [ market true; MoveParty world.PartyLocation; person "Vendor" here [] ] "the party came back"

              let tam =
                  { world.Characters[CharacterId "wolf"] with
                      Id = CharacterId "old-tam"
                      Name = "Old Tam"
                      Location = world.PartyLocation }

              let known = Evolve.fold world [ CharacterCreated tam ]
              let again = [ person "Old Tam" here []; market true ]
              Expect.equal (AnswerSlips.mend known again) again "he is there already, and the rules say so"
          }

          test "nobody is moved when the party stays, or goes to a place it knows" {
              let ops = [ person "Vendor" here []; market false ]
              Expect.equal (AnswerSlips.mend world ops) ops "a place that is only seen"

              let known =
                  match market true with
                  | CreateLocation spec ->
                      CreateLocation
                          { spec with
                              Name = world.Locations[world.PartyLocation].Name }
                  | other -> other

              let ops = [ person "Vendor" here []; known ]
              Expect.equal (AnswerSlips.mend world ops) ops "a place with an id that the answer could use"
          }

          // Page 66 of the evening of 31 December: they burst in on the page and were made two ways off.
          test "a foe made at a place that neither the words nor the beat name is here" {
              let away, lane = awayFrom ()

              let burst = [ market true; foe "Cultist" lane Hostile; foe "Cultist" lane Hostile ]

              let told = "Come and get us! Hooded figures surge in from the back kitchen."
              let mended = AnswerSlips.facing away told burst
              let after = fought away mended

              for one in after.Characters.Values |> Seq.filter (fun one -> one.Name.StartsWith "Cultist") do
                  Expect.equal one.Location after.PartyLocation "they stand where the party stands"

              Expect.equal (after.Characters.Values |> Seq.filter _.Name.StartsWith("Cultist") |> Seq.length) 2 "both"
          }

          test "a foe whom the page leaves elsewhere stays there" {
              let away, lane = awayFrom ()
              let place = lane
              let lurks = [ foe "Shadowy Wolf" place Hostile ]

              let stays world told ops why = Expect.equal (AnswerSlips.facing world told ops) ops why

              stays away "Something prowls in the direction of Gallows Lane." lurks "the beat names the place"
              stays away "We creep to the lane." lurks "and so do the words, by one of its words"
              stays away "" [ foe "Shadowy Wolf" place Indifferent ] "not hostile"
              stays away "" [ MoveParty(LocationId place); foe "Shadowy Wolf" place Hostile ] "the party goes on"
              stays away "" [ foe "Shadowy Wolf" "here" Hostile ] "here already"
              stays away "" [ foe "Shadowy Wolf" "nowhere-yet" Hostile ] "a place that this answer makes"

              stays away "He says they were seen on the lanes." lurks "a plural, in what somebody says"

              // A named person whom the story knows stays where the answer says (#356).
              let known =
                  Evolve.fold
                      away
                      [ CharacterCreated
                            { away.Characters[CharacterId "wolf"] with
                                Id = CharacterId "grimjaw"
                                Name = "Grimjaw" }
                        CharacterCreated
                            { away.Characters[CharacterId "wolf"] with
                                Id = CharacterId "cultist"
                                Name = "Cultist" } ]

              stays known "" [ foe "Grimjaw" place Hostile ] "known by that name"

              Expect.notEqual
                  (AnswerSlips.facing known "" [ foe "Cultist" place Hostile ])
                  [ foe "Cultist" place Hostile ]
                  "a kind of foe seen before comes in like a new one"
          }

          test "a name is no id, and neither is what somebody is hurt by" {
              let after = after [ person "Osgar" "here" [ "osgar-healer-kit" ]; item "the-vendor-stock" "here" ]
              let names = after.Items.Values |> Seq.map _.Name |> Set.ofSeq
              Expect.isTrue (names.Contains "osgar healer kit") "what a new person carries"
              Expect.isTrue (names.Contains "the vendor stock") "a thing by itself"
              Expect.isTrue (after.Items.ContainsKey(ItemId "the-vendor-stock")) "the id is as it was"

              let mended = AnswerSlips.mend world [ Damage(CharacterId "bram", "high-wave-surge", Nuisance, Cold) ]

              Expect.equal
                  mended
                  [ Damage(CharacterId "bram", "high wave surge", Nuisance, Cold) ]
                  "the People page tells of it"

              for name in [ "Half-Plate"; "Salt-Warden"; "the tide-gate"; "rope" ] do
                  Expect.equal (AnswerSlips.words name) name "a name stays as it is written"
          }

          test "nobody carries a person, and no throat or gasp is a thing" {
              let carried names =
                  match AnswerSlips.mend world [ person "The Frantic Man" "here" names ] with
                  | [ CreateCharacter spec ] -> spec.Carrying
                  | other -> failtest $"{other}"

              Expect.equal
                  (carried [ "rope"; "the-frantic-man-throat"; "The Frantic Man"; "old-tam" ])
                  [ "rope" ]
                  "themselves, somebody by id, and their own throat"

              Expect.equal
                  (carried [ "Old Tam"; "mira"; "a man's voice in a jar"; "the frantic man's hat" ])
                  [ "Old Tam"; "mira"; "a man's voice in a jar"; "the frantic man's hat" ]
                  "a name in words may be a thing's too"

              let made ops = AnswerSlips.mend world ops |> List.filter _.IsCreateItem |> List.length
              Expect.equal (made [ item "Old Tam's Gasp" "here" ]) 0 "of somebody here"

              Expect.isEmpty
                  (AnswerSlips.mend
                      world
                      [ item "Old Tam's Gasp" "here"; TransferItem(ItemId "old-tam-s-gasp", Destination "mira") ])
                  "nor does it change hands"


              Expect.equal
                  (made [ person "The Frantic Man" "here" []; item "The Frantic Man's Gasp" "here" ])
                  0
                  "somebody new"

              Expect.equal (made [ item "Old Tam's Hat" "here"; item "The Saint's Voice" "here" ]) 2 "things"
          } ]
