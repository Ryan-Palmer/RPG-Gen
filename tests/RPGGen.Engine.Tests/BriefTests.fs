/// The quest builder's engine side (#222): a story with no brief asks the arc writer exactly what it did before it
/// (pinned from v2 at b81a7e80), and one with a brief is told what the player asked for.
module RPGGen.Engine.Tests.BriefTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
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

let private brief: QuestBrief =
    { Premise = "The tides no longer go out."
      MainQuest = "Find the Tide Witch."
      People =
        [ { Name = "Quill"
            Nature = "a frightened harbourmaster" } ]
      Places =
        [ { Name = "Hollow Reef"
            About = "a ring of black rock"
            Safe = false } ]
      Scale = StoryScale.Campaign }

let private draft: Brief.Draft =
    { Premise = brief.Premise
      MainQuest = brief.MainQuest
      People = brief.People
      Places = brief.Places }

/// A builder whose fit odds, offer, pick and drafts are given; what it was asked goes in `asked`.
let private builder (asked: ConcurrentQueue<string>) no (offer: string) (pick: string) (drafts: Brief.Draft list) =
    let written = ref 0

    ({ Fits =
        fun question _ ->
            asked.Enqueue("fits " + question [ "YES"; "NO" ])

            Task.FromResult(no |> List.map (Option.map (fun share -> Map [ "NO", share; "YES", 1.0 - share ])))
       Offer =
         fun prompt _ ->
             asked.Enqueue("offer " + prompt)
             Task.FromResult(Ok { Offer = offer })
       Ask =
         fun _ prompt _ ->
             asked.Enqueue("ask " + prompt)
             Task.FromResult(Ok { Ask = pick })
       Write =
         fun prompt _ ->
             asked.Enqueue("write " + prompt)
             let index = min written.Value (drafts.Length - 1)
             written.Value <- written.Value + 1
             Task.FromResult(Ok drafts[index]) }
    : BriefStep.Builder)

let private kinds (asked: ConcurrentQueue<string>) = asked |> Seq.map (fun line -> line.Split(' ')[0]) |> Seq.toList

