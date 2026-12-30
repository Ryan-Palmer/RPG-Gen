/// The epilogue on the server (#581, docs/design/epilogue.md): a closed book takes the one turn that asks for it, and no other.
module RPGGen.Server.Tests.EpilogueTests

open System
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private tarn: Character =
    let world = Fixture.story.World

    { world.Characters[world.Party.Head] with
        Id = CharacterId "tarn-holt"
        Name = "Tarn Holt"
        Kind = NonPlayer
        Equipped = Set.empty }

/// The canned story, closed on a page of its own. `summary` is of that page and of the one before it.
let private closed (summary: string) =
    let pages = Fixture.story.Pages |> List.truncate 2

    let page number : Page =
        { List.last pages with
            Number = number
            Rolls = []
            Actions = []
            Events = []
            Summary = summary
            Narration = summary }

    pages
    @ [ { page 2 with
            Events = [ CharacterCreated tarn ] }
        { page 3 with
            Plotted = Some DmNotebook.Empty
            Arced = Some [ ArcDrafted FakeEngine.finishedArc; BookClosed 3 ] } ]

let private turn services id (words: string) =
    task {
        let context = Http.request "POST" $"""{{"Input":"{words}"}}"""
        let! _ = Program.takeTurn services id Http.finish context
        return Http.answer context
    }

let private withBook (pages: Page list) (work: Program.Services -> string -> Task<unit>) =
    task {
        use folder = new Fixture.Stories()
        let id = $"closed-{Guid.NewGuid():N}"
        Fixture.store folder.Root { Fixture.story.Header with Id = id } pages
        let canned = FakeEngine.create "The Silver Compass" Fixture.story.Pages 0.0

        let services =
            { Fixture.services folder.Root canned with
                Pictures =
                    Pictures.none () |> Pictures.withPlotter (Plots.recorder FakeEngine.plotter folder.Root ignore) }

        do! work services id
    }

let private load (services: Program.Services) id = Expect.wantOk (Store.load services.Stories id) "loads"

[<Tests>]
let tests =
    testList
        "epilogue"
        [ testTask "the closed book offers it, takes it once, and refuses any other words" {
              do!
                  withBook (closed "Tarn Holt walked with them.") (fun services id ->
                      task {
                          Expect.equal
                              (StoryView.ofStory (load services id)).Epilogue
                              (Some Epilogue.asked)
                              "the button's words"

                          let! other = turn services id "We look around."
                          Expect.stringContains other "the book is closed" "refused"

                          let! told = turn services id Epilogue.asked
                          Expect.stringContains told "event: PageReady" "written"
                          let story = load services id
                          Expect.isTrue (Epilogue.isTold story.Pages) "stored"
                          Expect.isSome (List.last story.Pages).Plotted "its last steps are done"
                          let view = StoryView.ofStory story
                          Expect.isNone view.Epilogue "not offered again"
                          Expect.isTrue view.Ended "the tale has ended"
                          Expect.isTrue view.Header.MayFollow "and the next book may begin"

                          let! again = turn services id Epilogue.asked
                          Expect.stringContains again "the book is closed" "once"

                          Expect.isOk (Store.tearOut services.Stories id) "torn out"

                          Expect.isSome (StoryView.ofStory (load services id)).Epilogue "offered again"
                      })
          }

          testTask "a closed book with nobody to tell of offers none" {
              do!
                  withBook (closed "They walked home.") (fun services id ->
                      task {
                          Expect.isNone (StoryView.ofStory (load services id)).Epilogue "no button"
                          let! told = turn services id Epilogue.asked
                          Expect.stringContains told "the book is closed" "refused"
                      })
          } ]
