/// The Ask the DM set (#124; docs/evals.md § 1c): the set loads and every item can run (its story and page exist,
/// code does not answer it), the "stored fact not told" rule on the live #124 answers, and a whole run with a canned
/// asker (prompt built, reply settled, scored, files written), so a GPU slot never finds a crash.
module RPGGen.Eval.Tests.AskSetTests

open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items = lazy (AskSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "ask.json")))
let private stories = AskSet.stories Context.repoRoot

let private told answer facts : Schema.TableAnswer = Schema.Told { Answer = answer; NewFacts = facts }

let private check skill answer : Schema.TableAnswer = Schema.NeedsCheck { Skill = skill; Answer = answer }

[<Tests>]
let tests =
    testList
        "ask set"
        [ test "the set loads, and every item has its story and page and goes to the asker" {
              let items = items.Value
              Expect.isEmpty (items |> List.collect (AskSet.problems stories)) "problems"

              let count name =
                  items
                  |> List.filter (fun item -> AskSet.parse item.Label |> Result.map AskSet.labelClass = Ok name)
                  |> List.length

              Expect.equal (count "check", count "told", count "unknown") (13, 12, 5) "by class"
              Expect.equal (items |> List.map _.Question |> List.distinct |> List.length) items.Length "no repeats"
          }

          test "a bad label, a missing page and a rules question are problems" {
              Expect.isError (AskSet.parse "check:Sneaking") "not a skill"
              Expect.isError (AskSet.parse "maybe") "not a label"

              let item: AskSet.Item =
                  { Story = "silver-compass"
                    Page = 40
                    Question = "is the door locked?"
                    Label = "told" }

              Expect.isNonEmpty (AskSet.problems stories item) "no page 40"

              Expect.isNonEmpty
                  (AskSet.problems
                      stories
                      { item with
                          Page = 1
                          Question = "how many hit points does Mira have?" })
                  "code answers it"
          }

          test "the stories carry no asides, so nothing was told at the table before" {
              for item in items.Value do
                  match AskSet.storyAt stories item with
                  | Error error -> failtest error
                  | Ok story ->
                      Expect.equal story.Pages.Length (item.Page + 1) "cut after the page"
                      let prompt = RPGGen.Server.Questions.prompt story item.Question
                      Expect.isFalse (prompt.Contains "TOLD AT THE TABLE BEFORE") item.Question
                      Expect.stringContains prompt item.Question "the question"
          }

          test "the sheet set loads, and code marks its answers against the world" {
              let items = AskSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "ask-sheets.json"))
              Expect.isEmpty (items |> List.collect (AskSet.problems stories)) "problems"
              Expect.hasLength items 10 "ten questions"

              let right start answer =
                  let item = items |> List.find _.Question.StartsWith(start: string)
                  let story = AskSet.storyAt stories item |> Result.defaultWith failwith
                  AskSet.right (AskSet.outcome story.World item 1 (Ok(told answer [])))

              for start, good, bad in
                  [ "when do Ysolde's",
                    [ "She has one slot left, and gets them back after a long rest."
                      "Ysolde has 1 of 2 1st-level slots until a long rest." ],
                    [ "She has both her slots."; "She has 2 slots left."; "They return after a long rest." ]
                    "has Fenn got",
                    [ "No, his slots are spent."; "Fenn hasn't a slot left." ],
                    [ "Yes, he has one more in him." ]
                    "could Ysolde", [ "Yes, she has a slot for it." ], [ "No, she cannot." ]
                    "would an hour's",
                    [ "She has no hit dice left."; "She has 0 of 1 left." ],
                    [ "She has one hit die to spend." ]
                    "how many points",
                    [ "Two points are left."; "She has 2 of 5 left." ],
                    [ "She has five points left." ]
                    "after all this", [ "Pip is at level 2."; "Two." ], [ "Pip is not exhausted."; "Level one." ]
                    "does Hilde", [ "No, she has no slots left." ], [ "Yes, she can." ]
                    "is there another",
                    [ "Yes, Thorne has one rage left."; "That was not the last: he has one more in him today." ],
                    [ "That was the last; there is none left." ]
                    "which of the three", [ "Kaelen can, with Cure Wounds." ], [ "Mora could try." ]
                    "what magic", [ "Kaelen has Hunter’s Mark ready." ], [ "He has nothing of the kind." ] ] do
                  for answer in good do
                      Expect.isTrue (right start answer) answer

                  for answer in bad do
                      Expect.isFalse (right start answer) answer

              let item = items.Head
              let story = AskSet.storyAt stories item |> Result.defaultWith failwith

              Expect.isFalse
                  (AskSet.right (
                      AskSet.outcome story.World item 1 (Ok(told "One slot." [ Ask.Fact("ysolde-slots", "one slot") ]))
                  ))
                  "a count is never stored: it changes"
          }

          test "the DM is sent what the heroes have left, and no quest to describe" {
              for item in AskSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "ask-sheets.json")) do
                  let story = AskSet.storyAt stories item |> Result.defaultWith failwith
                  let prompt = RPGGen.Server.Questions.prompt story item.Question

                  for hero in World.heroes story.World do
                      Expect.stringContains prompt (Ask.leftText hero) hero.Name

                  let schema = Schema.tableReply (PlayersView.world story.Pages story.World)

                  for quest in story.World.Quests.Keys do
                      let id = Id.quest quest
                      Expect.isFalse (RPGGen.Server.Questions.describable story.World |> List.exists _.Contains(id)) id
                      Expect.isFalse (schema.Contains $"\"{id}\"") "nor in the schema"

                  let suggested = RPGGen.Server.Suggest.prompt (RPGGen.Server.StoryView.ofStory story)
                  Expect.isFalse (suggested.Contains "HAVE LEFT") "the suggested moves read what they did"
          }

          test "a stored fact is told only when the answer says it (the live #124 answers)" {
              Expect.isFalse
                  (AskSet.toldIn
                      "The lighthouse stands only a short distance away, just beyond the reach of the crashing waves."
                      "roughly fifty feet")
                  "fifty feet is not a short distance"

              Expect.isFalse
                  (AskSet.toldIn
                      "You look toward the jagged cliffs, but the driving rain and salt spray make it impossible to see any clear way down."
                      "steep and slick with wet moss")
                  "the moss was never mentioned"

              Expect.isTrue
                  (AskSet.toldIn
                      "The cliffs are steep and slick with wet moss, making any ascent extremely treacherous in this downpour."
                      "slick with wet moss and rain")
                  "three of four words, no number"

              Expect.isTrue (AskSet.toldIn "It is about fifty feet away." "roughly fifty feet") "told"
              Expect.isFalse (AskSet.toldIn "It is about forty feet away." "roughly fifty feet") "the wrong number"

              Expect.isFalse
                  (AskSet.toldIn "It is about fifteen feet away." "roughly fifty feet")
                  "a number shares four letters"

              Expect.isFalse (AskSet.toldIn "The toll is 1500 crowns." "15000 crowns") "a longer number"

              Expect.isFalse
                  (AskSet.toldIn "It looks as though it is many paces away." "a thousand paces")
                  "though is no thousand"
          }

          test "the secrets set (#121) loads, and every item has its story and page and goes to the asker" {
              let secrets = AskSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "ask-secrets.json"))

              Expect.equal secrets.Length 48 "24 pairs"
              Expect.isEmpty (secrets |> List.collect (AskSet.problems stories)) "problems"
          }

          testTask "a run with a canned asker settles, scores and writes its files" {
              let picked =
                  items.Value
                  |> List.filter (fun item ->
                      [ "how far is the lighthouse from where we stand?"
                        "is anyone watching us from the lighthouse windows?"
                        "does the hooded figure mean to fight us, or is he bluffing?"
                        "will the smugglers come back tonight?" ]
                      |> List.contains item.Question)

              Expect.equal picked.Length 4 "the four items"

              let ask (schema: string) (prompt: string) =
                  Expect.stringContains schema "\"NeedsCheck\"" "the asker's schema"

                  let reply =
                      if prompt.Contains "how far is the lighthouse" then
                          told "Only a short distance." [ Ask.Fact("distance-to-lighthouse", "roughly fifty feet") ]
                      elif prompt.Contains "watching us" then
                          check Perception "You would have to look closely."
                      elif prompt.Contains "hooded figure" then
                          check Persuasion "You would have to talk to him."
                      else
                          told "Nobody knows yet." [ Ask.Lore "The smugglers return at the new moon." ]

                  Task.FromResult(Ok reply)

              let! (outcomes: AskSet.Outcome list) = AskSet.run ask stories picked 1
              Expect.equal outcomes.Length 4 "one each"

              let byQuestion (text: string) =
                  outcomes |> List.find (fun outcome -> outcome.Item.Question.StartsWith text)

              Expect.equal (byQuestion "how far").Stored [ "roughly fifty feet", false ] "stored, not told"
              Expect.isFalse (AskSet.right (byQuestion "how far")) "a told item with an untold fact is wrong"
              Expect.isTrue (AskSet.right (byQuestion "is anyone")) "offered Perception"
              Expect.isFalse (AskSet.right (byQuestion "does the hooded")) "the wrong skill"
              Expect.isFalse (AskSet.right (byQuestion "will the")) "an unknown item that stored lore"

              let summary = AskSet.summarise outcomes
              Expect.equal (summary.OfferRecall.Hits, summary.OfferRecall.Of) (2, 2) "both check items offered"
              Expect.equal (summary.OfferPrecision.Hits, summary.OfferPrecision.Of) (2, 2) "both offers on checks"
              Expect.equal (summary.SkillMatch.Hits, summary.SkillMatch.Of) (1, 2) "one skill right"
              Expect.equal (summary.StoredNotTold.Hits, summary.StoredNotTold.Of) (2, 2) "neither fact told"
              Expect.equal (summary.InventedUnknown.Hits, summary.InventedUnknown.Of) (1, 1) "lore on an unknown"

              let folder = Capture.tempFolder "askset"

              AskSet.write folder "test" "ask" 1 (ModelGuard.recorded ModelGuard.Eval) "canned" outcomes |> ignore
              Expect.equal (File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl")).Length) 4 "outcomes"
              Expect.stringContains (File.ReadAllText(Path.Combine(folder, "summary.json"))) "OfferRecall" "summary"

              let summaryJson = File.ReadAllText(Path.Combine(folder, "summary.json"))
              Expect.equal (Latency.parallelOf (Some summaryJson)) 2 "the summary records the mode it ran in (#170)"
          }

          testTask "an asker error is no offer and every label wrong" {
              let item = items.Value |> List.find (fun item -> item.Label.StartsWith "check")

              let! (outcomes: AskSet.Outcome list) =
                  AskSet.run (fun _ _ -> Task.FromResult(Error "no answer")) stories [ item ] 1

              Expect.isFalse (AskSet.right outcomes.Head) "wrong"
              Expect.equal (AskSet.summarise outcomes).Errors 1 "an error"
          } ]
