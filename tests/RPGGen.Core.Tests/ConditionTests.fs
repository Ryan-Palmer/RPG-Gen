/// When conditions end (docs/design/conditions.md): a fight's rounds reach the clock and its round timers become
/// minute expiries when it ends (#142); with no minutes code picks the duration, and a held character can break free
/// (#138).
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
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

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

              let later = Evolve.fold after (Clock.advanceTime after (24 * 60))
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
              let down = Evolve.fold fight (Harm.damage (bram' fight) (bram' fight).Hp.Current Bludgeoning "a blow")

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
                              StartedOnPage = 3
                              Fled = None
                              Edges = None } ]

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
              let later = Evolve.fold after (Clock.advanceTime after 1)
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
                  Combat.playRoundWith
                      None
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
                  Combat.playRoundWith
                      None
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

let private timers (current: World) = current.Combat |> Option.map _.Timers |> Option.defaultValue []

let private timerOf id condition (current: World) =
    timers current
    |> List.tryFind (fun timer -> timer.Who = id && timer.Condition = condition)
    |> Option.map _.EndsAfterRound

let private noMinutes = [ None; Some 0; Some -3 ]

let private durationTests =
    testList
        "no minutes: code picks the duration (#138)"
        [ test "null and 0 minutes take the condition's SRD duration, and neither is refused" {
              for minutes in noMinutes do
                  let ends condition =
                      let after, _ = apply world [ AddCondition(miraId, condition, minutes) ]
                      expiry miraId condition after

                  let at minute = Some(Some(GameTime(start + minute)))
                  Expect.equal (ends Restrained) (at 1) $"Restrained: a minute ({minutes})"
                  Expect.equal (ends Grappled) (at 1) $"Grappled: a minute ({minutes})"
                  Expect.equal (ends Frightened) (at 1) $"Frightened: a minute ({minutes})"
                  Expect.equal (ends Poisoned) (at 60) $"Poisoned: an hour ({minutes})"
                  Expect.equal (ends Charmed) (at 60) $"Charmed: an hour ({minutes})"
                  // Momentary: one round, which is a minute on the clock outside a fight.
                  Expect.equal (ends Stunned) (at 1) $"Stunned: a round ({minutes})"
                  Expect.equal (ends Petrified) (Some None) $"Petrified: until magic removes it ({minutes})"
          }

          test "minutes the model gives are kept" {
              let after, _ = apply world [ AddCondition(miraId, Restrained, Some 480) ]
              Expect.equal (expiry miraId Restrained after) (Some(Some(GameTime(start + 480)))) "a night in a cell"
          }

          test "in a fight, no minutes is a round timer" {
              for minutes in noMinutes do
                  let after, _ =
                      apply
                          fight
                          [ AddCondition(miraId, Stunned, minutes)
                            AddCondition(bramId, Restrained, minutes)
                            AddCondition(wolfId, Poisoned, minutes) ]

                  Expect.equal (timerOf miraId Stunned after) (Some 2) "a round: through the next one"
                  Expect.equal (timerOf bramId Restrained after) (Some 11) "a minute"
                  Expect.equal (timerOf wolfId Poisoned after) (Some 601) "an hour"
          }

          test "nothing the Resolver adds is left without an end, in a fight or out of one" {
              let endless = set [ Prone; Petrified ]

              let conditions =
                  [ Blinded
                    Charmed
                    Deafened
                    Frightened
                    Grappled
                    Incapacitated
                    Invisible
                    Paralyzed
                    Poisoned
                    Restrained
                    Stunned
                    Unconscious ]

              for current in [ world; fight ] do
                  for condition in conditions do
                      for minutes in [ None; Some 0; Some 5 ] do
                          let after, _ = apply current [ AddCondition(miraId, condition, minutes) ]

                          let ends =
                              expiry miraId condition after |> Option.flatten |> Option.isSome
                              || (timerOf miraId condition after).IsSome

                          Expect.isTrue ends $"{condition} for {minutes} ends"

              Expect.isFalse (endless.Contains Poisoned) "only Prone and Petrified have no clock"
          }

          test "outside a fight a re-add leaves the end where it is (#277)" {
              let first, _ = apply world [ AddCondition(bramId, Poisoned, Some 5) ]
              Expect.equal (expiry bramId Poisoned first) (Some(Some(GameTime(start + 5)))) "five minutes"

              for minutes in [ None; Some 0; Some 2; Some 10 ] do
                  let again, events = apply first [ AddCondition(bramId, Poisoned, minutes) ]
                  Expect.equal (expiry bramId Poisoned again) (Some(Some(GameTime(start + 5)))) $"{minutes}: no change"
                  Expect.isEmpty events "and is no event"

              let over = Evolve.fold first (Clock.passTime first (5 * 60))
              Expect.isNone (expiry bramId Poisoned over) "it ends at its own time"
              let anew, _ = apply over [ AddCondition(bramId, Poisoned, Some 10) ]
              Expect.equal (expiry bramId Poisoned anew) (Some(Some(GameTime(start + 15)))) "then a new one is new"
          }

          test "outside a fight Frightened lasts a minute at most; Poisoned as long as it is given (#277)" {
              for minutes in [ None; Some 0; Some 1; Some 10; Some 60 ] do
                  let after, _ = apply world [ AddCondition(bramId, Frightened, minutes) ]

                  Expect.equal
                      (expiry bramId Frightened after)
                      (Some(Some(GameTime(start + 1))))
                      $"Frightened {minutes}"

              let poisoned, _ = apply world [ AddCondition(bramId, Poisoned, Some 480) ]
              Expect.equal (expiry bramId Poisoned poisoned) (Some(Some(GameTime(start + 480)))) "eight hours"
          }

          test
              "a Frightened given in the fight's last round keeps its time; one given after the fight ended does not (#277)" {
              // Won, routed or lost: the fight closes after the page's ops, so the condition was given in it.
              let frightened, _ = apply fight [ AddCondition(bramId, Frightened, Some 10) ]
              Expect.equal (timerOf bramId Frightened frightened) (Some 101) "ten minutes of rounds"
              let _, won = win frightened
              // One round played: 6 seconds, rounded up to a minute; 100 rounds left are ten minutes.
              Expect.equal (expiry bramId Frightened won) (Some(Some(GameTime(start + 11)))) "carried whole"
              let again, _ = apply won [ AddCondition(bramId, Frightened, Some 60) ]
              Expect.equal (expiry bramId Frightened again) (expiry bramId Frightened won) "and not moved after it"

              // Surrendered or fled: the fight has ended before the page's ops.
              let yielded = Evolve.fold fight (Clock.endFight fight FightEnd.Surrendered)
              let after, _ = apply yielded [ AddCondition(bramId, Frightened, Some 10) ]
              Expect.equal (expiry bramId Frightened after) (Some(Some(GameTime(start + 2)))) "a minute, from 17:41"
          }

          test "in a fight a re-add keeps the later timer" {
              let first, _ = apply fight [ AddCondition(bramId, Frightened, Some 2) ]
              Expect.equal (timerOf bramId Frightened first) (Some 21) "two minutes of rounds"
              let again, _ = apply first [ AddCondition(bramId, Frightened, None) ]
              Expect.equal (timerOf bramId Frightened again) (Some 21) "the default minute is shorter: kept"
              let longer, _ = apply first [ AddCondition(bramId, Frightened, Some 3) ]
              Expect.equal (timerOf bramId Frightened longer) (Some 31) "extended"

              // A minute expiry from before the fight is kept when it is the later end.
              let before, _ = apply arena [ AddCondition(bramId, Poisoned, Some 30) ]

              let inFight =
                  Evolve.fold
                      before
                      [ FightBegan
                            { Round = 1
                              Order = [ party miraId 20; party bramId 15; foe wolfId 10 Close ]
                              Timers = []
                              StartedOnPage = 3
                              Fled = None
                              Edges = None } ]

              let readded, _ = apply inFight [ AddCondition(bramId, Poisoned, Some 1) ]
              Expect.equal (expiry bramId Poisoned readded) (Some(Some(GameTime(start + 30)))) "the half hour stays"
              Expect.isNone (timerOf bramId Poisoned readded) "no shorter timer"
          }

          test "a condition a Concentration spell holds stays the spell's" {
              let held =
                  Evolve.fold
                      world
                      [ ConditionAdded(wolfId, Paralyzed, None)
                        ConcentrationStarted(
                            miraId,
                            { Spell = "hold-person"
                              Until = Some(GameTime(start + 1))
                              EndsAfterRound = None
                              Holds = [ { Bearer = wolfId; Effect = Paralyzed } ] }
                        ) ]

              let after, events = apply held [ AddCondition(wolfId, Paralyzed, Some 10) ]
              Expect.equal (expiry wolfId Paralyzed after) (Some None) "it ends with the Concentration"
              Expect.isEmpty events "no event"
          }

          test "a condition left without an end by an older log gets one when it is added again" {
              let old = Evolve.fold world [ ConditionAdded(bramId, Restrained, None) ]
              let after, _ = apply old [ AddCondition(bramId, Restrained, None) ]
              Expect.equal (expiry bramId Restrained after) (Some(Some(GameTime(start + 1)))) "a minute from now"
          }

          test "sleep is a minute, and the sleeper lies Prone; a downed character's Unconscious keeps no end" {
              let asleep, _ = apply world [ AddCondition(miraId, Unconscious, None) ]
              Expect.equal (expiry miraId Unconscious asleep) (Some(Some(GameTime(start + 1)))) "a minute"
              Expect.equal (expiry miraId Prone asleep) (Some None) "Prone, until they act"

              let down = Evolve.fold world (Harm.damage (bram' world) (bram' world).Hp.Current Bludgeoning "a blow")

              let after, _ = apply down [ AddCondition(bramId, Unconscious, Some 0) ]
              Expect.equal (expiry bramId Unconscious after) (Some None) "until healed (#82)"
          } ]

