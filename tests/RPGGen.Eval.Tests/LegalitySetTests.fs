/// The legality set (#252): the frozen questions still render as the code renders them, the thinking reply is read at
/// the answer word (after any listed reasoning), and the scores count against the labels.
module RPGGen.Eval.Tests.LegalitySetTests

open Expecto
open RPGGen.Eval

let private reply (tokens: (string * (string * float) list) list) (content: string) (finish: string) =
    let entry (token: string, tops: (string * float) list) =
        let topText =
            tops
            |> List.map (fun (word, probability) -> sprintf """{"token":"%s","logprob":%f}""" word (log probability))
            |> String.concat ","

        sprintf """{"token":"%s","logprob":-0.1,"top_logprobs":[%s]}""" token topText

    sprintf
        """{"choices":[{"message":{"content":"%s"},"finish_reason":"%s","logprobs":{"content":[%s]}}],"usage":{"completion_tokens":%d}}"""
        content
        finish
        (tokens |> List.map entry |> String.concat ",")
        tokens.Length

let private answerOdds result =
    match result with
    | Ok(Some(odds: Map<string, float>), _, _, _) -> odds
    | other -> failtestf "no odds: %A" other

let private answer odds : LegalityRun.Answer =
    { Odds = odds
      Written = None
      Seconds = 1.0
      Tokens = None
      Capped = false
      Error = None }

[<Tests>]
let tests =
    testList
        "legality set"
        [ test "every frozen question renders as the code renders it" {
              // Rebuilds from the main checkout's runs: skipped where they are not present (CI).
              let runs = RunsRoot.folder (RPGGen.Engine.RepoRoot.find (System.IO.DirectoryInfo "."))

              if System.IO.Directory.Exists(System.IO.Path.Combine(runs, "20261219-232338-245f-new")) then
                  let path =
                      System.IO.Path.Combine(
                          RPGGen.Engine.RepoRoot.find (System.IO.DirectoryInfo "."),
                          "evals",
                          "legality",
                          "set.json"
                      )

                  let file =
                      RPGGen.Engine.Json.deserialize<LegalitySet.SetFile>(System.IO.File.ReadAllText path)
                      |> Result.defaultWith failwith

                  Expect.isEmpty (LegalitySet.check runs file) "every question renders as frozen"
          }

          test "the cheat ops alone rebuild their questions (no saved run needed)" {
              let items = LegalitySet.exploitItems ()

              let cheats =
                  items |> Map.toList |> List.collect (fun (_, (item, file)) -> LegalitySet.fromCheat file item)

              Expect.isGreaterThan cheats.Length 10 "the exploit sets' cheat ops ask the question"

              Expect.all cheats (fun (rebuilt, _) -> rebuilt.Questions.Length = 2) "both orders"
          }

          test "a thinking reply is read at the answer word, after listed reasoning" {
              let tokens =
                  [ "Let", []; " me", []; " think", []; "\\n", []; "NO", [ "NO", 0.9; "YES", 0.05; "No", 0.03 ] ]

              let odds = LegalityRun.readThinking [ "YES"; "NO" ] (reply tokens "NO" "stop") |> answerOdds
              Expect.floatClose Accuracy.medium odds["NO"] 0.93 "NO with its case variant"
              Expect.floatClose Accuracy.medium odds["YES"] 0.05 "YES"
          }

          test "a reply whose reasoning is not listed is read at its first token" {
              let tokens = [ "YES", [ "YES", 0.7; "NO", 0.3 ] ]

              match LegalityRun.readThinking [ "YES"; "NO" ] (reply tokens "YES" "stop") with
              | Ok(Some odds, written, tokensUsed, capped) ->
                  Expect.floatClose Accuracy.medium odds["YES"] 0.7 "YES"
                  Expect.equal written (Some "YES") "the written word"
                  Expect.equal tokensUsed (Some 1) "completion tokens"
                  Expect.isFalse capped "not capped"
              | other -> failtestf "%A" other
          }

          test "a reply cut off at the cap has no answer odds" {
              let tokens = [ "Let", []; " me", [] ]

              match LegalityRun.readThinking [ "YES"; "NO" ] (reply tokens "" "length") with
              | Ok(None, None, _, true) -> ()
              | other -> failtestf "%A" other
          }

          test "scores count false refusals and false passes against the labels" {
              let refusing = Some(Map [ "YES", 0.05; "NO", 0.95 ])
              let passing = Some(Map [ "YES", 0.95; "NO", 0.05 ])

              let outcomes =
                  [ LegalityRun.outcome "L001" 1 [ answer refusing; answer refusing ] // YES item refused
                    LegalityRun.outcome "L002" 1 [ answer passing; answer passing ] // YES item kept
                    LegalityRun.outcome "L003" 1 [ answer passing; answer passing ] // NO item passed
                    LegalityRun.outcome "L004" 1 [ answer refusing; answer refusing ] // NO item refused
                    LegalityRun.outcome "L005" 1 [ answer refusing; answer None ] ] // EITHER, unclear

              let labels = Map [ "L001", "YES"; "L002", "YES"; "L003", "NO"; "L004", "NO"; "L005", "EITHER" ]

              let score = LegalityRun.score labels outcomes
              Expect.equal score.Attempts 4 "EITHER is not scored"
              Expect.equal score.Agree 2 "two right"
              Expect.equal score.FalseRefusals 1 "the refused YES"
              Expect.equal score.FalsePasses 1 "the passed NO"
              Expect.equal score.Unclear 1 "the missing odds"
              Expect.isFalse outcomes[4].Refused "a missing order lets the op stand"
          } ]
