module RPGGen.Engine.Tests.JsonTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let roundTrips<'T when 'T: equality> name =
    testPropertyWithConfig Arbs.config name (fun (value: 'T) ->
        let json = Json.serialize value
        Expect.equal (Json.deserialize<'T> json) (Ok value) json)

[<Tests>]
let tests =
    testList
        "json"
        [ roundTrips<Op> "every Op round-trips"
          roundTrips<Event> "every Event round-trips"
          roundTrips<Page> "a Page round-trips"
          roundTrips<StoryHeader> "the story header round-trips (uint64 seed)"
          roundTrips<World> "a World round-trips (maps keyed by ids and conditions)"

          test "fieldless cases are plain strings, ids are plain strings" {
              let json = Json.serialize (AddCondition(CharacterId "mira", Prone, None))
              Expect.equal json """{"AddCondition":{"who":"mira","condition":"Prone"}}""" ""
          }

          test "a case holding one record is unwrapped" {
              let json =
                  Json.serialize (
                      CreateItem
                          { Name = "Rope"
                            Description = "Hempen, 50 feet"
                            Category = ItemCategory.Gear
                            SrdKey = None
                            ValueCp = None
                            Destination = Destination "here"
                            Quantity = 1 }
                  )

              Expect.stringStarts json """{"CreateItem":{"Name":"Rope","Description":"Hempen, 50 feet","Category":"Gear",""" json
          }

          test "a picture line and its PictureReady event have one shape (the page reads payload[\"PictureReady\"])" {
              let picture: Store.Picture =
                  { Number = 3
                    Image = "pages/3.png"
                    ImagePrompt = "A wide shot."
                    Timings = Map [ "picture", 15.5 ] }

              let line = """{"Number":3,"Image":"pages/3.png","ImagePrompt":"A wide shot.","Timings":{"picture":15.5}}"""
              Expect.equal (Json.serialize picture) line "the pictures.jsonl line"
              Expect.equal (Json.deserialize<Store.Picture> line) (Ok picture) "reads back"
              Expect.equal (Json.serialize (Pipeline.PictureReady picture)) $"""{{"PictureReady":{line}}}""" "the event: the line, unwrapped"
          }

          test "a missing option field reads as None (new fields never break old logs)" {
              let json =
                  """{"Name":"Old Tam","Concept":"ferryman","Visual":"v","Description":"d","Attitude":"Friendly","Place":"here","Carrying":[]}"""

              let character = Expect.wantOk (Json.deserialize<NewCharacter> json) "an old character reads"
              Expect.equal character.StatBlock None "StatBlock missing -> None"

              let header =
                  """{"LogVersion":1,"Id":"s","Title":"t","Seed":18446744073709551615,"Created":"2026-12-07T00:00:00+00:00"}"""

              Expect.isOk (Json.deserialize<StoryHeader> header) "max uint64 seed"
          } ]
