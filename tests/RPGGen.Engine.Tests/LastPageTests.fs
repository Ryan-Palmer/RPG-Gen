/// #569, docs/design/last-page.md: both writers are told of the book's last page, at the end of their requests, and of no
/// other page.
module RPGGen.Engine.Tests.LastPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private bram: PlannedAction =
    { Actor = CharacterId "bram"
      Intent = "Bram looks back at the sea"
      Kind = NoRoll "ordinary" }

let private opening =
    { ArcStepTests.openingPage () with
        Narration = "The rain falls." }

let private ended =
    { opening with
        Arced = Some [ ActEnded(1, 0); ActBegan(2, 0); ActEnded(2, 0); ActBegan(3, 0); ActEnded(3, 0) ] }

let private requests (page: Page) =
    task {
        let! _, resolve, narrate, _ =
            FallenWordsTests.turnOn [] [ page ] "Bram looks back at the sea." [ bram ] ignore

        return resolve, narrate
    }

let private last = "THIS IS THE LAST PAGE OF THE BOOK"

[<Tests>]
let tests =
    testList
        "the last page (#569)"
        [ testTask "both writers are told, last of all" {
              let! resolve, narrate = requests ended
              let resolve: string = resolve
              let narrate: string = narrate
              Expect.stringContains resolve last "the Resolver"
              Expect.stringEnds narrate Prompts.lastPageNote "the Narrator"
          }

          testTask "no other page has a word of it" {
              let! resolve, narrate = requests opening

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains last) "an ordinary page"
          } ]
