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
      Short = None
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

              Expect.stringContains
                  prompt
                  "YOUR LAST ACCOUNT (up to page 1; do not tell it again):\npages 0 to 1 told"
                  "last"

              Expect.isFalse (prompt.Contains "summary 1\n") "nothing from before the entry"
              // Pages 2 to 11 by their summaries, 12 to 19 in full.
              Expect.stringContains prompt "Page 2: summary 2\nPage 3: summary 3" "older pages: summaries only"
              Expect.isFalse (prompt.Contains "the words of page 11") "older pages' words left out"
              Expect.stringContains prompt "Page 12: summary 12\nthe words of page 12" "newest in full"
              Expect.stringContains prompt "the words of page 19" "the last page"
              Expect.isFalse (prompt.Contains "secret beat") "never the beat"

              let first = TablePrompts.chronicleUser "T" [] (pages 8)
              Expect.stringContains first "The opening: summary 0\nthe words of page 0" "the opening, in full"
              Expect.isFalse (first.Contains "YOUR LAST ACCOUNT") "no earlier entry"
          }

          test "an answer becomes an entry from the page after the last one; an empty one is refused" {
              let reply: Schema.ChronicleReply =
                  { ThesePages = "  They met Tam.\n\nThen   rain. "
                    InShort = " They met Tam. " }

              let story = pages 16 |> chronicled 7 0

              Expect.equal
                  (TablePrompts.tidyChronicle story reply)
                  (Ok
                      { From = 8
                        ThesePages = "They met Tam. Then rain."
                        Short = Some "They met Tam."
                        WholeStory = "the story to page 7 They met Tam. Then rain." })
                  "after an entry from before #395, whose whole story is kept"

              Expect.equal
                  (TablePrompts.tidyChronicle (pages 8) reply |> Result.map (fun entry -> entry.From, entry.WholeStory))
                  (Ok(0, "They met Tam. Then rain. Places reached: Cliff Foot."))
                  "the first covers the opening"

              Expect.isError (TablePrompts.tidyChronicle story { reply with InShort = " " }) "empty"
              Expect.isError (TablePrompts.tidyChronicle story { reply with ThesePages = " " }) "empty"
          }

          test
              "the newest two accounts are told in full, the older ones in one sentence, and none is written again (#395)" {
              let written =
                  [ 7; 15; 23; 31 ]
                  |> List.fold
                      (fun (story: Page list) last ->
                          let reply: Schema.ChronicleReply =
                              { ThesePages =
                                  $"Account {last}, with an over-long tail: "
                                  + String.replicate 80 "they walked on, "
                                  + $"end {last}."
                                InShort = $"Short {last}." }

                          let entry =
                              Expect.wantOk (TablePrompts.tidyChronicle (List.truncate (last + 1) story) reply) "kept"

                          story
                          |> List.map (fun one ->
                              if one.Number = last then { one with Chronicle = Some entry } else one))
                      (pages 32)

              let whole = (Slice.latestChronicle written |> Option.get |> snd).WholeStory

              Expect.stringStarts
                  whole
                  "Short 7. Places reached: Cliff Foot. Short 15. Account 23,"
                  "old ones in short, in order"

              Expect.stringEnds whole "end 31." "the newest whole, nothing cut (#152)"
              Expect.stringContains whole "end 23. Account 31," "both in full"
          }

          test "code adds the places reached and the people met that an entry does not name (#395)" {
              let world = Evolve.ofPages (pages 1)
              let start = world.Locations[world.PartyLocation].Name

              let whole told (story: Page list) =
                  let reply: Schema.ChronicleReply = { ThesePages = told; InShort = told }
                  (Expect.wantOk (TablePrompts.tidyChronicle story reply) "kept").WholeStory

              Expect.equal (whole "Rain." (pages 8)) $"Rain. Places reached: {start}." "a name no page gave stays out"

              let stranger (id: string) (name: string) =
                  CharacterCreated
                      { Seq.head world.Characters.Values with
                          Id = CharacterId id
                          Name = name
                          Kind = NonPlayer }

              let met words =
                  pages 8
                  |> List.map (fun one ->
                      if one.Number = 3 then
                          { one with
                              Events = [ stranger "tam" "Old Tam"; stranger "bess" "Bess" ]
                              Narration = words }
                      else
                          one)

              Expect.equal
                  (whole $"They came to {start.ToLowerInvariant()} and met Bess." (met "Old Tam waved at Bess."))
                  $"They came to {start.ToLowerInvariant()} and met Bess. People met: Old Tam."
                  "only what is left out"

              Expect.equal
                  (whole $"{start}." (met "A stranger waved at Bess."))
                  $"{start}. People met: Bess."
                  "not a name the reader has not been given"
          }

          test "code's entry is the answer's account, or every summary since, nothing cut (#269)" {
              let story = pages 16 |> chronicled 7 0
              let summaries = String.Join(" ", [ for number in 8..15 -> $"summary {number}." ])

              for account, told in [ Some "They met\n Tam.", "They met Tam."; None, summaries; Some " ", summaries ] do
                  Expect.equal
                      (TablePrompts.foldedChronicle story account)
                      (Some
                          { From = 8
                            ThesePages = told
                            Short = Some told
                            WholeStory = $"the story to page 7 {told}" })
                      "written by code"

              let blank = pages 8 |> List.map (fun one -> { one with Summary = " " })
              Expect.isNone (TablePrompts.foldedChronicle blank None) "nothing to tell"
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
                  Expect.stringContains told $"summary {number}" "no page lost"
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
                              |> Pictures.withChronicler (Chronicles.recorder write stories logged.Enqueue)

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
                                    Short = Some FakeEngine.chronicle.InShort
                                    WholeStory = $"{FakeEngine.chronicle.ThesePages} Places reached: Cliff Foot." })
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

                          let chronicler = Chronicles.recorder write stories logged.Enqueue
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
