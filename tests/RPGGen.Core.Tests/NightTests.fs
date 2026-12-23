/// Events in the night and on waking (#338, docs/design/night-events.md), on the arc tests' story: Mira and Bram at Cliff
/// Foot with Old Tam, who is of the arc's cast; Oriel is of it too and in no page yet.
module RPGGen.Core.Tests.NightTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Night
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private tam = CharacterId "old-tam"
let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"

/// The arc tests' story, with the act detailed and the cave the inn of the cast.
let private arc =
    let drafted = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"

    { drafted with
        Acts = drafted.Acts |> List.map (fun act -> { act with Detailed = act.Number = 1 }) }

let private keyOf name = arc.Cast |> List.find (fun entry -> entry.Name = name) |> _.Key

let private start =
    Evolve.fold
        world
        [ ArcDrafted arc
          CastBound(keyOf "Old Tam", Character tam, 0)
          CastBound(keyOf "The Gull Inn", Location cave, 0) ]

let private night kind after moment =
    { Key = NightKey "n1"
      Kind = kind
      After = after
      Moment = moment
      What = "something comes"
      Ready = Some 1
      Told = None }

let private sign = night Sign (Been(keyOf "The Gull Inn")) InTheNight

let private having nights = Evolve.fold start [ NightsWritten(1, nights) ]

let private sleep (current: World) =
    Mechanics.run
        (Rng.fixedRolls [ 5; 5; 5; 5 ])
        current
        [ { Actor = mira
            Intent = "the party sleeps"
            Kind = TakeRest LongRest } ]

let private tellings (outcome: Mechanics.Outcome) =
    outcome.Events
    |> List.choose (function
        | NightTold(NightKey key, _) -> Some key
        | _ -> None)

let private hourOf (world: World) = World.minutes world.Clock % 1440 / 60

let private later hours (current: World) = Evolve.fold current (Clock.passTime current (hours * 3600))

let private page number narration events =
    { ArcTests.blankPage with
        Number = number
        Narration = narration
        Events = events }

let private hurt (current: World) =
    Evolve.fold
        current
        [ Damaged(
              mira,
              1,
              Piercing,
              "a test",
              { current.Characters[mira].Hp with
                  Current = 1 }
          )
          ExhaustionSet(mira, 2) ]

let private restTests =
    testList
        "the rest"
        [ test "a quiet night is the rest it always was" {
              for quiet in [ start; having []; having [ { sign with Ready = None } ] ] do
                  Expect.equal
                      (Night.rest (Rng.fixedRolls [ 5 ]) quiet LongRest)
                      (Rest.rest (Rng.fixedRolls [ 5 ]) quiet LongRest)
                      "the same events"
          }

          test "in the night: whole recovery, a dark clock, the morning written ahead, then back to sleep" {
              let outcome = sleep (hurt (having [ sign ]))
              let woken = outcome.World
              Expect.equal (tellings outcome) [ "n1" ] "told"
              Expect.equal woken.Characters[mira].Hp.Current woken.Characters[mira].Hp.Max "healed first"
              Expect.equal woken.Characters[mira].Exhaustion 1 "one level less"
              Expect.isTrue (hourOf woken >= 20 || hourOf woken < 5) "dark"
              Expect.equal (World.nightLeft woken) 240 "half the night left"

              let again = sleep woken
              Expect.isEmpty (tellings again) "one a night"
              Expect.equal again.World.Clock woken.LastLongRest.Value "until the morning that was due"
              Expect.equal again.World.LastLongRest woken.LastLongRest "the same rest"
              Expect.equal again.World.Characters[mira].Exhaustion 1 "once a night"
              Expect.equal (World.nightLeft again.World) 0 "slept out"
              Expect.isSome (Rest.restRefusal again.World LongRest) "and the next is 16 hours off"
          }

          test "staying up needs nothing: the next long rest is 16 hours after that morning" {
              let woken = (sleep (having [ sign ])).World
              Expect.isNone (Rest.restRefusal (later 3 woken) LongRest) "still the night"
              Expect.isSome (Rest.restRefusal (later 5 woken) LongRest) "past it"
              Expect.isNone (Rest.restRefusal (later 20 woken) LongRest) "16 hours on"
          }

          test "on waking: at the end of the rest" {
              let outcome = sleep (having [ { sign with Moment = OnWaking } ])
              Expect.equal (tellings outcome) [ "n1" ] "told"
              Expect.equal outcome.World.LastLongRest (Some outcome.World.Clock) "the whole night slept"
          }

          test "nothing comes in the night to a party that sleeps by day; it keeps" {
              let day = later 14 (having [ sign ])
              Expect.equal (hourOf day) 7 "morning"
              Expect.isEmpty (tellings (sleep day)) "not now"
              Expect.isSome (Night.due (having [ sign ])) "another night"
          }

          test "a short rest tells nothing" {
              Expect.isFalse
                  (Night.rest (Rng.fixedRolls [ 5; 5 ]) (having [ sign ]) ShortRest |> List.exists _.IsNightTold)
                  "none"
          } ]

