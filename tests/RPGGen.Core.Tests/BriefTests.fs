/// The quest builder's brief (#222, docs/design/quest-builder.md): what it must hold, its event, its people and places
/// in the arc's cast, and the scale's node beats.
module RPGGen.Core.Tests.BriefTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let brief: QuestBrief =
    { Premise = "A cold coast."
      MainQuest = "Find the lost bell."
      People =
        [ { Name = "Oriel"
            Pronouns = None
            Nature = "a fence with a warm smile" } ]
      Places =
        [ { Name = "The Split Oar"
            About = "an inn where nobody asks"
            Safe = true } ]
      Scale = StoryScale.Campaign }

let private worldWith (brief: QuestBrief option) =
    Evolve.fold Evolve.empty (Expect.wantOk (Setup.opening { Fixture.opening with Brief = brief }) "the opening passes")

let private act number : ArcDraft.Act =
    { Question = "a question?"
      Front =
        { Name = "a front"
          Owner = "Oriel"
          Wants = "coin"
          Steps = [ "one"; "two"; "three" ]
          Pace = ClockPace.Steady }
      TurningPoint =
        { What = $"turn {number}"
          Lead = $"lead {number}"
          Needs = [ "The Split Oar" ] } }

let spine: ArcDraft.Spine =
    { Throughline = "a bell is lost"
      Ending = "will it ring?"
      Cast =
        [ { Name = "Oriel"
            Pronouns = None
            Kind = ArcDraft.Person
            Role = "the model's own idea of Oriel"
            Wants = ""
            Safety = ArcDraft.Dangerous
            Hub = ArcDraft.NotHub } ]
      Opening =
        { Situation = "a crowd shouts"
          Present = [ "Oriel" ] }
      Acts = [ act 1; act 2; act 3 ] }

let private detail count : ArcDraft.Detail =
    { Cast = []
      Beats =
        [ for number in 1..count do
              { What = $"beat {number}"
                Lead = $"way {number}"
                Needs = [] } ] }

