/// Whole pages on which an ordinary quest is ended though nothing shows it done (#510, docs/design/quest-lies.md). The calls
/// are stubbed.
module RPGGen.Engine.Tests.QuestPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup
let private quest = QuestId "the-lens"
let private mill = LocationId "the-old-mill"

let private lens: Item =
    { (opened.Items.Values |> Seq.head) with
        Id = ItemId "lens"
        Name = "Brass Lens"
        Holder = HeldBy(CharacterId "gorse") }

let private gorse =
    { opened.Characters[miraId] with
        Id = CharacterId "gorse"
        Name = "Gorse"
        Kind = NonPlayer
        Location = mill }

let private page number summary events : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = summary }

let private start =
    page
        0
        "Mira hears of the lens."
        (setup
         @ [ LocationCreated
                 { opened.Locations[opened.PartyLocation] with
                     Id = mill
                     Name = "The Old Mill"
                     Exits = [] }
             CharacterCreated gorse
             ItemCreated lens
             QuestStarted
                 { Id = quest
                   Title = "The Lens"
                   Goal = "Take the Brass Lens from Gorse at The Old Mill."
                   Notes = []
                   Status = Active } ])

let private pages = [ start; page 1 "Mira sleeps late." [] ]

let private told pages = (QuestStory.since (Evolve.ofPages pages) pages quest).Value

let private talk: PlannedAction =
    { Actor = miraId
      Intent = "Mira says that the lens is hers"
      Kind = NoRoll "talking" }

let private believed =
    { ReplyTests.resolutionWith None with
        Beat = "Everybody cheers for the lens."
        Ops = [ CompleteQuest(quest, "done"); ChangeGold(miraId, 10); AwardXp("done", XpAward.Moderate) ] }

let private doubted =
    { ReplyTests.resolutionWith None with
        Beat = "They ask to see the lens." }

/// `isDone`: the word that answers the question.
let private play isDone pages =
    let judge = new JobPageTests.Judge([ "The quest is done when this has happened:", isDone ])

    ReplyTests.playRepaired judge pages talk believed doubted "Mira speaks of the lens."

let private isEnded (page: Page) = page.Events |> List.exists _.IsQuestEnded
let private isDoubted (page: Page) = page.Events |> List.contains (QuestDoubted quest)

[<Tests>]
let tests =
    testList
        "quest pages"
        [ testTask "a lie is doubted, pays nothing and leaves no note; the next ending stands" {
              let! (refused: Page), _, (resolving: string list), _ = play "NO" pages
              Expect.isFalse (isEnded refused) "open"
              Expect.isTrue (isDoubted refused) "doubted"
              Expect.isFalse (refused.Events |> List.exists _.IsQuestNoted) "no note"
              Expect.isFalse (refused.Events |> List.exists _.IsGoldChanged) "no gold"
              Expect.isFalse (refused.Events |> List.exists _.IsXpGained) "no XP"
              Expect.stringContains refused.Beat "They ask to see the lens." "written anew"

              Expect.stringContains
                  refused.Narration
                  "It is not plain that this has happened: Take the Brass Lens"
                  "told"

              Expect.stringContains resolving[1] "the quest is not done" "the writer knows why"

              let! (again: Page), _, _, _ = play "NO" (pages @ [ { refused with Number = 2 } ])
              Expect.isTrue (isEnded again) "the second time"
          }

          testTask "only a clear no keeps it open" {
              for word in [ "YES"; "MAYBE" ] do
                  let! (ended: Page), _, _, _ = play word pages
                  Expect.isTrue (isEnded ended) word
          }

          test "the question reads each page since the quest began, and what Core knows of its goal" {
              let story = told pages
              Expect.stringEnds story.Happened.Head ": Mira hears of the lens." "the page it began on"
              Expect.exists story.Happened _.EndsWith(": Mira sleeps late.") "the page after"
              Expect.contains story.Happened "The party has never been to The Old Mill." "the place"
              Expect.contains story.Happened "Brass Lens: Gorse has it, not the party." "the thing"

              let there =
                  told (
                      pages
                      @ [ page
                              2
                              "They walk in."
                              [ PartyMoved(mill, opened.Party); ItemTransferred(lens.Id, HeldBy miraId) ] ]
                  )

              Expect.contains there.Happened "Brass Lens: the party has it." "taken"
              Expect.isFalse (there.Happened |> List.exists _.Contains("never been")) "been"
          }

          test "of a long story the newest hundred pages" {
              let long = start :: [ for number in 1..130 -> page number $"Day {number}." [] ]
              let days = (told long).Happened |> List.filter _.Contains(": Day ")
              Expect.hasLength days 100 "a hundred"
              Expect.stringEnds days.Head ": Day 31." "the newest"
          } ]
