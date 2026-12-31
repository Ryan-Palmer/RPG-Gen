/// The two jobs that a town is dealt (#334), on the fixture story.
module RPGGen.Core.Tests.JobDealTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tests.Fixture

let private here = world.PartyLocation

let private lands =
    [ Rows.Setting.City
      Rows.Setting.Coast
      Rows.Setting.Water
      Rows.Setting.Farm
      Rows.Setting.Mountain
      Rows.Setting.Under
      Rows.Setting.Wild ]

let private dealt (lands: Rows.Setting list) = JobDeal.dealt world 1 (Set.ofList lands)

/// The party in a new place, one way from where it was.
let private goTo (name: string) (world: World) =
    let from = world.Locations[world.PartyLocation]
    let id = LocationId(name.ToLowerInvariant())

    let way toward =
        { To = toward
          Label = "a way"
          Tags = Set.empty }

    { world with
        PartyLocation = id
        Hubs = world.Hubs.Add(id, true)
        Locations =
            world.Locations
                .Add(
                    from.Id,
                    { from with
                        Exits = way id :: from.Exits }
                )
                .Add(
                    id,
                    { from with
                        Id = id
                        Name = name
                        Exits = [ way from.Id ] }
                ) }

[<Tests>]
let tests =
    testList
        "the jobs of a town (#334)"
        [ test "a town of any one land has two jobs, and so has one whose land nobody could tell" {
              for land in [] :: List.map List.singleton lands do
                  let made = Evolve.fold world (dealt land)
                  Expect.hasLength made.Hooks JobDeal.count $"%A{land}"
                  Expect.isTrue (made.Hooks |> List.forall _.Taken.IsNone) "both on offer"
                  Expect.equal made.PartyLocation here "nobody has gone"
          }

          test "the same story deals the same jobs, and no key twice" {
              Expect.equal (dealt lands) (dealt lands) "again"
              let once = Evolve.fold world (dealt lands)
              let twice = Evolve.fold once (JobDeal.dealt once 9 (Set.ofList lands))
              Expect.hasLength (twice.Hooks |> List.distinctBy _.Key) (2 * JobDeal.count) "four keys"
          }

          test "a town is dealt for once in an act: not again in its inn, nor at a job's place; the next town is" {
              let ready = SideQuestTests.opened
              Expect.isTrue (JobDeal.isWanted ready 1) "a hub with none"
              let after = Evolve.fold ready (JobDeal.dealt ready 1 (Set.ofList lands))
              let inn = goTo "Inn" after
              Expect.isTrue (SideQuests.toSeed inn 2) "the inn is a hub with nobody who offers"
              Expect.isFalse (JobDeal.isWanted inn 2) "but of the same town"

              let far =
                  { inn with
                      Ways =
                          [ { One = here
                              Other = inn.PartyLocation
                              Miles = 12
                              Terrain = Terrain.Open } ] }

              Expect.isTrue (JobDeal.isWanted far 2) "twelve miles on is another town"

              // The docks lie beyond a job's place, which is seven miles from its town (334-stories-trial).
              let jobPlace = after.Hooks.Head.Place.Value.At

              let docks miles =
                  let world = goTo "Docks" { after with PartyLocation = jobPlace }

                  let measured other length =
                      { One = jobPlace
                        Other = other
                        Miles = length
                        Terrain = Terrain.Open }

                  { world with
                      Ways = measured here 7 :: (miles |> Option.map (measured world.PartyLocation) |> Option.toList) }

              Expect.isTrue (SideQuests.toSeed (docks None) 2) "the docks are a hub"
              Expect.isFalse (JobDeal.isWanted (docks None) 2) "not yet measured: a short walk from a job's place"
              Expect.isFalse (JobDeal.isWanted (docks (Some 2)) 2) "nor once measured"
              Expect.isTrue (JobDeal.isWanted (docks (Some 8)) 2) "eight miles on is another town"

              let before =
                  { docks (Some 2) with
                      Seeded = Map [ here, -1 ] }

              Expect.isTrue (JobDeal.isWanted before 2) "a job's place of an earlier act keeps nobody from new jobs"

              let atJob =
                  { ready with
                      Hooks = after.Hooks
                      Seeded = Map.empty
                      PartyLocation = here
                      Hubs = ready.Hubs.Add(here, true) }

              let place =
                  { atJob.Hooks.Head.Place.Value with
                      At = here }

              let atJob =
                  { atJob with
                      Hooks =
                          [ { atJob.Hooks.Head with
                                Holder = ContactPlace(LocationId "nowhere")
                                Place = Some place } ] }

              Expect.isTrue (SideQuests.toSeed atJob 2) "a job's place may be a hub"
              Expect.isFalse (JobDeal.isWanted atJob 2) "it gets no jobs of its own"
          }

          test "a thing to carry is the asker's until the party takes the job, and goes over once" {
              let trouble =
                  Troubles.troubles |> List.find (fun trouble -> trouble.Thing |> Option.exists (snd >> _.IsParty))

              let roll =
                  Places.places
                  |> List.filter (fun place -> place.Name = trouble.Place)
                  |> Jobs.places (Rng.seeded 3UL) (Set.ofList lands) Troubles.troubles
                  |> Jobs.roll (Rng.seeded 3UL) [] 1
                  |> List.exactlyOne

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = None
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let made, _, _ = Decide.applyOps context world (Jobs.parts world roll)
              let hook = Jobs.hook made (HookKey "h1") roll
              let item = Expect.wantSome hook.Place.Value.Carried "something to carry"
              let hero = world.Party.Head

              Expect.contains (SideQuests.take made 1 hook) (ItemTransferred(item, HeldBy hero)) "handed over"

              let bereaved = Evolve.fold made [ LifeChanged(hero, Dead) ]

              Expect.contains
                  (SideQuests.take bereaved 1 hook)
                  (ItemTransferred(item, HeldBy world.Party[1]))
                  "never to the dead"

              let given = Evolve.fold made [ ItemTransferred(item, HeldBy hero) ]
              Expect.isFalse (SideQuests.take given 1 hook |> List.exists _.IsItemTransferred) "the page did it"
          } ]
