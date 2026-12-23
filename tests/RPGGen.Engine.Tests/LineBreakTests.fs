/// A request holds line breaks, never a backslash and an n (#311): a triple-quoted F# string reads no escapes, so "\n"
/// written in one reaches the model as two characters.
module RPGGen.Engine.Tests.LineBreakTests

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open Expecto
open RPGGen.Engine

let private engine = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "src", "RPGGen.Engine")

/// The holes of an interpolated string, where an escape is code and is read.
let private holes = Regex(@"\{(?>[^{}]+|(?<open>\{)|(?<-open>\}))*(?(open)(?!))\}")

let private unread (source: string) =
    [ for literal in Regex.Matches(source, "(\\$*)\"\"\"(.*?)\"\"\"", RegexOptions.Singleline) do
          let text = literal.Groups[2].Value
          let shown = if literal.Groups[1].Length > 0 then holes.Replace(text, "") else text

          if Regex.IsMatch(shown, @"\\[nrt]") then
              literal.Value ]

/// The words of a recorded chat request, one string per message.
let private messages (request: string) =
    use body = JsonDocument.Parse request

    match body.RootElement.TryGetProperty "messages" with
    | true, found -> [ for message in found.EnumerateArray() -> message.GetProperty("content").ToString() ]
    | _ -> []

[<Tests>]
let tests =
    testList
        "line breaks in requests"
        [ test "an escape in a triple-quoted string is found, one in a hole is not" {
              let quotes = "\"\"\""
              Expect.hasLength (unread $"let a = ${quotes}{{b}}\\nTURNS{quotes}") 1 "in the text"
              Expect.isEmpty (unread $"let a = ${quotes}{{String.Join(\"\\n\", b)}}{quotes}") "in a hole"
          }

          test "no triple-quoted string in the Engine holds an escape" {
              let files = Directory.GetFiles(engine, "*.fs", SearchOption.AllDirectories)
              Expect.isGreaterThan files.Length 20 "the Engine's source is found"

              let found =
                  [ for file in files do
                        for literal in unread (File.ReadAllText file) -> $"{Path.GetFileName file}: {literal}" ]

              Expect.isEmpty found "an escape there reaches the model as a backslash and a letter"
          }

          for name in [ "compass"; "skirmish" ] do
              test $"no request recorded in {name} holds a backslash and an n" {
                  let folder = Path.Combine(System.AppContext.BaseDirectory, "cassettes", name)

                  let found =
                      [ for file in Directory.GetFiles(folder, "*.json") do
                            match Json.deserialize<Cassette.Entry>(File.ReadAllText file) with
                            | Ok entry when messages entry.Request |> List.exists _.Contains(@"\n") ->
                                Path.GetFileName file
                            | Ok _ -> ()
                            | Error problem -> failtest $"{file}: {problem}" ]

                  Expect.isEmpty found "every request the played stories made"
              } ]
