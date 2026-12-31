/// Texts for the player that state a number or a command which code holds too.
module RPGGen.Server.Tests.TextsTests

open System.IO
open System.Text.RegularExpressions
open Expecto
open RPGGen.Core
open RPGGen.Server

let private read (parts: string list) = File.ReadAllText(Path.Combine(Program.repoRoot :: parts |> List.toArray))

let private found (pattern: string) (text: string) =
    Regex.Matches(text, pattern)
    |> Seq.map (fun hit -> hit.Groups[1].Value, hit.Groups[2].Value)
    |> Seq.toList

[<Tests>]
let tests =
    testList
        "texts for the player"
        [ test "the README's numbers are the game's" {
              let readme = read [ "README.md" ]
              Expect.equal Srd.classes.Length 12 "classes"
              Expect.stringContains readme "twelve classes" "as the README says"
              let spells = found @"about (\d+)( )spells" readme |> List.exactlyOne |> fst |> int
              Expect.isLessThan (abs (Spells.spells.Length - spells)) 6 "about as many spells"
              Expect.equal Creation.maxParty 4 "heroes"
              Expect.stringContains readme "party of one to four heroes" "as the README says"
          }

          test "the quill offers the book's commands that Core knows" {
              let quill = read [ "web"; "src"; "quill.ts" ]
              let offered = found "{ Verb: \"([a-z-]+)\", (Help)" quill |> List.map (fun (verb, _) -> $"/{verb}")

              match Commands.ofInput Fixture.story.World "/dance" with
              | Some(Error reason) ->
                  Expect.stringContains reason $"""for the book, {String.concat ", " offered};""" "the same"
              | other -> failtestf "no refusal: %A" other
          }

          test "the form for a new tale names the hours as the book does" {
              let line =
                  read [ "web"; "src"; "wizard.ts" ] |> found "const hourName(.*\n.*)()\n" |> List.exactlyOne |> fst

              let bands =
                  found "hour < (\\d+) \\? \"([a-z ]+)\"" line |> List.map (fun (hour, part) -> int hour, part)

              Expect.hasLength bands 6 "six parts of the day, and the night"

              for hour in 0..23 do
                  let part =
                      bands
                      |> List.tryFind (fun (until, _) -> hour < until)
                      |> Option.map snd
                      |> Option.defaultValue "night"

                  Expect.equal $"Day 1, {part}" (StoryView.clock (GameTime(hour * 60))) $"{hour}:00"
          } ]
