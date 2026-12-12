/// Retrieval (#31, docs/design/retrieval.md) without a model: what a page's memories are (and what they never are),
/// what may be recalled, the ranking, the budget, the memo, and the embedding requests through a cassette.
module RPGGen.Engine.Tests.RecallTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private none = CancellationToken.None

let private entry from (text: string) : Chronicle =
    { From = from
      ThesePages = text
      WholeStory = $"whole story to here: {text}" }

/// A page with a summary and a beat.
let page number (summary: string) (beat: string) : Page =
    { blank number with
        Summary = summary
        Beat = beat }

/// A story of ten pages after the opening, each about its own thing, with chronicle entries on pages 8 and 10 (the
/// latest covers pages 9 and 10, so pages 0 to 8 and the first entry may be recalled).
let story: Page list =
    [ { blank 0 with
          Events = setupEvents
          Summary = "The story began on the beach." }
      page 1 "Mira searched the wreck." "Mira pulled a brass compass from the wreck of the Gull."
      page 2 "The party met the ferryman." "Old Tam the ferryman asked two coins to cross the river."
      page 3 "A storm drove them into the mill." "Lightning struck the old mill and the wheel stopped turning."
      page 4 "They found a cellar door." "Under the mill a cellar door was locked with an iron padlock."
      page 5 "Mira picked the padlock." "The iron padlock gave way and the cellar smelled of salt."
      page 6 "A smuggler's ledger lay in the cellar." "The ledger named the harbour reeve as the buyer of the cargo."
      page 7 "They rested until dawn." "The party slept in the mill loft until dawn broke grey."
      { page 8 "They walked back to the shore." "At the shore the tide had taken the wreck of the Gull." with
          Chronicle = Some(entry 0 "The party found a compass in a wreck, met a ferryman and searched a mill cellar.") }
      page 9 "A rider came from the harbour." "A rider in the reeve's colours asked who had been in the mill."
      { page 10 "They hid the ledger." "Mira hid the smuggler's ledger under the ferry bench." with
          Chronicle = Some(entry 9 "A rider asked about the mill and Mira hid the ledger.") } ]

let private worldOf (pages: Page list) = Evolve.ofPages pages
let private sliceOf (pages: Page list) = Prompts.stateSlice (worldOf pages) pages

