/// The quest builder's engine side (#222): a story with no brief asks the arc writer exactly what it did before it
/// (pinned from v2 at b81a7e80), and one with a brief is told what the player asked for.
module RPGGen.Engine.Tests.BriefTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.Snapshot

let private worldOf (spec: Setup.OpeningSpec) = Evolve.fold Evolve.empty (Expect.wantOk (Setup.opening spec) "opens")

let private act number : ArcDraft.Act =
    { Question = $"question {number}?"
      Front =
        { Name = $"front {number}"
          Owner = "nobody"
          Wants = $"wants {number}"
          Steps = [ "one"; "two"; "three" ]
          Pace = ClockPace.Steady }
      TurningPoint =
        { What = $"turn {number}"
          Lead = $"lead {number}"
          Needs = [] } }

let private spine: ArcDraft.Spine =
    { Throughline = "throughline"
      Ending = "ending?"
      Cast =
        [ { Name = "Oriel"
            Kind = ArcDraft.Person
            Role = "a fence"
            Wants = "coin"
            Safety = ArcDraft.Dangerous } ]
      Opening =
        { Situation = "situation"
          Present = [] }
      Acts = [ act 1; act 2; act 3 ] }

let private arcOf (world: World) = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 spine) "the spine passes"

let private place (world: World) = world.Locations[world.PartyLocation]

[<Tests>]
let tests =
    testList
        "quest brief"
        [ test "no brief: the arc writer's requests and schemas are the ones before the quest builder" {
              let world = worldOf Samples.compass
              let arc = arcOf world
              snapshot "arc-spine-compass.txt" (ArcPrompts.spineUser world [] (place world))
              snapshot "arc-detail-compass.txt" (ArcPrompts.detailUser world [] arc arc.Acts.Head)
              snapshot "arc-spine.schema.json" Schema.arcSpine
              snapshot "arc-detail.schema.json" (Schema.arcDetail 3)
          } ]