let private dueTests =
    testList
        "when one is due"
        [ test "one a rest, the longest ready first, and never two rests running" {
              let second =
                  { sign with
                      Key = NightKey "n2"
                      Ready = Some 0
                      Moment = OnWaking }

              let first = sleep (having [ sign; second ])
              Expect.equal (tellings first) [ "n2" ] "ready longest"
              let next = sleep (later 16 first.World)
              Expect.isEmpty (tellings next) "a quiet night after it"
              let third = sleep (later 20 next.World)
              Expect.equal (tellings third) [ "n1" ] "then the other"
              Expect.isNone (Night.due (later 40 third.World)) "each once"
          }

          test "not while something else has the party's attention" {
              let ready = having [ sign ]
              let plus notebook = Evolve.fold ready [ NotebookUpdated notebook ]
              Expect.isSome (Night.due ready) "due"

              let danger stage =
                  plus
                      { ready.Notebook with
                          Danger = Some { Foe = tam; Stage = stage } }

              Expect.isNone (Night.due (danger (DangerStage.Warned 1))) "a danger"
              Expect.isSome (Night.due (danger (DangerStage.Over 1))) "one that is over"

              Expect.isNone
                  (Night.due (
                      plus
                          { ready.Notebook with
                              Pending = [ Complication None ] }
                  ))
                  "another event about to be told"
          }

          test "an act that ends takes its events with it, and so does the book" {
              let ready = having [ sign ]
              Expect.isNone (Night.due (Evolve.fold ready [ ActEnded(1, 2); ActBegan(2, 2) ])) "the act"
              Expect.isNone (Night.due (Evolve.fold ready [ BookClosed 2 ])) "the book"
          }

          test "whoever comes must be able to, and be no enemy" {
              let visit = having [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ]
              Expect.isSome (Night.due visit) "can"
              Expect.isNone (Night.due (Evolve.fold visit [ AttitudeChanged(tam, Hostile) ])) "an enemy"
              Expect.isNone (Night.due (Evolve.fold visit [ LifeChanged(tam, Dead) ])) "dead"

              let joined =
                  { visit with
                      Party = visit.Party @ [ tam ] }

              Expect.isNone (Night.due joined) "one of the party does not come to it"

              let speaks = having [ night (Comes(keyOf "Old Tam")) (Joined(keyOf "Old Tam")) InTheNight ]
              Expect.isNone (Night.due speaks) "nor a companion speak who is none"

              Expect.isSome
                  (Night.due
                      { speaks with
                          Party = speaks.Party @ [ tam ] })
                  "a companion speaks"
          }

          test "whoever comes is brought to the party" {
              let away =
                  Evolve.fold
                      (having [ night (Comes(keyOf "Old Tam")) (Met(keyOf "Old Tam")) InTheNight ])
                      [ CharacterMoved(tam, cave) ]

              Expect.equal (sleep away).World.Characters[tam].Location here "here"
          }

          test "a stranger is made there, and stays the arc's secret until a page names them" {
              let visit = having [ night (Comes(keyOf "Oriel")) (Met(keyOf "Old Tam")) InTheNight ]
              let outcome = sleep visit

              let oriel = outcome.World.Characters.Values |> Seq.find (fun someone -> someone.Name = "Oriel")

              Expect.equal oriel.Location here "with the party"

              let pages narration = [ page 0 "" setupEvents; page 1 narration outcome.Events ]
              let entity = EntityRef.Character oriel.Id

              Expect.isTrue ((PlayersView.unrevealed (pages "It is dark.") "" outcome.World).Contains entity) "secret"
              Expect.isFalse ((PlayersView.unrevealed (pages "Oriel is here.") "" outcome.World).Contains entity) "met"

              Expect.notEqual
                  (PlayersView.roleless (pages "Oriel is here.") outcome.World).Characters[oriel.Id].Concept
                  oriel.Concept
                  "the role is never shown"
          } ]

