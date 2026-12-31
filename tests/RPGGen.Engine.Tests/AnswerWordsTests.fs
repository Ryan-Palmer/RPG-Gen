/// Every closed question's answers can be read from a reply's first token (#417).
module RPGGen.Engine.Tests.AnswerWordsTests

open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private source = Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "src")

/// Lists in capitals that are never put to the model: a set's labels and forms, and code's own names for the roll question's odds.
let private notAsked =
    [ [ "YES"; "NO"; "EITHER" ]
      [ "ROLL"; "NOROLL" ]
      [ "CHANGE"; "STORY"; "REMIND" ]
      [ "EARLIER"; "LAST" ]
      [ "DEED"; "ASIDE"; "OTHER" ]
      [ "CLEAR"; "OTHER"; "SECOND" ] ]

/// Every list of capital words written out in the source, a new question's too: `[ "YES"; "NO" ]`.
let private written =
    [ for file in Directory.EnumerateFiles(source, "*.fs", SearchOption.AllDirectories) do
          for list in Regex.Matches(File.ReadAllText file, "\\[\\s*\"[A-Z]+\"(?:\\s*;\\s*\"[A-Z]+\")+\\s*\\]") do
              [ for word in Regex.Matches(list.Value, "[A-Z]+") -> word.Value ] ]
    |> List.distinct
    |> List.except notAsked

/// The questions whose words are not one list in the source.
let private built =
    [ "contest", List.map fst Rulings.contestWords
      "tend, and a won try", [ for number in 1..9 -> string number ] @ [ "OTHER" ]
      "speaker", [ for number in 0..9 -> string number ]
      "still here", PartyMove.stillWords
      "gone", PartyMove.goneWords
      "where", PartyMove.placeWords @ [ PartyMove.somewhereNew ]
      "blow", AttackChoice.blowWords
      "edge", List.map fst (QuestionPrompts.edgeOptions "Mira" "the wolf")
      "leave", List.map fst (QuestionPrompts.leaveOptions "Bram")
      "what a foe wants", Creatures.letters 4
      "kind of creature", Creatures.letters Creatures.kinds.Length
      yield!
          Creatures.kinds
          |> List.map (fun kind -> $"which creature: {kind}", Creatures.letters (Creatures.within kind).Length) ]

[<Tests>]
let tests =
    testList
        "answer words (#417)"
        [ test "every list of answers in the source can be read" {
              Expect.isGreaterThan written.Length 10 "the lists are found"
              Expect.contains written Sales.answers "one of them"

              for answers in written do
                  Expect.equal (AnswerWords.problems answers) [] $"%A{answers}"
          }

          test "so can the answers a question builds" {
              for question, answers in built do
                  Expect.equal (AnswerWords.problems answers) [] question
          }

          test "a word that starts with one letter is lost, as play lost it" {
              for word in [ "CURE"; "EACH"; "GIVES"; "KEEPS"; "TOLD"; "TOWN" ] do
                  Expect.hasLength (AnswerWords.problems [ word; "OTHER" ]) 1 word
          }

          test "a word nobody has looked up fails" {
              Expect.hasLength (AnswerWords.problems [ "YES"; "10" ]) 1 "two digits are two tokens"
              Expect.hasLength (AnswerWords.problems [ "YES"; "PERHAPS" ]) 1 "not in the table"
          }

          test "two answers may not share a first token" {
              Expect.equal
                  (AnswerWords.problems [ "NO"; "NOT" ])
                  [ "NO starts with NO, which also counts for NOT" ]
                  "NO is the start of NOT"

              Expect.isNonEmpty (AnswerWords.problems [ "STAY"; "STREETS" ]) "both start with ST"
          }

          testTask "a question with a lost word is stopped before it is asked" {
              // No server is there: a call would give no odds, not an exception.
              let http = new HttpClient()

              let settings =
                  { Llm.defaults with
                      Endpoint = "http://127.0.0.1:9/v1" }

              let! stopped =
                  task {
                      try
                          let! _ =
                              Llm.firstWordOdds
                                  http
                                  settings
                                  "t"
                                  "rule"
                                  "question"
                                  [ "EACH"; "OTHER" ]
                                  CancellationToken.None

                          return ""
                      with :? System.InvalidOperationException as error ->
                          return error.Message
                  }

              Expect.stringContains stopped "EACH is lost" "and says which word"
          } ]
