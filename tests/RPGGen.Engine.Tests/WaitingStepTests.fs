/// The question and the field of a danger that neither comes nor goes (#383, docs/design/waiting-dangers.md).
module RPGGen.Engine.Tests.WaitingStepTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private ids = Schema.Ids.ofWorld world

[<Tests>]
let tests =
    testList
        "waiting dangers (#383)"
        [ test "the wording is the one that was measured" {
              let measured =
                  File.ReadAllText(
                      Path.Combine(
                          RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__),
                          "spikes",
                          "waiting-dangers-383",
                          "ask.fsx"
                      )
                  )

              Expect.stringContains measured WaitingStep.rule "the rule"

              for line in
                  (WaitingStep.question "" "" "" "" [] [ "YES"; "NO" ]).Split '\n'
                  |> Array.filter (fun line -> line.Length > 60) do
                  Expect.stringContains measured (line.Replace("YES: ", "").Replace("NO: ", "")) "the question"
          }

          test "the ending is asked for only on a page that settles a danger, and first" {
              let without = Schema.forType<Resolution> ids
              Expect.isFalse (without.Contains "\"Ending\"") "no field"

              let settling = Schema.forType<Resolution> { ids with Settles = true }
              Expect.isLessThan (settling.IndexOf "\"Ending\"") (settling.IndexOf "\"Beat\"") "before the beat"
              Expect.stringContains settling "\"InTheOpen\"" "all three"

              let known =
                  Schema.forTypeHiding<Resolution> [ typeof<DangerEnd>, "InTheOpen" ] { ids with Settles = true }

              Expect.isFalse (known.Contains "\"InTheOpen\"") "withheld"
              Expect.stringContains known "\"Waits\"" "still a choice"
          }

          test "an ending reads back from its JSON" {
              for ending in [ Gone "It left."; Waits "It stays." ] do
                  Expect.equal (Json.deserialize<DangerEnd>(Json.serialize ending)) (Ok ending) "the same"
          }

          test "nothing is added to a request where nothing was settled" {
              Expect.equal (WaitingStep.keptNote world) "" "no note"
              Expect.equal (WaitingStep.tellNote None) "" "no note"
          } ]
