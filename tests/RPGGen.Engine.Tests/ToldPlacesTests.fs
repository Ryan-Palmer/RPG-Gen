/// The places that a ready opening tells of are in the world from page 1 (#484, docs/design/missing-place.md, M6).
module RPGGen.Engine.Tests.ToldPlacesTests

open System
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private opened spec = Expect.wantOk (Setup.opening spec) "opens"

let private pageOf events : Page =
    { NotebookPromptTests.blank 0 with
        Events = events
        Narration = ""
        Summary = "" }

/// The one place of the arc: named as a page writes it, and needed by the first act.
let private spineWith name : ArcDraft.Spine =
    let spine = ArcStepTests.spine

    { spine with
        Cast =
            { spine.Cast.Head with
                Name = name
                Kind = ArcDraft.Place }
            :: spine.Cast
        Acts =
            spine.Acts
            |> List.mapi (fun index act ->
                if index = 0 then
                    { act with
                        TurningPoint =
                            { act.TurningPoint with
                                Needs = name :: act.TurningPoint.Needs } }
                else
                    act) }

let private draftOf spine =
    let world = Evolve.fold Evolve.empty (opened Samples.ready["bell"])
    let fake = ArcStepTests.fakeWriter [ spine ]

    let events, _ =
        Expect.wantOk
            ((ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None).Result)
            "drafted"

    events

let private arcWith name = draftOf (spineWith name)

let private boundPlace name =
    let world = Evolve.fold Evolve.empty (opened Samples.ready["bell"] @ arcWith name)

    world.Arc.Value.Cast |> List.find (fun entry -> entry.Name = name) |> _.Bound |> Option.map fst

[<Tests>]
let tests =
    testList
        "told places"
        [ for KeyValue(key, spec) in Samples.ready do
              test $"{key}: each place stands in the start's description, with a way there and back" {
                  let world = Evolve.fold Evolve.empty (opened spec)
                  Expect.isEmpty (Invariants.check Evolve.empty world) "no broken invariant"
                  Expect.isNonEmpty spec.Nearby "it has some"
                  Expect.equal world.Locations.Count (spec.Nearby.Length + 1) "the start and these"

                  for place in spec.Nearby do
                      let last = (place.Name.ToLowerInvariant().Split ' ' |> Array.last).TrimEnd 's'

                      Expect.isTrue
                          (spec.StartDescription.Contains(last, StringComparison.OrdinalIgnoreCase)
                           || place.Name = "The Stair Down" && spec.StartDescription.Contains "stair")
                          $"{place.Name} is told of"

                      let made = world.Locations.Values |> Seq.find (fun location -> location.Name = place.Name)

                      Expect.isTrue
                          (world.Locations[world.PartyLocation].Exits |> List.exists (fun exit -> exit.To = made.Id))
                          "there"

                      Expect.isTrue (made.Exits |> List.exists (fun exit -> exit.To = world.PartyLocation)) "back"
              }

              test $"{key}: page 1's map shows them, not visited" {
                  let events = opened spec
                  let page = pageOf events
                  let chart = Chart.ofPages [ page ] (Evolve.ofPages [ page ])

                  Expect.equal
                      (chart.Places
                       |> List.filter (fun place -> place.State = Chart.InSight)
                       |> List.map _.Name
                       |> List.sort)
                      (spec.Nearby |> List.map _.Name |> List.sort)
                      "in sight"
              }

          test
              "the arc writer's hub answer is kept for a place the opening made, and nobody answers for the start (#508)" {
              let hubs answer =
                  let spine = spineWith "The Fish Market"

                  draftOf
                      { spine with
                          Cast = { spine.Cast.Head with Hub = answer } :: spine.Cast.Tail }
                  |> List.choose (fun event ->
                      match event with
                      | HubJudged(place, hub) -> Some(Id.location place, hub)
                      | _ -> None)

              Expect.equal (hubs ArcDraft.Hub) [ "fish-market", true ] "a hub"
              Expect.equal (hubs ArcDraft.NotHub) [ "fish-market", false ] "not a hub"
          }

          test "an arc's place of the same name is the one in the world, with or without The" {
              for name in [ "Customs House"; "The Customs House" ] do
                  Expect.equal
                      (boundPlace name)
                      (Some(EntityRef.Location(LocationId "customs-house")))
                      $"{name} is tied"

              Expect.equal (boundPlace "The Salt House") None "another is not"
          }

          test "the arc's own places stay off the map" {
              let page = pageOf (opened Samples.ready["bell"] @ arcWith "The Salt House")
              let chart = Chart.ofPages [ page ] (Evolve.ofPages [ page ])
              Expect.isFalse (chart.Places |> List.exists (fun place -> place.Name = "The Salt House")) "hidden"
          }

          test "to make a told place again only finds it" {
              let world = Evolve.fold Evolve.empty (opened Samples.ready["bell"])

              let page =
                  Samples.withSetup
                      [ CreateLocation
                            { Name = "The Customs House"
                              Description = "a hall"
                              Visual = "a hall"
                              ConnectTo = Some(Place "here")
                              WayThere = "over"
                              WayBack = "back"
                              PartyEntersNow = false } ]
                      (pageOf (opened Samples.ready["bell"]))

              Expect.equal
                  (Evolve.ofPages [ Expect.wantOk page "accepted" ]).Locations.Count
                  world.Locations.Count
                  "none is new"
          } ]
