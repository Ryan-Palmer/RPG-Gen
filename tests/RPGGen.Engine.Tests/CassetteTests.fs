/// The cassette itself: keys that ignore line endings (#90).
module RPGGen.Engine.Tests.CassetteTests

open System
open System.IO
open Expecto
open RPGGen.Engine

let compass = Path.Combine(AppContext.BaseDirectory, "cassettes", "compass")

/// A chat request body as System.Text.Json writes it, the prompt's line breaks given as `newline`.
let body (newline: string) =
    let escaped = newline.Replace("\r", @"\r").Replace("\n", @"\n")
    $"""{{"messages":[{{"role":"system","content":"First line.{escaped}Second line."}}],"temperature":0}}"""

[<Tests>]
let tests =
    testList
        "cassette"
        [ test "a request keys the same with CRLF or LF line endings" {
              Expect.equal (Cassette.key (body "\r\n")) (Cassette.key (body "\n")) "escaped CRLF vs LF"
              Expect.equal (Cassette.key "a\r\nb") (Cassette.key "a\nb") "raw CRLF vs LF"
              Expect.notEqual (Cassette.key (body "\n")) (Cassette.key (body " ")) "a different body keys differently"
          }

          test "every compass entry is named by the key of its request" {
              let files = Directory.GetFiles(compass, "*.json")
              Expect.isNonEmpty files "the cassette is copied to the output"

              for path in files do
                  let entry = Expect.wantOk (Json.deserialize<Cassette.Entry> (File.ReadAllText path)) path
                  Expect.equal (Path.GetFileName path) (Cassette.key entry.Request + ".json") path
          } ]
