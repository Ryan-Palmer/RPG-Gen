/// When conditions end (docs/design/conditions.md): a fight's rounds reach the clock and its round timers become
/// minute expiries when it ends (#142).
module RPGGen.Core.Tests.ConditionTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private cave = LocationId "ledge-cave"

/// The fixture's clock: 17:40, no seconds.
let private start = World.minutes world.Clock

let private arena = Evolve.fold world [ AttitudeChanged(wolfId, Hostile) ]

let private party id initiative =
    { Id = id
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private foe id initiative zone =
    { Id = id
      Side = FoeSide
      Initiative = initiative
      Zone = Some zone }

/// A fight on round 1: Mira, Bram, then the wolf at `zone`.
let private fightAt zone =
    Evolve.fold
        arena
        [ FightBegan
              { Round = 1
                Order = [ party miraId 20; party bramId 15; foe wolfId 10 zone ]
                Timers = []
                StartedOnPage = 3 } ]

let private fight = fightAt Close

let private onRound round (current: World) = Evolve.fold current [ RoundBegan round ]

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private kill id =
    update id (fun character ->
        { character with
            Life = Dead
            Hp = { character.Hp with Current = 0 } })

/// The wolf dies and the round page closes: the closing events and the world after them.
let private win (current: World) =
    let beaten = kill wolfId current
    let closing = Combat.close beaten
    closing, Evolve.fold beaten closing

let private expiry id condition (current: World) = current.Characters[id].Conditions.TryFind condition

let private act actor kind : PlannedAction =
    { Actor = actor
      Intent = "acts"
      Kind = kind }

let private fightEndTests =
    testList
        "a fight ends (#142)"
        [ test "a timed condition set in a fight that ends first still ends" {
              let poisoned, _ = apply fight [ AddCondition(miraId, Poisoned, Some 1) ]
              Expect.equal (expiry miraId Poisoned poisoned) (Some None) "a round timer, no minute expiry yet"

              let closing, after = win poisoned
              Expect.isNone after.Combat "the fight is over"
              // 6 seconds into 17:40 rounds up to 17:41; 10 rounds left is one more minute.
              Expect.contains
                  closing
                  (ConditionTimed(miraId, Poisoned, GameTime(start + 2)))
                  "the timer goes to the clock"

              Expect.equal
                  (expiry miraId Poisoned after)
                  (Some(Some(GameTime(start + 2))))
                  "still Poisoned, with an end"

              Expect.isFalse
                  (closing |> List.exists _.IsConditionAdded)
                  "the condition is not new: no page fact says so again"

              let later = Evolve.fold after (Decide.advanceTime after (24 * 60))
              Expect.isNone (expiry miraId Poisoned later) "gone a day later"
          }

          test "the clock moves 6 seconds for each round played" {
              let _, short = win (fight |> onRound 3)
              Expect.equal (World.minutes short.Clock, short.Seconds) (start, 18) "three rounds"

              let _, long = win (fight |> onRound 11)
              Expect.equal (World.minutes long.Clock, long.Seconds) (start + 1, 6) "eleven rounds"
          }

          test "a timer due at the last round's end ends its condition" {
              let stunned, _ = apply fight [ AddCondition(bramId, Frightened, Some 1) ]
              let closing, after = win (stunned |> onRound 11)
              Expect.contains closing (ConditionRemoved(bramId, Frightened)) "round 1 + 10 is up"
              Expect.isNone (expiry bramId Frightened after) "gone"
              Expect.isFalse (closing |> List.exists _.IsConditionTimed) "nothing to carry"
          }

          test "rounds left round up to whole minutes, counted from the fight's end" {
              let frightened, _ = apply (fight |> onRound 4) [ AddCondition(bramId, Frightened, Some 2) ]
              // Set in round 4 for 20 rounds (ends after round 24); the fight ends in round 9: 15 rounds left.
              let _, after = win (frightened |> onRound 9)
              // 54 seconds rounds up to 17:41; 15 rounds round up to 2 minutes.
              Expect.equal (expiry bramId Frightened after) (Some(Some(GameTime(start + 3)))) "late, never early"
          }

          test "a downed bearer's Unconscious is not timed (healing ends it)" {
              let down = Evolve.fold fight (Decide.damage (bram' fight) (bram' fight).Hp.Current Bludgeoning "a blow")

              let timed =
                  Evolve.fold
                      down
                      [ RoundTimerSet
                            { Who = bramId
                              Condition = Unconscious
                              EndsAfterRound = 8 } ]

              let closing, after = win timed
              Expect.isFalse (closing |> List.exists _.IsConditionTimed) "not timed"
              Expect.equal (expiry bramId Unconscious after) (Some None) "until healed"
          }

          test "a minute condition from before the fight ends when the fight's time reaches it" {
              let frightened, _ = apply arena [ AddCondition(bramId, Frightened, Some 1) ]

              let inFight =
                  Evolve.fold
                      frightened
                      [ FightBegan
                            { Round = 10
                              Order = [ party miraId 20; party bramId 15; foe wolfId 10 Close ]
                              Timers = []
                              StartedOnPage = 3 } ]

              let closing, after = win inFight
              Expect.contains closing (ConditionRemoved(bramId, Frightened)) "ten rounds are a minute"
              Expect.isNone (expiry bramId Frightened after) "gone"
          }

          test "a 1-minute spell or feature started in the fight outlives a two-round fight" {
              let started =
                  Evolve.fold
                      fight
                      [ FeatureStarted(miraId, ClassFeatures.lasting fight InnateSorcery 1)
                        ConcentrationStarted(
                            miraId,
                            { Spell = "bless"
                              Until = Spellcasting.until fight (Spells.For(Spells.Minutes 1))
                              EndsAfterRound = Spellcasting.untilRound fight (Spells.For(Spells.Minutes 1))
                              Holds = [] }
                        ) ]

              let holding (current: World) =
                  Active.has InnateSorcery (mira' current), (mira' current).Concentration.IsSome

              let _, after = win (started |> onRound 2)
              Expect.equal (holding after) (true, true) "12 seconds on: both hold"
              let later = Evolve.fold after (Decide.advanceTime after 1)
              Expect.equal (holding later) (false, false) "a minute later both are over"
          }

          test "a duration started late in a fight counts from the rounds already played" {
              let late = fight |> onRound 9
              // 48 seconds of the fight are not on the clock yet: 17:40:48 rounds up to 17:41, plus the minute.
              let sorcery = ClassFeatures.lasting late InnateSorcery 1
              Expect.equal sorcery.Ends (Some(GameTime(start + 2))) "the feature"

              Expect.equal
                  (Spellcasting.until late (Spells.For(Spells.Minutes 1)))
                  (Some(GameTime(start + 2)))
                  "the spell"

              let _, after = win (Evolve.fold late [ FeatureStarted(miraId, sorcery) ])
              Expect.isTrue (Active.has InnateSorcery (mira' after)) "not ended by the fight's 54 seconds"
          }

          test "a party that flees carries its timers out, and the rounds reach the clock" {
              let poisoned, _ = apply (fightAt Far) [ AddCondition(miraId, Poisoned, Some 1) ]

              let play =
                  Combat.playRound
                      11UL
                      4
                      (poisoned |> onRound 2)
                      []
                      []
                      [ act miraId (Flee cave); act bramId (Flee cave) ]
                  |> Option.defaultWith (fun () -> failtest "a round is played")

              let after = play.Outcome.World
              Expect.equal (List.last play.Outcome.Events) (FightEnded FightEnd.Fled) "fled"
              Expect.equal (World.minutes after.Clock, after.Seconds) (start, 12) "two rounds"
              // Set in round 1 (ends after round 11), fled in round 2: 9 rounds left, one minute after 17:41.
              Expect.equal (expiry miraId Poisoned after) (Some(Some(GameTime(start + 2)))) "an end on the clock"
          }

          test "a party that yields carries its timers out, and the rounds reach the clock" {
              let poisoned, _ = apply fight [ AddCondition(miraId, Poisoned, Some 1) ]

              let play =
                  Combat.playRound
                      11UL
                      4
                      (poisoned |> onRound 2)
                      []
                      []
                      [ act miraId (Yield "we yield"); act bramId (Yield "we yield") ]
                  |> Option.defaultWith (fun () -> failtest "a round is played")

              let after = play.Outcome.World
              Expect.equal (List.last play.Outcome.Events) (FightEnded FightEnd.Surrendered) "surrendered"
              Expect.equal (World.minutes after.Clock, after.Seconds) (start, 12) "two rounds"
              Expect.equal (expiry miraId Poisoned after) (Some(Some(GameTime(start + 2)))) "an end on the clock"
          }

          test "ConditionTimed gives a condition the character has an end, and nothing to one they lack" {
              let poisoned = Evolve.fold world [ ConditionAdded(miraId, Poisoned, None) ]
              let timed = Evolve.fold poisoned [ ConditionTimed(miraId, Poisoned, GameTime(start + 5)) ]
              Expect.equal (expiry miraId Poisoned timed) (Some(Some(GameTime(start + 5)))) "the end"

              let none = Evolve.fold world [ ConditionTimed(miraId, Poisoned, GameTime(start + 5)) ]
              Expect.isNone (expiry miraId Poisoned none) "no condition appears"
          } ]

[<Tests>]
let tests = testList "conditions" [ fightEndTests ]
