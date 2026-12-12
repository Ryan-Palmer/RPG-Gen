/// Retrieval's memories on the server (#31, docs/design/retrieval.md): after a stored page its memories are embedded,
/// with the chronicle entry written after it, and kept in memory.jsonl; nothing of it reaches the players; a failure
/// never costs the page; a fork starts without the file.
module RPGGen.Server.Tests.MemoriesTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private header: StoryHeader =
    { Fixture.story.Header with
        Id = "remembered"
        Parent = None }

let private page (number: int) : Page =
    { Fixture.story.Pages.Head with
        Number = number
        Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
        Summary = $"Page {number} happened."
        Beat = $"On page {number} the party did thing number {number}."
        Asides = None
        Chronicle = None
        Plotted = None }

/// A recaller over the word-hash embedder with its vectors kept in `stories`.
let private recaller (embedder: Recall.Embedder) (stories: Store.StoriesRoot) : Recall.Recaller =
    { Embedder = embedder
      Model = "test-embedder"
      Shelf = Store.shelf stories
      Settings = Recall.defaults
      Recent = Recall.inMemoryRecent () }

/// Write `next` after `before` through the server's page step: the fake chronicler, then the rememberer.
let private written
    (stories: Store.StoriesRoot)
    (embedder: Recall.Embedder)
    (log: string -> unit)
    (before: Page list)
    (next: Page)
    (emit: Pipeline.TurnEvent -> unit)
    =
    let write (_: string) (_: CancellationToken) = Task.FromResult(Ok FakeEngine.chronicle)

    let engraver =
        Pictures.none ()
        |> Pictures.withChronicler (Chronicles.recorder write stories log)
        |> Pictures.withRememberer (Memories.recorder (recaller embedder stories) log)

    let writer (send: Backend.Emit) (_: CancellationToken) =
        send (Pipeline.PageReady next)
        Task.FromResult(Ok next)

    Pictures.pageThenPicture engraver stories header before writer ignore emit CancellationToken.None

/// A fresh stories folder holding the story's first `count` pages, removed after `test`.
let private withStory (count: int) (test: Store.StoriesRoot -> Task<unit>) =
    task {
        let root = Path.Combine(Path.GetTempPath(), $"rpggen-memories-{Guid.NewGuid():N}")
        let stories = Store.StoriesRoot root

        try
            Expect.isOk (Store.create stories header) "created"

            for number in 0 .. count - 1 do
                Expect.isOk (Store.append stories header.Id (page number)) $"page {number}"

            do! test stories
        finally
            if Directory.Exists root then
                Directory.Delete(root, true)
    }

[<Tests>]
let tests =
    testList
        "memories on the server"
        [ testTask "after a stored page its memories are embedded with its new chronicle entry, and nothing is sent" {
              do!
                  withStory 7 (fun stories ->
                      task {
                          let events = ConcurrentQueue<Pipeline.TurnEvent>()
                          let logged = ConcurrentQueue<string>()
                          let before = (Expect.wantOk (Store.load stories header.Id) "loads").Pages

                          // Page 7 makes a chronicle entry due (8 pages since the opening).
                          let! result = written stories Recall.lexical logged.Enqueue before (page 7) events.Enqueue
                          Expect.isOk result "the page"
                          Expect.isEmpty logged "nothing went wrong"

                          let story = Expect.wantOk (Store.load stories header.Id) "loads"
                          let entry = Expect.wantSome story.Pages.[7].Chronicle "the entry is on page 7"
                          let memo = Store.memo stories header.Id
                          let keyOf (memory: Recall.Memory) = Recall.key "test-embedder" (Recall.document memory)
                          let memories = story.Pages |> List.collect Recall.batch

                          Expect.equal memories.Length 9 "eight pages and the entry"

                          Expect.all
                              memories
                              (fun memory -> memo.ContainsKey(keyOf memory))
                              "every memory has its vector"

                          Expect.exists
                              memories
                              (fun memory -> memory.Source.IsOfEntry && memory.Text = entry.ThesePages)
                              "the new entry is among them"

                          // The players are sent the page and the chronicle entry, never a vector or a memory.
                          let sent =
                              events |> Seq.map (StoryView.eventForPlayers >> Json.serialize) |> String.concat "\n"

                          Expect.isFalse (sent.Contains "Vector") "no vector in the stream"
                          Expect.isFalse (sent.Contains Recall.documentPrefix) "no memory in the stream"
                      })
          }

          testTask "an embedder that is away never costs the page" {
              do!
                  withStory 2 (fun stories ->
                      task {
                          let logged = ConcurrentQueue<string>()
                          let away = Recall.embedderOf (fun _ -> raise (HttpRequestException "connection refused"))
                          let before = (Expect.wantOk (Store.load stories header.Id) "loads").Pages
                          let! result = written stories away logged.Enqueue before (page 2) ignore

                          Expect.isOk result "the page is written all the same"

                          Expect.equal
                              (Expect.wantOk (Store.load stories header.Id) "loads").Pages.Length
                              3
                              "and stored"

                          Expect.isEmpty (Store.memo stories header.Id) "with nothing remembered"
                          Expect.stringContains (Seq.exactlyOne logged) "not remembered" "logged"
                          Expect.stringContains (Seq.exactlyOne logged) "connection refused" "with the reason"
                      })
          }

          testTask "a fork starts without the memo and fills it again; the parent's stays" {
              do!
                  withStory 3 (fun stories ->
                      task {
                          let pages = (Expect.wantOk (Store.load stories header.Id) "loads").Pages
                          let parent = recaller Recall.lexical stories
                          let! learned = Recall.remember parent header.Id pages CancellationToken.None
                          Expect.equal learned (Ok 3) "the parent's three pages"

                          let forked =
                              Expect.wantOk (Store.fork stories header.Id 1 7UL DateTimeOffset.UtcNow) "forked"

                          Expect.isEmpty (Store.memo stories forked.Id) "the fork has no memory.jsonl"

                          let child = (Expect.wantOk (Store.load stories forked.Id) "the fork loads").Pages
                          let! again = Recall.remember parent forked.Id child CancellationToken.None
                          Expect.equal again (Ok 2) "its two pages are embedded again"
                          Expect.equal (Store.memo stories header.Id).Count 3 "the parent's memo is as it was"
                      })
          } ]
