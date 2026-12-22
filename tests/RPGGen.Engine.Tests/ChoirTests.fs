/// The `choir` cassette (#275): whole turns at a set piece, replayed with no GPU: a wrong try, a part met, then two bell
/// blows that the attack question refused (as recorded; the way opening is in SetPieceStepTests). After a
/// change to a turn's or a set piece's prompts or schemas re-record it with
///   dotnet run --project src/RPGGen.Eval -- play --choir --record tests/RPGGen.Engine.Tests/cassettes/choir
/// (delete the old folder first).
module RPGGen.Engine.Tests.ChoirTests

open System
open System.IO
open System.Threading
open Expecto
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests
open RPGGen.Eval

let private cassette = Path.Combine(AppContext.BaseDirectory, "cassettes", "choir")

let private header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "choir"
      Title = "replay"
      Seed = 42UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// The page `play --choir` starts from (`SetPieceSet.openingPage`).
let private start =
    let events = Expect.wantOk (Setup.opening Samples.drownedBell) "the opening"

    { blank 0 with
        Events = events @ SetPieceFixtures.choirEvents (Evolve.fold Evolve.empty events)
        Summary = SetPieceFixtures.choir.Situation
        Narration = SetPieceFixtures.choir.Situation }
    |> Samples.withSetup SetPieceFixtures.choirGear

let private playAll () : Threading.Tasks.Task<Page list> =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults

        return!
            TaskSeq.ofList SetPieceFixtures.choirScript
            |> TaskSeq.foldAsync
                (fun (pages: Page list) input ->
                    task {
                        let! turn = Pipeline.turn engine header pages input ignore CancellationToken.None
                        return pages @ [ Expect.wantOk turn $"the turn '{input}' replays" ]
                    })
                [ Expect.wantOk start "the setup" ]
    }

[<Tests>]
let tests =
    testList
        "choir (cassette)"
        [ testTask "a wrong try raises the alarm, a part is met, and refused acts leave the piece as it was" {
              let! (pages: Page list) = playAll ()
              let has test (page: Page) = page.Events |> List.exists test
              Expect.isTrue (has _.IsAlarmRaised pages[1]) "a wrong try"
              Expect.isFalse (has _.IsPartMet pages[1]) "meets nothing"
              Expect.isTrue (has _.IsPartMet pages[2]) "the lamp"
              Expect.isFalse (has _.IsAlarmRaised pages[2]) "and no alarm"

              Expect.isFalse
                  (has (fun event -> event.IsPartMet || event.IsAlarmRaised || event.IsSetPieceWon) pages[3])
                  "refused acts change nothing"

              Expect.isSome (StoryArc.facing (Evolve.ofPages pages)) "the way is still shut"

              // A missed request would read as no odds, and so as NO.
              for page in pages[1..2] do
                  Expect.isGreaterThan page.Timings["partasked"] 0.0 $"page {page.Number} asked its questions"
          } ]
