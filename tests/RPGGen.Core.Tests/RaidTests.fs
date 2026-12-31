/// Foes who come upon a camp in the wild at night (docs/design/real-dangers.md, slice 4), on the arc tests' story: Mira and Bram at Cliff Foot.
module RPGGen.Core.Tests.RaidTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private here = LocationId "cliff-foot"

let private arc = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"

let private at hour (current: World) =
    let minutes = (hour * 60 - World.minutes current.Clock % 1440 + 1440) % 1440
    Evolve.fold current (Clock.passTime current (minutes * 60))

/// Ten in the evening, nobody else about.
let private evening = Evolve.fold world [ ArcDrafted arc ] |> at 22

let private pages = [ ArcTests.blank ]

let private sleepsAfter input (rest: PlannedAction list) dice (current: World) =
    Mechanics.runRaided
        (Raid.raiders (Some StoryDifficulty.Normal) pages input)
        (Some StoryDifficulty.Normal)
        RulingAnswers.none
        (Rng.fixedRolls dice)
        current
        ({ Actor = mira
           Intent = "the party makes camp and sleeps"
           Kind = TakeRest LongRest }
         :: rest)

/// The first die says that they come; the next who.
let private sleeps input current = sleepsAfter input [] [ 1; 1; 5; 5; 5; 5 ] current

let private isRaided (outcome: Mechanics.Outcome) = outcome.Events |> List.exists _.IsCampRaided

let private camp = "We make camp and sleep."

let private place (change: Location -> Location) (current: World) =
    { current with
        Locations = current.Locations |> Map.change here (Option.map change) }

[<Tests>]
let tests =
    testList
        "a camp in the wild is attacked at night"
        [ test "they are woken in the dark, by foes no stronger than a road's, with the rest counted in full" {
              let tired =
                  Evolve.fold
                      evening
                      [ Damaged(
                            mira,
                            1,
                            Piercing,
                            "a test",
                            { evening.Characters[mira].Hp with
                                Current = evening.Characters[mira].Hp.Current - 1 }
                        ) ]

              let slept = sleeps camp tired
              Expect.isTrue (isRaided slept) "they come"
              let foes = Encounter.foesAt slept.World here
              Expect.isNonEmpty foes "here"
              Expect.isLessThanOrEqual (foes |> List.sumBy Encounter.xp) (Dangers.limit evening) "the road's limit"
              Expect.isNone slept.World.Combat "no fight yet: the page warns first"
              Expect.isFalse (slept.Events |> List.exists (fun event -> event.IsFightBegan)) "nor on this page"

              let hero = slept.World.Characters[mira]
              Expect.equal hero.Hp.Current hero.Hp.Max "healed as by a whole night"
              Expect.isTrue (slept.Events |> List.exists _.IsLongRestEnded) "the rest is taken"
              Expect.isGreaterThan (World.nightLeft slept.World) 0 "in the night, not as it ends"

              Expect.isGreaterThan
                  (World.minutes slept.World.Clock)
                  (World.minutes tired.Clock + 59)
                  "and not as they lie down"

              Expect.isNone (Rest.restRefusal slept.World LongRest) "they may sleep on afterwards"
          }

          test "once in an act, and by the dice" {
              Expect.isFalse (isRaided (sleepsAfter camp [] [ 2; 1; 5; 5; 5; 5 ] evening)) "most nights are quiet"
              Expect.isFalse (isRaided (sleeps camp (Evolve.fold evening [ CampRaided 1 ]))) "they came in this act"
              Expect.isTrue (isRaided (sleeps camp (Evolve.fold evening [ CampRaided 2 ]))) "not in this one"
              Expect.isFalse (isRaided (sleeps camp (at 22 world))) "no story, no act"
          }

          test "never under a roof, nor in a safe place, nor where the words go to a bed" {
              let named name = place (fun place -> { place with Name = name }) evening
              let told text = place (fun place -> { place with Description = text }) evening

              for name in [ "The Gull Inn"; "Forest Chapel"; "Harbour Street"; "Old Mill"; "Ledge Cave"; "Market" ] do
                  Expect.isFalse (isRaided (sleeps camp (named name))) name

              for name in [ "Pine Woods"; "The Long Moor"; "Cliff Ledge" ] do
                  Expect.isTrue (isRaided (sleeps camp (named name))) name

              Expect.isFalse (isRaided (sleeps camp (told "A cottage under the cliff."))) "a roof by its words"

              Expect.isFalse
                  (isRaided (
                      sleeps
                          camp
                          { evening with
                              Judged = Map [ here, true ] }
                  ))
                  "a place judged safe"

              let offering isHub =
                  { evening with
                      Hubs = Map [ here, isHub ]
                      Judged = Map [ here, false ] }

              Expect.isFalse (isRaided (sleeps camp (offering true))) "work is on offer"
              Expect.isTrue (isRaided (sleeps camp (offering false))) "asked about, and neither safe nor offering work"
              Expect.isFalse (isRaided (sleeps "We go back to the inn and sleep." evening)) "to a bed"
              Expect.isTrue (isRaided (sleeps "We bed down under the stars." evening)) "no bed"

              let beside =
                  let ledge =
                      { evening.Locations[here] with
                          Id = LocationId "cliff-ledge"
                          Name = "Cliff Ledge" }

                  { evening with
                      Locations = evening.Locations.Add(ledge.Id, ledge) }

              Expect.isTrue (isRaided (sleeps "We make camp here at Cliff Foot." beside)) "the place they are at"
              Expect.isFalse (isRaided (sleeps "We climb to Cliff Ledge and sleep." beside)) "another place"
          }

          test "never with a hero at 0 hit points, nor beside a foe, nor by day" {
              let down =
                  { evening with
                      Characters =
                          evening.Characters
                          |> Map.map (fun id one ->
                              if id = mira then
                                  { one with
                                      Hp = { one.Hp with Current = 0 }
                                      Life = Down }
                              else
                                  one) }

              let bram = evening.Party |> List.find ((<>) mira)

              let asked =
                  Mechanics.runRaided
                      (Raid.raiders None pages camp)
                      None
                      RulingAnswers.none
                      (Rng.fixedRolls [ 1; 1; 5; 5; 5; 5 ])
                      down
                      [ { Actor = bram
                          Intent = "sleeps"
                          Kind = TakeRest LongRest } ]

              Expect.isFalse (isRaided asked) "a hero is down"

              let dawn = at 9 evening
              Expect.isFalse (isRaided (sleeps camp dawn)) "asleep by day"

              let raided = (sleeps camp evening).World
              let again = { raided with Raided = Set.empty }
              Expect.isFalse (isRaided (sleeps camp (at 22 again))) "a foe is here already"
          }

          test "what they meant to do after the sleep waits for the next page" {
              let search =
                  { Actor = mira
                    Intent = "searches the cave in the morning"
                    Kind = Check("a search", SkillCheck Perception, Medium, Normal, None) }

              let slept = sleepsAfter camp [ search ] [ 1; 1; 5; 5; 5; 5 ] evening
              Expect.isTrue (isRaided slept) "they come"
              Expect.isTrue (slept.Rolls |> List.exists _.IsRefused) "and the search is not played"
          } ]
