/// The question as a press brings the party to a place they were told of (#498): when it is asked, and what the Resolver is told.
module RPGGen.Engine.Tests.ToldPlaceTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private farMill: Location =
    { Id = LocationId "far-mill"
      Name = "Far Mill"
      Description = "A mill with a broken wheel."
      Visual = ""
      Exits = []
      Tags = Set.empty }

/// Answers each question with the letter of the option that holds `words`, and counts the questions.
let private asker (asked: string list ref) (words: string) : ToldPlaceStep.Ask =
    fun _ question letters _ ->
        asked.Value <- question :: asked.Value

        let letter =
            question.Split '\n'
            |> Array.find (fun line -> line.Length > 1 && line[1] = ':' && line.Contains(words: string))
            |> _.Substring(0, 1)

        Task.FromResult(
            Some(Map [ for other in letters -> other, (if other = letter then 0.999 else 0.0001) ]),
            Shared.marker "toldcheck"
        )

let private find asked words =
    let pages =
        [ { blank 0 with Events = setupEvents }
          { blank 1 with
              Beat = "Old Tam says: “A light burns in the mill.”"
              Events = [ LocationCreated farMill ] } ]

    ToldPlaceStep.find (asker asked words) (Evolve.ofPages pages) pages farMill.Id CancellationToken.None

[<Tests>]
let tests =
    testList
        "told place question"
        [ testTask "asked in two orders, and the line it is sure of is found" {
              let asked = ref []
              let! (found: ToldPlace.Telling option), (calls: Llm.CallRecord list) = find asked "at Far Mill"
              Expect.equal (found |> Option.map _.Says) (Some "A light burns in the mill.") "found"
              Expect.equal (asked.Value.Length, calls.Length) (2, 2) "both orders"
          }

          testTask "not of the place: one order settles it" {
              let asked = ref []
              let! (found: ToldPlace.Telling option), (_: Llm.CallRecord list) = find asked "do not say"
              Expect.isNone found "none"
              Expect.equal asked.Value.Length 1 "one question"
          }

          test "the note names the place, who said it and what they said" {
              let note =
                  ArrivalPrompts.toldNote
                      farMill.Name
                      { By = Some "Old Tam"
                        Says = "A light burns in the mill." }

              Expect.stringContains note "TOLD OF Far Mill BEFORE" "the place"
              Expect.stringContains note "Old Tam said: “A light burns in the mill.”" "the words"
          } ]
