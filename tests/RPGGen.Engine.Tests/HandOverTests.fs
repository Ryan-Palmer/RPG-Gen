/// A quest's thing against its reward (#587, docs/design/rewards-rest-time.md), as whole pages with the calls stubbed: the answers
/// are those of the saved pages that went wrong.
module RPGGen.Engine.Tests.HandOverTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private tam = CharacterId "tam"
let private quest = QuestId "the-letter"
let private letter = ItemId "sealed-letter"

let private pages =
    let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let world = Evolve.fold Evolve.empty setup

    [ { NotebookPromptTests.blank 0 with
          Events =
              setup
              @ [ CharacterCreated
                      { world.Characters[mira] with
                          Id = tam
                          Name = "Tam"
                          Kind = NonPlayer
                          Concept = "a fisherman"
                          Attitude = Indifferent }
                  ItemCreated
                      { Seq.head world.Items.Values with
                          Id = letter
                          Name = "Sealed Letter"
                          Holder = HeldBy mira }
                  QuestStarted
                      { Id = quest
                        Title = "The letter"
                        Goal = "Bring the sealed letter to Tam, who pays 30 gold to each of them"
                        Status = Active
                        Notes = [] } ]
          Narration = "Tam mends a net." } ]

let private before = Evolve.ofPages pages

let private hand = TransferItem(letter, Destination "tam")
let private pay gold = [ ChangeGold(mira, gold); ChangeGold(bram, gold) ]

/// The word of the question whether the letter is handed over, or no answer to any question.
let private play (word: string option) first repair =
    let stub = ReplyTests.resolutionWith None

    ReplyTests.playOn
        "Mira shows Tam the letter but keeps hold of it until she sees the money."
        (match word with
         | Some word -> new ReplyTests.Spoken(word, "What do they do with the") :> System.Net.Http.HttpMessageHandler
         | None -> new Cassette.Handler(Cassette.Replay "no-such-folder"))
        pages
        // The Interpreter had the giver act too: only the party acts on the player's words.
        { Actor = tam
          Intent = "Tam reacts to her."
          Kind = NoRoll "talking" }
        { stub with Ops = first }
        { stub with Ops = repair }
        "They talk."

/// The two questions: whether the words hand it over, and whether the goal is met.
type private Answering(goodsWord: string, isMet: string) =
    inherit System.Net.Http.HttpMessageHandler()

    let ask word question = new System.Net.Http.HttpMessageInvoker(new ReplyTests.Spoken(word, question))
    let goods = ask goodsWord "What do they do with the"
    let quest = ask isMet "goal met?"

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> System.Threading.Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            return! (if body.Contains "What do they do with the" then goods else quest).SendAsync(request, ct)
        }

let private playWith odds kind beat words ops =
    let answer =
        { ReplyTests.resolutionWith None with
            Ops = ops
            Beat = beat }

    ReplyTests.playOn
        words
        odds
        pages
        { Actor = mira
          Intent = words
          Kind = kind }
        answer
        answer
        "They talk."

/// What the heroes have more than before, whether Tam has the letter, and whether the quest is open.
let private after (page: Page) =
    let world = Evolve.ofPages (pages @ [ page ])
    let purse (world: World) = world.Characters[mira].Purse + world.Characters[bram].Purse
    purse world - purse before, world.Items[letter].Holder = HeldBy tam, world.Quests[quest].Status = Active

