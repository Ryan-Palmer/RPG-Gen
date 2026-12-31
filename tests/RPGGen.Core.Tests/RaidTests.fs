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

              for name in
                  [ "Lighthouse Ledge"
                    "Cliff Farm"
                    "The Gull Inn"
                    "Forest Chapel"
                    "Harbour Street"
                    "Old Mill"
                    "Ledge Cave"
                    "Market" ] do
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

              let kind kind =
                  isRaided (
                      sleeps
                          camp
                          { evening with
                              Kinds = Map [ here, kind ] }
                  )

              Expect.isFalse (kind PlaceKind.Building) "the map has it as a building, whatever its name"
              Expect.isTrue (kind PlaceKind.Height) "or as a height"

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

          test "a camp made in the afternoon goes on through the night, and foes may come upon it too" {
              // Up at six in the morning, and it is two in the afternoon.
              let morning = at 6 (Evolve.fold world [ ArcDrafted arc ])
              let afternoon = Evolve.fold morning [ LongRestEnded morning.Clock ] |> at 14

              let hurt =
                  Evolve.fold
                      afternoon
                      [ for id in afternoon.Party ->
                            Damaged(
                                id,
                                1,
                                Piercing,
                                "a test",
                                { afternoon.Characters[id].Hp with
                                    Current = 1 }
                            ) ]

              let input = "We make camp here for the night."

              let rest =
                  { Actor = mira
                    Intent = "the party makes camp"
                    Kind = TakeRest LongRest }

              let slept dice =
                  Mechanics.runRaided
                      (Raid.raiders (Some StoryDifficulty.Normal) pages input)
                      (Some StoryDifficulty.Normal)
                      (CampByDay.answers hurt input [ rest ] RulingAnswers.none)
                      (Rng.fixedRolls dice)
                      hurt
                      [ rest ]

              let raided = slept [ 1; 1; 5; 5; 5; 5 ]
              Expect.isTrue (isRaided raided) "they come"
              let hour = World.minutes raided.World.Clock % 1440 / 60
              Expect.isTrue (hour >= 20 || hour < 5) "in the dark"
              Expect.isNone raided.World.Combat "only seen"
              Expect.isTrue (Dangers.isWorn hurt) "badly hurt as they made camp"
              Expect.isFalse (Dangers.isWorn raided.World) "the rest came first, in full"
              let told = CampByDay.sitsUp hurt raided.World [ rest ] |> Option.defaultValue ""
              Expect.stringContains told "still day" "how the night began"
              Expect.isFalse (told.Contains "whole night") "they did not sleep it through"

              let quiet = slept [ 2; 1; 5; 5; 5; 5 ]
              Expect.isFalse (isRaided quiet) "most nights are quiet"

              Expect.stringContains
                  (CampByDay.sitsUp hurt quiet.World [ rest ] |> Option.defaultValue "")
                  "the whole night"
                  "slept through"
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
