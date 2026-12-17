/// Model-written chapter titles (#113): the titler's schema, its prompt builder and the tidying of its answer. No model
/// call: the live check of the wording is still to come (DECISIONS, 10 Dec: unmeasured).
module RPGGen.Engine.Tests.ChapterTitleTests

open System
open System.Text.Json.Nodes
open Expecto
open RPGGen.Engine

let private parse (json: string) =
    match JsonNode.Parse json with
    | null -> failwith "null schema"
    | node -> node

[<Tests>]
let tests =
    testList
        "chapter titles"
        [ test "the schema asks for one named string, Title, and nothing else" {
              let schema = parse Schema.chapterTitle
              Expect.equal (schema["type"] |> nonNull |> _.GetValue<string>()) "object" "an object"
              Expect.equal (schema["additionalProperties"] |> nonNull |> _.GetValue<bool>()) false "closed"

              let required =
                  (schema["required"] |> nonNull).AsArray() |> Seq.map (nonNull >> _.GetValue<string>()) |> Seq.toList

              Expect.equal required [ "Title" ] "Title, required"

              let properties = (schema["properties"] |> nonNull).AsObject()
              Expect.equal properties.Count 1 "one property"
              Expect.equal (properties["Title"] |> nonNull |> _.ToJsonString()) """{"type":"string"}""" "a string"
          }

          test "a reply in the schema's shape reads back" {
              Expect.equal
                  (Json.deserialize<Schema.ChapterTitle> """{"Title":"The Gathering Dusk"}""")
                  (Ok { Title = "The Gathering Dusk" })
                  "read"
          }

          test
              "the prompt holds the story, the plain name, the earlier chapters, the recent lines and the page, then the ask" {
              let prompt =
                  TablePrompts.chapterTitleUser
                      "The Silver Compass"
                      "Old Ferry Landing"
                      [ "Chapter I: Cliff Foot" ]
                      [ " Mira reached the pier. "; "Bram searched the shore." ]
                      "The ferryman is found."
                      "  Rain fell on the landing.  "

              let lines = prompt.Split '\n' |> Array.toList

              Expect.equal
                  lines
                  [ "STORY: The Silver Compass"
                    "PLAIN NAME FOR THIS CHAPTER: Old Ferry Landing"
                    ""
                    "EARLIER CHAPTERS:"
                    "Chapter I: Cliff Foot"
                    ""
                    "THE PAGES JUST BEFORE IT (one line per page):"
                    "- Mira reached the pier."
                    "- Bram searched the shore."
                    ""
                    "THE PAGE THAT BEGINS THE CHAPTER:"
                    "The ferryman is found."
                    "Rain fell on the landing."
                    ""
                    "The title of the chapter that begins on this page:" ]
                  "in this order, trimmed"
          }

          test "the first chapter has no earlier chapters and no recent lines: those sections are left out" {
              let prompt = TablePrompts.chapterTitleUser "A Tale" "Cliff Foot" [] [] "" ""
              Expect.isFalse (prompt.Contains "EARLIER CHAPTERS") "no earlier chapters"
              Expect.isFalse (prompt.Contains "JUST BEFORE") "no recent lines"
              Expect.stringContains prompt "PLAIN NAME FOR THIS CHAPTER: Cliff Foot" "the plain name"
          }

          test "the instructions quote no example title, ask for a short title and warn against repeats and secrets" {
              Expect.isFalse (TablePrompts.chapterTitler.Contains "\"") "no quotation marks to copy"
              Expect.stringContains TablePrompts.chapterTitler "two to six words" "short"
              Expect.stringContains TablePrompts.chapterTitler "only what the players know" "players only"

              Expect.stringContains
                  TablePrompts.chapterTitler
                  "Do not repeat the title of an earlier chapter"
                  "no repeats"
          }

          test "a title is tidied: one line, quotes, a Chapter prefix and a final full stop go" {
              let tidy = TablePrompts.tidyChapterTitle

              Expect.equal (tidy "The Gathering Dusk") (Some "The Gathering Dusk") "as is"
              Expect.equal (tidy "  The   Gathering\nDusk. ") (Some "The Gathering Dusk") "one line, no full stop"
              Expect.equal (tidy "\"What the Tide Left\"") (Some "What the Tide Left") "straight quotes"
              Expect.equal (tidy "“What the Tide Left”") (Some "What the Tide Left") "curly quotes"
              Expect.equal (tidy "Chapter II: The Pier") (Some "The Pier") "Chapter prefix with a numeral"
              Expect.equal (tidy "chapter 3 - The Pier") (Some "The Pier") "Chapter prefix with a digit"
              Expect.equal (tidy "Chapter Two. The Pier") (Some "The Pier") "Chapter prefix with a word"

              Expect.equal
                  (tidy "Chapterhouse Stairs")
                  (Some "Chapterhouse Stairs")
                  "a word that only begins with Chapter"
          }

          test "an empty title, one of nine words, or over sixty characters is no title" {
              Expect.isNone (TablePrompts.tidyChapterTitle "") "empty"
              Expect.isNone (TablePrompts.tidyChapterTitle "  \"\"  ") "only quotes"
              Expect.isNone (TablePrompts.tidyChapterTitle "Chapter I:") "only a prefix"

              Expect.isSome
                  (TablePrompts.tidyChapterTitle "One two three four five six seven eight")
                  $"{TablePrompts.maxTitleWords} words is allowed"

              Expect.isNone (TablePrompts.tidyChapterTitle "One two three four five six seven eight nine") "nine words"
              Expect.isNone (TablePrompts.tidyChapterTitle (String('x', TablePrompts.maxTitleLength + 1))) "too long"

              Expect.isSome
                  (TablePrompts.tidyChapterTitle (String('x', TablePrompts.maxTitleLength)))
                  "just short enough"
          } ]
