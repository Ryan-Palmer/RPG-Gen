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
