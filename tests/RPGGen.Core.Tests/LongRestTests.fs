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
                  [ "the party cannot take another long rest yet (11 hours 40 minutes left)" ]
                  "refused"

              Expect.equal outcome.World.Characters[mira].Hp.Current 2 "no healing"
              Expect.equal outcome.World.Clock hurtAgain.Clock "no time passes"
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
              // From the eight hours, over at 01:40; the party got up at 06:00.
              let reason minutes = refusals (rest LongRest (later (minutes - 260) rested)) |> List.tryHead

              Expect.stringContains (reason (5 * 60)).Value "(11 hours left)" "after 5 hours"
              Expect.stringContains (reason (15 * 60 + 30)).Value "(30 minutes left)" "after 15.5 hours"
              Expect.stringContains (reason (15 * 60 + 59)).Value "(1 minute left)" "one minute short"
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
