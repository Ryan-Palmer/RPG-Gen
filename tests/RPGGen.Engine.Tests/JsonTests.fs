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

          test "stored ops in shapes the schema no longer offers still read and write the same (#131)" {
              // Refused first attempts as stored: the place, MoveCharacter and MoveParty lines are from `20261210-103242-t1-dev-new`
              // pages.jsonl; the quest line is made up (no run holds one).
              for line in
                  [ """{"UpdateDescription":{"target":{"Location":{"id":"cliff-foot"}},"text":"The ledge is narrow."}}"""
                    """{"UpdateDescription":{"target":{"Quest":{"id":"find-the-bell"}},"text":"Find it."}}"""
                    """{"MoveCharacter":{"who":"fenn","toward":"here"}}"""
                    """{"MoveParty":{"toward":"saint-orla-s-steps"}}""" ] do
                  match Json.deserialize<Op> line with
                  | Ok op -> Expect.equal (Json.serialize op) line "the same JSON"
                  | Error error -> failtestf "%s: %s" line error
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

              Expect.stringStarts
                  json
                  """{"CreateItem":{"Name":"Rope","Description":"Hempen, 50 feet","Category":"Gear","""
                  json
          }

          test "a picture line and its PictureReady event have one shape (the page reads payload[\"PictureReady\"])" {
              let picture: Store.Picture =
                  { Number = 3
                    Image = "pages/3.png"
                    ImagePrompt = "A wide shot."
                    Timings = Map [ "picture", 15.5 ] }

              let line =
                  """{"Number":3,"Image":"pages/3.png","ImagePrompt":"A wide shot.","Timings":{"picture":15.5}}"""

              Expect.equal (Json.serialize picture) line "the pictures.jsonl line"
              Expect.equal (Json.deserialize<Store.Picture> line) (Ok picture) "reads back"

              Expect.equal
                  (Json.serialize (Pipeline.PictureReady picture))
                  $"""{{"PictureReady":{line}}}"""
                  "the event: the line, unwrapped"
          }

          test "a missing option field reads as None (new fields never break old logs)" {
              let json =
                  """{"Name":"Old Tam","Concept":"ferryman","Visual":"v","Description":"d","Attitude":"Friendly","Place":"here","Carrying":[]}"""

              let character = Expect.wantOk (Json.deserialize<NewCharacter> json) "an old character reads"
              Expect.equal character.StatBlock None "StatBlock missing -> None"

              let header =
                  """{"LogVersion":1,"Id":"s","Title":"t","Seed":18446744073709551615,"Created":"2026-12-07T00:00:00+00:00"}"""

              Expect.isOk (Json.deserialize<StoryHeader> header) "max uint64 seed"
          }

          // The combat log shape (#95). Later combat tickets write these into stories, so the shape is pinned here.
          test "combat events, roll results and a round page have a fixed JSON shape" {
              let mira = CharacterId "mira"
              let wolf = CharacterId "wolf"

              let pinned (value: 'T) (json: string) =
                  Expect.equal (Json.serialize value) json (sprintf "%A" value)
                  Expect.equal (Json.deserialize<'T> json) (Ok value) json

              let fight =
                  { Round = 1
                    Order =
                      [ { Id = mira
                          Side = PartySide
                          Initiative = 18
                          Zone = None }
                        { Id = wolf
                          Side = FoeSide
                          Initiative = 12
                          Zone = Some Near } ]
                    Timers =
                      [ { Who = wolf
                          Condition = Prone
                          EndsAfterRound = 2 } ]
                    StartedOnPage = 3 }

              pinned
                  (FightBegan fight)
                  """{"FightBegan":{"Round":1,"Order":[{"Id":"mira","Side":"PartySide","Initiative":18},{"Id":"wolf","Side":"FoeSide","Initiative":12,"Zone":"Near"}],"Timers":[{"Who":"wolf","Condition":"Prone","EndsAfterRound":2}],"StartedOnPage":3}}"""

              // Logs written before #26 kept the tally in the fight: the field is ignored on reading.
              Expect.equal
                  (Json.deserialize<Event>
                      """{"FightBegan":{"Round":1,"Order":[{"Id":"mira","Side":"PartySide","Initiative":18},{"Id":"wolf","Side":"FoeSide","Initiative":12,"Zone":"Near"}],"Timers":[{"Who":"wolf","Condition":"Prone","EndsAfterRound":2}],"DeathSaves":{"bram":{"Successes":1,"Failures":0}},"StartedOnPage":3}}""")
                  (Ok(FightBegan fight))
                  "an old FightBegan still reads"

              pinned (CombatantLeft(wolf, LeftHow.Fled)) """{"CombatantLeft":{"who":"wolf","how":"Fled"}}"""

              pinned
                  (DeathSaveRolled(mira, { Successes = 0; Failures = 2 }))
                  """{"DeathSaveRolled":{"who":"mira","tally":{"Successes":0,"Failures":2}}}"""

              pinned (FightEnded FightEnd.Won) """{"FightEnded":{"ending":"Won"}}"""

              let roll =
                  { Faces = [ 9 ]
                    Kept = 9
                    Modifier = 2
                    Total = 11
                    Advantage = Normal }

              pinned
                  (Initiative([ wolf; CharacterId "wolf-2" ], roll, 11))
                  """{"Initiative":{"who":["wolf","wolf-2"],"roll":{"Faces":[9],"Kept":9,"Modifier":2,"Total":11,"Advantage":"Normal"},"total":11}}"""

              pinned (Skipped(mira, "down")) """{"Skipped":{"who":"mira","reason":"down"}}"""
              pinned (Closed(wolf, mira, Close)) """{"Closed":{"who":"wolf","toward":"mira","zone":"Close"}}"""

              let page =
                  { Number = 4
                    Input = "we fight"
                    Actions = []
                    Rolls = [ Skipped(mira, "down") ]
                    Round = Some 2
                    Defaulted = Some [ CharacterId "bram" ]
                    Requested = []
                    Rejected = []
                    Repaired = false
                    Asides = None
                    ChapterTitle = None
                    FirstOps = None
                    FirstRejected = None
                    Events = [ RoundBegan 3 ]
                    Beat = ""
                    Summary = ""
                    Narration = ""
                    Shot = None
                    ImagePrompt = None
                    Image = None
                    Audio = None
                    Timings = Map.empty }

              pinned
                  page
                  """{"Number":4,"Input":"we fight","Actions":[],"Rolls":[{"Skipped":{"who":"mira","reason":"down"}}],"Round":2,"Defaulted":["bram"],"Requested":[],"Rejected":[],"Repaired":false,"Events":[{"RoundBegan":{"round":3}}],"Beat":"","Summary":"","Narration":"","Timings":{}}"""
          } ]
