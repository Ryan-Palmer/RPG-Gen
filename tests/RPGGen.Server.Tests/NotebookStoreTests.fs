/// notebook.jsonl beside the page log (#30): the DM's notebook after a page is merged on load and folded into the
/// world; a torn-out page takes its line with it; a fork keeps the lines up to its page; a torn line is skipped.
module RPGGen.Server.Tests.NotebookStoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private header: StoryHeader =
    { Fixture.story.Header with
        Id = "plotted"
        Parent = None }

let private page (number: int) : Page =
    { Fixture.story.Pages.Head with
        Number = number
        Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
        Asides = None
        Chronicle = None
        Plotted = None }

/// A notebook that can be told apart by `mark`.
let private notebook (mark: string) = Fixture.hiddenNotebook mark |> fst

/// A fresh stories folder holding a story with `count` pages, removed after `test`.
let private withStory (count: int) (test: Store.StoriesRoot -> unit) =
    let root = Path.Combine(Path.GetTempPath(), $"rpggen-notebook-{Guid.NewGuid():N}")
    let stories = Store.StoriesRoot root

    try
        Expect.isOk (Store.create stories header) "created"

        for number in 0 .. count - 1 do
            Expect.isOk (Store.append stories header.Id (page number)) $"page {number}"

        test stories
    finally
        if Directory.Exists root then
            Directory.Delete(root, true)

let private load stories id = Expect.wantOk (Store.load stories id) "loads"

[<Tests>]
let tests =
    testList
        "notebook store"
        [ test "a recorded notebook is on its page and in the world; the latest line for a page wins" {
              withStory 3 (fun stories ->
                  Expect.equal (load stories header.Id).World.Notebook DmNotebook.Empty "empty before any plot step"
                  Expect.isOk (Store.appendNotebook stories header.Id 0 (notebook "after-0")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "first-try")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded again"
                  let story = load stories header.Id

                  Expect.equal
                      (story.Pages |> List.map _.Plotted)
                      [ Some(notebook "after-0"); None; Some(notebook "after-2") ]
                      "each line on its page"

                  Expect.equal story.World.Notebook (notebook "after-2") "the world holds the latest"

                  Expect.equal
                      (Evolve.ofPages (List.take 2 story.Pages)).Notebook
                      (notebook "after-0")
                      "paging back shows the notebook as it stood then"

                  let log = File.ReadAllText(Path.Combine(Store.folder stories header.Id, "pages.jsonl"))
                  Expect.isFalse (log.Contains "after-0") "never written in pages.jsonl")
          }

          test "a torn-out page takes its notebook with it" {
              withStory 3 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"
                  Expect.isOk (Store.tearOut stories header.Id) "torn out"
                  let story = load stories header.Id
                  Expect.equal story.World.Notebook (notebook "after-1") "back to the plan before the page"
                  // A page written again under the torn number starts with no notebook of its own.
                  Expect.isOk (Store.append stories header.Id (page 2)) "written again"
                  Expect.isNone (load stories header.Id).Pages[2].Plotted "the torn page's notebook is gone")
          }

          test "a fork keeps the notebook up to its page" {
              withStory 3 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"

                  let fork = Expect.wantOk (Store.fork stories header.Id 1 7UL DateTimeOffset.UnixEpoch) "forked"

                  let forked = load stories fork.Id
                  Expect.equal forked.Pages.Length 2 "pages 0 and 1"
                  Expect.equal forked.World.Notebook (notebook "after-1") "the same plan at the fork"
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-2") "the parent is untouched")
          }

          test "a torn last line is skipped, and the next record cuts it off" {
              withStory 2 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 0 (notebook "after-0")) "recorded"
                  let path = Path.Combine(Store.folder stories header.Id, "notebook.jsonl")
                  File.AppendAllText(path, """{"Number":1,"Notebook":{"Secrets":[{"Tru""")
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-0") "the torn line is not read"
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded over it"
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-1") "the new line is read"
                  Expect.equal (File.ReadAllLines path).Length 2 "two whole lines")
          }

          test "a story that is not there records nothing" {
              withStory 1 (fun stories ->
                  Expect.isError (Store.appendNotebook stories "no-such-story" 0 DmNotebook.Empty) "refused")
          } ]
