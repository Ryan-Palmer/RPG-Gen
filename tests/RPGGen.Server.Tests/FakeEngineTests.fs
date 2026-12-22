/// The fake engine streams the real pipeline's events from canned pages, and its pages keep the world valid.
module RPGGen.Server.Tests.FakeEngineTests

open System.Collections.Concurrent
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private canned = Fixture.story.Pages
let private instant = FakeEngine.create Fixture.story.Header.Title canned 0.0

/// Run one backend call and return its outcome with every event it emitted, in order.
let private record (run: Backend.Emit -> CancellationToken -> System.Threading.Tasks.Task<Result<'outcome, string>>) =
    task {
        let events = ConcurrentQueue<Shared.TurnEvent>()
        let! outcome = run events.Enqueue CancellationToken.None
        return outcome, List.ofSeq events
    }

/// The event's shape without its payload, e.g. "Stage narrating" or "NarrationDelta".
let private shape (event: Shared.TurnEvent) =
    match event with
    | Shared.Stage name -> $"Stage {name}"
    | Shared.Interpreted _ -> "Interpreted"
    | Shared.Rolled _ -> "Rolled"
    | Shared.Resolved _ -> "Resolved"
    | Shared.NarrationDelta _ -> "NarrationDelta"
    | Shared.PageReady _ -> "PageReady"
    | Shared.PictureReady _ -> "PictureReady"
    | Shared.ChronicleReady _ -> "ChronicleReady"
    | Shared.Questioned _ -> "Questioned"
    | Shared.Failed _ -> "Failed"

let private narration (events: Shared.TurnEvent list) =
    events
    |> List.choose (function
        | Shared.NarrationDelta text -> Some text
        | _ -> None)
    |> String.concat ""

/// Play `turns` fake turns from the opening, checking the world's invariants after each page.
let private playThrough (turns: int) =
    [ 1..turns ]
    |> List.fold
        (fun (pages: Page list, broken: string list) number ->
            let page = FakeEngine.nextPage canned pages $"turn {number}"
            let before = Evolve.ofPages pages
            let after = Evolve.fold before page.Events
            pages @ [ page ], broken @ Invariants.check before after)
        ([ canned.Head ], [])

[<Tests>]
let tests =
    testList
        "fake engine"
        [ test "the deltas joined are exactly the narration" {
              for text in [ ""; "One."; "  Leading space and\n\nparagraphs.  "; canned[3].Narration ] do
                  let deltas = FakeEngine.deltas text
                  Expect.equal (String.concat "" deltas) text "nothing lost or added"
                  Expect.isTrue (deltas |> List.forall (fun delta -> delta <> "")) "no empty deltas"
          }

          testTask "a turn streams the pipeline's events in the pipeline's order" {
              let! outcome, events =
                  record (
                      instant.Turn
                          Fixture.story.Header
                          [ canned.Head ]
                          { Input = "We walk to the landing."
                            Answering = false }
                  )

              let page =
                  match outcome with
                  | Ok(Shared.Written page) -> page
                  | other -> failtest $"no page: {other}"

              let shapes = events |> List.map shape |> List.filter (fun name -> name <> "NarrationDelta")

              Expect.equal
                  shapes
                  [ "Stage interpreting"
                    "Interpreted"
                    "Stage rolling"
                    "Rolled"
                    "Stage resolving"
                    "Resolved"
                    "Stage narrating"
                    "PageReady" ]
                  "same order as Pipeline.turn"

              Expect.isGreaterThan
                  (events |> List.filter (shape >> (=) "NarrationDelta") |> List.length)
                  5
                  "narration in small deltas"

              Expect.equal (narration events) page.Narration "the deltas add up to the page's narration"
              Expect.equal page.Number 1 "numbered after the story so far"
              Expect.equal page.Input "We walk to the landing." "carries what the player typed"
              Expect.equal page.Events canned[1].Events "replays the canned page's events"
              Expect.equal (List.last events) (Shared.PageReady page) "ends with the page"
          }

          testTask "in the canned fight \"keep fighting\" is questioned once, then played (#297)" {
              let fighting =
                  match FakeFight.next (Evolve.ofPages [ canned.Head ]) 1 "Wolves come" with
                  | Some(Ok round) -> [ canned.Head; round ]
                  | other -> failtest $"no fight: {other}"

              let send answering =
                  record (
                      instant.Turn
                          Fixture.story.Header
                          fighting
                          { Input = "We keep fighting."
                            Answering = answering }
                  )

              let! asked, events = send false
              Expect.equal asked (Ok(Shared.DmAsks "What do Mira and Bram do?")) "both are asked about"
              Expect.equal (events |> List.map shape) [ "Stage interpreting" ] "nothing rolled, no page"

              match! send true with
              | Ok(Shared.Written page), _ -> Expect.equal page.Round (Some 2) "the next round"
              | other, _ -> failtest $"no page: {other}"
          }

          testTask "an opening streams narration then the canned opening page" {
              let! outcome, events = record (instant.Opening (Backend.FromTale "canned") Fixture.story.Header)
              let page: Page = Expect.wantOk outcome "the fake opening succeeds"
              Expect.equal (shape (List.head events)) "Stage narrating" "the opening only narrates"
              Expect.equal page.Events canned.Head.Events "the canned opening's events"
              Expect.equal (narration events) page.Narration "the deltas add up to the narration"
              Expect.isTrue (page.Timings.ContainsKey "fake") "marked as fake"
          }

          test "playing past the canned pages keeps every invariant, and extra pages change nothing" {
              let pages, broken = playThrough (canned.Length + 3)
              Expect.isEmpty broken "no invariant broken on any page"
              Expect.equal (pages |> List.map _.Number) [ 0 .. canned.Length + 3 ] "numbered in order"

              Expect.isTrue
                  (pages |> List.skip canned.Length |> List.forall (fun page -> page.Events.IsEmpty))
                  "pages after the canned log carry no events"
          }

          test "a story that does not follow the canned log gets pages with no events" {
              let stranger =
                  { canned.Head with
                      Events = [ TimeAdvanced 5 ] }

              let page = FakeEngine.nextPage canned [ stranger ] "Look around."
              Expect.isEmpty page.Events "nothing applied to a world the canned events were not written for"
              Expect.equal page.Number 1 "numbered after the story so far"
              Expect.isNonEmpty page.Narration "still has words"
          } ]