let private held =
    Evolve.fold world [ ConditionAdded(bramId, Restrained, None); ConditionAdded(bramId, Grappled, None) ]

let private check actor kind difficulty = act actor (Check("to get free", kind, difficulty, Normal, None))

let private heldConditions (current: World) =
    [ Grappled; Restrained ] |> List.filter (bram' current).Conditions.ContainsKey

let private escapeTests =
    testList
        "the escape check (#138)"
        [ test "a held character's own successful Strength or Dexterity check frees them" {
              for kind in [ SkillCheck Athletics; SkillCheck Acrobatics; AbilityCheck Strength; AbilityCheck Dexterity ] do
                  let outcome = Mechanics.run (Rng.fixedRolls [ 15 ]) held [ check bramId kind Easy ]
                  Expect.isEmpty (heldConditions outcome.World) $"{kind}: free of both"
                  Expect.contains outcome.Events (ConditionRemoved(bramId, Restrained)) "the event"
                  Expect.contains outcome.Events (ConditionRemoved(bramId, Grappled)) "and the grapple"
          }

          test "a failed check, another kind of check, or someone else's check frees nobody" {
              let after actions rolls = (Mechanics.run (Rng.fixedRolls rolls) held actions).World
              let both = [ Grappled; Restrained ]
              Expect.equal (heldConditions (after [ check bramId (SkillCheck Athletics) Hard ] [ 2 ])) both "failed"
              Expect.equal (heldConditions (after [ check bramId (SkillCheck Perception) Easy ] [ 19 ])) both "Wisdom"
              Expect.equal (heldConditions (after [ check miraId (SkillCheck Athletics) Easy ] [ 19 ])) both "Mira's"
          }

          test "in a fight the escape check is the turn's action" {
              let inFight =
                  Evolve.fold
                      held
                      [ AttitudeChanged(wolfId, Hostile)
                        FightBegan
                            { Round = 1
                              Order = [ party miraId 20; party bramId 15; foe wolfId 10 Close ]
                              Timers = []
                              StartedOnPage = 3
                              Fled = None
                              Edges = None } ]

              // Only Bram rolls (the others dodge).
              let dice (_: CharacterId) = Rng.fixedRolls [ 15 ]

              let outcome =
                  Round.round
                      dice
                      Set.empty
                      inFight
                      [ act miraId (Dodge "wary"); check bramId (SkillCheck Athletics) Easy; act wolfId (Dodge "wary") ]

              Expect.isEmpty (heldConditions outcome.World) "free"
              Expect.contains outcome.Events (ConditionRemoved(bramId, Restrained)) "the event"
          } ]

[<Tests>]
let tests = testList "conditions" [ fightEndTests; durationTests; escapeTests ]
