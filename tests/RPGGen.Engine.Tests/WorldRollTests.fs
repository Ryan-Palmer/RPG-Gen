/// Roll a world (#42): the world roller's schema and prompt. No model call: the live check of the wording is still to
/// come (DECISIONS, 9 Dec: unmeasured).
module RPGGen.Engine.Tests.WorldRollTests

open System.Text.Json.Nodes
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private parse (json: string) =
    match JsonNode.Parse json with
    | null -> failwith "null schema"
    | node -> node

let private schema = parse (Schema.worldChoice "a woodcut")
let private properties (node: JsonNode) = (nonNull node["properties"]).AsObject()
let private world = properties schema
let private party = nonNull world["Party"]
let private pcFields = properties (nonNull party["items"])

let private strings (node: JsonNode | null) =
    (nonNull node).AsArray() |> Seq.map (nonNull >> _.GetValue<string>()) |> Seq.toList

let private generic = parse (Schema.forType<Creation.WorldChoice> Schema.Ids.Empty)

[<Tests>]
let tests =
    testList
        "roll a world"
        [ test "the schema is WorldChoice's, every field required, in order" {
              Expect.equal
                  (strings schema["required"])
                  [ for field in Reflection.FSharpType.GetRecordFields typeof<Creation.WorldChoice> -> field.Name ]
                  "the world's fields"

              Expect.equal
                  (strings (nonNull party["items"]).["required"])
                  [ for field in Reflection.FSharpType.GetRecordFields typeof<Creation.PcChoice> -> field.Name ]
                  "a character's fields"

              Expect.equal (schema["additionalProperties"] |> nonNull |> _.GetValue<bool>()) false "closed"
          }

          test "the class is one the wizard offers, the art style is the one given, the party at most four" {
              Expect.equal (strings (nonNull pcFields["Class"]).["enum"]) Schema.worldClasses "the classes"

              Expect.equal
                  Schema.worldClasses
                  (Srd.classes |> List.map _.Key)
                  "all twelve SRD classes have a kit and a suggested array"

              Expect.equal (strings (nonNull world["ArtStyle"]).["enum"]) [ "a woodcut" ] "the art style"
              Expect.equal (party["maxItems"] |> nonNull |> _.GetValue<int>()) Creation.maxParty "the party's cap"
          }

          test "nothing else is narrowed: the rest is the generated schema" {
              let narrowed = parse (Schema.worldChoice "a woodcut")
              let generated = parse (Schema.forType<Creation.WorldChoice> Schema.Ids.Empty)

              let reset (node: JsonNode) =
                  let fields = properties node
                  fields["ArtStyle"] <- null
                  let partyNode = nonNull fields["Party"]
                  partyNode["maxItems"] <- null
                  (properties (nonNull partyNode["items"]))["Class"] <- null
                  node.ToJsonString()

              Expect.equal (reset narrowed) (reset generated) "the same apart from the three narrowings"

              Expect.equal
                  ((properties generic)["Title"] |> nonNull |> _.ToJsonString())
                  """{"type":"string"}"""
                  "text stays text"

              Expect.equal
                  (strings (nonNull pcFields["Plus2"]).["enum"])
                  [ "Strength"; "Dexterity"; "Constitution"; "Intelligence"; "Wisdom"; "Charisma" ]
                  "abilities by name"
          }

          test "a reply in the schema's shape reads back" {
              let reply =
                  """{"Title":"T","Genre":"G","Tone":"","Magic":"","Limits":"","ArtStyle":"a woodcut","Place":"Gull Steps","PlaceDescription":"D","PlaceLooks":"L","Weather":"","StartHour":21,"Party":[{"Name":"Nell","Pronouns":"They","Concept":"c","Looks":"l","Class":"rogue","Array":{"Str":12,"Dex":15,"Con":13,"Int":14,"Wis":10,"Cha":8},"Plus2":"Dexterity","Plus1":"Intelligence","Skills":["Stealth","SleightOfHand","Acrobatics","Perception"],"Expertise":["Stealth","SleightOfHand"]}]}"""

              match Json.deserialize<Creation.WorldChoice> reply with
              | Ok choice ->
                  Expect.equal choice.StartHour 21 "the hour"

                  Expect.equal
                      choice.Party.Head.Skills
                      [ Stealth; SleightOfHand; Acrobatics; Perception ]
                      "skills by name"

                  Expect.equal choice.Party.Head.Plus2 Dexterity "the +2"
                  Expect.isOk (Creation.opening choice) "and Core takes it"
              | Error error -> failtest error
          }

          test
              "the system prompt carries Core's rules: every class, its skills and count, expertise, the array, the limits" {
              let prompt = TablePrompts.worldRoller
              Expect.stringContains prompt "15, 14, 13, 12, 10, 8" "the Standard Array"
              Expect.stringContains prompt $"at most {Creation.maxTitle} characters" "the title's limit"
              Expect.stringContains prompt $"at most {Creation.maxName} characters" "the names' limit"
              Expect.stringContains prompt $"1 to {Creation.maxParty} characters" "the party's size"

              for data in Srd.classes do
                  let suggested = (Creation.suggested data.Key).Value
                  let line = prompt.Split('\n') |> Array.find (fun line -> line.StartsWith $"- {data.Key}:")
                  Expect.stringContains line $"{data.SkillCount} skills from" $"{data.Key}'s count"

                  for skill in data.SkillChoices do
                      Expect.stringContains line (string skill) $"{data.Key} offers {skill}"

                  Expect.stringContains
                      line
                      $"Str {suggested.Str}, Dex {suggested.Dex}, Con {suggested.Con}, Int {suggested.Int}, Wis {suggested.Wis}, Cha {suggested.Cha}"
                      $"{data.Key}'s suggested array"

                  let expertise = Creation.expertiseCount data.Key

                  if expertise = 0 then
                      Expect.stringContains line "Expertise: none" $"{data.Key} has none"
                  else
                      Expect.stringContains line $"Expertise: exactly {expertise}" $"{data.Key}'s expertise"
          }

          test "the system prompt holds no example world" {
              Expect.isFalse (TablePrompts.worldRoller.Contains "canal") "the placeholder's line stays on the page"
              Expect.isFalse (TablePrompts.worldRoller.Contains "e.g.") "no examples"
          }

          test "the user turn is the reader's line, trimmed; an empty line leaves the choice free" {
              let prompt = TablePrompts.rollWorldUser "  a heist in a city of canals \n"
              Expect.stringContains prompt "THE READER'S LINE: a heist in a city of canals\n" "the line, trimmed"
              Expect.isTrue (prompt.EndsWith "The new world and party for this line.") "the ask last"
              Expect.stringContains (TablePrompts.rollWorldUser "   ") "left the line empty" "an empty line"
              Expect.isFalse ((TablePrompts.rollWorldUser "").Contains "THE READER'S LINE") "no empty line quoted"
          } ]
