/// What this build reads of a line that another one wrote (OtherBuilds). All events here that it does not know are made up.
module RPGGen.Engine.Tests.OtherBuildsTests

open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private line (page: Page) = Json.serialize page

let private turn: Page =
    { blank 3 with
        Narration = "The tide went out."
        Events = [ PartyMoved(world.PartyLocation, []); TimeAdvanced 5; GoldChanged(world.Party.Head, 7) ] }

let private readPage (json: string) =
    Expect.isError (Json.deserialize<Page> json) "it does not read as it is"
    Expect.wantSome (OtherBuilds.read<Page> json) "it reads in part"

[<Tests>]
let tests =
    testList
        "lines of another build"
        [ for name, event in
              [ "with fields", """{"TideTurned":{"by":2,"who":["a","b"]}}"""
                "with none", "\"TideTurned\""
                "holding a record", """{"TideTurned":{"Name":"x","More":{"Deep":[1]}}}""" ] do
              test $"an unknown event {name} is stepped over and named; the others and the words stay, in order" {
                  let json = (line turn).Replace("\"Events\":[", $"\"Events\":[{event},")
                  let page, leftOut = readPage json
                  Expect.equal page turn "all the rest"
                  Expect.equal leftOut [ "Events: TideTurned" ] "what was left out"
              }

          test "a known event with a value that is not known goes as a whole, and its words are never told" {
              let json =
                  (line turn)
                      .Replace(
                          "{\"TimeAdvanced\"",
                          "{\"LifeChanged\":{\"who\":\"mira\",\"life\":\"Sleeping by the old gate\"}},{\"TimeAdvanced\""
                      )

              let page, leftOut = readPage json
              Expect.equal page turn "all the rest"
              Expect.equal leftOut [ "Events: LifeChanged" ] "the event's name alone"
          }

          test "in an event that makes somebody only what is not known goes" {
              let mira = world.Characters[world.Party.Head]

              let prone =
                  { mira with
                      Conditions = Map.empty.Add(Prone, None) }

              let page =
                  { turn with
                      Events = [ CharacterCreated mira ] }

              Expect.isEmpty mira.Conditions "no condition before"

              let json =
                  (line page)
                      .Replace(
                          "\"Conditions\":[]",
                          "\"Conditions\":[[\"Prone\",null],[\"Moonstruck\",null]],\"Joined\":{\"Later\":1}"
                      )

              let read, leftOut = readPage json
              Expect.equal read.Events [ CharacterCreated prone ] "the same hero, with the condition that is known"
              Expect.equal (List.length leftOut) 2 "a condition and a field"
          }

          test "a list that an older build did not write is empty; a page with no words, or no number, is none" {
              let without (field: string) =
                  use json = JsonDocument.Parse(line turn)

                  json.RootElement.EnumerateObject()
                  |> Seq.filter (fun entry -> entry.Name <> field)
                  |> Seq.map (fun entry -> $"\"{entry.Name}\":{entry.Value.GetRawText()}")
                  |> String.concat ","
                  |> fun entries -> "{" + entries + "}"

              Expect.equal (fst (readPage (without "Rejected"))) turn "no list"
              Expect.isNone (OtherBuilds.read<Page>(without "Narration")) "no words"
              Expect.isNone (OtherBuilds.read<Page>(without "Number")) "no number"
              Expect.isNone (OtherBuilds.read<Page> "[1]") "no page at all"
              Expect.isNone (OtherBuilds.read<Page> "{\"Number\":") "no JSON"
          }

          test "the names a line may have: fields, cases and their fields, the words of a page never" {
              let names = OtherBuilds.names<Page>()

              Expect.containsAll
                  names
                  [ "Narration"; "PartyMoved"; "TimeAdvanced"; "CharacterCreated"; "Conditions" ]
                  "known"

              Expect.isFalse (names.Contains "TideTurned") "not known"
          } ]
