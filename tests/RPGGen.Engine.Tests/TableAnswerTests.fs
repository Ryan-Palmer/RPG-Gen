/// The asker's schema and replies (#120): a reply written to the schema's shape reads back as the F# answer, so the
/// live model's JSON lands as the route expects (the fake engine builds F# values and never parses).
module RPGGen.Engine.Tests.TableAnswerTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    Setup.opening Samples.compass
    |> Result.map (Evolve.fold Evolve.empty)
    |> Result.defaultWith (fun errors -> failwithf "%A" errors)

[<Tests>]
let tests =
    testList
        "table answers (#120)"
        [ test "a told answer with every kind of new fact reads back" {
              let party = Id.character world.Party.Head

              let json =
                  """{"Reply":{"Told":{"Answer":"Half a day north.","NewFacts":[{"Fact":{"key":"tower-distance","value":"half a day"}},{"Lore":{"text":"the old kings sleep"}},{"Describe":{"target":{"Character":{"id":"PARTY"}},"text":"muddy to the knees"}}]}}}"""
                      .Replace("PARTY", party)

              let expected: Schema.TableReply =
                  { Reply =
                      Schema.Told
                          { Answer = "Half a day north."
                            NewFacts =
                              [ Ask.Fact("tower-distance", "half a day")
                                Ask.Lore "the old kings sleep"
                                Ask.Describe(Character world.Party.Head, "muddy to the knees") ] } }

              Expect.equal (Json.deserialize<Schema.TableReply> json) (Ok expected) "reads back"
          }

          test "a check reads back" {
              let json =
                  """{"Reply":{"NeedsCheck":{"Skill":"Insight","Answer":"You would have to watch him closely."}}}"""

              let expected: Schema.TableReply =
                  { Reply =
                      Schema.NeedsCheck
                          { Skill = Insight
                            Answer = "You would have to watch him closely." } }

              Expect.equal (Json.deserialize<Schema.TableReply> json) (Ok expected) "reads back"
          }

          test "the schema names what a reply uses, and only the party and what they see as ids" {
              let schema = Schema.tableReply world

              for name in
                  [ "\"Reply\""
                    "\"Told\""
                    "\"NewFacts\""
                    "\"Fact\""
                    "\"key\""
                    "\"Lore\""
                    "\"Describe\""
                    "\"target\""
                    "\"NeedsCheck\""
                    "\"Skill\"" ] do
                  Expect.stringContains schema name name

              let told = schema.Substring(schema.IndexOf "\"Told\"")

              Expect.isLessThan
                  (told.IndexOf "\"NewFacts\"")
                  (told.IndexOf "\"Answer\"")
                  "facts before the answer (#124)"

              Expect.stringContains schema $"\"{Id.character world.Party.Head}\"" "a party member"
              Expect.isFalse (schema.Contains "\"Location\"") "never a place"
              Expect.isFalse (schema.Contains(Id.location world.PartyLocation)) "no place id"
          } ]
