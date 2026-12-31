/// The rolling chronicle (#29): when an entry is due, what the chronicler is told, how the slice tells the story so far
/// with an entry, chronicle.jsonl beside the page log (tear-out and fork), the background step after a stored page, and
/// the Journal's view.
module RPGGen.Server.Tests.ChronicleTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private header (id: string) : StoryHeader =
    { Fixture.story.Header with
        Id = id
        Parent = None }

/// Page `number` of a story: the fixture's opening events on page 0, none after; its own summary, words and beat.
let private page (number: int) : Page =
    { Fixture.story.Pages.Head with
        Number = number
        Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
        Beat = $"secret beat {number}"
        Summary = $"summary {number}"
        Narration = $"the words of page {number}"
        Asides = None
        Counter = None
        Chronicle = None
        Plotted = None }

let private entry (from: int) (through: int) : Chronicle =
    { From = from
      ThesePages = $"pages {from} to {through} told"
      WholeStory = $"the story to page {through}" }

let private pages (count: int) = List.init count page

/// `pages` with an entry on page `number` (covering from `from`).
let private chronicled (number: int) (from: int) (story: Page list) =
    story
    |> List.map (fun one ->
        if one.Number = number then
            { one with
                Chronicle = Some(entry from number) }
        else
            one)

/// A fresh stories folder holding a story with `count` pages, removed after `test`.
let private withStory (count: int) (test: Store.StoriesRoot -> StoryHeader -> Task<'result>) : Task<'result> =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root
        let story = header "chronicled"

        Fixture.store stories story (pages count)

        return! test stories story
    }

type private Step =
    | Turn
    | Chronicle
    | TearOut

type private StepsArb =
    static member Steps() =
        Gen.listOf (Gen.frequency [ 4, Gen.constant Turn; 2, Gen.constant Chronicle; 2, Gen.constant TearOut ])
        |> Arb.fromGen

let private config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<StepsArb> ]
        maxTest = 60 }

/// The pages written by `steps` after the opening, and the entry on each (the model).
let private play (stories: Store.StoriesRoot) (id: string) (steps: Step list) =
    let step (model: (int * Chronicle option) list) (next: Step) =
        let last = List.length model - 1

        match next with
        | Turn ->
            Expect.isOk (Store.append stories id (page (last + 1))) "appended"
            model @ [ last + 1, None ]
        | Chronicle ->
            let written = entry 0 last
            Expect.isOk (Store.appendChronicle stories id last written) "recorded"
            model |> List.map (fun (number, kept) -> number, (if number = last then Some written else kept))
        | TearOut when last = 0 -> model
        | TearOut ->
            Expect.isOk (Store.tearOut stories id) "torn out"
            List.take last model

    steps |> List.fold step [ 0, None ]

let private entriesOf (story: Store.Story) = story.Pages |> List.map (fun one -> one.Number, one.Chronicle)

