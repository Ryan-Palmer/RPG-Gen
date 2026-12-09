/// Pictures on new pages: the backend's page is held until its picture is drawn, then shown and returned once; a
/// picture that cannot be made never costs the page.
module RPGGen.Server.Tests.PicturesTests

open System
open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private header = Fixture.story.Header
let private before = Fixture.story.Pages |> List.take 1
let private written = { (List.item 1 Fixture.story.Pages) with Image = None; ImagePrompt = None }

/// A backend whose turn streams a stage and then the page (or fails), as the real pipeline does.
let private backend (outcome: Result<Page, string>) : Backend.Backend =
    let write (emit: Backend.Emit) =
        emit (Pipeline.Stage "narrating")
        outcome |> Result.iter (fun page -> emit (Pipeline.PageReady page))
        Task.FromResult outcome

    { Tales = []
      Opening = fun _ _ emit _ -> write emit
      Turn = fun _ _ _ emit _ -> write emit }

let private drawing: Illustrate.Illustration =
    { Image = "pages/1.png"
      Prompt = "A wide shot."
      Seed = 7UL
      Cast = []
      Portraits = [ "portraits/mira.png" ]
      Timings = Map [ "page", 15.0; "free", 1.5; "portrait-mira", 11.0 ]
      GpuMegabytes = 16000, 16500 }

/// Run one turn through the wrapped backend: its outcome, its events, the stories the illustrator was given and
/// what was logged.
let private turn
    (illustrator: Pictures.Illustrator)
    (outcome: Result<Page, string>)
    : Task<Result<Page, string> * Pipeline.TurnEvent list * (Store.Story * int) list * string list> =
    task {
        let events = ConcurrentQueue<Pipeline.TurnEvent>()
        let asked = ConcurrentQueue<Store.Story * int>()
        let logged = ConcurrentQueue<string>()

        let watched: Pictures.Illustrator =
            fun story number ct ->
                asked.Enqueue(story, number)
                illustrator story number ct

        let wrapped = Pictures.illustrated watched logged.Enqueue (backend outcome)
        let! result = wrapped.Turn header before "look around" events.Enqueue CancellationToken.None
        return result, List.ofSeq events, List.ofSeq asked, List.ofSeq logged
    }

let private ready (events: Pipeline.TurnEvent list) =
    events
    |> List.choose (function
        | Pipeline.PageReady page -> Some page
        | _ -> None)

let private stages (events: Pipeline.TurnEvent list) =
    events
    |> List.choose (function
        | Pipeline.Stage name -> Some name
        | _ -> None)

[<Tests>]
let tests =
    testList
        "pictures"
        [ testTask "a drawn page carries its picture, shown once, after the illustrating stage" {
              let! result, events, asked, logged = turn (fun _ _ _ -> Task.FromResult(Ok drawing)) (Ok written)
              let page = Expect.wantOk result "the page"
              Expect.equal page.Image (Some "pages/1.png") "the picture's path"
              Expect.equal page.ImagePrompt (Some "A wide shot.") "the prompt"
              Expect.equal (ready events) [ page ] "one PageReady, with the picture"
              Expect.equal (stages events) [ "narrating"; "illustrating" ] "the backend's stages, then illustrating"
              Expect.isEmpty logged "nothing to report"

              match asked with
              | [ (story: Store.Story), number ] ->
                  Expect.equal number written.Number "the new page's number"
                  Expect.equal story.Pages (before @ [ written ]) "the story so far with the new page last"
                  Expect.equal story.Header header "the story's header"
              | other -> failtest $"the illustrator should be asked once, was asked {other.Length} times"
          }

          testTask "the picture's timings join the page's under their own names" {
              let! result, _, _, _ = turn (fun _ _ _ -> Task.FromResult(Ok drawing)) (Ok written)
              let page = Expect.wantOk result "the page"

              for stage, seconds in [ "picture", 15.0; "picture-free", 1.5; "portrait-mira", 11.0 ] do
                  Expect.equal (page.Timings.TryFind stage) (Some seconds) stage

              for KeyValue(stage, seconds) in written.Timings do
                  Expect.equal (page.Timings.TryFind stage) (Some seconds) $"the page's own {stage}"
          }

          testTask "a picture that fails leaves the page whole, without one, and says why" {
              let! result, events, _, logged = turn (fun _ _ _ -> Task.FromResult(Error "ComfyUI is not answering")) (Ok written)
              let page = Expect.wantOk result "the page is still written"
              Expect.equal page written "unchanged"
              Expect.equal (ready events) [ written ] "shown once"
              Expect.equal (List.length logged) 1 "one line in the log"
              Expect.stringContains (List.head logged) "ComfyUI is not answering" "the reason"
          }

          testTask "an illustrator that throws is a failed picture, not a failed page" {
              let! result, events, _, logged = turn (fun _ _ _ -> raise (InvalidOperationException "boom")) (Ok written)
              Expect.equal (Expect.wantOk result "the page") written "unchanged"
              Expect.equal (List.length (ready events)) 1 "shown once"
              Expect.stringContains (List.head logged) "boom" "the reason"
          }

          testTask "a failed turn is not illustrated" {
              let! result, events, asked, _ = turn (fun _ _ _ -> Task.FromResult(Ok drawing)) (Error "the model did not answer")
              Expect.equal result (Error "the model did not answer") "the turn's own error"
              Expect.isEmpty asked "no picture asked for"
              Expect.isFalse (stages events |> List.contains "illustrating") "no illustrating stage"
          }

          testTask "the opening page is drawn too, as page 0 of a story with no pages before it" {
              let asked = ConcurrentQueue<Store.Story * int>()

              let illustrator: Pictures.Illustrator =
                  fun story number _ ->
                      asked.Enqueue(story, number)
                      Task.FromResult(Ok { drawing with Image = "pages/0.png" })

              let opening = Fixture.story.Pages.Head
              let wrapped = Pictures.illustrated illustrator ignore (backend (Ok opening))
              let! result = wrapped.Opening (Backend.FromTale "test") header ignore CancellationToken.None
              Expect.equal (Expect.wantOk result "the opening").Image (Some "pages/0.png") "the plate"
              Expect.equal (List.ofSeq asked |> List.map (fun (story, number) -> story.Pages, number)) [ [ opening ], 0 ] "page 0 alone"
          }

          test "the players' view keeps the picture" {
              let page = Pictures.attach drawing written
              Expect.equal (StoryView.forPlayers page).Image (Some "pages/1.png") "the path reaches the page"
          } ]
