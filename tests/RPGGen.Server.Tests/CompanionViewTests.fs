/// A companion in the story view (#224): marked on the Party tab with when they joined and who they are, and one of the people again once they leave. Over the fake engine's events, which come from Core.
module RPGGen.Server.Tests.CompanionViewTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private opening = Fixture.story.Pages.Head

/// The pages so far, and one more holding what the fake engine makes of these words.
let private turn words (pages: Page list) =
    let page =
        { opening with
            Number = pages.Length
            Events = FakeCompanion.events (Evolve.ofPages pages) words }

    pages @ [ page ]

let private viewOf pages = StoryView.ofStory { Fixture.story with Pages = pages }

let private joined = [ opening ] |> turn "Wren joins us on the shingle"
let private parted = joined |> turn "Wren parts from us at the headland"

[<Tests>]
let tests =
    testList
        "a companion in the view (#224)"
        [ test "the party shows who joined and when, and marks nobody else" {
              let party = (viewOf joined).Party
              let marks = party |> List.map (fun view -> view.Name, view.Joined.IsSome)
              Expect.equal (List.last marks) ("Wren", true) "Wren comes last, marked"
              Expect.hasLength (marks |> List.filter snd) 1 "the story's own characters carry no mark"
          }

          test "who joined is still who they were, with a class for the rules (#494)" {
              let untold = (viewOf joined).Party |> List.last

              Expect.equal
                  untold.Concept
                  "a ferrywoman"
                  "her plain work (#582): not her class, nor what no page has told"

              let told =
                  joined
                  |> List.map (fun page ->
                      { page with
                          Narration = $"{page.Narration} She was a ferrywoman, she said, and had lost her boat." })

              let wren = (viewOf told).Party |> List.last
              Expect.equal wren.Concept "a ferrywoman who lost her boat" "once a page has told it"
          }

          test "the page on which somebody joins says what they fight as now (#582)" {
              let gained pages = (viewOf pages).Journal |> List.last |> _.Gained
              let wren = (Evolve.ofPages joined).Characters.Values |> Seq.find (fun who -> who.Name = "Wren")
              let className = (Srd.tryClass wren.Class.Value).Value.Name.ToLowerInvariant()

              Expect.equal
                  (gained joined)
                  [ $"Wren fights as a {className} of level {wren.Level} now." ]
                  "in a line by code"

              Expect.isEmpty (gained parted) "and only there"

              let back = parted |> turn "Wren joins us once more"
              Expect.isEmpty (gained back) "who has a class already has nothing new"
          }

          test "one who parts is out of the party and among the people" {
              let view = viewOf parted
              Expect.isFalse (view.Party |> List.exists (fun view -> view.Name = "Wren")) "gone from the party"
              Expect.isEmpty (Invariants.check (Evolve.ofPages joined) (Evolve.ofPages parted)) "the world holds"
          }

          test "other words, and a second joining, do nothing" {
              Expect.isEmpty (FakeCompanion.events (Evolve.ofPages [ opening ]) "Mira looks at the sea") "no Wren"
              Expect.isEmpty (FakeCompanion.events (Evolve.ofPages joined) "Wren joins us") "already here"
          } ]
