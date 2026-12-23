/// The continuity quiz (#29; docs/evals.md "Continuity quiz"), offline: the questions code asks from a log, their
/// answers, the two orders, the checkpoints and the scoring.
module RPGGen.Eval.Tests.QuizTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number summary events : Page =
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
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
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

/// A non-player made from the first party member's record, with its own id and name.
let private person (id: string) (name: string) =
    let template = world.Value.Characters[world.Value.Party.Head]

    CharacterCreated
        { template with
            Id = CharacterId id
            Name = name
            Kind = NonPlayer }

/// A place made from the starting place's record, with its own id and name and no exits.
let private place (id: string) (name: string) =
    let template = world.Value.Locations[world.Value.PartyLocation]

    LocationCreated
        { template with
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

/// Ten pages: the compass opening, then people met on pages 1, 2, 4 and 6 (two of them share a name), places made and
/// reached, a quest done and one still open.
let private story =
    lazy
        [ page 0 "The party wakes at the cliff foot." openingEvents.Value
          page 1 "Old Tam waves from his boat." [ person "tam" "Old Tam"; quest "nets" "The Torn Nets" ]
          page
              2
              "A wolf watches."
              [ person "wolf-1" "Grey Wolf"; place "mill" "The Old Mill"; place "ford" "Black Ford" ]
          page 3 "They walk to the mill." [ moveTo "mill"; quest "bell" "The Lost Bell" ]
          page 4 "Another wolf, and Mother Sele." [ person "wolf-2" "Grey Wolf"; person "sele" "Mother Sele" ]
          page 5 "The nets are mended." [ QuestEnded(QuestId "nets", Completed "mended") ]
          page 6 "Brother Ivo greets them." [ person "ivo" "Brother Ivo"; place "chapel" "Saint Orin's Chapel" ]
          page 7 "They reach the chapel." [ moveTo "chapel" ]
          page 8 "They go back to the mill." [ moveTo "mill" ]
          page 9 "They rest." [] ]

let private pick (questions: Quiz.Question list) (kind: Quiz.Kind) =
    questions
    |> List.filter (fun question -> question.Kind = kind)
    |> List.map (fun question -> question.Text, question.Form)

[<Tests>]
let tests =
    testList
        "continuity quiz (#29)"
        [ test "checkpoints come every few pages, up to the page after the last" {
              let pages = story.Value
              Expect.equal (Quiz.checkpoints 4 pages) [ 4; 8 ] "before pages 4 and 8"
              Expect.equal (Quiz.checkpoints 5 pages) [ 5; 10 ] "the page after the last counts"
              Expect.equal (Quiz.checkpoints 0 pages) [] "never"
          }

          test "who came first: named people only, at least two pages apart, the oldest pairs first" {
              let questions = Quiz.questions story.Value

              // Grey Wolf is two people: never asked about. Tam (1), Sele (4), Ivo (6): (Tam, Sele) is the oldest pair
              // two pages apart; Ivo is left with no partner (Sele is used; Tam is used).
              Expect.equal
                  (pick questions Quiz.AppearedFirst)
                  [ "Which of these came into the story first?", Quiz.Pick("Old Tam", "Mother Sele") ]
                  "pairs"
          }

          test "which place first: the starting place left out, the first arrival counts" {
              let questions = Quiz.questions story.Value

              Expect.equal
                  (pick questions Quiz.ReachedFirst)
                  [ "Which of these places did the party reach first?", Quiz.Pick("The Old Mill", "Saint Orin's Chapel") ]
                  "mill (page 3) before chapel (page 7); going back to the mill is no new arrival"
          }

          test "been there: the oldest place reached that is not here, and the oldest place never reached" {
              let questions = Quiz.questions story.Value
              let start = world.Value.Locations[world.Value.PartyLocation].Name

              Expect.equal
                  (pick questions Quiz.Visited)
                  [ $"Has the party been to {start}?", Quiz.YesNo true
                    "Has the party been to Black Ford?", Quiz.YesNo false ]
                  "yes and no"
          }

          test "quests: the oldest done and the oldest still open" {
              let questions = Quiz.questions story.Value

              Expect.equal
                  (pick questions Quiz.QuestDone)
                  [ "Is this quest done: The Torn Nets?", Quiz.YesNo true
                    "Is this quest done: The Lost Bell?", Quiz.YesNo false ]
                  "done and open"
          }

          test "only the pages before the checkpoint are asked about" {
              let before = story.Value |> List.take 4
              let questions = Quiz.questions before
              Expect.isEmpty (pick questions Quiz.AppearedFirst) "Sele and Ivo come later"
              Expect.isEmpty (pick questions Quiz.ReachedFirst) "one arrival only"

              Expect.equal
                  (Quiz.storyAt story.Value 4).Length
                  (Slice.storySoFar before |> String.concat "\n").Length
                  "story"

              Expect.stringContains (Quiz.storyAt story.Value 4) "3. They walk to the mill." "the last page before"
              Expect.isFalse ((Quiz.storyAt story.Value 4).Contains "4. ") "not page 4"
          }

          test "each question is asked both ways round, the truth moving with it" {
              let both =
                  Quiz.askings
                      "STORY"
                      { Kind = Quiz.AppearedFirst
                        Text = "Which first?"
                        Form = Quiz.Pick("Tam", "Ivo") }

              Expect.equal (both |> List.map _.Truth) [ "A"; "B" ] "truth"
              Expect.stringContains both[0].Prompt "A: Tam\nB: Ivo" "first order"
              Expect.stringContains both[1].Prompt "A: Ivo\nB: Tam" "second order"

              let yesNo =
                  Quiz.askings
                      "STORY"
                      { Kind = Quiz.Visited
                        Text = "Been?"
                        Form = Quiz.YesNo false }

              Expect.equal (yesNo |> List.map _.Truth) [ "NO"; "NO" ] "truth"
              Expect.stringContains yesNo[0].Prompt "YES or NO" "first order"
              Expect.stringContains yesNo[1].Prompt "NO or YES" "second order"
          }

          test "scoring: the true word's share of the two words' odds, averaged over the answered askings" {
              let asking: Quiz.Asking =
                  { Prompt = ""
                    Words = [ "A"; "B" ]
                    Truth = "B" }

              Expect.equal (Quiz.share asking (Map [ "A", 0.25; "B", 0.75 ])) (Some 0.75) "share"
              Expect.equal (Quiz.share asking (Map [ "A", 0.0; "B", 0.0 ])) None "no odds"
              Expect.equal (Quiz.score [ Some 0.75; Some 0.25 ]) (Some 0.5) "the mean of both orders"
              Expect.equal (Quiz.score [ Some 0.75; None ]) None "one order alone keeps its bias (#236)"
              Expect.equal (Quiz.score [ None ]) None "none answered"

              let asked score : Quiz.Asked =
                  { Scenario = "s"
                    Seed = 1
                    Checkpoint = 4
                    Kind = "Visited"
                    Question = "?"
                    Truth = "YES"
                    Shares = []
                    Score = score
                    StoryLength = 10 }

              let totals = Quiz.tally [ asked (Some 0.9); asked (Some 0.5); asked None ]
              Expect.equal (totals.Questions, totals.Answered, totals.Right.Hits) (3, 2, 1) "a half is not right"
          } ]
