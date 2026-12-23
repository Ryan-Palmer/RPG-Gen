/// A whole story through the voice eval (#14) with a transcriber that hears the narration word for word: pages with
/// audio are scored, pages with narration and no audio are silent, a missing WAV is unscored, empty narration skipped.
module RPGGen.Eval.Tests.VoiceScoreTests

open System
open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.VoiceEval

let private rate = 48_000

let private wavBytes (seconds: float) =
    let data =
        Array.init (int (float rate * seconds)) (fun index ->
            int16 (0.5 * 32767.0 * sin (2.0 * Math.PI * 220.0 * float index / float rate)))
        |> Array.collect BitConverter.GetBytes

    Array.append (Speech.wavHeader rate data.Length) data

let private page number narration audio : Page =
    { Number = number
      Input = ""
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
      Events = []
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = audio
      Timings = Map.empty }

let private header: StoryHeader =
    { LogVersion = 1
      Id = "lantern"
      Title = "The Lantern"
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let private narration = "The road was long and the lantern burned low."

[<Tests>]
let tests =
    testList
        "voice score"
        [ testTask "scored, silent, unscored and skipped pages of one story" {
              let folder = Capture.tempFolder "voice-score"
              Directory.CreateDirectory(Path.Combine(folder, "voice")) |> ignore
              File.WriteAllBytes(Path.Combine(folder, "voice", "1.wav"), wavBytes 2.0)

              let story: Store.Story =
                  { Header = header
                    Pages =
                      [ page 0 "" None
                        page 1 narration (Some "voice/1.wav")
                        page 2 narration None
                        page 3 narration (Some "voice/3.wav") ] }

              let hears: Transcribe = fun _ -> Task.FromResult(Ok narration)
              let! scorecard = VoiceEval.score hears "http://127.0.0.1:8766/" folder story
              Expect.equal scorecard.Story "lantern" "story id"
              Expect.equal scorecard.Marks marks "the marks"

              Expect.equal
                  (scorecard.Pages |> List.map (fun score -> score.Page, score.Errors))
                  [ 1, 0 ]
                  "page 1 heard exactly"

              Expect.equal scorecard.Silent [ 2 ] "no audio"
              Expect.equal (scorecard.Unscored |> List.map _.Page) [ 3 ] "the WAV is missing"
              Expect.equal scorecard.Summary.Pages 1 "one page in the summary"
              Expect.equal scorecard.Summary.Wer 0.0 "no errors"
          } ]
