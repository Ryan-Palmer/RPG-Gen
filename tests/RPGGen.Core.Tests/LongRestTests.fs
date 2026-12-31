module RPGGen.Core.Tests.LongRestTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"

let private rest kind (current: World) =
    Mechanics.run
        (Rng.fixedRolls [ 5; 5; 5; 5 ])
        current
        [ { Actor = mira
            Intent = "the party rests"
            Kind = TakeRest kind } ]

let private refusals (outcome: Mechanics.Outcome) =
    outcome.Rolls
    |> List.choose (function
        | Refused(_, reason) -> Some reason
        | _ -> None)

let private later (minutes: int) (current: World) = Evolve.fold current (Clock.passTime current (minutes * 60))

/// The fixture with Mira hurt, so a rest that works shows in her hit points.
let private hurt =
    { world with
        Characters =
            world.Characters.Add(
                mira,
                { world.Characters[mira] with
                    Hp =
                        { world.Characters[mira].Hp with
                            Current = 1 } }
            ) }

/// After the first long rest.
let private rested = (rest LongRest hurt).World

[<Tests>]
let tests =
    testList
        "a long rest needs 16 hours since the last one ended (#158)"
        [ test "the first long rest heals and notes when it ended" {
              Expect.isEmpty (refusals (rest LongRest hurt)) "allowed"
              Expect.equal rested.Characters[mira].Hp.Current rested.Characters[mira].Hp.Max "healed"
              Expect.equal rested.LastLongRest (Some(Rest.restedAt hurt)) "eight hours after they lay down, at 01:40"
              Expect.equal (World.minutes rested.Clock % 1440) (6 * 60) "and up in the morning"
          }

          test "whoever is with the party heals over its night, where the page ends" {
              let inn = world.Locations.Keys |> Seq.find ((<>) world.PartyLocation)
              let tam = world.Characters[CharacterId "old-tam"]

              // Old Tam lies hurt at the inn, and the party walks there and sleeps.
              let after rest answer (change: Character -> Character) =
                  let one =
                      change
                          { tam with
                              Location = inn
                              Attitude = Friendly
                              Conditions = Map.ofList [ Prone, None ]
                              Hp = { tam.Hp with Current = 1; Max = 4 } }

                  let before =
                      { world with
                          Characters = world.Characters.Add(tam.Id, one) }

                  let answer = PartyMoved(inn, world.Party) :: answer
                  let ended = Evolve.fold before (rest @ answer)
                  (Evolve.fold ended (Road.sleepBeside before rest answer ended)).Characters[tam.Id]

              let night = [ LongRestEnded world.Clock ]

              let tied (one: Character) =
                  { one with
                      Attitude = Hostile
                      Tags = one.Tags.Add "tied-up" }

              for change, hp, why in
                  [ id, 4, "a friend"
                    tied, 4, "a captive"
                    (fun (one: Character) ->
                        { one with
                            Location = world.PartyLocation }),
                    1,
                    "one left where they set out"
                    (fun one -> { one with Attitude = Hostile }), 1, "a free enemy"
                    (fun one -> { one with Attitude = Indifferent }), 1, "a bystander, or a foe who gave way"
                    (fun one -> { one with Life = Dead }), 1, "the dead"
                    (fun one ->
                        { one with
                            Tags = one.Tags.Add "hidden" }),
                    1,
                    "one nobody has seen" ] do
                  Expect.equal (after night [] change).Hp.Current hp why

              Expect.isFalse ((after night [] id).Conditions.ContainsKey Prone) "and on their feet"
              Expect.equal (after [] [] id).Hp.Current 1 "no night, no healing"

              let stabbed = [ Damaged(tam.Id, 1, Cold, "the cold", { tam.Hp with Current = 2; Max = 4 }) ]
              Expect.equal (after night stabbed id).Hp.Current 2 "hurt on this page"
              Expect.equal (after (night @ stabbed) [] id).Hp.Current 2 "hurt after the night"
              Expect.equal (after (stabbed @ night) [] id).Hp.Current 4 "hurt before it"

              let bound (one: Character) =
                  { one with
                      Attitude = Hostile
                      Tags = one.Tags.Add "restrained" }

              Expect.equal (after night [] bound).Hp.Current 4 "a captive whose bonds are only a tag"

              let joined =
                  [ CompanionJoined
                        { tam with
                            Location = inn
                            Hp = { tam.Hp with Current = 1; Max = 4 } } ]

              Expect.equal (after night joined id).Hp.Current 4 "one who joins them that evening"

              let waits = [ WaitSet(tam.Id, Some inn) ]

              Expect.equal
                  (after night waits (fun one -> { one with Attitude = Indifferent })).Hp.Current
                  4
                  "one told to wait there"

              let elsewhere = LocationId "far-away"

              let came = [ CharacterMoved(tam.Id, inn) ]
              Expect.equal (after night came (fun one -> { one with Location = elsewhere })).Hp.Current 1 "came at dawn"
          }

          test "a second one straight away is refused, with the time left, and heals nothing" {
              let hurtAgain =
                  { rested with
                      Characters =
                          rested.Characters.Add(
                              mira,
                              { rested.Characters[mira] with
                                  Hp =
                                      { rested.Characters[mira].Hp with
                                          Current = 2 } }
                          ) }

              let outcome = rest LongRest hurtAgain

              Expect.equal
                  (refusals outcome)
                  [ "the party cannot take another long rest yet (11 hours to go): nobody falls asleep, and no rest is taken however long they lie there" ]
                  "refused"

              Expect.equal outcome.World.Characters[mira].Hp.Current 2 "no healing"
              Expect.equal outcome.World.Clock hurtAgain.Clock "no time passes"
          }

          test "code never orders a refused night as one slept through" {
              let intent world = (Mechanics.settleRest world (Some LongRest) [] |> fst |> List.exactlyOne).Intent

              Expect.stringContains (intent hurt) "sleeps through the night" "a night they get"
              Expect.isFalse ((intent rested).Contains "sleeps") "one they do not"
          }

          test "a bed an evening or two after a late one is a night's rest: it begins as soon as it may" {
              // To bed at 00:40, up at 08:40; the next long rest may start at 00:40.
              let late = (rest LongRest (later (7 * 60) hurt)).World
              Expect.equal (World.minutes late.Clock % 1440) (8 * 60 + 40) "up late"

              let evening =
                  Evolve.fold
                      (later (12 * 60) late)
                      [ Damaged(
                            mira,
                            1,
                            Piercing,
                            "a test",
                            { late.Characters[mira].Hp with
                                Current = 1 }
                        ) ]

              let night = rest LongRest evening
              Expect.isEmpty (refusals night) "to bed at 20:40"
              Expect.equal night.World.Characters[mira].Hp.Current late.Characters[mira].Hp.Max "healed"
              Expect.equal (World.minutes night.World.Clock % 1440) (8 * 60 + 40) "eight hours from 00:40"
              Expect.equal night.World.LastLongRest (Some night.World.Clock) "and counted from there"

              Expect.isEmpty (refusals (rest LongRest (later (9 * 60) late))) "nor at 17:40, seven hours early"
              Expect.isNonEmpty (refusals (rest LongRest (later (8 * 60) late))) "not at 16:40, by day"
          }

          test "whoever lies down when it is evening by the almanac sleeps, and never two nights in one day" {
              /// Up at this minute of the day, and to bed this many minutes later.
              let bed up later' =
                  let clock = World.minutes hurt.Clock
                  let woken = Evolve.fold hurt [ TimeAdvanced(1440 - clock % 1440 + up) ]
                  let woken = Evolve.fold woken [ LongRestEnded woken.Clock ]
                  let bed = later later' woken
                  woken, bed, rest LongRest bed

              // Up at 05:43, to bed at 17:05; up at 11:00, to bed at 19:10; up at 16:00, to bed at 17:00.
              for up, awake, ends in
                  [ 5 * 60 + 43, 11 * 60 + 22, 6 * 60; 11 * 60, 8 * 60 + 10, 11 * 60; 16 * 60, 60, 16 * 60 ] do
                  let woken, bed, night = bed up awake
                  Expect.isEmpty (refusals night) $"up at {up}: slept"
                  Expect.equal (World.minutes night.World.Clock % 1440) ends $"up at {up}: and woken"

                  Expect.isGreaterThanOrEqual
                      (World.minutes night.World.LastLongRest.Value)
                      (World.minutes woken.Clock + 24 * 60)
                      "a day after the last"

                  Expect.equal
                      (Rest.waitUp bed)
                      (World.minutes woken.Clock + 16 * 60 - World.minutes bed.Clock)
                      "they sit up until it may begin"

              let _, _, noon = bed (6 * 60) (6 * 60)

              Expect.stringContains
                  (refusals noon |> List.exactlyOne)
                  "(5 hours to go)"
                  "at noon: when the evening comes, not 16 hours on"

              // The rule and the almanac have one evening.
              for hour in 0..23 do
                  let time = GameTime(hour * 60 + 59)

                  let isBedtime =
                      match World.dayPart time with
                      | DayPart.Evening
                      | DayPart.Night
                      | DayPart.DeepNight -> true
                      | _ -> false

                  Expect.equal (World.untilEvening time = 0) isBedtime $"{hour}:59"
          }

          test "an hour's rest and then the night on one page is the night" {
              let hour: PlannedAction =
                  { Actor = mira
                    Intent = "they rest an hour"
                    Kind = TakeRest ShortRest }

              let both = [ hour; { hour with Kind = TakeRest LongRest } ]
              let settled, _ = Mechanics.settleRest hurt None both
              let after = Mechanics.run (Rng.fixedRolls [ 5; 5; 5; 5 ]) hurt settled
              Expect.isTrue (after.Events |> List.exists _.IsLongRestEnded) "a long rest"
              Expect.equal (fst (Mechanics.settleRest hurt None [ hour ])) [ hour ] "an hour alone stays one"

              let refused = later (3 * 60) rested
              Expect.equal (fst (Mechanics.settleRest refused None both)) both "an hour is had where no night is"
          }

          test "no second bed by day after an afternoon camp" {
              // Camped at noon, the eight hours over at 20:00, up at 06:00.
              let noon = later (18 * 60 + 20) hurt
              Expect.equal (World.minutes noon.Clock % 1440) (12 * 60) "noon"
              let morning = (rest LongRest noon).World
              Expect.equal (World.minutes morning.Clock % 1440) (6 * 60) "up at six"
              Expect.isNonEmpty (refusals (rest LongRest (later 60 morning))) "at seven"
              Expect.isEmpty (refusals (rest LongRest (later (12 * 60) morning))) "at six in the evening"
          }

          test "a night nobody could rest through is not the last long rest (#341)" {
              let down =
                  { world.Characters[mira] with
                      Hp =
                          { world.Characters[mira].Hp with
                              Current = 0 }
                      Life = Down }

              let alone =
                  { world with
                      Party = [ mira ]
                      Characters = world.Characters.Add(mira, down) }

              let night = (rest LongRest alone).World
              Expect.equal night.Characters[mira].Hp.Current 0 "the dying gain nothing"
              Expect.isGreaterThan night.Clock alone.Clock "the night passes"

              let stable = Evolve.fold night [ DeathSaveRolled(mira, DeathSaves.stable) ]
              let outcome = rest LongRest stable
              Expect.isEmpty (refusals outcome) "once stable, the rest is allowed"
              Expect.equal outcome.World.Characters[mira].Hp.Current 1 "and wakes her"
              Expect.equal outcome.World.LastLongRest night.LastLongRest "nobody had a long rest"
          }

          test "the time left counts down; at 16 hours it is allowed" {
              // The eight hours were over at 22:00; the party got up at 06:00.
              let early =
                  { rested with
                      LastLongRest = Some(GameTime(World.minutes rested.Clock - 8 * 60)) }

              let reason minutes = refusals (rest LongRest (later (minutes - 8 * 60) early)) |> List.tryHead

              Expect.stringContains (reason (9 * 60)).Value "(7 hours to go" "after 9 hours"
              Expect.stringContains (reason (15 * 60 + 30)).Value "(30 minutes to go" "after 15.5 hours"
              Expect.stringContains (reason (15 * 60 + 59)).Value "(1 minute to go" "one minute short"
              Expect.isNone (reason (16 * 60)) "16 hours exactly"
              Expect.isNone (reason (30 * 60)) "later"
          }

          test "a short rest is allowed straight after a long one" {
              Expect.isEmpty (refusals (rest ShortRest rested)) "short"
          }

          test "/rest long is refused in the quill with the same reason; /rest short is not" {
              Expect.isError (Commands.parse rested mira "/rest long") "long"
              Expect.isOk (Commands.parse rested mira "/rest short") "short"
              Expect.isOk (Commands.parse (later (16 * 60) rested) mira "/rest long") "after 16 hours"
          } ]
