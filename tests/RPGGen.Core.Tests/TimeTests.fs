/// Contextual time, like a tabletop DM (#1, Ryan 9 Dec): each page picks moments, minutes or hours, or a journey
/// whose time code works out; every page moves the clock at least a few seconds, so short conditions end.
module RPGGen.Core.Tests.TimeTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let miraId = CharacterId "mira"

/// The clock in seconds since the story began.
let totalSeconds (current: World) = World.minutes current.Clock * 60 + current.Seconds

let genPace = Gen.elements [ Pace.Slow; Pace.Normal; Pace.Fast ]
let genTerrain = Gen.elements [ Terrain.Open; Terrain.Rough ]

let genTime =
    let count = Gen.choose (-100, 100_000)

    Gen.oneof
        [ count |> Gen.map Moments
          count |> Gen.map Minutes
          count |> Gen.map Hours
          Gen.map3 (fun miles pace terrain -> Travel(miles, pace, terrain)) count genPace genTerrain ]

type TimeArb =
    static member Time() = Arb.fromGen genTime

let config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<TimeArb> ]
        maxTest = 400 }

/// The fixture world moved on by `seconds`, so tests can start part way through a minute.
let after seconds = Evolve.fold world (Decide.passTime world seconds)

[<Tests>]
let tests =
    testList
        "time"
        [ test "seconds carry into the clock's minutes" {
              let start = totalSeconds world
              let later = after 50
              Expect.equal (totalSeconds later) (start + 50) "50 seconds"
              Expect.equal later.Seconds 50 "under a minute"

              let carried = Evolve.fold later (Decide.passTime later 25)
              Expect.equal (totalSeconds carried) (start + 75) "75 seconds"
              Expect.equal carried.Seconds 15 "one minute carried"
              Expect.equal (World.minutes carried.Clock) (World.minutes world.Clock + 1) "the clock moved a minute"
          }

          test "whole minutes are TimeAdvanced, the rest SecondsPassed" {
              Expect.equal (Decide.passTime world 125) [ TimeAdvanced 2; SecondsPassed 5 ] "2 min 5 s"
              Expect.equal (Decide.passTime world 120) [ TimeAdvanced 2 ] "2 min"
              Expect.equal (Decide.passTime world 6) [ SecondsPassed 6 ] "6 s"
              Expect.equal (Decide.advanceTime world 30) [ TimeAdvanced 30 ] "AdvanceTime as before"
          }

          test "the SRD travel pace: 2, 3 or 4 miles an hour, halved on rough ground" {
              Expect.equal (Srd.travelMinutes 6 Pace.Normal Terrain.Open) 120 "6 miles at 3 mph"
              Expect.equal (Srd.travelMinutes 6 Pace.Slow Terrain.Open) 180 "at 2 mph"
              Expect.equal (Srd.travelMinutes 6 Pace.Fast Terrain.Open) 90 "at 4 mph"
              Expect.equal (Srd.travelMinutes 6 Pace.Normal Terrain.Rough) 240 "rough halves the speed"
              Expect.equal (Srd.travelMinutes 0 Pace.Normal Terrain.Open) 0 "no distance"
          }

          test "a journey past a day's marching adds the nights (8 hours of travel a day)" {
              Expect.equal (Srd.travelMinutes 24 Pace.Normal Terrain.Open) (8 * 60) "a day's march, no night"
              Expect.equal (Srd.travelMinutes 27 Pace.Normal Terrain.Open) (25 * 60) "a day, a night, an hour"
              Expect.equal (Srd.travelMinutes 48 Pace.Normal Terrain.Open) (32 * 60) "two days' march, one night"
          }

          test "a page's pick in seconds, clamped and never refused" {
              Expect.equal (Decide.secondsOf (Moments 20)) 20 "moments"
              Expect.equal (Decide.secondsOf (Moments 0)) 6 "at least a round"
              Expect.equal (Decide.secondsOf (Moments 300)) 59 "moments stay under a minute"
              Expect.equal (Decide.secondsOf (Minutes 10)) 600 "minutes"
              Expect.equal (Decide.secondsOf (Minutes 0)) 60 "at least a minute"
              Expect.equal (Decide.secondsOf (Hours 2)) 7200 "hours"
              Expect.equal (Decide.secondsOf (Hours 100_000)) (30 * 24 * 3600) "at most 30 days"
              Expect.equal (Decide.secondsOf (Travel(3, Pace.Normal, Terrain.Open))) 3600 "3 miles at 3 mph"

              Expect.equal
                  (Decide.secondsOf (Travel(0, Pace.Normal, Terrain.Open)))
                  6
                  "a journey of nothing still moves"
          }

          test "a page moves the clock, except a rest page or a fight" {
              Expect.equal (Decide.pageTime world false (Minutes 5)) [ TimeAdvanced 5 ] "a minutes page"
              Expect.isEmpty (Decide.pageTime world true (Minutes 5)) "the rest already moved the clock"

              let fighting =
                  { world with
                      Combat =
                          Some
                              { Round = 1
                                Order = []
                                Timers = []
                                DeathSaves = Map.empty
                                StartedOnPage = 1 } }

              Expect.isEmpty (Decide.pageTime fighting false (Minutes 5)) "rounds keep the time in a fight"
          }

          test "a 1-minute stun ends on a minutes page, or after ten 6-second pages" {
              let stunned, _ = apply world [ AddCondition(miraId, Stunned, Some 1) ]

              let afterMinutes = Evolve.fold stunned (Decide.pageTime stunned false (Minutes 1))
              Expect.isFalse ((mira' afterMinutes).Conditions.ContainsKey Stunned) "a minute later"

              let pagesUntilFree =
                  Seq.unfold
                      (fun (current: World) ->
                          let next = Evolve.fold current (Decide.pageTime current false (Moments 6))
                          Some((mira' next).Conditions.ContainsKey Stunned, next))
                      stunned
                  |> Seq.takeWhile id
                  |> Seq.length

              Expect.equal (pagesUntilFree + 1) 10 "the tenth moments page ends it"
          }

          test "part way through a minute, a new condition's expiry rounds up, so it never ends early" {
              let mid = after 30
              let stunned, events = apply mid [ AddCondition(miraId, Stunned, Some 1) ]

              Expect.contains
                  events
                  (ConditionAdded(miraId, Stunned, Some(GameTime(World.minutes mid.Clock + 2))))
                  "rounded up"

              let early = Evolve.fold stunned (Decide.passTime stunned 59)
              Expect.isTrue ((mira' early).Conditions.ContainsKey Stunned) "still stunned after 59 seconds"
          }

          testPropertyWithConfig
              config
              "every page moves at least 6 seconds and at most 30 days"
              (fun (time: TimePassed) ->
                  let seconds = Decide.secondsOf time
                  Expect.isGreaterThanOrEqual seconds Decide.shortestPageSeconds "at least a round"
                  Expect.isLessThanOrEqual seconds (Decide.longestPageMinutes * 60) "at most 30 days"

                  let moved = Evolve.fold world (Decide.pageTime world false time)
                  Expect.equal (totalSeconds moved) (totalSeconds world + seconds) "the clock moves by exactly that"
                  Expect.isLessThan moved.Seconds 60 "seconds stay under a minute")

          testPropertyWithConfig
              config
              "longer journeys never take less time; rough ground and a slower pace never less"
              (fun (miles: int, pace: Pace, terrain: Terrain) ->
                  let miles = abs miles % 500
                  let time = Srd.travelMinutes miles pace terrain
                  Expect.isGreaterThanOrEqual (Srd.travelMinutes (miles + 1) pace terrain) time "more miles"
                  Expect.isGreaterThanOrEqual (Srd.travelMinutes miles pace Terrain.Rough) time "rough"
                  Expect.isGreaterThanOrEqual (Srd.travelMinutes miles Pace.Slow terrain) time "slow"
                  Expect.isLessThanOrEqual (Srd.travelMinutes miles Pace.Fast terrain) time "fast")

          testPropertyWithConfig
              config
              "a timed condition lasts at least its minutes and ends within a minute after"
              (fun (offset: int, duration: int, step: TimePassed) ->
                  let start = after (abs offset % 3600)
                  let duration = abs duration % 30 + 1
                  let poisoned, _ = apply start [ AddCondition(miraId, Poisoned, Some duration) ]
                  let began = totalSeconds poisoned
                  let seconds = Decide.secondsOf step
                  let moved = Evolve.fold poisoned (Decide.pageTime poisoned false step)
                  let held = (mira' moved).Conditions.ContainsKey Poisoned

                  if seconds < duration * 60 then
                      Expect.isTrue held $"ended early: {seconds} s of {duration} min from {began}"
                  elif seconds >= duration * 60 + 60 then
                      Expect.isFalse held $"ended late: {seconds} s of {duration} min from {began}")

          testPropertyWithConfig
              config
              "pages of time fold the same in one go as page by page (tear-out, fork)"
              (fun (times: TimePassed list) ->
                  let times = List.truncate 20 times

                  let pages =
                      times
                      |> List.scan
                          (fun (current: World, _) time ->
                              let events = Decide.pageTime current false time
                              Evolve.fold current events, events)
                          (world, [])
                      |> List.tail

                  let all = pages |> List.collect snd
                  let last = pages |> List.tryLast |> Option.map fst |> Option.defaultValue world
                  Expect.equal (Evolve.fold world all) last "one fold"
                  Expect.isEmpty (Invariants.check world last) "no broken invariants") ]
