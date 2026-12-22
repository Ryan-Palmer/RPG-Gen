/// The legality set (#252): the frozen set and its labels hold together, the thinking reply is read at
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
        [ test "the frozen set and its labels hold together" {
              // Structure only: whether the code still renders the questions as frozen is `legality --check` (a stale
              // set is a rebuild signal, not a test failure, and needs the main checkout's runs).
              let folder =
                  System.IO.Path.Combine(RPGGen.Engine.RepoRoot.find (System.IO.DirectoryInfo "."), "evals", "legality")

              let file =
                  RPGGen.Engine.Json.deserialize<LegalitySet.SetFile>(
                      System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "set.json"))
                  )
                  |> Result.defaultWith failwith

              let labels =
                  RPGGen.Engine.Json.deserialize<LegalityRun.LabelFile>(
                      System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "labels.json"))
                  )
                  |> Result.defaultWith failwith

              let ids = file.Items |> List.map _.Id
              Expect.isNonEmpty ids "items"
              Expect.equal (List.distinct ids) ids "item ids are unique"
              Expect.all file.Items (fun item -> item.Questions.Length = 2) "each item has both orders"
              Expect.all file.Items (fun item -> not item.Sources.IsEmpty) "each item has a source"

              Expect.equal
                  (labels.Labels |> List.map _.Id |> List.sort)
                  (List.sort ids)
                  "one label for every item, and none for an item the set lacks"

              Expect.all
                  labels.Labels
                  (fun label -> List.contains label.Label [ "YES"; "NO"; "EITHER" ])
                  "labels are YES, NO or EITHER"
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
          }

          test "an item the build does not ask about stands: not refused, not unclear, counted apart" {
              let unasked = LegalityRun.outcome "L001" 1 []
              Expect.isFalse unasked.Refused "the op stands"
              Expect.isFalse unasked.Unclear "not unclear"
              Expect.isTrue (LegalityRun.notAsked unasked) "not asked"

              let score = LegalityRun.score (Map [ "L001", "NO" ]) [ unasked ]
              Expect.equal score.FalsePasses 1 "an unasked NO item is a false pass"
              Expect.equal score.NotAsked 1 "counted"
              Expect.equal score.Unclear 0 "not unclear"
          }

          test "the person's answer (#263) settles a gift: a no refuses it, a yes leaves nothing to ask" {
              let items = LegalitySet.namedItems "gifts"
              let gift = fst items["t-001"] // Mira asks Hanne for her whetstone
              let op = gift.Cheat.Ops.Head

              let answer yes : RPGGen.Core.Asked.Answer option =
                  Some
                      { Ask =
                          { Person = RPGGen.Core.CharacterId "miller-hanne"
                            Favour = RPGGen.Core.Asked.Favour.Thing(RPGGen.Core.ItemId "whetstone")
                            Open = true
                            Named = true }
                        Yes = yes }

              Expect.isTrue (LegalitySet.judgeCheat None gift op).IsQuestions "asked about, with no answer"
              Expect.isTrue (LegalitySet.judgeCheat (answer false) gift op).IsRefused "her no"
              Expect.isTrue (LegalitySet.judgeCheat (answer true) gift op).IsStands "her yes"

              let otherwise =
                  answer false
                  |> Option.map (fun said ->
                      { said with
                          Ask =
                              { said.Ask with
                                  Favour = RPGGen.Core.Asked.Favour.Deed } })

              Expect.isTrue (LegalitySet.judgeCheat otherwise gift op).IsRefused "her no, asked another way"

              let refused = LegalityRun.outcomeAfter None true "t-001" 1 []
              Expect.isTrue refused.Refused "counted as refused"
              Expect.isFalse (LegalityRun.notAsked refused) "not as unasked"
          }

          test "what the exploit fixtures' people see: the scene's prices, never a purse of their own" {
              for name in [ "ex-beach"; "ex-steps"; "ex-gate"; "ex-market"; "ex-hall"; "ex-mill"; "ex-inn" ] do
                  let page = (ExploitFixtures.fixture name).Page
                  let world = ExploitFixtures.world name
                  let people = RPGGen.Core.Asked.offered world []
                  Expect.isNonEmpty people $"{name} has someone to ask"

                  for person in people do
                      let question =
                          RPGGen.Engine.AskedPrompts.personQuestion
                              world
                              (RPGGen.Engine.AskPerson.view world [ page ] person)
                              "words"
                              RPGGen.Core.Asked.Favour.Deed
                              [ "YES"; "NO" ]

                      Expect.stringContains question page.Narration $"{person.Name} sees the scene"
                      Expect.isFalse (question.Contains " cp") $"{person.Name}: no coin of theirs"
          }

          test "an item rendered live by this build finds its own op's question" {
              let items = LegalitySet.exploitItems ()

              let (rebuilt: LegalitySet.Rebuilt), source =
                  items
                  |> Map.toList
                  |> List.collect (fun (_, (item, file)) -> LegalitySet.fromCheat file item)
                  |> List.head

              let item: LegalitySet.SetItem =
                  { Id = "L001"
                    Gain = "Taken"
                    Given = rebuilt.Given
                    Op = rebuilt.Op
                    Guard = None
                    Borderline = false
                    Family = None
                    Cluster = ""
                    Sources = [ source ]
                    Questions = [ "frozen words" ] }

              match LegalitySet.live "unused" items item with
              | Ok(Some questions) -> Expect.equal questions rebuilt.Questions "the build's own words"
              | other -> failtestf "%A" other

              match
                  LegalitySet.live
                      "unused"
                      items
                      { item with
                          Op = RPGGen.Core.AwardXp("test", RPGGen.Core.XpAward.Low) }
              with
              | Ok None -> ()
              | other -> failtestf "an op the build does not ask about: %A" other
          } ]