let private readWith no offer pick gap : Task<BriefStep.Reading * string list> =
    task {
        let asked = ConcurrentQueue()
        let calls = builder asked no offer pick []
        let! reading = BriefStep.read calls Brief.Topic.World gap "a coast" CancellationToken.None
        return Expect.wantOk reading "read", kinds asked
    }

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
          }

          test "a brief: the spine's request ends with what was asked for, and the detail asks for the scale's beats" {
              let plain = worldOf Samples.compass

              let world =
                  worldOf
                      { Samples.compass with
                          Brief = Some brief }

              let before = ArcPrompts.spineUser plain [] (place plain)
              let after = ArcPrompts.spineUser world [] (place world)
              Expect.stringStarts after before "nothing before it changes"

              for words in [ brief.Premise; brief.MainQuest; "Quill (person)"; "Hollow Reef (a dangerous place)" ] do
                  Expect.stringContains (after.Substring before.Length) words "asked for"

              let arc = arcOf world
              Expect.stringContains (ArcPrompts.detailUser world [] arc arc.Acts.Head) "five node beats" "campaign"
          }

          testTask "NO in both orders steers, and gets an offer; anything less goes on to the follow-up" {
              let! (reading: BriefStep.Reading), (asked: string list) =
                  readWith [ Some 0.9; Some 0.85 ] " a ship\n of the void " "Power" None

              Expect.isTrue reading.Steered "steered"
              Expect.equal reading.Offer (Some "a ship of the void") "tidied"
              Expect.isNone reading.FollowUp "no follow-up"
              Expect.equal asked [ "fits"; "offer" ] "two calls"

              for odds in [ [ Some 0.9; Some 0.7 ]; [ Some 0.9; None ]; [ Some 0.1; Some 0.1 ] ] do
                  let! (reading: BriefStep.Reading), (asked: string list) = readWith odds "x" "Power" None
                  Expect.isFalse reading.Steered "let through"
                  Expect.equal reading.FollowUp (Some Brief.Gap.Power) "its follow-up"
                  Expect.equal asked [ "fits"; "ask" ] "two calls"
          }

          testTask "no follow-up when none is picked, for another topic's gap, or after a follow-up" {
              let! (none: BriefStep.Reading), (_: string list) = readWith [ Some 0.1; Some 0.1 ] "x" Schema.noGap None
              Expect.isNone none.FollowUp "none picked"
              let! (other: BriefStep.Reading), (_: string list) = readWith [ Some 0.1; Some 0.1 ] "x" "Stakes" None
              Expect.isNone other.FollowUp "not this topic's"

              let! (after: BriefStep.Reading), (asked: string list) =
                  readWith [ Some 0.1; Some 0.1 ] "x" "Power" (Some Brief.Gap.Magic)

              Expect.isNone after.FollowUp "one a topic"
              Expect.equal asked [ "fits" ] "not even asked"
          }

          testTask "a follow-up's answer is judged, and offered its fantasy form, beside the follow-up's question" {
              let asked = ConcurrentQueue()
              let calls = builder asked [ Some 0.9; Some 0.9 ] "a war elephant" "" []

              let! _ =
                  BriefStep.read
                      calls
                      Brief.Topic.Quest
                      (Some Brief.Gap.Opponent)
                      "a guy\n- in a tank"
                      CancellationToken.None

              Expect.equal (kinds asked) [ "fits"; "offer" ] "both asked"

              for request in asked do
                  Expect.stringContains request (Brief.followUp Brief.Gap.Opponent) "the question asked"
                  Expect.isFalse (request.Contains(Brief.question Brief.Topic.Quest)) "not the topic's own"
                  Expect.stringContains request "answered: a guy - in a tank" "the answer stays on one line"
          }

          testTask "no odds in either order is a failure, not a pass" {
              let calls = builder (ConcurrentQueue()) [ None; None ] "x" "Power" []
              let! read = BriefStep.read calls Brief.Topic.World None "a coast" CancellationToken.None
              Expect.equal read (Error BriefStep.unread) "not read"
          }

          testTask "the brief: written from the talk, once more with code's problems, then given up" {
              let talk: Brief.Talk =
                  { Answers =
                      [ { Topic = Brief.Topic.Quest
                          Words = "find the witch"
                          FollowUp = Some(Brief.Gap.Stakes, "the shore drowns") } ]
                    Scale = Some StoryScale.Campaign }

              let bad = { draft with Premise = "" }
              let asked = ConcurrentQueue()
              let! written = BriefStep.write (builder asked [] "" "" [ bad; draft ]) talk CancellationToken.None
              Expect.equal written (Ok brief) "the second draft, with the player's scale"
              let prompts = asked |> Seq.toList
              Expect.equal prompts.Length 2 "asked again"
              Expect.stringContains prompts.Head "THE MAIN QUEST: find the witch" "the words"
              Expect.stringContains prompts.Head "What is lost if nobody acts? the shore drowns" "the follow-up"
              Expect.stringContains prompts.Head "THE WORLD: left to you" "the gaps"
              Expect.stringContains prompts[1] "the premise is empty" "the problem"
              let! failed = BriefStep.write (builder asked [] "" "" [ bad ]) talk CancellationToken.None
              Expect.isError failed "twice bad"
          }

          test "the schemas hold the pick to the topic's gaps, and the lists to their sizes" {
              let ask = Schema.briefAsk (Brief.gaps Brief.Topic.Places)
              Expect.stringContains ask """["Danger","Draw","Sight","None"]""" "the gaps and none"
              Expect.stringContains Schema.briefDraft "\"minItems\":1" "at least one"
              Expect.stringContains Schema.briefDraft "\"maxItems\":3" "at most three"
          } ]