/// An embedder that answers with the word-hash vectors and keeps every request's texts.
let listening () =
    let requests = ResizeArray<string list>() // a test fake's sink

    let embedder =
        { new Recall.Embedder with
            member _.GenerateAsync(values, _, _) =
                let texts = List.ofSeq values
                requests.Add texts

                GeneratedEmbeddings(
                    texts |> List.map (fun text -> Embedding<float32>(ReadOnlyMemory(Recall.lexicalVector text)))
                )
                |> Task.FromResult

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    embedder, requests

/// An embedder that always fails.
let private broken =
    { new Recall.Embedder with
        member _.GenerateAsync(_, _, _) = Task.FromException<_>(HttpRequestException "connection refused")
        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A recaller over `embedder` with a memo in memory and a floor the word-hash vectors can reach.
let recallerOver (embedder: Recall.Embedder) : Recall.Recaller =
    { Embedder = embedder
      Model = "test-embedder"
      Shelf = Recall.inMemory ()
      // No relative floor here, so the word-hash scores' spread does not decide what the older tests see.
      Settings =
        { Recall.defaults with
            Floor = 0.2
            Margin = 1.0 }
      Recent = Recall.inMemoryRecent () }

let private scored (memory: Recall.Memory) (score: float) : Recall.Scored = { Memory = memory; Score = score }

let private memoryOf source number (text: string) : Recall.Memory =
    { Source = source
      Page = number
      Text = text
      Shown = text }

/// LM Studio's embeddings endpoint, faked: a float array per input, from the word-hash vectors; it counts its calls.
type FakeEmbeddings() =
    inherit HttpMessageHandler()
    let mutable calls = 0 // a test fake's counter

    member _.Calls = calls

    override _.SendAsync(request, ct) =
        task {
            calls <- calls + 1

            let! body =
                match request.Content with
                | null -> Task.FromResult "{}"
                | content -> content.ReadAsStringAsync ct

            use document = JsonDocument.Parse body

            let inputs =
                [ for input in document.RootElement.GetProperty("input").EnumerateArray() ->
                      input.GetString() |> Option.ofObj |> Option.defaultValue "" ]

            let data =
                inputs
                |> List.mapi (fun index text ->
                    {| ``object`` = "embedding"
                       index = index
                       embedding = Recall.lexicalVector text |})

            let reply =
                JsonSerializer.Serialize
                    {| ``object`` = "list"
                       data = data
                       model = Recall.model
                       usage =
                        {| prompt_tokens = 1
                           total_tokens = 1 |} |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

/// An inner handler that must never be reached (a replay).
type Unreachable() =
    inherit HttpMessageHandler()
    override _.SendAsync(_, _) = failwith "the replay sent a live request"

[<Tests>]
let tests =
    testList
        "recall"
        [ test "a page's memories are its record, its chronicle entry, then its facts and lore, in order" {
              let written =
                  { page 4 "They found a cellar door." "Under the mill a cellar door was locked." with
                      Events = [ FactSet("cellar-door", "locked"); LoreAdded "The mill was built by smugglers." ]
                      Asides =
                          Some
                              [ { Question = "How deep is the ford?"
                                  Answer = "Knee-deep."
                                  Requested = []
                                  Rejected = []
                                  Events = [ FactSet("ford-depth", "knee-deep") ] } ]
                      Chronicle = Some(entry 0 "The party searched the mill.") }

              let memories = Recall.batch written

              Expect.equal
                  (memories |> List.map _.Source)
                  [ Recall.OfPage
                    Recall.OfEntry 0
                    Recall.OfFact("cellar-door", "locked")
                    Recall.OfLore
                    Recall.OfFact("ford-depth", "knee-deep") ]
                  "the sources, in order"

              Expect.equal
                  memories.Head.Text
                  "They found a cellar door.\nUnder the mill a cellar door was locked."
                  "summary and beat are embedded"

              Expect.equal memories.Head.Shown "Under the mill a cellar door was locked." "the beat is shown"
              Expect.equal (Recall.batch written) memories "the same every time"
              Expect.isTrue (memories |> List.forall (fun memory -> memory.Page = 4)) "all on the page"
          }

          test "the opening page (no beat) is remembered by its summary" {
              let memories = Recall.batch story.Head
              Expect.equal (memories |> List.map _.Shown) [ "The story began on the beach." ] ""
          }

          test "the notebook is never a memory: no secret, clue, agenda, clock step or scene question" {
              // Every page carries the notebook as the plot step left it, and the world holds it too.
              let plotted = story |> List.map (fun written -> { written with Plotted = Some notebook })
              let world = worldOf plotted
              Expect.equal world.Notebook notebook "the world holds the notebook"

              let texts =
                  (plotted |> List.collect Recall.batch) @ Recall.candidates "" world plotted
                  |> List.collect (fun memory -> [ memory.Text; memory.Shown ])
                  |> String.concat "\n"

              let hidden =
                  [ "hidden-truth-of-the-ferry"
                    "clue-on-the-beach"
                    "clue-in-the-mill"
                    "clue-tam-carries"
                    "agenda-of-tam"
                    "agenda-of-the-absent"
                    "clock-name"
                    "step-one"
                    "step-two"
                    "step-three"
                    "scene-question?"
                    "ending-good"
                    "ending-bad" ]

              for secret in hidden do
                  Expect.isFalse (texts.Contains secret) $"'{secret}' is in no memory"
          }

          test "nothing may be recalled before the first chronicle entry" {
              let early = story |> List.truncate 8

              Expect.isEmpty
                  (Recall.candidates (sliceOf early) (worldOf early) early)
                  "pages 0 to 7: every line is in the slice"
          }

          test "pages the latest entry covers are not recalled, nor that entry; earlier pages and entries may be" {
              let oneEntry = story |> List.truncate 10

              Expect.isEmpty
                  (Recall.candidates (sliceOf oneEntry) (worldOf oneEntry) oneEntry)
                  "one entry, over pages 0 to 8: the slice's story so far tells them all (#31 retry)"

              let candidates = Recall.candidates (sliceOf story) (worldOf story) story

              Expect.equal
                  (candidates |> List.filter _.Source.IsOfPage |> List.map _.Page)
                  [ 0..8 ]
                  "the pages before the latest entry's (9 and 10)"

              Expect.equal
                  (candidates |> List.filter _.Source.IsOfEntry |> List.map _.Page)
                  [ 8 ]
                  "the earlier entry, not the latest"
          }

          test "a fact or lore line the slice shows is not recalled; one it does not show is" {
              let withFacts =
                  story
                  |> List.map (fun written ->
                      if written.Number = 2 then
                          { written with
                              Events = [ FactSet("ferry-fare", "two coins"); LoreAdded "The river is tidal." ] }
                      else
                          written)

              let world = worldOf withFacts
              let slice = Prompts.stateSlice world withFacts
              Expect.stringContains slice "- ferry-fare = two coins" "today's slice prints every fact"

              let shown = Recall.candidates slice world withFacts

              Expect.isFalse
                  (shown |> List.exists (fun memory -> memory.Source.IsOfFact || memory.Source.IsOfLore))
                  "all shown"

              // A slice that has lost them (the day it is capped): now they may be recalled.
              let capped = slice.Replace("- ferry-fare = two coins", "").Replace("- The river is tidal.", "")
              let lost = Recall.candidates capped world withFacts

              Expect.equal
                  (lost
                   |> List.filter (fun memory -> memory.Source.IsOfFact || memory.Source.IsOfLore)
                   |> List.map _.Text)
                  [ "ferry-fare = two coins"; "The river is tidal." ]
                  "the fact and the lore line"
          }

          test "a fact that was set again is recalled only as it now stands" {
              let reset =
                  story
                  |> List.map (fun written ->
                      match written.Number with
                      | 2 ->
                          { written with
                              Events = [ FactSet("bridge", "standing") ] }
                      | 5 ->
                          { written with
                              Events = [ FactSet("bridge", "burned") ] }
                      | _ -> written)

              let facts =
                  Recall.candidates "" (worldOf reset) reset
                  |> List.filter _.Source.IsOfFact
                  |> List.map (fun memory -> memory.Page, memory.Text)

              Expect.equal facts [ 5, "bridge = burned" ] "the stale value is gone"
          }

          test "ranking: the closest first; a tie goes to the newer page" {
              let query = [| 1.0f; 0.0f |]

              let vectors =
                  Map
                      [ "far", [| 0.0f; 1.0f |]
                        "near", [| 1.0f; 0.1f |]
                        "same-old", [| 1.0f; 1.0f |]
                        "same-new", [| 1.0f; 1.0f |] ]

              let memories =
                  [ memoryOf Recall.OfPage 1 "far"
                    memoryOf Recall.OfPage 2 "same-old"
                    memoryOf Recall.OfPage 3 "near"
                    memoryOf Recall.OfPage 4 "same-new"
                    memoryOf Recall.OfPage 5 "no vector" ]

              let ranked = Recall.rank query (fun memory -> vectors.TryFind memory.Text) memories
              Expect.equal (ranked |> List.map _.Memory.Text) [ "near"; "same-new"; "same-old"; "far" ] "order"
              Expect.floatClose Accuracy.high ranked.[3].Score 0.0 "at right angles"
          }

          test "cosine is 1 for the same direction, 0 for mismatched lengths" {
              Expect.floatClose Accuracy.high (Recall.cosine [| 2.0f; 0.0f |] [| 5.0f; 0.0f |]) 1.0 ""
              Expect.equal (Recall.cosine [| 1.0f |] [| 1.0f; 0.0f |]) 0.0 ""
              Expect.equal (Recall.cosine [||] [||]) 0.0 ""
              Expect.equal (Recall.cosine [| 0.0f; 0.0f |] [| 1.0f; 0.0f |]) 0.0 ""
          }

          test "the budget: the floor, at most four items, one chronicle entry, in page order" {
              let ranked =
                  [ scored (memoryOf (Recall.OfEntry 9) 16 "second entry") 0.95
                    scored (memoryOf Recall.OfPage 7 "page seven") 0.9
                    scored (memoryOf (Recall.OfEntry 0) 8 "first entry") 0.85
                    scored (memoryOf Recall.OfPage 2 "page two") 0.8
                    scored (memoryOf Recall.OfPage 5 "page five") 0.7
                    scored (memoryOf Recall.OfPage 3 "page three") 0.6
                    scored (memoryOf Recall.OfPage 1 "page one") 0.4 ]

              let picked = Recall.pick { Recall.defaults with Margin = 1.0 } ranked

              Expect.equal
                  (picked |> List.map _.Memory.Text)
                  [ "page two"; "page five"; "page seven"; "second entry" ]
                  "the four closest that fit, one entry, in page order"

              Expect.isEmpty
                  (Recall.pick Recall.defaults [ scored (memoryOf Recall.OfPage 1 "page one") 0.49 ])
                  "under the floor"
          }

          test "the relative floor: a memory more than the margin under the closest is not recalled (#31 retry)" {
              let ranked =
                  [ scored (memoryOf Recall.OfPage 7 "page seven") 0.93
                    scored (memoryOf Recall.OfPage 5 "page five") 0.90
                    scored (memoryOf Recall.OfPage 2 "page two") 0.88
                    scored (memoryOf Recall.OfPage 0 "the story began") 0.75 ]

              Expect.equal
                  (Recall.pick Recall.defaults ranked |> List.map _.Memory.Page)
                  [ 2; 5; 7 ]
                  "0.75 is more than 0.05 under 0.93; 0.88 is not"

              Expect.floatClose Accuracy.high (Recall.floorOf Recall.defaults ranked) 0.88 "best less the margin"
              Expect.equal (Recall.floorOf Recall.defaults []) Recall.defaults.Floor "nothing ranked: the fixed floor"

              Expect.equal
                  (Recall.floorOf Recall.defaults [ scored (memoryOf Recall.OfPage 1 "low") 0.52 ])
                  Recall.defaults.Floor
                  "the fixed floor when it is higher"
          }

          test "the budget: an item is cut at a sentence and the section stays within its characters" {
              let long = String.replicate 30 "The mill wheel turned slowly in the dark water. "

              let ranked =
                  [ for number in 1..6 ->
                        scored (memoryOf Recall.OfPage number ($"{number} " + long)) (1.0 - float number / 100.0) ]

              let picked = Recall.pick Recall.defaults ranked
              let lines = picked |> List.map (fun one -> Recall.line Recall.defaults one.Memory)

              Expect.equal picked.Length 3 "three items of about 420 characters fit in 1,400"

              Expect.isLessThanOrEqual
                  (Recall.section Recall.defaults picked).Length
                  Recall.defaults.Characters
                  "the whole section, heading and line ends included, within its budget (#165)"

              for text in lines do
                  Expect.isLessThanOrEqual
                      text.Length
                      (Recall.defaults.ItemCharacters + 12)
                      "the item's limit (and its label)"

                  Expect.isTrue (text.EndsWith ".") "cut at a sentence's end"
          }

          test "the budget holds for any items: the section never passes its characters, an item never its limit (#165)" {
              let word = String.replicate 500 "x"

              let texts =
                  [ String.replicate 20 "The mill wheel turned. "
                    word
                    String.replicate 60 "wheel "
                    "Short."
                    String.replicate 30 "A long sentence without a stop and on and on " ]

              for items in 1..6 do
                  let ranked =
                      [ for number in 1..items ->
                            scored (memoryOf Recall.OfPage number texts.[number % texts.Length]) 0.9 ]

                  let settings =
                      { Recall.defaults with
                          Items = items
                          Characters = 900 }

                  let picked = Recall.pick settings ranked
                  Expect.isLessThanOrEqual (Recall.section settings picked).Length settings.Characters $"{items} items"

              let cut = Recall.line Recall.defaults (memoryOf Recall.OfPage 1 word)

              Expect.isLessThanOrEqual
                  cut.Length
                  ("- Page 1: ".Length + Recall.defaults.ItemCharacters)
                  "a word cut short"
          }

          test "the section: nothing picked is nothing at all; otherwise a blank line, the heading and the lines" {
              Expect.equal (Recall.section Recall.defaults []) "" "byte-identical request"

              let picked =
                  [ scored (memoryOf Recall.OfPage 3 "The wheel stopped.") 0.9
                    scored (memoryOf (Recall.OfEntry 0) 8 "They searched the mill.") 0.8
                    scored (memoryOf (Recall.OfFact("door", "locked")) 4 "door = locked") 0.7
                    scored (memoryOf Recall.OfLore 5 "The mill is old.") 0.6 ]

              let newline = Environment.NewLine

              Expect.equal
                  (Recall.section Recall.defaults picked)
                  (String.concat
                      newline
                      [ ""
                        Recall.heading
                        "- Page 3: The wheel stopped."
                        "- Pages 0 to 8: They searched the mill."
                        "- Fact: door = locked"
                        "- Lore: The mill is old."
                        "" ])
                  ""
          }

          test "a vector survives the memo's encoding; another embedder has other keys" {
              let vector = Recall.lexicalVector "search_document: the iron padlock"
              Expect.equal (Recall.decode (Recall.encode vector)) (Some vector) "round trip"
              Expect.equal (Recall.decode "not base64!") None ""
              Expect.equal (Recall.decode "") None ""
              Expect.notEqual (Recall.key "one" "text") (Recall.key "other" "text") "the model is in the key"
          }

          test "a query is the player's words and the actions' intents" {
              let action intent : PlannedAction =
                  { Actor = mira
                    Intent = intent
                    Kind = NoRoll "talk" }

              Expect.equal
                  (Recall.question
                      " We ask Tam about the ledger "
                      [ action "Mira asks Old Tam about the ledger"; action "" ])
                  "We ask Tam about the ledger\nMira asks Old Tam about the ledger"
                  ""
          }

          testTask "remember: one request per page, in page order, each page's memories in order; then nothing" {
              let embedder, requests = listening ()
              let recaller = recallerOver embedder
              let! first = Recall.remember recaller "story" story none

              Expect.equal first (Ok 13) "11 pages and two chronicle entries"
              Expect.equal requests.Count 11 "one request a page"

              Expect.equal
                  requests.[8]
                  (story.[8] |> Recall.batch |> List.map Recall.document)
                  "page 8: its record, then its chronicle entry"

              Expect.isTrue (requests.[8].[0].StartsWith Recall.documentPrefix) "the document prefix"

              let! again = Recall.remember recaller "story" story none
              Expect.equal again (Ok 0) "all known"
              Expect.equal requests.Count 11 "no new request"
          }

          testTask "remember: two pages with the same memory learn its key once (#165)" {
              let embedder, _ = listening ()

              let learnedKeys = ResizeArray<string>() // a test fake's sink
              let shelf = Recall.inMemory ()

              let recaller =
                  { recallerOver embedder with
                      Shelf =
                          { shelf with
                              Learn =
                                  fun id learned ->
                                      learnedKeys.AddRange(learned |> List.map fst)
                                      shelf.Learn id learned } }

              let twice =
                  [ story.[0]
                    page 1 "They rested." "The party slept in the loft."
                    page 2 "They rested." "The party slept in the loft." ]

              let! learned = Recall.remember recaller "story" twice none
              Expect.equal learned (Ok learnedKeys.Count) "the count is of keys learned"
              Expect.equal (List.ofSeq learnedKeys) (List.distinct (List.ofSeq learnedKeys)) "each key once"
          }

          testTask "recall: a vector of another length (another embedder under the same name) is embedded again (#165)" {
              let embedder, requests = listening ()
              let recaller = recallerOver embedder

              let stale =
                  story
                  |> List.collect Recall.batch
                  |> List.map (fun memory -> Recall.key recaller.Model (Recall.document memory), [| 1.0f; 0.0f; 0.0f |])

              recaller.Shelf.Learn "story" stale

              let! (outcome: Recall.Outcome) =
                  Recall.recall
                      recaller
                      "story"
                      (sliceOf story)
                      (worldOf story)
                      story
                      "Mira looks again at the iron padlock on the cellar door"
                      none

              Expect.equal requests.Count 12 "the query, then the eleven pages again"
              Expect.equal requests.[0].Length 1 "the query first: the old vectors looked known"
              Expect.contains (outcome.Picked |> List.map _.Memory.Page) 4 "the padlock's page is recalled"

              let known = recaller.Shelf.Known "story"

              Expect.isTrue
                  (stale |> List.forall (fun (textKey, _) -> known.[textKey].Length = Recall.lexicalVector("x").Length))
                  "every old vector replaced"
          }

          testTask "recall: with nothing to recall, nothing is sent" {
              let embedder, requests = listening ()
              let early = story |> List.truncate 6

              let! (outcome: Recall.Outcome) =
                  Recall.recall
                      (recallerOver embedder)
                      "story"
                      (sliceOf early)
                      (worldOf early)
                      early
                      "We open the cellar door"
                      none

              Expect.equal outcome.Text "" ""
              Expect.equal outcome.Candidates 0 ""
              Expect.equal outcome.Problem None ""
              Expect.equal requests.Count 0 "no request"
          }

          testTask "recall: the pages that share the action's words come back, and a warm memo sends the query alone" {
              let embedder, requests = listening ()
              let recaller = recallerOver embedder
              let! _ = Recall.remember recaller "story" story none
              let before = requests.Count

              let! (outcome: Recall.Outcome) =
                  Recall.recall
                      recaller
                      "story"
                      (sliceOf story)
                      (worldOf story)
                      story
                      "Mira looks again at the iron padlock on the cellar door"
                      none

              Expect.equal (requests.Count - before) 1 "one request"

              Expect.equal
                  requests.[before]
                  [ Recall.queryPrefix + "Mira looks again at the iron padlock on the cellar door" ]
                  "the query alone, with its prefix"

              let recalledPages = outcome.Picked |> List.map _.Memory.Page
              Expect.contains recalledPages 4 "the page with the padlock"
              Expect.contains recalledPages 5 "the page where it was picked"

              Expect.stringContains
                  outcome.Text
                  "- Page 4: Under the mill a cellar door was locked with an iron padlock."
                  "the beat is shown"

              Expect.stringStarts outcome.Text (Environment.NewLine + Recall.heading) "the heading after a blank line"
              Expect.equal outcome.Candidates 10 "pages 0 to 8 and the entry"
              Expect.isGreaterThan outcome.BelowFloor 0 "most pages are not about the padlock"
              Expect.equal outcome.Problem None ""
          }

          testTask "a turn does not recall what the last turn did; a question neither rests nor notes (#31 retry)" {
              let embedder, _ = listening ()
              let recaller = recallerOver embedder
              let query = "Mira looks again at the iron padlock on the cellar door"

              let turnAfter (pages: Page list) =
                  Recall.recallTurn recaller "story" (sliceOf pages) (worldOf pages) pages query none

              let pagesOf (outcome: Recall.Outcome) = outcome.Picked |> List.map _.Memory.Page |> Set.ofList

              let! (asked: Recall.Outcome) =
                  Recall.recall recaller "story" (sliceOf story) (worldOf story) story query none

              let! (first: Recall.Outcome) = turnAfter story
              Expect.equal (pagesOf first) (pagesOf asked) "the question before it noted nothing"
              Expect.contains (pagesOf first) 4 "the padlock's page"

              let next = story @ [ page 11 "They wait." "The party waited by the ferry." ]
              let! (second: Recall.Outcome) = turnAfter next
              Expect.isNonEmpty second.Picked "other pages are recalled"
              Expect.isEmpty (Set.intersect (pagesOf first) (pagesOf second)) "none of the last turn's pages"

              let further = next @ [ page 12 "They wait on." "The party waited on." ]
              let! (third: Recall.Outcome) = turnAfter further
              Expect.contains (pagesOf third) 4 "two turns on, the padlock's page may come back (Rest = 1)"

              // Page 13 written again (tear-out): only the turns before it rest, never its own earlier note.
              let! (again: Recall.Outcome) = turnAfter further
              Expect.equal (pagesOf again) (pagesOf third) "the same page, the same picks"
          }

          testTask "recall: a cold memo is filled first (an old story, a fork), then the query" {
              let embedder, requests = listening ()

              let! (outcome: Recall.Outcome) =
                  Recall.recall
                      (recallerOver embedder)
                      "story"
                      (sliceOf story)
                      (worldOf story)
                      story
                      "the smuggler's ledger"
                      none

              Expect.equal requests.Count 12 "eleven pages, then the query"
              Expect.equal requests.[11].Length 1 "the query alone"
              Expect.contains (outcome.Picked |> List.map _.Memory.Page) 6 "the ledger's page"
          }

          testTask "recall: an embedder that fails costs nothing but the section" {
              let! (outcome: Recall.Outcome) =
                  Recall.recall (recallerOver broken) "story" (sliceOf story) (worldOf story) story "the ledger" none

              Expect.equal outcome.Text "" "the request is as with the switch off"
              Expect.isEmpty outcome.Picked ""
              Expect.isSome outcome.Problem "the failure is named"
              Expect.stringContains outcome.Problem.Value "connection refused" ""
          }

          testTask "the memo on disk: vectors come back, a torn line is skipped, tear-out leaves the file alone" {
              let root = Path.Combine(Path.GetTempPath(), "rpggen-memo-" + Guid.NewGuid().ToString("N"))
              let stories = Store.StoriesRoot root
              Expect.wantOk (Store.create stories PipelineTests.header) "created"

              story
              |> List.iter (fun written ->
                  Expect.wantOk (Store.append stories PipelineTests.header.Id written) "stored")

              let embedder, requests = listening ()

              let recaller =
                  { recallerOver embedder with
                      Shelf = Store.shelf stories }

              let! learned = Recall.remember recaller PipelineTests.header.Id story none
              Expect.equal learned (Ok 13) ""
              Expect.equal (Store.memo stories PipelineTests.header.Id).Count 13 "thirteen vectors on disk"

              let vector = Recall.lexicalVector (Recall.document (Recall.batch story.[3]).Head)

              Expect.equal
                  ((Store.memo stories PipelineTests.header.Id)
                      .TryFind(Recall.key recaller.Model (Recall.document (Recall.batch story.[3]).Head)))
                  (Some vector)
                  "the same numbers"

              // A write cut short: the half line is skipped, and the next append cuts it off.
              let path = Path.Combine(Store.folder stories PipelineTests.header.Id, "memory.jsonl")
              File.AppendAllText(path, """{"Key":"torn","Vec""")
              Expect.equal (Store.memo stories PipelineTests.header.Id).Count 13 "the torn line is not a vector"
              Expect.wantOk (Store.appendMemo stories PipelineTests.header.Id [ "extra", [| 1.0f; 2.0f |] ]) "appended"
              Expect.equal ((Store.memo stories PipelineTests.header.Id).TryFind "extra") (Some [| 1.0f; 2.0f |]) ""
              Expect.isFalse ((File.ReadAllText path).Contains "torn") "the torn line is gone"

              // The file is a memo of text to vector: a torn-out page's vectors stay and are never asked for.
              Expect.isOk (Store.tearOut stories PipelineTests.header.Id) "tear out page 10"
              let shorter = Expect.wantOk (Store.load stories PipelineTests.header.Id) "loads"
              Expect.equal shorter.Pages.Length 10 ""
              let before = requests.Count
              let! again = Recall.remember recaller PipelineTests.header.Id shorter.Pages none
              Expect.equal again (Ok 0) "nothing new to embed"
              Expect.equal requests.Count before ""

              Directory.Delete(root, true)
          }

          testTask "a cassette records the embedding requests and replays them without the embedder" {
              let folder = Path.Combine(Path.GetTempPath(), "rpggen-recall-cassette-" + Guid.NewGuid().ToString("N"))
              let live = new FakeEmbeddings()

              let play (handler: HttpMessageHandler) : Task<Result<int, string> * Recall.Outcome> =
                  task {
                      use http = new HttpClient(handler)

                      let recaller =
                          { recallerOver (Recall.embedder http Llm.defaults Recall.model) with
                              Model = Recall.model }

                      let! learned = Recall.remember recaller "story" story none

                      let! (outcome: Recall.Outcome) =
                          Recall.recall
                              recaller
                              "story"
                              (sliceOf story)
                              (worldOf story)
                              story
                              "Mira looks again at the iron padlock"
                              none

                      return learned, outcome
                  }

              let! learned, (recorded: Recall.Outcome) = play (new Cassette.Handler(Cassette.Record folder, live))
              Expect.equal learned (Ok 13) "embedded through the OpenAI client"
              Expect.equal live.Calls 12 "eleven pages and the query"
              Expect.equal (Directory.GetFiles(folder, "*.json").Length) 12 "one recording a request"
              Expect.isNonEmpty recorded.Picked "something was recalled"

              let! relearned, (replayed: Recall.Outcome) =
                  play (new Cassette.Handler(Cassette.Replay folder, new Unreachable()))

              Expect.equal relearned (Ok 13) "the replay embeds the same"
              Expect.equal replayed.Text recorded.Text "the same section"
              Expect.equal (replayed.Picked |> List.map _.Score) (recorded.Picked |> List.map _.Score) "the same scores"

              Directory.Delete(folder, true)
          } ]
