/// Suggested moves (#43): the suggester's schema, its prompt builder and the tidying of its moves. No model call: the
/// live check of the wording is still to come (DECISIONS, 9 Dec: unmeasured).
module RPGGen.Engine.Tests.SuggestTests

open System
open System.Text.Json.Nodes
open Expecto
open RPGGen.Engine

let private parse (json: string) =
    match JsonNode.Parse json with
    | null -> failwith "null schema"
    | node -> node

let private sheet =
    "The Silver Compass\nTIME: Day 1, evening. WEATHER: rain.\n\nPARTY:\n- Mira, Rogue level 1 (alive): HP 9/9, AC 14, 0 gold"

[<Tests>]
let tests =
    testList
        "suggested moves"
        [ test "the schema asks for exactly the three named moves, as strings" {
              let schema = parse Schema.suggestions
              Expect.equal (schema["type"] |> nonNull |> _.GetValue<string>()) "object" "an object"
              Expect.equal (schema["additionalProperties"] |> nonNull |> _.GetValue<bool>()) false "closed"

              let required =
                  (schema["required"] |> nonNull).AsArray() |> Seq.map (nonNull >> _.GetValue<string>()) |> Seq.toList

              Expect.equal required [ "Bold"; "Careful"; "Strange" ] "the three moves, in order, all required"

              let properties = (schema["properties"] |> nonNull).AsObject()

              for KeyValue(name, property) in properties do
                  Expect.equal (property |> nonNull |> _.ToJsonString()) """{"type":"string"}""" $"{name} is a string"
          }

          test "a reply in the schema's shape reads back" {
              let reply = """{"Bold":"Leap the gap","Careful":"Test the rope first","Strange":"Sing to the cliff"}"""

              Expect.equal
                  (Json.deserialize<Schema.Suggestions> reply)
                  (Ok
                      { Bold = "Leap the gap"
                        Careful = "Test the rope first"
                        Strange = "Sing to the cliff" })
                  "read"
          }

          test "the prompt holds the sheet, the people, the latest journal lines and page, then the ask" {
              let journal = [ for number in 0..9 -> $"summary {number}" ]

              let prompt =
                  TablePrompts.suggestUser sheet [ "- Bram (friendly): a ferryman" ] journal "  The rain eases.  "

              Expect.isTrue (prompt.StartsWith "The Silver Compass") "the sheet first"
              Expect.stringContains prompt "PEOPLE WITH THE PARTY:\n- Bram (friendly): a ferryman" "the people"
              Expect.stringContains prompt "THE LATEST PAGE:\nThe rain eases." "the latest page, trimmed"

              Expect.isTrue
                  (prompt.EndsWith "Three moves for the party now: one bold, one careful, one strange.")
                  "the ask last"

              let kept =
                  journal |> List.filter (fun line -> prompt.Contains $"- {line}\n" || prompt.Contains $"- {line}\r")

              Expect.equal
                  kept
                  [ for number in 4..9 -> $"summary {number}" ]
                  $"the latest {TablePrompts.suggestionJournal}, oldest first"

              Expect.isLessThan (prompt.IndexOf "summary 4") (prompt.IndexOf "summary 9") "in order"
          }

          test "empty parts leave out their headings" {
              let prompt = TablePrompts.suggestUser sheet [] [] ""
              Expect.isFalse (prompt.Contains "PEOPLE WITH THE PARTY") "no people heading"
              Expect.isFalse (prompt.Contains "STORY SO FAR") "no journal heading"
              Expect.isFalse (prompt.Contains "THE LATEST PAGE") "no page heading"
          }

          test "the instructions quote no example move" {
              // docs/holly-lessons.md: quoted example phrasings become stock phrases.
              Expect.isFalse (TablePrompts.suggester.Contains "\"") "no quotation marks"
          }

          test "a move is tidied to one line and cut on a word" {
              Expect.equal (TablePrompts.tidyMove "  Climb\n the   cliff\t") "Climb the cliff" "one line, single spaces"

              let long = String.Join(" ", List.replicate 40 "onward")
              let tidied = TablePrompts.tidyMove long
              Expect.isLessThanOrEqual tidied.Length (TablePrompts.maxMove + 1) "at most the cap and the ellipsis"
              Expect.isTrue (tidied.EndsWith "onward…") "cut after a whole word"
          } ]
