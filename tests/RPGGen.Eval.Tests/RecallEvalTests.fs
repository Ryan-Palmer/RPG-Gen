/// Retrieval's eval tooling (#31; docs/evals.md "Retrieval"), offline: the scorecard counts, the quiz's recall arm,
/// the evidence a quiz question rests on and whether what was recalled covers it, and the embedder guard.
module RPGGen.Eval.Tests.RecallEvalTests

open System
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number (summary: string) (beat: string) events : Page =
    { Number = number
      Input = if number = 0 then "" else "We go on."
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = beat
      Summary = summary
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private openingEvents =
    lazy (Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}"))

let private world = lazy (Evolve.fold Evolve.empty openingEvents.Value)

let private person (id: string) (name: string) =
    CharacterCreated
        { world.Value.Characters[world.Value.Party.Head] with
            Id = CharacterId id
            Name = name
            Kind = NonPlayer }

let private place (id: string) (name: string) =
    LocationCreated
        { world.Value.Locations[world.Value.PartyLocation] with
            Id = LocationId id
            Name = name
            Exits = [] }

let private moveTo (id: string) = PartyMoved(LocationId id, world.Value.Party)

let private quest (id: string) (title: string) =
    QuestStarted
        { Id = QuestId id
          Title = title
          Goal = "find it"
          Notes = []
          Status = Active }

/// Twelve pages with a chronicle entry on page 7: people, places and quests come in before and after it.
let private story =
    lazy
        [ page 0 "The party wakes at the cliff foot." "" openingEvents.Value
          page 1 "Old Tam waves from his boat." "Old Tam the ferryman waved from his boat." [ person "tam" "Old Tam" ]
          page
              2
              "They hear of a mill and a ford."
              "A shepherd spoke of The Old Mill and of Black Ford beyond it."
              [ place "mill" "The Old Mill"; place "ford" "Black Ford"; quest "nets" "The Torn Nets" ]
          page 3 "They walk to the mill." "The party reached The Old Mill at dusk." [ moveTo "mill" ]
          page 4 "Mother Sele greets them." "Mother Sele opened the mill door." [ person "sele" "Mother Sele" ]
          page 5 "The nets are mended." "The Torn Nets were mended." [ QuestEnded(QuestId "nets", Completed "mended") ]
          page 6 "Rain falls." "Rain fell all night." []
          { page 7 "They sleep." "The party slept." [] with
              Chronicle =
                  Some
                      { From = 0
                        ThesePages = "The party met Old Tam, reached The Old Mill and mended the nets."
                        WholeStory = "The party met Old Tam, reached The Old Mill and mended the nets." } }
          page
              8
              "They find a chapel."
              "Brother Ivo showed them Saint Orin's Chapel."
              [ person "ivo" "Brother Ivo"; place "chapel" "Saint Orin's Chapel" ]
          page 9 "They reach the chapel." "The party reached Saint Orin's Chapel." [ moveTo "chapel" ]
          page 10 "A bell is lost." "The chapel's bell was gone." [ quest "bell" "The Lost Bell" ]
          page 11 "They rest." "The party rested." [] ]

/// The story with a second chronicle entry on page 12 (over pages 8 to 12), so pages 0 to 7 and the first entry may
/// be recalled.
let private longer =
    lazy
        (story.Value
         @ [ { page 12 "They rest again." "The party rested again." [] with
                 Chronicle =
                     Some
                         { From = 8
                           ThesePages = "Brother Ivo showed the chapel; its bell was lost."
                           WholeStory = "The party met Old Tam, mended the nets and lost the chapel's bell." } } ])

let private question kind text form : Quiz.Question =
    { Kind = kind
      Text = text
      Form = form }

let private lexical () : Recall.Recaller =
    { Embedder = Recall.lexical
      Model = "lexical"
      Shelf = Recall.inMemory ()
      Settings = { Recall.defaults with Floor = 0.2 }
      Recent = Recall.inMemoryRecent () }

let private asked lost ranked : RecallEval.EvidenceAsked =
    { Scenario = "s"
      Seed = 1
      Checkpoint = 12
      Kind = "Visited"
      Question = "q"
      Lost = lost
      Ranked = ranked }

[<Tests>]
let tests =
    testList
        "recall eval"
        [ test "the scorecard counts come from the pages' timings, and are all 0 with the switch off" {
              let timings =
                  Map
                      [ "total", [ 5.0; 6.0; 7.0; 8.0 ]
                        "recall", [ 0.0; 0.02; 0.03 ]
                        "recalled", [ 0.0; 2.0; 0.0 ]
                        "recalledchars", [ 0.0; 610.0; 0.0 ]
                        "recallcandidates", [ 0.0; 9.0; 9.0 ]
                        "recallbelow", [ 0.0; 7.0; 9.0 ]
                        "recallfailed", [ 0.0; 0.0; 1.0 ] ]

              Expect.equal
                  (Metrics.recallMarks timings)
                  { Pages = 3
                    WithCandidates = 2
                    Recalled = 1
                    Items = 2
                    Characters = 610
                    Candidates = 18
                    BelowFloor = 16
                    Failures = 1
                    Seconds = [ 0.02; 0.03 ] }
                  ""

              Expect.equal
                  (Metrics.recallMarks (Map [ "total", [ 5.0; 6.0 ] ]))
                  { Pages = 0
                    WithCandidates = 0
                    Recalled = 0
                    Items = 0
                    Characters = 0
                    Candidates = 0
                    BelowFloor = 0
                    Failures = 0
                    Seconds = [] }
                  "the switch off"
          }

          test "the run scorecard counts recall over the pages with a candidate, as recall <run> does (#165)" {
              let timings =
                  Map
                      [ "total", [ 5.0; 6.0; 7.0 ]
                        "recall", [ 0.001; 0.02; 0.03 ]
                        "recalled", [ 0.0; 2.0; 0.0 ]
                        "recallcandidates", [ 0.0; 9.0; 9.0 ] ]

              let recall =
                  (Runner.overall
                      [ { Scenario = "s"
                          Seed = 1
                          Metrics =
                            { Metrics.ofStory story.Value 0 0 with
                                Timings = timings } } ])
                      .Recall

              Expect.equal (recall.Recalled.Hits, recall.Recalled.Of) (1, 2) "one of the two pages with a candidate"
              Expect.floatClose Accuracy.high recall.Seconds.P50 0.025 "the page with no candidate is not timed"
          }

          test "far reuse: a phrase from a page more than 3 back counts, from a nearer page it does not" {
              let told (number: int) (beat: string) (narration: string) =
                  { page number "" beat [] with
                      Narration = narration }

              let echo = "the brass compass spun wildly"

              let pages =
                  [ told 0 "" "The story began on the beach."
                    told 1 $"Mira found {echo}." "Mira searched the wreck."
                    told 2 "" "Rain fell on the grey harbour."
                    told 3 "" "A gull cried over the quay."
                    told 4 "" "The ferry bell rang twice."
                    told 5 "" $"Again {echo} in her hand."
                    told 6 "" $"Bram watched as {echo} once more." ]

              let turns index = index > 0
              let result = Metrics.farReuse pages turns
              let alone = Metrics.farReuse (pages |> List.truncate 5) turns

              Expect.equal alone.Reused 0 "nothing on pages 1 to 4 comes from more than 3 pages back"
              Expect.isGreaterThan result.Reused 0 "page 5 echoes page 1's beat"

              let onlySix = Metrics.farReuse pages (fun index -> index = 6)
              let onlyFive = Metrics.farReuse pages (fun index -> index = 5)
              Expect.equal onlySix.Reused onlyFive.Reused "page 6 is 5 pages after page 1, page 5 four: both far"
              Expect.equal (result.Reused) (onlyFive.Reused + onlySix.Reused) "pages 1 to 4 add nothing"
          }

          test "a question's query: its text, and for a choice the two names in alphabetical order" {
              Expect.equal
                  (Quiz.queryOf (
                      question
                          Quiz.AppearedFirst
                          "Which of these came into the story first?"
                          (Quiz.Pick("Old Tam", "Brother Ivo"))
                  ))
                  "Which of these came into the story first?\nBrother Ivo\nOld Tam"
                  "the true name is not first"

              Expect.equal
                  (Quiz.queryOf (question Quiz.Visited "Has the party been to Black Ford?" (Quiz.YesNo false)))
                  "Has the party been to Black Ford?"
                  ""
          }

          test "the evidence of each kind of question, from the log" {
              let pages = story.Value
              let evidence = RecallEval.evidence pages

              Expect.equal
                  (evidence (
                      question
                          Quiz.AppearedFirst
                          "Which of these came into the story first?"
                          (Quiz.Pick("Old Tam", "Brother Ivo"))
                  ))
                  [ 1; 8 ]
                  "where each came in"

              Expect.equal
                  (evidence (
                      question
                          Quiz.ReachedFirst
                          "Which of these places did the party reach first?"
                          (Quiz.Pick("The Old Mill", "Saint Orin's Chapel"))
                  ))
                  [ 3; 9 ]
                  "where each was reached"

              Expect.equal
                  (evidence (question Quiz.Visited "Has the party been to The Old Mill?" (Quiz.YesNo true)))
                  [ 3 ]
                  "reached on page 3"

              Expect.equal
                  (evidence (question Quiz.Visited "Has the party been to Black Ford?" (Quiz.YesNo false)))
                  [ 2 ]
                  "made on page 2, never reached"

              Expect.equal
                  (evidence (question Quiz.QuestDone "Is this quest done: The Torn Nets?" (Quiz.YesNo true)))
                  [ 2; 5 ]
                  "begun and ended"

              Expect.equal
                  (evidence (question Quiz.QuestDone "Is this quest done: The Lost Bell?" (Quiz.YesNo false)))
                  [ 10 ]
                  "begun, still open"
          }

          test "a name is matched as a whole word: Ann is not in Anna (#165)" {
              let pages =
                  story.Value
                  @ [ page 12 "Ann comes." "Ann came." [ person "ann" "Ann" ]
                      page 13 "Anna comes." "Anna came." [ person "anna" "Anna" ] ]

              Expect.equal
                  (RecallEval.evidence
                      pages
                      (question
                          Quiz.AppearedFirst
                          "Which of these came into the story first?"
                          (Quiz.Pick("Anna", "Old Tam"))))
                  [ 1; 13 ]
                  "Anna's page and Old Tam's, not Ann's"
          }

          testTask "recall <run> times the turn's step alone: the earlier pages are embedded first, untimed (#165)" {
              // Each page's memories take 0.2 s to embed; the query is instant.
              let slow =
                  { new Recall.Embedder with
                      member _.GenerateAsync(values, _, ct) =
                          task {
                              let texts = List.ofSeq values

                              if texts |> List.exists _.StartsWith(Recall.documentPrefix) then
                                  do! Task.Delay(200, ct)

                              return
                                  GeneratedEmbeddings(
                                      texts
                                      |> List.map (fun text ->
                                          Embedding<float32>(ReadOnlyMemory(Recall.lexicalVector text)))
                                  )
                          }

                      member _.GetService(_, _) = null
                      member _.Dispose() = () }

              let recaller = { lexical () with Embedder = slow }

              let! (outcome: Recall.Outcome) =
                  RecallEval.recallAfter true recaller "story" longer.Value "Old Tam's boat"

              Expect.isGreaterThan outcome.Candidates 0 "there was something to recall"
              Expect.isNone outcome.Problem ""
              Expect.isLessThan outcome.Seconds 1.0 "twelve pages would take 2.4 s inside the timed step"
          }

          test "lost evidence is what lies at or before the latest chronicle entry" {
              let pages = story.Value

              let both =
                  question
                      Quiz.AppearedFirst
                      "Which of these came into the story first?"
                      (Quiz.Pick("Old Tam", "Brother Ivo"))

              Expect.equal (RecallEval.lostEvidence pages both) [ 1 ] "page 8's line is still in the slice"
              Expect.isEmpty (RecallEval.lostEvidence (pages |> List.truncate 7) both) "no entry yet: nothing is lost"
          }

          test "evidence is covered by its page or by an entry over it, within the floor and the limits" {
              let settings = Recall.defaults

              let ranked =
                  [ 3, None, 0.9 // page 3
                    7, Some 0, 0.8 // the entry over pages 0 to 7
                    15, Some 8, 0.7 // a second entry: over the limit of one
                    9, None, 0.4 ] // under the floor

              let at (lost: int list) = RecallEval.evidenceAt settings settings.Floor [ asked lost ranked ]

              Expect.equal (at [ 3 ]).All.Hits 1 "the page itself"
              Expect.equal (at [ 5 ]).All.Hits 1 "inside the entry's pages"
              Expect.equal (at [ 12 ]).All.Hits 0 "only the second entry covers it, and one entry is the limit"
              Expect.equal (at [ 9 ]).Any.Hits 0 "under the floor"
              Expect.equal (at [ 3; 9 ]).All.Hits 0 "not all"
              Expect.equal (at [ 3; 9 ]).Any.Hits 1 "but one"

              Expect.equal
                  (RecallEval.evidenceAt settings 0.3 [ asked [ 9 ] ranked ]).All.Hits
                  1
                  "a lower floor lets it in"
          }

          testTask "the quiz's recall arm adds the recalled section to the story-so-far lines" {
              let pages = longer.Value
              let lines = Prompts.storySoFar pages |> String.concat "\n"
              let asking = question Quiz.Visited "Has the party been to The Old Mill?" (Quiz.YesNo true)

              let! plain, nothing = Quiz.storyFor None "story" pages lines asking
              Expect.equal plain lines "without a recaller the lines are unchanged"
              Expect.isNone nothing ""

              let! (withRecall: string), (outcome: Recall.Outcome option) =
                  Quiz.storyFor (Some(lexical ())) "story" pages lines asking

              let recalled = Expect.wantSome outcome "retrieval ran"

              Expect.stringStarts withRecall lines "the story-so-far lines come first"
              Expect.stringContains withRecall Recall.heading "then the section"

              Expect.stringContains
                  withRecall
                  "- Page 3: The party reached The Old Mill at dusk."
                  "the page that answers it"

              Expect.contains (recalled.Picked |> List.map _.Memory.Page) 3 ""
              Expect.isGreaterThan withRecall.Length plain.Length "StoryLength counts the section"
          }

          test "the embedder must be loaded by hand" {
              let loaded = Ok [ Llm.defaults.Model, 12288; Recall.model, 2048 ]
              Expect.isOk (ModelGuard.has Recall.model loaded) "beside Gemma"

              let missing = ModelGuard.has Recall.model (Ok [ Llm.defaults.Model, 12288 ])

              Expect.stringContains
                  (Expect.wantError missing "not loaded")
                  $"lms load {Recall.model}"
                  "says how to load it"

              Expect.isError (ModelGuard.has Recall.model (Error "lms did not start")) ""
          } ]