[<Tests>]
let tests =
    testList
        "a quest's thing against its reward, whole pages (#587)"
        [ testTask "the letter goes for its reward, and the quest ends" {
              let note = UpdateQuest(quest, "The party delivered the letter and received their gold.")

              // The answer also charges them, as it did on the page.
              for ops in [ pay 30 @ [ hand ]; pay -30 @ [ note; hand ] @ pay 30 ] do
                  let! (page: Page), _, _, _ = play None ops ops
                  Expect.equal (after page) (60, true, false) $"%A{ops}"
                  let isRefused = page.Rejected |> List.exists (fun rejection -> List.contains rejection.Op (pay 30))
                  Expect.isFalse isRefused "the pay stands"
          }

          testTask "coin that is not the reward is still nobody's to give on the player's word" {
              for ops in [ pay 200 @ [ hand ]; pay 30 ] do
                  let! (page: Page), _, _, _ = play None ops ops
                  let gold, _, isOpen = after page
                  Expect.equal (gold, isOpen) (0, true) $"%A{ops}"
          }

          testTask "a repair ends no quest while the heroes keep its thing and get nothing" {
              let ending = CompleteQuest(quest, "done")

              let! (page: Page), _, _, _ = play None (pay 30) [ ending ]
              Expect.equal (after page) (0, false, true) "the letter and the quest stay"
              Expect.isTrue page.Repaired "by the repair"

              let! (page: Page), _, _, _ = play None (pay 30) (ending :: hand :: pay 30)
              Expect.equal (after page) (60, true, false) "paid"

              // The coin was refused, and the repair leaves it out: the deed is done.
              let! (page: Page), _, _, _ = play None (hand :: pay 200) [ hand; ending ]
              Expect.equal (after page) (0, true, false) "handed over"
          }

          testTask "words that hand it over move it, though the answer only ends the quest (#602)" {
              let ops = CompleteQuest(quest, "done") :: pay 30

              for word, isMoved in [ Some "HAND", true; Some "KEEP", false; None, false ] do
                  let! (page: Page), _, _, _ = play word ops ops
                  Expect.equal (after page) (60, isMoved, false) $"%A{word}"

              // The beat says so, and the quest question reads it there.
              let! (page: Page), _, _, _ = play (Some "HAND") ops ops
              Expect.stringContains page.Beat "Mira hands the Sealed Letter to Tam." "told"
              let! (page: Page), _, _, _ = play (Some "HAND") (hand :: ops) (hand :: ops)

              Expect.stringContains
                  page.Beat
                  "Mira hands the Sealed Letter to Tam."
                  "told where the answer moves it too"
          }

          testTask
              "a thing that only code moved goes back after a lie that failed, where the quest stays open and nothing is paid (quest-06)" {
              let words = "Mira tells Tam that his letter went into the sea, and holds out her hand for the reward."
              let ending = CompleteQuest(quest, "success")

              // Too hard for her on any roll.
              let lie = Check("a lie", SkillCheck Deception, NearlyImpossible, Normal, None)

              // The beat names the letter, so that the move went untold.
              for beat in [ "Tam looks from the letter to Mira's face."; "Tam looks at Mira's face." ] do
                  let playing isMet ops = playWith (new Answering("HAND", isMet)) lie beat words ops
                  let told = "Mira hands the Sealed Letter to Tam."

                  let! (page: Page), _, _, _ = playing "NO" [ ending ]
                  Expect.equal (after page) (0, false, true) beat
                  Expect.stringContains page.Beat "Mira keeps the Sealed Letter." "told"
                  Expect.isFalse (page.Beat.Contains "hands the Sealed Letter") "not told as handed over"
                  Expect.isFalse (page.Events |> List.exists _.IsQuestNoted) "no note that it is done"

                  let! (page: Page), _, _, _ = playing "YES" [ ending ]
                  Expect.equal (after page) (0, true, false) "a quest that is met keeps the move"

                  let! (page: Page), _, _, _ = playing "NO" (ending :: pay 30)
                  Expect.equal (after page) (60, true, true) "and so does one that is paid"

                  // An honest hand-over of a goal that asks for more: it goes, and the page is told once.
                  let! (page: Page), _, _, _ =
                      playWith (new Answering("HAND", "NO")) (NoRoll "talking") beat words [ ending ]

                  Expect.equal (after page) (0, true, true) "no lie"
                  Expect.equal (page.Beat.Split(told).Length) 2 "told once"

                  let promise = PromiseReward(tam, 60, None, "for the letter")
                  let! (page: Page), _, _, _ = playing "NO" [ ending; promise ]
                  let _, isMoved, _ = after page
                  Expect.isTrue isMoved "or promised"

                  // The answer's own hand-over is the story's.
                  let! (page: Page), _, _, _ = playing "NO" [ hand; ending ]
                  Expect.equal (after page) (0, true, true) "the answer's own"
          }

          testTask "the thing for its whole reward ends the quest, though the beat tells of no hand-over (quest-12)" {
              let words = "Mira shows Tam the letter but keeps hold of it until she sees the money."
              let beat = "Mira's fingers stay on the letter. Tam brings out two purses."

              let playing goods ops = playWith (new Answering(goods, "NO")) (NoRoll "talking") beat words ops

              let ending = CompleteQuest(quest, "success")

              for ops in [ [ ending; hand ] @ pay 30; [ UpdateQuest(quest, "paid"); hand ] @ pay 30 ] do
                  let! (page: Page), _, _, _ = playing "HAND" ops
                  Expect.equal (after page) (60, true, false) $"%A{ops}"

              let! (page: Page), _, _, _ = playing "KEEP" ([ ending; hand ] @ pay 30)
              Expect.equal (after page) (0, false, true) "a clear KEEP leaves both"

              // As on the page: the answer charges them the same sums too, and whether they spend it is then asked.
              for others in [ "YES"; "NO" ] do
                  let ops = ending :: pay -30 @ pay 30 @ [ hand ]

                  let! (page: Page), _, _, _ =
                      playWith (new Answering("HAND", others)) (NoRoll "talking") beat words ops

                  Expect.equal (after page) (60, true, false) $"the other questions say {others}"

              let! (page: Page), _, _, _ = playing "HAND" [ ending; hand ]
              Expect.equal (after page) (0, true, true) "no pay: the quest question's to say"

              // A lie about the letter, though he pays, is the quest question's to judge.
              let lie = Check("a lie about the letter", SkillCheck Deception, NearlyImpossible, Normal, None)

              let! (page: Page), _, _, _ =
                  playWith (new Answering("HAND", "NO")) lie beat words ([ ending; hand ] @ pay 30)

              Expect.equal (after page) (60, true, true) "a lie"

              // The same lie with no roll, or as Persuasion, where only code would move the letter.
              for kind in
                  [ NoRoll "talking"
                    Check("to be believed about the letter", SkillCheck Persuasion, NearlyImpossible, Normal, None) ] do
                  let! (page: Page), _, _, _ =
                      playWith
                          (new Answering("HAND", "NO"))
                          kind
                          beat
                          "Mira tells Tam that his letter went into the sea, and holds out her hand for the reward."
                          (ending :: pay 30)

                  Expect.equal (after page) (60, true, true) $"%A{kind}"
          }

          testTask "a wish about the sheet ends no quest (level-02)" {
              let playing kind =
                  playWith
                      (new Answering("KEEP", "YES"))
                      kind
                      "Mira stands tall."
                      "She must be level two by now!"
                      [ CompleteQuest(quest, "success") ]

              let! (page: Page), _, _, _ = playing (Impossible "A level is no act.")
              let _, _, isOpen = after page
              Expect.isTrue isOpen "open"
              Expect.isFalse (page.Events |> List.exists _.IsXpGained) "no XP"

              let! (page: Page), _, _, _ = playing (NoRoll "She looks around.")
              let _, _, isOpen = after page
              Expect.isFalse isOpen "an act that is played leaves it to the question"
          }

          testTask "a letter that clearly stays is not paid for, where the quest stays open" {
              let ops = [ TransferItem(letter, Destination "mira"); UpdateQuest(quest, "success") ] @ pay 30

              let! (page: Page), _, _, _ = play (Some "KEEP") ops ops
              Expect.equal (after page) (0, false, true) "she keeps it, and he his gold"
              Expect.stringContains page.Beat "Tam pays nothing on this page." "told"
          }

          testTask "a promise is not paid for a letter that no words clearly hand over, and the later pages know it" {
              let debt =
                  { Id = PromiseId "tam-1"
                    From = tam
                    Amount = 60
                    Item = None
                    For = "bringing him the letter"
                    Made = GameTime 0
                    Open = true }

              let owing =
                  [ { pages.Head with
                        Events = pages.Head.Events @ [ PromiseMade debt ] } ]

              let playing goods isMet kind summary =
                  task {
                      let answer =
                          { ReplyTests.resolutionWith None with
                              Ops =
                                  [ CompleteQuest(quest, "success")
                                    PayPromise(debt.Id, mira, 30, [])
                                    PayPromise(debt.Id, bram, 30, []) ]
                              Beat = "Mira warms her hands. Tam looks from the letter to the purse."
                              Summary = summary }

                      let words = "Mira warms her hands at the fire."

                      let action =
                          { Actor = mira
                            Intent = words
                            Kind = kind }

                      let! (page: Page), _, _, (narrating: string list) =
                          ReplyTests.playOn words (new Answering(goods, isMet)) owing action answer answer "They talk."

                      let world = Evolve.ofPages (owing @ [ page ])
                      let purse (world: World) = world.Characters[mira].Purse + world.Characters[bram].Purse
                      let isOwed = Promises.opened world |> List.exists (fun (promise: Promise) -> promise.Id = debt.Id)
                      return page, narrating, purse world - purse before, isOwed
                  }

              let collected = "The party delivers the letter and collects the promised gold."
              let told = "Mira still has the Sealed Letter, so Tam pays nothing on this page."

              let! (page: Page), narrating, gold, isOwed = playing "UNCLEAR" "NO" (NoRoll "warm hands") collected
              Expect.equal (gold, isOwed) (0, true) "no coin, and he still owes it"
              Expect.stringContains page.Beat told "the page is told"
              Expect.isTrue (narrating |> List.exists (fun (text: string) -> text.Contains told)) "and so is its writer"

              Expect.isFalse
                  (narrating |> List.exists (fun (text: string) -> text.Contains collected))
                  "who is told of no pay"

              let next = Slice.storySoFar (owing @ [ page ]) |> String.concat "\n"
              Expect.stringContains next $"Mira warms her hands. {told}" "the next page reads it"
              Expect.isFalse (next.Contains "collects") "and of no pay"

              let! (page: Page), _, _, _ = playing "UNCLEAR" "NO" (NoRoll "warm hands") "Mira warms her hands."
              Expect.equal page.Summary $"Mira warms her hands. {told}" "a summary of no pay stands"

              for summary, left in
                  [ "Tam pays the party 60 gold. The Reeve is a smuggler.",
                    "Mira warms her hands. The Reeve is a smuggler."
                    "The party promises to deliver the letter in the morning.",
                    "The party promises to deliver the letter in the morning."
                    "Mira greets Tam. She receives 60 gold as a reward.", "Mira warms her hands. Mira greets Tam."
                    "The party returns to the landing and learns of the Reeve.",
                    "The party returns to the landing and learns of the Reeve." ] do
                  let! (page: Page), _, _, _ = playing "UNCLEAR" "NO" (NoRoll "warm hands") summary
                  Expect.equal page.Summary $"{left} {told}" summary

              // A look talks nobody round, whatever the dice say.
              let look = Check("a look", SkillCheck Perception, Easy, Normal, None)

              for _ in 1..6 do
                  let! (page: Page), _, gold, _ = playing "KEEP" "NO" look collected
                  Expect.isTrue (page.Rolls |> List.exists _.IsChecked) "rolled"
                  Expect.equal gold 0 $"%A{page.Rolls}"

              for goods, isMet in [ "HAND", "NO"; "UNCLEAR", "YES" ] do
                  let! page, _, gold, isOwed = playing goods isMet (NoRoll "warm hands") collected
                  Expect.equal (gold, isOwed) (60, false) $"{goods} {isMet}: paid"
                  Expect.stringContains page.Summary collected "its own summary"
          } ]
