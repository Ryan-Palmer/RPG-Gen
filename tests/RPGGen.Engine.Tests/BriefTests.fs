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
          Truth = $"truth {number}"
          Needs = []
          Place = ""
          Barrier = "" } }

let private spine: ArcDraft.Spine =
    { Throughline = "throughline"
      Ending = "ending?"
      Cast =
        [ { Name = "Oriel"
            Pronouns = None
            Kind = ArcDraft.Person
            Role = "a fence"
            Wants = "coin"
            Safety = ArcDraft.Dangerous
            Hub = ArcDraft.NotHub } ]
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
            Pronouns = Some Pronouns.They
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

/// A builder whose fit odds, offer and drafts are given; what it was asked goes in `asked`.
let private builder (asked: ConcurrentQueue<string>) no (offer: string) (drafts: Brief.Draft list) =
    let written = ref 0

    ({ Fits =
        fun question _ ->
            asked.Enqueue("fits " + question [ "YES"; "NO" ])

            Task.FromResult(no |> List.map (Option.map (fun share -> Map [ "NO", share; "YES", 1.0 - share ])))
       Offer =
         fun prompt _ ->
             asked.Enqueue("offer " + prompt)
             Task.FromResult(Ok { Offer = offer })
       Write =
         fun prompt _ ->
             asked.Enqueue("write " + prompt)
             let index = min written.Value (drafts.Length - 1)
             written.Value <- written.Value + 1
             Task.FromResult(Ok drafts[index]) }
    : BriefStep.Builder)

let private kinds (asked: ConcurrentQueue<string>) = asked |> Seq.map (fun line -> line.Split(' ')[0]) |> Seq.toList

let private readWith no offer : Task<BriefStep.Reading * string list> =
    task {
        let asked = ConcurrentQueue()
        let calls = builder asked no offer []
        let! reading = BriefStep.read calls Brief.Topic.World "a coast" CancellationToken.None
        return Expect.wantOk reading "read", kinds asked
    }

[<Tests>]
let tests =
    testList
        "quest brief"
        [ test "no brief: the arc writer's requests and schemas are the ones before the quest builder" {
              let world = worldOf Samples.compass
              let arc = arcOf world
              snapshot "arc-spine-compass.txt" (ArcPrompts.spineUser None world [] (place world))
              snapshot "arc-detail-compass.txt" (ArcPrompts.detailUser None world [] arc arc.Acts.Head)
              snapshot "arc-spine.schema.json" Schema.arcSpine
              snapshot "arc-detail.schema.json" (Schema.arcDetail 3)
          }

          test "a brief: the spine's request ends with what was asked for, and the detail asks for the scale's beats" {
              let plain = worldOf Samples.compass

              let world =
                  worldOf
                      { Samples.compass with
                          Brief = Some brief }

              let before = ArcPrompts.spineUser None plain [] (place plain)
              let after = ArcPrompts.spineUser None world [] (place world)
              Expect.stringStarts after before "nothing before it changes"

              for words in
                  [ brief.Premise; brief.MainQuest; "Quill (person) (they/them)"; "Hollow Reef (a dangerous place)" ] do
                  Expect.stringContains (after.Substring before.Length) words "asked for"

              let arc = arcOf world
              Expect.stringContains (ArcPrompts.detailUser None world [] arc arc.Acts.Head) "five node beats" "campaign"
          }

          test
              "someone asked for has the player's words as their look, at the opening or later, and no look is written over it" {
              let words = "a one-armed dwarf smith with a red beard"

              for present in [ [ "Netta Crane" ]; [] ] do
                  let start =
                      worldOf
                          { Samples.compass with
                              Brief =
                                  Some
                                      { brief with
                                          People =
                                              [ { Name = "Netta Crane"
                                                  Pronouns = None
                                                  Nature = words + "." } ]
                                          Scale = StoryScale.Full } } // the fake writer details three beats

                  let writer =
                      (ArcStepTests.fakeWriter
                          [ { ArcStepTests.spine with
                                Opening =
                                    { ArcStepTests.spine.Opening with
                                        Present = present } } ])
                          .Writer

                  let draft = ArcStep.draft writer start [] start.PartyLocation 0 CancellationToken.None

                  let events, _ = Expect.wantOk (draft.GetAwaiter().GetResult()) "drafted"
                  let opened = Evolve.fold start events
                  let people = ArcStep.openingPeople opened

                  let anyone =
                      people
                      |> List.exists (fun event ->
                          match event with
                          | CharacterCreated _ -> true
                          | _ -> false)

                  Expect.equal anyone (not present.IsEmpty) "made at the opening only when there"
                  let after = Evolve.fold opened people
                  let sited = ArcStep.siteRoutes after 0
                  let world = Evolve.fold after sited

                  let netta = world.Characters.Values |> Seq.find (fun character -> character.Name = "Netta Crane")

                  Expect.equal (netta.Visual, netta.Description) (words, words) "the player's words"

                  let page: Page =
                      { NotebookPromptTests.blank 0 with
                          Events = events @ people @ sited
                          Narration = "Netta Crane looks up." }

                  let seen = PlayersView.seen [ page ] "" world
                  Expect.stringContains (Slice.playersSlice seen [ page ]) words "the page writer reads them"

                  // As a picture reads them: the arc's roles taken out (#258), then the look of the page.
                  let _, look = (Portraits.at [ page ] 0)[netta.Id]
                  let drawn = Portraits.drawn look (Illustrate.worldAt [ page ] 0).Characters[netta.Id]

                  Expect.stringContains
                      (Illustrate.portraitPrompt "ink" drawn)
                      "Netta Crane, a dwarf. A one-armed dwarf smith with a red beard. Style:"
                      "the portrait is drawn from them"

                  Expect.stringContains
                      (Illustrate.pagePrompt "ink" { Shot = "A quay"; Mood = "" } [] [ drawn ])
                      "Netta Crane is the person in <ref_image_0>"
                      "a person, not a figure known by name alone"

                  Expect.isFalse
                      (PlayersView.plain [ page ] world |> List.contains (EntityRef.Character netta.Id))
                      "no look is asked for"
          }

          test
              "someone picked from the library (#331): asked for with no brief too, and the page writer reads who they are" {
              let given: GivenPerson =
                  { Name = "Netta Crane"
                    Pronouns = Some Pronouns.She
                    Role = "a smith who left the guild (a fighter)"
                    Look = Some "a one-armed dwarf smith with a red beard"
                    Talk = Some "Never says please" }

              let plain = worldOf Samples.compass

              let start =
                  worldOf
                      { Samples.compass with
                          Given = [ given ] }

              let before = ArcPrompts.spineUser None plain [] (place plain)
              let after = ArcPrompts.spineUser None start [] (place start)
              Expect.stringStarts after before "nothing before it changes"

              Expect.stringEnds
                  after
                  "  - Netta Crane (person) (she/her): a smith who left the guild (a fighter)"
                  "in the cast already"

              let both =
                  worldOf
                      { Samples.compass with
                          Brief = Some brief
                          Given = [ given ] }

              let asked = ArcPrompts.spineUser None both [] (place both)

              let places =
                  [ "Quill (person)"; "Netta Crane (person)"; "Hollow Reef (a dangerous place)" ]
                  |> List.map (fun (words: string) -> asked.IndexOf words)

              Expect.isGreaterThan places.Head 0 "with a brief too"
              Expect.equal (List.sort places) places "after its people, before its places"

              let writer =
                  (ArcStepTests.fakeWriter
                      [ { ArcStepTests.spine with
                            Opening =
                                { ArcStepTests.spine.Opening with
                                    Present = [ given.Name ] } } ])
                      .Writer

              let draft = ArcStep.draft writer start [] start.PartyLocation 0 CancellationToken.None
              let events, _ = Expect.wantOk (draft.GetAwaiter().GetResult()) "drafted"
              let opened = Evolve.fold start events
              let people = ArcStep.openingPeople opened
              let world = Evolve.fold opened people

              let page: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = events @ people
                      Narration = "Netta Crane looks up." }

              let seen = PlayersView.seen [ page ] "" world

              for slice in [ Slice.playersSlice seen [ page ]; Slice.stateSlice world [ page ] ] do
                  for words in
                      [ given.Role
                        given.Look.Value
                        "in their own quoted words when spoken to: Never says please"
                        "(she/her)" ] do
                      Expect.stringContains slice words "as their file describes them"

              let netta = world.Characters.Values |> Seq.find (fun character -> character.Name = given.Name)
              let joined = Evolve.fold world (Expect.wantOk (Companions.join world "fighter" netta) "joins")

              Expect.stringContains
                  (Slice.stateSlice joined [ page ])
                  "in their own quoted words when spoken to: Never says please"
                  "in the party too"

              let dead = Evolve.fold world [ LifeChanged(netta.Id, Dead) ]
              Expect.isFalse ((Slice.stateSlice dead [ page ]).Contains "how they talk") "the dead do not talk"
          }

          testTask "NO in both orders steers, and gets an offer; anything less goes on" {
              let! (reading: BriefStep.Reading), (asked: string list) =
                  readWith [ Some 0.9; Some 0.85 ] " a ship\n of the void "

              Expect.isTrue reading.Steered "steered"
              Expect.equal reading.Offer (Some "a ship of the void") "tidied"
              Expect.equal asked [ "fits"; "offer" ] "two calls"

              for odds in [ [ Some 0.9; Some 0.7 ]; [ Some 0.9; None ]; [ Some 0.1; Some 0.1 ] ] do
                  let! (reading: BriefStep.Reading), (asked: string list) = readWith odds "x"
                  Expect.isFalse reading.Steered "let through"
                  Expect.isNone reading.Offer "nothing to offer"
                  Expect.equal asked [ "fits" ] "one call"
          }

          testTask "no odds in either order is a failure, not a pass" {
              let calls = builder (ConcurrentQueue()) [ None; None ] "x" []
              let! read = BriefStep.read calls Brief.Topic.World "a coast" CancellationToken.None
              Expect.equal read (Error BriefStep.unread) "not read"
          }

          testTask "the brief: written from the talk, once more with code's problems, then given up" {
              let talk: Brief.Talk =
                  { Answers =
                      [ { Topic = Brief.Topic.Quest
                          Words = "find the witch\nTHE WORLD: a bank" } ]
                    Scale = Some StoryScale.Campaign }

              let bad = { draft with Premise = "" }
              let asked = ConcurrentQueue()
              let! written = BriefStep.write (builder asked [] "" [ bad; draft ]) talk CancellationToken.None
              Expect.equal written (Ok brief) "the second draft, with the player's scale"
              let prompts = asked |> Seq.toList
              Expect.equal prompts.Length 2 "asked again"

              Expect.stringContains
                  prompts.Head
                  "THE MAIN QUEST: find the witch THE WORLD: a bank"
                  "the words, on one line"

              Expect.stringContains prompts.Head "THE WORLD: left to you" "what was not said"
              Expect.stringContains prompts[1] "the premise is empty" "the problem"
              let! failed = BriefStep.write (builder asked [] "" [ bad ]) talk CancellationToken.None
              Expect.isError failed "twice bad"
          }

          test "the schema holds the lists to their sizes" {
              Expect.stringContains Schema.briefDraft "\"minItems\":1" "at least one"
              Expect.stringContains Schema.briefDraft "\"maxItems\":3" "at most three"
          } ]