[<Tests>]
let tests =
    testList
        "rolling chronicle (#29)"
        [ test "an entry is due once eight pages have been written since the last one" {
              Expect.isFalse (TablePrompts.chronicleDue []) "no pages"
              Expect.isFalse (TablePrompts.chronicleDue (pages 7)) "the opening to page 6"
              Expect.isTrue (TablePrompts.chronicleDue (pages 8)) "the opening to page 7"
              Expect.isFalse (TablePrompts.chronicleDue (pages 15 |> chronicled 7 0)) "seven since page 7"
              Expect.isTrue (TablePrompts.chronicleDue (pages 16 |> chronicled 7 0)) "eight since page 7"
              Expect.isTrue (TablePrompts.chronicleDue (pages 40)) "an old story with none: due at once"
          }

          test "with no entry the story so far is one line per page, as before" {
              Expect.equal
                  (Slice.storySoFar (pages 3))
                  [ ""; "STORY SO FAR (one line per page):"; "0. summary 0"; "1. summary 1"; "2. summary 2" ]
                  "unchanged"

              Expect.isEmpty (Slice.storySoFar []) "nothing before the opening"
          }

          test "with an entry: the whole story in short to its page, then one line per page since" {
              let story = pages 11 |> chronicled 3 0 |> chronicled 7 4

              Expect.equal
                  (Slice.storySoFar story)
                  [ ""
                    "STORY SO FAR (pages 0 to 7, in short):"
                    "the story to page 7"
                    ""
                    "SINCE THEN (one line per page):"
                    "8. summary 8"
                    "9. summary 9"
                    "10. summary 10" ]
                  "the latest entry"

              Expect.equal
                  (Slice.storySoFar (pages 8 |> chronicled 7 0))
                  [ ""; "STORY SO FAR (pages 0 to 7, in short):"; "the story to page 7" ]
                  "nothing since"

              Expect.stringContains
                  (Slice.stateSlice (Evolve.ofPages story) story)
                  "STORY SO FAR (pages 0 to 7, in short):"
                  "in the slice"
          }

          test "the chronicler reads the last entry and the pages since, the newest in full, never the beat" {
              let story = pages 20 |> chronicled 1 0
              let prompt = TablePrompts.chronicleUser "The Silver Compass" [ "Mira"; "Bram" ] story

              Expect.stringContains prompt "STORY: The Silver Compass" "title"
              Expect.stringContains prompt "THE PARTY: Mira, Bram" "party"
              Expect.stringContains prompt "THE CHRONICLE SO FAR (the opening to page 1):\nthe story to page 1" "last"
              Expect.isFalse (prompt.Contains "summary 1\n") "nothing from before the entry"
              // Pages 2 to 11 by their summaries, 12 to 19 in full.
              Expect.stringContains prompt "Page 2: summary 2\nPage 3: summary 3" "older pages: summaries only"
              Expect.isFalse (prompt.Contains "the words of page 11") "older pages' words left out"
              Expect.stringContains prompt "Page 12: summary 12\nthe words of page 12" "newest in full"
              Expect.stringContains prompt "the words of page 19" "the last page"
              Expect.isFalse (prompt.Contains "secret beat") "never the beat"

              let first = TablePrompts.chronicleUser "T" [] (pages 8)
              Expect.stringContains first "The opening: summary 0\nthe words of page 0" "the opening, in full"
              Expect.isFalse (first.Contains "THE CHRONICLE SO FAR") "no earlier entry"
          }

          test "an answer becomes an entry from the page after the last one; an empty one is refused" {
              let reply: Schema.ChronicleReply =
                  { ThesePages = "  They met Tam.\n\nThen   rain. "
                    WholeStory = "All of it." }

              let story = pages 16 |> chronicled 7 0

              Expect.equal
                  (TablePrompts.tidyChronicle story reply)
                  (Ok
                      { From = 8
                        ThesePages = "They met Tam. Then rain."
                        WholeStory = "All of it." })
                  "tidied"

              Expect.equal
                  (TablePrompts.tidyChronicle (pages 8) reply |> Result.map _.From)
                  (Ok 0)
                  "the first covers the opening"

              Expect.isError (TablePrompts.tidyChronicle story { reply with WholeStory = " " }) "empty"

              let long = String.replicate 300 "The party walks on. "
              let cut = TablePrompts.tidyChronicle story { reply with ThesePages = long } |> Result.map _.ThesePages

              Expect.isTrue
                  (cut |> Result.exists (fun text -> text.Length <= TablePrompts.maxThesePages && text.EndsWith "."))
                  "the pages' account is cut at a sentence"
          }

          test "an over-long whole story is thinned from its oldest sentences on, never cut at its end (#152, #582)" {
              let reply: Schema.ChronicleReply =
                  { ThesePages = "Mira found the silver key."
                    WholeStory =
                      "Tam hired them at the mill. "
                      + String.replicate 91 "The party walked on. "
                      + "They swore to come back. On page 15 Mira found the silver key." }

              Expect.isGreaterThan reply.WholeStory.Length 1900 "longer than the book keeps"
              let story = pages 16 |> chronicled 7 0

              let thinned =
                  TablePrompts.tidyChronicle story reply |> Result.map _.WholeStory |> Result.defaultValue "refused"

              Expect.isLessThan thinned.Length 1201 "as short as code's own, so that the next answer has room"

              Expect.stringStarts
                  thinned
                  "Tam hired them at the mill. The party walked on."
                  "the story's first sentence stays"

              Expect.stringEnds
                  thinned
                  "The party walked on. They swore to come back. On page 15 Mira found the silver key."
                  "and all of its newest"

              let unbroken =
                  { reply with
                      WholeStory = String.replicate 300 "walking " + "to the mill." }

              Expect.isError
                  (TablePrompts.tidyChronicle story unbroken)
                  "one endless sentence cannot be thinned: code writes"

              // Spaces are collapsed before the length is checked: a story the book can keep is kept whole.
              let spaced =
                  { reply with
                      WholeStory = String.replicate 70 "The party walked on.   \n" + "Mira found the key." }

              Expect.equal
                  (TablePrompts.tidyChronicle story spaced |> Result.map _.WholeStory)
                  (Ok(String.replicate 70 "The party walked on. " + "Mira found the key."))
                  "fits once tidied"

              Expect.isOk (TablePrompts.tidyChronicle story FakeEngine.chronicle) "the fake chronicler's entry fits"
          }

          testProperty "whatever the chronicler writes, every page is in the slice that follows (#152)"
          <| fun (words: NonNegativeInt) (count: PositiveInt) ->
              let story = pages (8 + count.Get % 24) |> chronicled 7 0

              let reply: Schema.ChronicleReply =
                  { ThesePages = "They walked."
                    WholeStory =
                      String.replicate (1 + words.Get * 13 % 400) "walked " + "and found the key on the last page." }

              let after =
                  match TablePrompts.tidyChronicle story reply with
                  | Ok chronicle ->
                      Expect.stringContains chronicle.WholeStory "found the key on the last page." "kept whole"

                      story
                      |> List.mapi (fun index one ->
                          if index = story.Length - 1 then { one with Chronicle = Some chronicle } else one)
                  | Error _ -> story

              let lines = Slice.storySoFar after

              let told =
                  Slice.latestChronicle after |> Option.map (fun (one, _) -> one.Number) |> Option.defaultValue -1

              for one in after do
                  if one.Number > told then
                      Expect.contains lines $"{one.Number}. {one.Summary}" $"page {one.Number} in the slice"

          test "code's entry is the last whole story, then what is new (#269)" {
              let story = pages 16 |> chronicled 7 0
              let entry = TablePrompts.foldedChronicle story (Some "They met Tam.")

              let summaries = String.Join(" ", [ for number in 8..15 -> $"summary {number}." ])

              Expect.equal
                  entry
                  (Some
                      { From = 8
                        ThesePages = "They met Tam."
                        WholeStory = $"the story to page 7 {summaries}" })
                  "an account that leaves most pages out: their summaries"

              let account = "They met Tam at the mill and he showed them the way to the old quarry."

              Expect.equal
                  (TablePrompts.foldedChronicle story (Some account) |> Option.map _.WholeStory)
                  (Some $"the story to page 7 {account}")
                  "the answer's own account of the new pages, in place of their summaries"

              Expect.equal
                  (TablePrompts.foldedChronicle story None |> Option.map _.ThesePages)
                  (Some summaries)
                  "with no account read, the Journal shows the summaries"

              let blank = pages 8 |> List.map (fun one -> { one with Summary = " " })
              Expect.isNone (TablePrompts.foldedChronicle blank None) "nothing to tell"
          }

          test "code's entry has the captions without code's notes, and all that comes after a note (#582)" {
              let noted =
                  pages 16
                  |> chronicled 7 0
                  |> List.map (fun one ->
                      match one.Number with
                      | 9 ->
                          { one with
                              Summary =
                                  "They look round the yard. Still in plain view: A goat stands on the roof. It eats the thatch." }
                      | 12 ->
                          { one with
                              Summary =
                                  "They ask the price. Nothing is bought yet: no coin is paid, and nothing changes hands." }
                      | _ -> one)

              let clean =
                  String.Join(
                      " ",
                      [ for number in 8..15 ->
                            match number with
                            | 9 -> "They look round the yard."
                            | 12 -> "They ask the price."
                            | _ -> $"summary {number}." ]
                  )

              Expect.equal
                  (TablePrompts.foldedChronicle noted None)
                  (Some
                      { From = 8
                        ThesePages = clean
                        WholeStory = $"the story to page 7 {clean}" })
                  "in the Journal and in the story so far"
          }

          test
              "all that is new is told, however many sentences the story before it has, and a runaway account is cut (#582)" {
              for sentences in 1..30 do
                  let before =
                      { From = 0
                        ThesePages = ""
                        WholeStory =
                          [ for number in 1..sentences -> $"Long ago they saw the {number}th tower of the old wall." ]
                          |> String.concat " " }

                  let story =
                      pages 16
                      |> List.map (fun one ->
                          if one.Number = 7 then
                              { one with Chronicle = Some before }
                          else
                              { one with
                                  Summary =
                                      $"On page {one.Number} they walked on along the wall, and Tam told them of the winter when the snow lay to the eaves and nobody came." })

                  let whole account =
                      TablePrompts.foldedChronicle story account |> Option.map _.WholeStory |> Option.defaultValue ""

                  for number in 8..15 do
                      Expect.stringContains (whole None) $"On page {number} " $"after {sentences} sentences"

                  Expect.isLessThanOrEqual
                      (whole (Some(String.replicate 90 "They rang the bell again. "))).Length
                      1600
                      "a loop"

                  let unbroken = whole (Some(String.replicate 600 "ring "))
                  Expect.isLessThanOrEqual unbroken.Length 1600 "no sentence's end"
                  Expect.stringContains unbroken "tower" "and the story before it stays"
                  Expect.stringContains unbroken "ring" "beside what is new"
          }

          test "code's entries stay as short as the chronicler's own, however often it fails (#582)" {
              let told (number: int) = $"On page {number} they walked on past the {number}th stone of the long road."

              let story, sizes =
                  [ 0..199 ]
                  |> List.fold
                      (fun (story, sizes) number ->
                          let story =
                              story
                              @ [ { page number with
                                      Summary = told number } ]

                          if TablePrompts.chronicleDue story then
                              let entry = TablePrompts.foldedChronicle story None

                              (story
                               |> List.map (fun one ->
                                   if one.Number = number then { one with Chronicle = entry } else one)),
                              sizes @ [ entry |> Option.map _.WholeStory.Length |> Option.defaultValue 0 ]
                          else
                              story, sizes)
                      ([], [])

              Expect.equal sizes.Length 25 "an entry every eight pages"
              Expect.isLessThanOrEqual (List.max sizes) 1600 "never longer than an entry may be"

              let whole =
                  Slice.latestChronicle story
                  |> Option.map (fun (_, entry) -> entry.WholeStory)
                  |> Option.defaultValue ""

              Expect.stringStarts whole (told 0) "how it began"

              for number in 192..199 do
                  Expect.stringContains whole (told number) "all that is new"
          }

          testTask "an answer refused every time still gives an entry every eight pages, asked once each (#269)" {
              let asked = ConcurrentQueue<string>()

              let write (prompt: string) (_: CancellationToken) =
                  asked.Enqueue prompt
                  Task.FromResult(Error "the chronicler's answer could not be read")

              // The story as it grows, one page at a time, each due entry on its page.
              let grow (earlier: Task<Page list>) (number: int) =
                  task {
                      let! before = earlier
                      let story = before @ [ page number ]
                      let! entry = TableCalls.chronicleEntry write "A title" story CancellationToken.None

                      match entry with
                      | Some(Ok(written, _)) ->
                          return
                              before
                              @ [ { page number with
                                      Chronicle = Some written } ]
                      | Some(Error error) -> return failtest error
                      | None -> return story
                  }

              let! story = List.fold grow (Task.FromResult []) [ 0..59 ]

              Expect.equal asked.Count 7 "one call for each entry"

              let told = Slice.storySoFar story |> String.concat "\n"

              for number in 0..59 do
                  Expect.stringContains told $"summary {number}" "no page lost while there is room"
          }

          testPropertyWithConfig
              config
              "turns, entries and tear-outs: the stored story is the model's, and so is a fork at any page"
              (fun (steps: Step list, forkAt: NonNegativeInt) ->
                  use folder = new Fixture.Stories()
                  let stories = folder.Root
                  let id = "chronicles"

                  Expect.isOk (Store.create stories (header id)) "created"
                  Expect.isOk (Store.append stories id (page 0)) "opening"
                  let model = play stories id steps
                  let story = Expect.wantOk (Store.load stories id) "loads"
                  Expect.equal (entriesOf story) model "entries on their pages"

                  let at = forkAt.Get % model.Length
                  let forked = Expect.wantOk (Store.fork stories id at 2UL DateTimeOffset.UtcNow) "forked"
                  let child = Expect.wantOk (Store.load stories forked.Id) "the fork loads"
                  Expect.equal (entriesOf child) (List.take (at + 1) model) "the fork's entries")

          testTask "after a stored page that makes an entry due: the chronicler writes it, it is recorded and sent" {
              do!
                  withStory 7 (fun stories story ->
                      task {
                          let asked = ConcurrentQueue<string>()
                          let logged = ConcurrentQueue<string>()
                          let events = ConcurrentQueue<Shared.TurnEvent>()

                          let write prompt (_: CancellationToken) =
                              asked.Enqueue prompt
                              Task.FromResult(Ok FakeEngine.chronicle)

                          let engraver =
                              Pictures.none ()
                              |> Pictures.withChronicler (
                                  Chronicles.recorder write stories (RPGGen.Engine.Log.text >> logged.Enqueue)
                              )

                          let before = pages 7
                          let next = page 7

                          let writer (emit: Backend.Emit) (_: CancellationToken) =
                              emit (Shared.PageReady next)
                              Task.FromResult(Ok next)

                          let! result =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  story
                                  before
                                  writer
                                  ignore
                                  events.Enqueue
                                  CancellationToken.None

                          Expect.isOk result "the page"
                          Expect.equal asked.Count 1 "asked once"

                          let sent =
                              events
                              |> Seq.choose (function
                                  | Shared.ChronicleReady line -> Some line
                                  | _ -> None)
                              |> List.ofSeq

                          Expect.equal (sent |> List.map _.Number) [ 7 ] "sent for page 7"

                          let loaded = Expect.wantOk (Store.load stories story.Id) "loads"

                          Expect.equal
                              (loaded.Pages |> List.last |> _.Chronicle)
                              (Some
                                  { From = 0
                                    ThesePages = FakeEngine.chronicle.ThesePages
                                    WholeStory = FakeEngine.chronicle.WholeStory })
                              "recorded on page 7"

                          Expect.isEmpty logged "nothing missing"
                      })
          }

          testTask "no entry when none is due, and a failed one never costs the page" {
              do!
                  withStory 3 (fun stories story ->
                      task {
                          let asked = ConcurrentQueue<string>()
                          let logged = ConcurrentQueue<string>()

                          let write prompt (_: CancellationToken) : Task<Result<Schema.ChronicleReply, string>> =
                              asked.Enqueue prompt
                              failwith "the model is away"

                          let chronicler = Chronicles.recorder write stories (RPGGen.Engine.Log.text >> logged.Enqueue)
                          let! early = chronicler story (pages 3)
                          Expect.isNone early "not due"
                          Expect.isEmpty asked "not asked"

                          let! failed = chronicler story (pages 8)
                          Expect.isNone failed "no entry"
                          Expect.equal asked.Count 1 "asked"
                          Expect.stringContains (Seq.exactlyOne logged) "no chronicle (the model is away)" "logged"

                          Expect.isFalse
                              (File.Exists(Path.Combine(Store.folder stories story.Id, "chronicle.jsonl")))
                              "nothing"
                      })
          }

          test "the Journal shows each entry under the page it was written after" {
              let story: Store.Story =
                  { Header = header "journal"
                    Pages = pages 9 |> chronicled 7 0 }

              let view = StoryView.ofStoryWith (fun _ -> None) story

              Expect.equal
                  (view.Journal |> List.choose _.Chronicle)
                  [ { From = 0
                      Through = 7
                      Text = "pages 0 to 7 told" } ]
                  "one entry, on page 7"
          } ]