let private readyTests =
    testList
        "ready"
        [ test "by what the party did, whenever that was, and never by pages alone" {
              let wrote nights =
                  page
                      0
                      ""
                      (setupEvents
                       @ [ ArcDrafted arc
                           CastBound(keyOf "Old Tam", Character tam, 0)
                           CastBound(keyOf "The Gull Inn", Location cave, 0)
                           NightsWritten(1, nights) ])

              let unready night = { night with Ready = None }

              let nights =
                  [ unready sign
                    { unready (night Dream (Met(keyOf "Old Tam")) InTheNight) with
                        Key = NightKey "n2" } ]

              let readied pages = Night.ready pages (Evolve.ofPages pages)
              let idle = wrote nights :: [ for number in 1..40 -> page number "Rain." [] ]
              Expect.isEmpty (readied idle) "forty pages do nothing"

              Expect.equal
                  (readied (idle @ [ page 41 "Old Tam nods." [] ]))
                  [ NightReady(NightKey "n2", 41) ]
                  "met, once a page has them there"

              let moved = idle @ [ page 41 "The inn." [ PartyMoved(cave, world.Party) ] ]
              Expect.equal (readied moved) [ NightReady(NightKey "n1", 41) ] "been there"

              let marked = moved @ [ page 42 "Rain." [ NightReady(NightKey "n1", 41) ] ]
              Expect.isEmpty (readied marked) "once"
          } ]

let private draftTests =
    let act = arc.Acts.Head
    let pages = [ page 0 "" setupEvents; page 1 "Old Tam nods." [] ]

    let afters world =
        Night.afters
            [ pages[0]
              { pages[1] with
                  Events = [ ArcDrafted arc; CastBound(keyOf "Old Tam", Character tam, 0) ] } ]
            world
            arc
            act

    let draft after kind who : NightDraft.Night =
        { After = after
          Kind = kind
          Who = who
          Moment = OnWaking
          What = " It  comes. " }

    let ofDraft world nights = Night.ofDraft world arc act (afters world) { Nights = nights }

    testList
        "drafts"
        [ test "an event waits for what is not done yet, or for a companion; the turning point's needs are left out" {
              Expect.equal
                  (afters start |> List.map fst)
                  [ "the party has met Oriel"; "the party has been to The Gull Inn" ]
                  "not Old Tam, met already, nor the foundry"

              Expect.contains
                  (afters
                      { start with
                          Party = start.Party @ [ tam ] }
                   |> List.map fst)
                  "Old Tam is in the party"
                  "a companion"
          }

          test "code keeps what it can use, with its own keys; a dream comes in the night" {
              let kept =
                  Expect.wantOk
                      (ofDraft
                          start
                          [ draft "the party has met Oriel" NightDraft.Kind.Dream "Old Tam"
                            draft "the party has met nobody" NightDraft.Kind.Sign "nobody" ])
                      "one is good"

              Expect.equal
                  kept
                  [ { night Dream (Met(keyOf "Oriel")) InTheNight with
                        What = "It comes."
                        Ready = None } ]
                  "kept"

              let more =
                  Expect.wantOk
                      (ofDraft (having [ sign ]) [ draft "the party has met Oriel" NightDraft.Kind.Person "Old Tam" ])
                      "a visitor"

              Expect.equal (more |> List.map _.Key) [ NightKey "n2" ] "a key is never used again"
          }

          test "refused: nobody who can come, an enemy, a companion as a visitor" {
              let visitor who world = ofDraft world [ draft "the party has met Oriel" NightDraft.Kind.Person who ]

              Expect.isError (visitor "nobody" start) "nobody"
              Expect.isError (visitor "Old Tam" (Evolve.fold start [ AttitudeChanged(tam, Hostile) ])) "an enemy"

              Expect.isError
                  (visitor
                      "Old Tam"
                      { start with
                          Party = start.Party @ [ tam ] })
                  "a companion"
          }

          test "asked for once an act, when the act is detailed" {
              Expect.isSome (Night.unwritten start) "to write"
              Expect.isNone (Night.unwritten (having [])) "none is an answer"
              Expect.isNone (Night.unwritten (Evolve.fold start [ ActEnded(1, 2); ActBegan(2, 2) ])) "not detailed yet"
          } ]

[<Tests>]
let tests = testList "events in the night (#338)" [ restTests; dueTests; readyTests; draftTests ]