[<Tests>]
let tests =
    testList
        "quest brief"
        [ test "a story without a brief has no event for it; with one, the world keeps it" {
              let events = Expect.wantOk (Setup.opening Fixture.opening) "opens"
              Expect.isFalse (events |> List.exists _.IsBriefGiven) "no event"
              Expect.isNone (worldWith None).Brief "none kept"
              Expect.equal (worldWith (Some brief)).Brief (Some brief) "kept"
          }

          test "a sound brief has no problems; each fault is its own line" {
              Expect.isEmpty (Brief.problems brief) "sound"

              let faulty =
                  { brief with
                      Premise = " "
                      People = []
                      Places =
                          brief.Places
                          @ [ { brief.Places.Head with
                                  Name = "the split oar!" } ] }

              Expect.equal
                  (Brief.problems faulty)
                  [ "the premise is empty"
                    "the brief names 1 to 3 people"
                    "the brief names \"the split oar\" twice" ]
                  "each fault"
          }

          test "a person or place with a party member's name is refused, whatever the case" {
              Expect.isEmpty (Brief.partyProblems [ "Mira"; "Bram" ] brief) "nobody shared"

              let shared =
                  { brief with
                      People =
                          [ { Name = "MIRA"
                              Pronouns = None
                              Nature = "a stranger" } ] }

              Expect.equal (Brief.partyProblems [ "Mira"; "Bram" ] shared).Length 1 "Mira is in the party"

              let place =
                  { brief with
                      Places =
                          [ { Name = "bram"
                              About = "a village"
                              Safe = true } ] }

              Expect.equal (Brief.partyProblems [ "Mira"; "Bram" ] place).Length 1 "so is Bram"
          }

          test "a talk: nothing asked for, a question answered twice, an answer too long" {
              let answer topic words : Brief.Answer = { Topic = topic; Words = words }

              let problems answers scale = Brief.talkProblems { Answers = answers; Scale = scale }

              Expect.equal (problems [] None) [ "nothing was asked for" ] "empty"
              Expect.isEmpty (problems [] (Some StoryScale.Short)) "a scale alone is asked for"
              let world = answer Brief.Topic.World "a coast"
              Expect.isEmpty (problems [ world ] None) "one answer"
              Expect.equal (problems [ world; world ] None) [ "a question is answered twice" ] "twice"

              Expect.equal
                  (problems [ answer Brief.Topic.World (String.replicate 501 "x") ] None)
                  [ "an answer is longer than 500 characters" ]
                  "long"
          }

          test "the brief's people and places are in the arc's cast by code, with the brief's words" {
              let world = worldWith (Some brief)
              let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 spine) "passes"

              Expect.equal
                  (arc.Cast |> List.map (fun entry -> entry.Name, entry.Role, entry.Safe))
                  [ "Cliff Foot", "where the story begins", false
                    "Oriel", "a fence with a warm smile", false
                    "The Split Oar", "an inn where nobody asks", true ]
                  "the model's double of Oriel is dropped"

              Expect.equal arc.Acts.Head.Front.Owner (Some arc.Cast[1].Key) "a front may be theirs"
              Expect.equal arc.Opening.Present [ arc.Cast[1].Key ] "and they may be at the opening"
              Expect.isTrue (StoryArc.askedFor world arc.Cast[2]) "the inn was asked for"
              Expect.equal arc.Cast[2].Hub None "nobody said whether it is a hub: the question will (#272)"
              Expect.isFalse (StoryArc.askedFor world arc.Cast[0]) "the start place was not"
          }

          test "someone the player asked for looks as the player said, whoever makes them; anyone else as before" {
              let made world name =
                  let _, events =
                      apply
                          world
                          [ CreateCharacter
                                { Name = name
                                  Pronouns = None
                                  Concept = "the maker's concept"
                                  Visual = "the maker's look"
                                  Description = "the maker's words"
                                  StatBlock = None
                                  Attitude = Indifferent
                                  Place = Place "here"
                                  Carrying = [] } ]

                  events
                  |> List.pick (fun event ->
                      match event with
                      | CharacterCreated character -> Some(character.Visual, character.Description, character.Concept)
                      | _ -> None)

              let words = "a one-armed dwarf smith with a red beard, who is really the thief"

              let asked =
                  worldWith (
                      Some
                          { brief with
                              People =
                                  [ { Name = "Oriel"
                                      Pronouns = None
                                      Nature = words + "." } ] }
                  )

              let plain = "the maker's look", "the maker's words", "the maker's concept"
              Expect.equal (made asked "ORIEL") (words, words, "the maker's concept") "word for word, whole"
              Expect.equal (made asked "Pell") plain "not asked for"
              Expect.equal (made (worldWith None) "Oriel") plain "no brief"
          }

          test "the scale sets an act's node beats and how many open the turning point" {
              let scales =
                  [ None, [ 3; 4; 2 ]
                    Some StoryScale.Short, [ 2; 3; 2 ]
                    Some StoryScale.Full, [ 3; 4; 2 ]
                    Some StoryScale.Campaign, [ 5; 6; 4 ] ]

              for scale, number, nodes in
                  scales
                  |> List.collect (fun (scale, acts) -> acts |> List.mapi (fun index nodes -> scale, index + 1, nodes)) do
                  let world = worldWith (scale |> Option.map (fun scale -> { brief with Scale = scale }))

                  let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 spine) "passes"
                  let ofDetail count = StoryArc.ofDetail world 0 number arc (detail count)
                  Expect.isError (ofDetail (nodes - 1)) $"{scale}: too few"
                  let beats, _ = Expect.wantOk (ofDetail (nodes + 1)) $"{scale}: extras are cut"
                  Expect.equal beats.Length nodes $"{scale}: beats"
                  let turn = (StoryArc.turnOf number arc).Value
                  let detailed = Evolve.fold world [ ArcDrafted arc; ActDetailed(number, beats @ [ turn ], []) ]

                  let inReach reached =
                      let after =
                          beats
                          |> List.truncate reached
                          |> List.map (fun beat -> BeatReached(beat.Key, 1))
                          |> Evolve.fold detailed

                      StoryArc.turnInReach after number after.Arc.Value

                  Expect.isFalse (inReach (nodes - 2)) $"{scale}: not yet"
                  Expect.isTrue (inReach (nodes - 1)) $"{scale}: all but one"
          }

          test "an act of a saved story keeps the count it was written with (#580)" {
              // Three smaller events in every act, as before: two of them come before the turning point.
              let world = worldWith None
              let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 spine) "passes"

              for number in 1..3 do
                  let drafted = StoryArc.ofDetailOf (fun _ -> StoryArc.maxWhat) 3 world 0 number arc (detail 3)
                  let beats, _ = Expect.wantOk drafted "three"
                  let turn = (StoryArc.turnOf number arc).Value

                  let reached count =
                      [ ArcDrafted arc; ActDetailed(number, beats @ [ turn ], []) ]
                      @ (beats |> List.truncate count |> List.map (fun beat -> BeatReached(beat.Key, 1)))
                      |> Evolve.fold world

                  let inReach count =
                      let after = reached count
                      StoryArc.turnInReach after number after.Arc.Value

                  Expect.isFalse (inReach 1) $"act {number}: one is too few"
                  Expect.isTrue (inReach 2) $"act {number}: two are enough"
          } ]
