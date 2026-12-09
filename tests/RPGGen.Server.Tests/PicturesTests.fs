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
      GpuBefore = 16000
      Freed = Ok 16500 }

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

          testTask "a picture made while ComfyUI kept its memory is kept, and the log says so" {
              let kept = { drawing with Freed = Error "ComfyUI did not free its memory: GPU memory still 25000 MiB" }
              let! result, events, _, logged = turn (fun _ _ _ -> Task.FromResult(Ok kept)) (Ok written)
              let page = Expect.wantOk result "the page"
              Expect.equal page.Image (Some "pages/1.png") "the picture stays"
              Expect.equal (ready events) [ page ] "shown once, with the picture"
              Expect.equal (List.length logged) 1 "one line in the log"
              Expect.stringContains (List.head logged) "25000 MiB" "the reason"
          }

          testTask "the picture is drawn on the server's time: a reader who goes away does not cancel it" {
              let reader = new CancellationTokenSource()
              let given = ConcurrentQueue<CancellationToken>()

              let illustrator: Pictures.Illustrator =
                  fun _ _ ct ->
                      given.Enqueue ct
                      Task.FromResult(Ok drawing)

              // The reader leaves while the text is being written, before the picture.
              let leaving: Backend.Backend =
                  { Tales = []
                    Opening = fun _ _ _ _ -> Task.FromResult(Ok written)
                    Turn =
                      fun _ _ _ _ _ ->
                          reader.Cancel()
                          Task.FromResult(Ok written) }

              let wrapped = Pictures.illustrated illustrator ignore leaving
              let! result = wrapped.Turn header before "look around" ignore reader.Token
              Expect.equal (Expect.wantOk result "the page").Image (Some "pages/1.png") "drawn anyway"

              match List.ofSeq given with
              | [ token ] -> Expect.isFalse token.IsCancellationRequested "not the reader's token"
              | other -> failtest $"asked {other.Length} times"
          }

          testTask "one picture at a time across the server" {
              let inside = ref 0 // how many drawings are running now
              let seen = ConcurrentQueue<int>() // that count as each drawing starts
              let release = TaskCompletionSource()

              let slow: Pictures.Illustrator =
                  fun _ _ _ ->
                      task {
                          seen.Enqueue(Interlocked.Increment &inside.contents)
                          do! release.Task
                          Interlocked.Decrement &inside.contents |> ignore
                          return Ok drawing
                      }

              let shared = Pictures.oneAtATime slow
              let first = shared Fixture.story 1 CancellationToken.None
              let second = shared Fixture.story 1 CancellationToken.None
              do! Task.Delay 100
              Expect.equal (List.ofSeq seen) [ 1 ] "the second waits for the first"
              release.SetResult()
              let! outcomes = Task.WhenAll [| first; second |]
              Expect.all outcomes Result.isOk "both drawn"
              Expect.equal (List.ofSeq seen) [ 1; 1 ] "never two at once"
          }

          test "the players' view keeps the picture" {
              let page = Pictures.attach drawing written
              Expect.equal (StoryView.forPlayers page).Image (Some "pages/1.png") "the path reaches the page"
          } ]
