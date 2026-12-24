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
          roundTrips<RulingAnswer> "every ruling answer round-trips (#181)"
          roundTrips<((CharacterId * string) * RulingAnswer) list> "the rulings span tag's answers round-trip (#181)"
          roundTrips<Event> "every Event round-trips"
          roundTrips<Page> "a Page round-trips"
          roundTrips<StoryHeader> "the story header round-trips (uint64 seed)"
          roundTrips<World> "a World round-trips (maps keyed by ids and conditions)"

          test "a character saved before companions reads as nobody who joined (#224)" {
              let mira = Samples.compass.Party.Head

              let created = Setup.newPc Evolve.empty mira (LocationId "here") |> Result.defaultValue [] |> List.head

              let json = Json.serialize created
              Expect.isFalse (json.Contains "Joined") "None is left out, so the line is as it was"
              Expect.equal (Json.deserialize<Event> json) (Ok created) "and missing reads as None"
          }

          test "a character saved before #311 reads as one whose pronouns nobody recorded, never as they" {
              let of' pronouns =
                  Setup.newPc
                      Evolve.empty
                      { Samples.compass.Party.Head with
                          Pronouns = pronouns }
                      (LocationId "here")
                  |> Result.defaultValue []
                  |> List.head

              let older = of' None
              Expect.isFalse ((Json.serialize older).Contains "Pronouns") "no field: the line is an older log's"
              Expect.equal (Json.deserialize<Event>(Json.serialize older)) (Ok older) "missing reads as None"
              let they = of' (Some Pronouns.They)
              Expect.stringContains (Json.serialize they) "\"Pronouns\":\"They\"" "a choice is written"
              Expect.equal (Json.deserialize<Event>(Json.serialize they)) (Ok they) "and read back"
          }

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
                  (Json.serialize (Shared.PictureReady picture))
                  $"""{{"PictureReady":{line}}}"""
                  "the event: the line, unwrapped"
          }

          test "the Interpreter's trace on a page reads back, and a page saved before it reads as None (#259)" {
              let trace =
                  { Answer =
                      [ { Actor = CharacterId "mira"
                          Intent = "Mira attacks"
                          Kind = Attack(CharacterId "old-tam", None) } ]
                    Guards =
                      [ { Guard = "refuseAbsent"
                          Asked = 1
                          Fired = 1 } ] }

              let json =
                  """{"Answer":[{"Actor":"mira","Intent":"Mira attacks","Kind":{"Attack":{"target":"old-tam"}}}],"Guards":[{"Guard":"refuseAbsent","Asked":1,"Fired":1}]}"""

              Expect.equal (Json.serialize trace) json "the trace's shape"
              Expect.equal (Json.deserialize<InterpreterTrace> json) (Ok trace) "reads back"

              let old =
                  """{"Number":1,"Input":"look","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Events":[],"Beat":"","Summary":"","Narration":"","Timings":{}}"""

              match Json.deserialize<Page> old with
              | Ok page -> Expect.isNone page.Interpreted "missing reads as None"
              | Error error -> failtest error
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

          test "a check is read by its one name or as it is stored, and always written as stored (#351)" {
              for name, check in Rules.checkNames do
                  Expect.equal (Json.deserialize<CheckKind> $"\"{name}\"") (Ok check) name
                  Expect.equal (Json.deserialize<CheckKind>(Json.serialize check)) (Ok check) $"{name}, stored"

              Expect.equal (Rules.checkNames |> List.map fst |> List.distinct |> List.length) 30 "every name once"

              Expect.equal
                  (Json.serialize (AbilityCheck Strength))
                  """{"AbilityCheck":{"ability":"Strength"}}"""
                  "the stored shape"

              Expect.isError (Json.deserialize<CheckKind> "\"Lockpicking\"") "no such check"

              let contest = """{"Contest":{"check":"Athletics","opponent":"wolf","opposing":"Strength"}}"""

              Expect.equal
                  (Json.deserialize<ActionKind> contest)
                  (Ok(Contest(SkillCheck Athletics, CharacterId "wolf", AbilityCheck Strength)))
                  "inside an action"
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
                    StartedOnPage = 3
                    Fled = None }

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

              // A fight's round timer carried to the clock (#142).
              pinned
                  (ConditionTimed(mira, Poisoned, GameTime 1062))
                  """{"ConditionTimed":{"who":"mira","condition":"Poisoned","until":1062}}"""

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
                    Counter = None
                    ChapterTitle = None
                    Chronicle = None
                    Plotted = None
                    Arced = None
                    Interpreted = None
                    Cast = None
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
