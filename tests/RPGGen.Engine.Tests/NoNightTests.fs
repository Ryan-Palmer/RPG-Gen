/// A long rest that the rules refuse, through a whole turn: the page's account says that nobody slept, whatever the answer says
/// (docs/design/long-stories.md).
module RPGGen.Engine.Tests.NoNightTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private miraId = CharacterId "mira"

/// The last night ended so many hours before 17:40, and they lie down so many hours after it.
let private bed before hours =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let start = Evolve.fold Evolve.empty setup

        let first =
            { NotebookPromptTests.blank 0 with
                Events =
                    setup
                    @ [ LongRestEnded(GameTime(World.minutes start.Clock - before * 60)); TimeAdvanced(hours * 60) ]
                Narration = "The rain falls." }

        let resolution: Resolution =
            { Beat = "Sleep comes, though it is heavy."
              Reply = None
              Ops = []
              Time = Moments 6
              Illustration = { Shot = "a dark loft"; Mood = "calm" }
              Summary = "The party takes a long rest." }

        let night: PlannedAction =
            { Actor = miraId
              Intent = "Mira lies down"
              Kind = TakeRest LongRest }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ night ] })
                Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                Narrator = DrawnInTests.agent "narrator" "The night is long." }

        let! page =
            Pipeline.turn engine PipelineTests.header [ first ] "Mira takes a long rest." ignore CancellationToken.None

        return Expect.wantOk page "played"
    }

/// They woke `hours` hours ago.
let private turn hours = bed 0 hours

[<Tests>]
let tests =
    testList
        "a night that the rules refuse"
        [ testTask "its page keeps for later pages that nobody slept" {
              let! (page: Page) = turn 14
              Expect.isTrue (page.Rolls |> List.exists _.IsRefused) "refused"
              Expect.stringContains page.Summary "nobody gets a night's sleep" "in the summary"
              Expect.stringContains page.Beat "nobody gets a night's sleep" "and for the storyteller"
          }

          testTask "a night that they get is told as it was" {
              let! (page: Page) = turn 20
              Expect.isFalse (page.Rolls |> List.exists _.IsRefused) "had"
              Expect.equal page.Summary "The party takes a long rest." "nothing added"
              Expect.isFalse (page.Beat.Contains "sit up") "they sleep at once"
          }

          testTask "one that begins later is told so" {
              // Sleep begins at 01:40.
              let! (page: Page) = bed 8 1
              Expect.isTrue (page.Events |> List.exists _.IsLongRestEnded) "had"

              Expect.stringStarts
                  page.Beat
                  "When they lie down for the night it is too soon to sleep"
                  "before the account"

              Expect.stringContains page.Beat "they sit up for a good while first" "for the storyteller"

              // They woke at 17:40 and lie down an hour later: sleep begins at 09:40.
              let! (page: Page) = turn 1
              Expect.stringContains page.Beat "sit up until it is day" "a night by the fire"
          } ]
